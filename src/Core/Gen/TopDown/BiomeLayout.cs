using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>Two neighboring habitats and the contribution of the second, sampled in absolute reef coordinates.</summary>
public readonly record struct BiomeBlend(BiomeDefinition First, BiomeDefinition Second, float SecondWeight)
{
    public BiomeDefinition Dominant => SecondWeight < 0.5f ? First : Second;
}

/// <summary>
/// Which biome lies where, planned on the reef's bare footprint before any rock is cut. The five follow each other down,
/// Sunlit Reef first, and every border leans: a depth holds one biome, or two with the main one on at least Main of it.
/// </summary>
public sealed class BiomeLayout
{
    public const int Version = 2;
    public const int BiomesPerRun = 5;
    /// <summary>The main biome's least share of a depth, and a second one's.</summary>
    public const float Main = 0.6f, Least = 0.1f;
    /// <summary>Half the width of a border's blend (metres).</summary>
    const float Fade = 8f;
    /// <summary>How many depths a border climbs from the reef's middle to its edge.</summary>
    const float Lean = 0.56f;
    /// <summary>Metres round her first landing that stay the first biome's alone.</summary>
    const float Home = 19f;
    const int MaxOrders = 72;

    readonly Slope _slope;
    readonly float[] _cuts;

    public IReadOnlyList<BiomeDefinition> Definitions { get; }
    public IReadOnlyList<string> OrderedIds { get; }
    public BiomeDefinition Starting => Definitions[0];

    BiomeLayout(BiomeDefinition[] definitions, Slope slope, float[] cuts)
    {
        Definitions = Array.AsReadOnly(definitions);
        OrderedIds = Array.AsReadOnly(definitions.Select(d => d.Id).ToArray());
        (_slope, _cuts) = (slope, cuts);
    }

    public BiomeBlend At(Vector2 at, float band)
    {
        float down = _slope.At(at, band), metres = _slope.Metres(band);
        for (int i = 0; i < _cuts.Length; i++)
        {
            float past = (down - _cuts[i]) * metres;
            if (past <= -Fade) return Pure(Definitions[i]);
            if (past < Fade) return new BiomeBlend(Definitions[i], Definitions[i + 1], Smooth((past + Fade) / (Fade * 2f)));
        }
        return Pure(Definitions[^1]);
    }

    public BiomeDefinition DominantAt(Vector2 at, float band) => At(at, band).Dominant;

    /// <summary>The place in the order of the biome a spot lies in.</summary>
    internal int PlaceAt(Vector2 at, float band)
    {
        float down = _slope.At(at, band);
        return _cuts.Count(cut => down > cut);
    }

    /// <summary>How far past the border from the biome of this place in the order into the next a spot lies (metres; negative: before it).</summary>
    internal float Past(int biome, Vector2 at, float band) => (_slope.At(at, band) - _cuts[biome]) * _slope.Metres(band);

    static BiomeBlend Pure(BiomeDefinition biome) => new(biome, biome, 0f);
    static float Smooth(float t) => t * t * (3f - 2f * t);

    internal static BiomeLayout Plan(FiniteReef reef, ulong seed, BiomeCatalog catalog, IReadOnlyList<string>? orderedIds)
    {
        var rng = new Rng(seed).Stream("habitats");
        var start = reef.Start(1);
        // Down along the slope is away from her first landing.
        float bearing = MathF.Atan2(-start.Y, -start.X) + rng.Range(-0.49f, 0.49f);
        var slope = new Slope(reef, new Vector2(MathF.Cos(bearing), MathF.Sin(bearing)), rng.Range(0f, MathF.Tau), rng.Range(0f, MathF.Tau));
        var ground = new Ground(reef, slope);
        float home = slope.At(start, 1f) + Home / slope.Metres(1f);
        var sizes = Enumerable.Range(0, BiomesPerRun).Select(_ => rng.Range(0.7f, 1.3f) / BiomesPerRun).ToArray();

        if (orderedIds is not null)
        {
            var saved = orderedIds.Select(catalog.Get).ToArray();
            if (saved.Length != BiomesPerRun || saved.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() != BiomesPerRun || saved[0].Id != catalog.Default.Id)
                throw new InvalidOperationException("The saved reef needs five distinct habitats, the starting biome first.");
            return Fit(saved, slope, ground, home, sizes) ?? throw new InvalidOperationException("The saved habitat order no longer fits the reef.");
        }
        foreach (var order in Orders(catalog, rng.Stream("order")).Take(MaxOrders))
            if (Fit(order, slope, ground, home, sizes) is { } layout) return layout;
        throw new InvalidOperationException("The biome catalog could not fit five compatible habitats within their size limits.");
    }

    /// <summary>
    /// The coordinate the biomes follow each other along: the depth, and a little more of it toward one side of the reef,
    /// bent so that no border runs straight.
    /// </summary>
    readonly record struct Slope(FiniteReef Reef, Vector2 Down, float BendA, float BendB)
    {
        float Reach(float band) => 1f / (Down / Reef.ShapeAt(band).Radii).Length();
        public float Metres(float band) => Reach(band) / Lean;

        public float At(Vector2 at, float band)
        {
            var d = at - Reef.ShapeAt(band).Centre;
            float reach = Reach(band), along = Vector2.Dot(d, Down) / reach, side = (d.Y * Down.X - d.X * Down.Y) / reach;
            return band + Lean * (along + 0.06f * MathF.Sin(side * 4.6f + band * 0.5f + BendA) + 0.03f * MathF.Sin(along * 5.6f + side * 1.4f - band * 0.34f + BendB));
        }
    }

    /// <summary>The cells of every depth above the last that may be carved, counted along the slope.</summary>
    sealed class Ground
    {
        /// <summary>Steps of the slope to a depth.</summary>
        public const int Fine = 32;
        const int Count = (Crossover.FinalDepth + 1) * Fine;
        /// <summary>A share of a depth too small to be any biome's.</summary>
        const float Corner = 0.004f;
        readonly int[][] _before = new int[Crossover.FinalDepth][];
        /// <summary>
        /// How much of the dive lies before each step, and the sum of its depths. Every depth counts alike, though the
        /// deeper are smaller: a biome's size is how long the dive stays in it.
        /// </summary>
        public readonly float[] Size = new float[Count + 1], Depths = new float[Count + 1];
        /// <summary>The steps a border may lie on: it leaves every depth whole or in two fair parts.</summary>
        public readonly int[] Fair;
        /// <summary>For a border on each step: the last depth it leaves some of before it, and the first it leaves some of past it.</summary>
        public readonly int[] Last = new int[Count + 1], First = new int[Count + 1];

        public Ground(FiniteReef reef, Slope slope)
        {
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                var before = _before[band] = new int[Count + 1];
                int y = band * ReefField.Steps;
                for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
                for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
                    if (reef.Contains(x, z, y) && !reef.IsBoundary(x, z, y))
                        before[Math.Clamp((int)(slope.At(new Vector2(x, z) * ReefField.Cell, band) * Fine), 0, Count - 1) + 1]++;
                for (int i = 1; i <= Count; i++) before[i] += before[i - 1];
                for (int i = 1; i <= Count; i++)
                {
                    Size[i] += Share(band, 0, i) / (Crossover.FinalDepth - 1);
                    Depths[i] += Share(band, 0, i) * band / (Crossover.FinalDepth - 1);
                }
            }
            for (int i = 0; i <= Count; i++)
            {
                First[i] = Crossover.FinalDepth;
                for (int band = 1; band < Crossover.FinalDepth; band++)
                {
                    float share = Share(band, 0, i);
                    if (share > Corner) Last[i] = band;
                    if (share < 1f - Corner) First[i] = Math.Min(First[i], band);
                }
            }
            Fair = Enumerable.Range(0, Count + 1).Where(i => Enumerable.Range(1, Crossover.FinalDepth - 1).All(band =>
            {
                float share = Share(band, 0, i), less = MathF.Min(share, 1f - share);
                return less < Corner || less is >= Least and <= 1f - Main;
            })).ToArray();
        }

        public int Steps => Count;
        public float Share(int band, int from, int to) => (_before[band][to] - _before[band][from]) / (float)_before[band][Count];
        /// <summary>Whether what lies between two borders is the main biome of some depth.</summary>
        public bool Leads(int from, int to) => Enumerable.Range(1, Crossover.FinalDepth - 1).Any(band => Share(band, from, to) >= Main - 0.001f);
    }

    /// <summary>Compatible orders of five, the starting biome first, in a random turn: the likelier the nearer a biome comes to the depth it likes.</summary>
    static IEnumerable<BiomeDefinition[]> Orders(BiomeCatalog catalog, Rng rng)
    {
        var others = catalog.Definitions.Where(d => d.Id != catalog.Default.Id).OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        // (Rolled anew for each place in the order, so that a first choice is not the first everywhere.)
        var picks = Enumerable.Range(0, BiomesPerRun).Select(place => others.OrderBy(d =>
        {
            float off = (d.PreferredDepth - (1.3f + 1.8f * place)) / 2f;
            return -MathF.Log(MathF.Max(1e-6f, rng.NextFloat())) * (1f + off * off) / d.Weight;
        }).ToArray()).ToArray();
        return Next(new[] { catalog.Default });

        IEnumerable<BiomeDefinition[]> Next(BiomeDefinition[] order) => order.Length == BiomesPerRun ? new[] { order }
            : picks[order.Length].Where(d => !order.Contains(d) && catalog.CanTouch(order[^1].Id, d.Id)).SelectMany(d => Next(order.Append(d).ToArray()));
    }

    /// <summary>The borders between biomes in this order, near the wanted sizes and the depths they like; null where none keep the rules.</summary>
    static BiomeLayout? Fit(BiomeDefinition[] order, Slope slope, Ground ground, float home, float[] sizes)
    {
        // The best cost of ending each biome at each step, and where it then began.
        var best = new Dictionary<int, float> { [0] = 0f };
        var began = new Dictionary<int, int>[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            var biome = order[i];
            var next = new Dictionary<int, float>();
            began[i] = new Dictionary<int, int>();
            foreach (int to in i == order.Length - 1 ? new[] { ground.Steps } : ground.Fair)
            {
                if (i == 0 && to < home * Ground.Fine) continue;
                foreach (var (from, cost) in best)
                {
                    // (Never three to a depth.)
                    if (to <= from || i > 0 && ground.First[to] <= ground.Last[from]) continue;
                    float share = ground.Size[to] - ground.Size[from];
                    if (share < biome.MinShare || share > biome.MaxShare || !ground.Leads(from, to)) continue;
                    float size = share - Math.Clamp(sizes[i], biome.MinShare, biome.MaxShare);
                    float depth = ((ground.Depths[to] - ground.Depths[from]) / share - biome.PreferredDepth) / Crossover.FinalDepth;
                    float sum = cost + size * size * 9f + depth * depth * 0.5f;
                    if (next.TryGetValue(to, out float least) && least <= sum) continue;
                    (next[to], began[i][to]) = (sum, from);
                }
            }
            best = next;
        }
        if (best.Count == 0) return null;
        var cuts = new float[order.Length - 1];
        for (int i = cuts.Length, to = ground.Steps; i > 0; i--)
        {
            to = began[i][to];
            cuts[i - 1] = to / (float)Ground.Fine;
        }
        return new BiomeLayout(order, slope, cuts);
    }
}
