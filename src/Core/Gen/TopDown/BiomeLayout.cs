using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>Two neighboring habitats and the contribution of the second, sampled in absolute reef coordinates.</summary>
public readonly record struct BiomeBlend(BiomeDefinition First, BiomeDefinition Second, float SecondWeight)
{
    public BiomeDefinition Dominant => SecondWeight < 0.5f ? First : Second;
}

/// <summary>
/// A deterministic, area-balanced partition of the reef. Boundaries follow a continuous warped coordinate.
/// A path can branch either way from the Sunlit starting region, and its blend bands never intersect.
/// </summary>
public sealed partial class BiomeLayout
{
    public const int Version = 1;
    public const int BiomesPerRun = 5;
    const int Fade = 6, MinimumSpan = 22;
    const int MaxOrders = 72, MaxSearchSteps = 4096;

    readonly Phase _phase;
    readonly float[] _cuts;
    readonly Star? _star;

    public IReadOnlyList<BiomeDefinition> Definitions { get; }
    public IReadOnlyList<string> OrderedIds { get; }

    BiomeLayout(BiomeDefinition[] definitions, BiomeDefinition start, Phase phase, float[] cuts, Star? star = null)
    {
        Definitions = Array.AsReadOnly(definitions);
        OrderedIds = Array.AsReadOnly(definitions.Select(d => d.Id).ToArray());
        _phase = phase;
        _cuts = cuts;
        _star = star;
        _start = start;
    }

    public BiomeBlend At(Vector2 at, float band)
    {
        if (_star is { } star) return star.At(at, band, Definitions);
        float phase = _phase.At(at, band);
        for (int i = 0; i < _cuts.Length; i++)
        {
            float cut = _cuts[i];
            if (phase <= cut - Fade) return Pure(Definitions[i]);
            if (phase < cut + Fade)
                return new BiomeBlend(Definitions[i], Definitions[i + 1], Smooth((phase - cut + Fade) / (Fade * 2f)));
        }
        return Pure(Definitions[^1]);
    }

    public BiomeDefinition DominantAt(Vector2 at, float band) => At(at, band).Dominant;

    static BiomeBlend Pure(BiomeDefinition biome) => new(biome, biome, 0f);
    static float Smooth(float t) => t * t * (3f - 2f * t);

    internal static BiomeLayout Plan(FiniteReef reef, ulong seed, BiomeCatalog catalog, IReadOnlyList<string>? orderedIds)
    {
        var start = reef.Start(1);
        var side = MakePhase(seed, start, branch: true);
        var descent = MakePhase(seed, start, branch: false);
        if (orderedIds is not null)
        {
            var replay = orderedIds.Select(catalog.Get).ToArray();
            if (replay.Length != BiomesPerRun || replay.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() != BiomesPerRun ||
                !replay.Any(b => b.Id == catalog.Default.Id))
                throw new InvalidOperationException("The saved reef needs five distinct habitats including the starting biome.");
            if (IsPath(replay, catalog))
            {
                bool branch = replay[0].Id != catalog.Default.Id;
                var phase = branch ? side : descent;
                if (Fit(replay, catalog, phase, CountWater(reef, phase), start, branch) is { } path) return path;
            }
            return PlanStar(reef, seed, catalog, replay)
                ?? throw new InvalidOperationException("The saved habitat order no longer fits the reef generation contract.");
        }

        var sideWater = CountWater(reef, side);
        foreach (var order in CandidateOrders(catalog, seed, branch: true, sideWater, side.At(start, 1f)))
            if (Fit(order, catalog, side, sideWater, start, branch: true) is { } layout) return layout;

        var descentWater = CountWater(reef, descent);
        foreach (var order in CandidateOrders(catalog, seed, branch: false, descentWater, descent.At(start, 1f)))
            if (Fit(order, catalog, descent, descentWater, start, branch: false) is { } layout) return layout;

        return PlanStar(reef, seed, catalog, null)
            ?? throw new InvalidOperationException("The biome catalog could not fit five compatible habitats around the start within their area limits.");
    }

    public BiomeDefinition Starting => _start;
    readonly BiomeDefinition _start;

    // Both phases run across and down the reef. A sideways bearing puts Sunlit between two contacts,
    // while the downwards bearing can put it first when authored area and neighbor rules are tighter.
    static Phase MakePhase(ulong seed, Vector2 start, bool branch)
    {
        var rng = new Rng(seed).Stream(branch ? "habitat branches" : "habitat descent");
        float inward = MathF.Atan2(-start.Y, -start.X);
        float bearing = inward + rng.Range(-0.49f, 0.49f);
        if (branch) bearing += (rng.Int(2) == 0 ? 1f : -1f) * MathF.PI * 0.5f;
        return new Phase(new Vector2(MathF.Cos(bearing), MathF.Sin(bearing)), branch ? 0.96f : 0.48f,
            branch ? 0.46f : 1f, rng.Range(0f, MathF.Tau), rng.Range(0f, MathF.Tau));
    }

    readonly record struct Phase(Vector2 Direction, float Across, float Descending, float BendA, float BendB)
    {
        public float At(Vector2 at, float band)
        {
            float along = Vector2.Dot(at, Direction);
            float side = at.Y * Direction.X - at.X * Direction.Y;
            float depth = (band - 1f) * ReefField.Band;
            return along * Across + depth * Descending + MathF.Sin(side * 0.038f + depth * 0.025f + BendA) * 7f
                + MathF.Sin(along * 0.047f + side * 0.012f - depth * 0.016f + BendB) * 3f;
        }
    }

    readonly record struct Water(int First, int[] Counts, int[] BandTotals)
    {
        public int Total => Counts[^1];
        public int Span => Counts.Length - 1;
        public int Before(float phase) => Counts[Math.Clamp((int)MathF.Floor(phase) - First, 0, Span)];
    }

    static Water CountWater(FiniteReef reef, Phase phase)
    {
        // Absolute reef dimensions and bounded bends fit comfortably in this signed one-metre histogram.
        const int extent = 512;
        var counts = new int[extent * 2];
        var depths = new int[counts.Length];
        int first = counts.Length, last = 0;
        for (int band = 1; band < Crossover.FinalDepth; band++)
        for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
        for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
        {
            if (reef.Sample(x, z, band * ReefField.Steps) >= 0f) continue;
            var at = new Vector2(x, z) * ReefField.Cell;
            int bin = (int)MathF.Floor(phase.At(at, band)) + extent;
            counts[bin]++;
            depths[bin] += band;
            first = Math.Min(bin, first);
            last = Math.Max(bin, last);
        }

        int span = last - first + 1;
        var water = new int[span + 1];
        var bands = new int[span + 1];
        for (int i = 0; i < span; i++)
        {
            water[i + 1] = water[i] + counts[first + i];
            bands[i + 1] = bands[i] + depths[first + i];
        }
        return new Water(first - extent, water, bands);
    }

    static IEnumerable<BiomeDefinition[]> CandidateOrders(BiomeCatalog catalog, ulong seed, bool branch, Water water, float startPhase)
    {
        float startShare = water.Before(startPhase) / (float)water.Total;
        int[] starts = branch ? new[] { 1, 2, 3 }.OrderBy(i => MathF.Abs((i + 0.5f) / BiomesPerRun - startShare)).ToArray()
                              : new[] { 0 };
        var rng = new Rng(seed).Stream(branch ? "branched habitat selection" : "descending habitat selection");
        var definitions = catalog.Definitions.Where(d => d.Id != catalog.Default.Id).OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        // Stable, weighted random order. Re-key for each slot to avoid forcing the same first choices into all paths.
        var picks = new BiomeDefinition[BiomesPerRun][];
        for (int i = 0; i < picks.Length; i++)
            picks[i] = definitions.OrderBy(d => -MathF.Log(MathF.Max(1e-6f, rng.NextFloat())) / d.Weight).ToArray();

        foreach (int centre in starts)
        {
            var order = new BiomeDefinition[BiomesPerRun];
            order[centre] = catalog.Default;
            var taken = new HashSet<string>(StringComparer.Ordinal) { catalog.Default.Id };
            int steps = 0, results = 0;
            foreach (var path in Advance(centre, centre)) yield return path;

            IEnumerable<BiomeDefinition[]> Advance(int left, int right)
            {
                if (++steps > MaxSearchSteps || results >= MaxOrders) yield break;
                if (left == 0 && right == order.Length - 1)
                {
                    if (order.Sum(d => d.MinShare) > 1f || order.Sum(d => d.MaxShare) < 1f) yield break;
                    results++;
                    yield return (BiomeDefinition[])order.Clone();
                    yield break;
                }

                bool extendLeft = left > 0;
                int slot = extendLeft ? left - 1 : right + 1;
                var previous = order[extendLeft ? left : right];
                foreach (var next in picks[slot])
                {
                    if (steps >= MaxSearchSteps || results >= MaxOrders) break;
                    if (taken.Contains(next.Id) || !catalog.CanTouch(previous.Id, next.Id)) continue;
                    taken.Add(next.Id);
                    order[slot] = next;
                    foreach (var path in Advance(extendLeft ? slot : left, extendLeft ? right : slot)) yield return path;
                    taken.Remove(next.Id);
                }
            }
        }
    }

    static BiomeLayout? Fit(BiomeDefinition[] definitions, BiomeCatalog catalog, Phase phase, Water water, Vector2 start, bool branch)
    {
        if (!IsPath(definitions, catalog)) return null;

        float startPhase = phase.At(start, 1f);
        float protection = branch ? 19f : 13f;
        int span = water.Span;
        int stride = span + 1;
        var parents = new int[BiomesPerRun * stride];
        var previous = new float[stride];
        var next = new float[stride];
        Array.Fill(previous, float.PositiveInfinity);
        previous[0] = 0f;
        // Find split points by volume, with narrow blend strips and enough pure habitat on both sides.
        for (int region = 0; region < definitions.Length; region++)
        {
            var definition = definitions[region];
            int min = (int)MathF.Ceiling(definition.MinShare * water.Total);
            int max = (int)MathF.Floor(definition.MaxShare * water.Total);
            bool first = region == 0, last = region == definitions.Length - 1;
            bool home = definition.Id == catalog.Default.Id;
            float want = Math.Clamp(1f / BiomesPerRun, definition.MinShare, definition.MaxShare);
            Array.Fill(next, float.PositiveInfinity);
            for (int left = 0; left <= span; left++)
            {
                if (float.IsPositiveInfinity(previous[left]) || (home && !first && water.First + left > startPhase - protection)) continue;
                int earliest = last ? span : left + MinimumSpan;
                int latest = span - MinimumSpan * (definitions.Length - region - 1);
                if (home && !last) earliest = Math.Max(earliest, (int)MathF.Ceiling(startPhase + protection) - water.First);
                int coreLeft = left + (first ? 0 : Fade);
                for (int right = earliest; right <= latest; right++)
                {
                    int amount = water.Counts[right] - water.Counts[left];
                    if (amount < min) continue;
                    if (amount > max) break;
                    int coreRight = right - (last ? 0 : Fade);
                    int core = water.Counts[coreRight] - water.Counts[coreLeft];
                    if (core < Math.Max(40, amount * 0.35f)) continue;
                    float shareError = amount / (float)water.Total - want;
                    float depth = (water.BandTotals[right] - water.BandTotals[left]) / (float)amount;
                    float depthError = (depth - definition.PreferredDepth) / Crossover.FinalDepth;
                    float cost = previous[left] + shareError * shareError * 9f + depthError * depthError * 0.5f;
                    if (cost >= next[right]) continue;
                    next[right] = cost;
                    parents[region * stride + right] = left;
                }
            }
            (previous, next) = (next, previous);
        }

        if (float.IsPositiveInfinity(previous[span])) return null;
        var cuts = new float[BiomesPerRun - 1];
        for (int i = cuts.Length, right = span; i > 0; i--)
        {
            right = parents[i * stride + right];
            cuts[i - 1] = water.First + right;
        }
        return new BiomeLayout(definitions, catalog.Default, phase, cuts);
    }

    static bool IsPath(BiomeDefinition[] definitions, BiomeCatalog catalog)
    {
        for (int i = 1; i < definitions.Length; i++)
            if (!catalog.CanTouch(definitions[i - 1].Id, definitions[i].Id)) return false;
        return true;
    }
}
