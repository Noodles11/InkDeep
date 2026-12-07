using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Gen.TopDown;

public sealed partial class BiomeLayout
{
    const int StarBins = 256, StartRoom = 17;

    readonly record struct Arm(int Parent, int Tip, Vector2 Left, Vector2 Right)
    {
        public float Reach(Vector2 p) => MathF.Min(Vector2.Dot(p, Left), Vector2.Dot(p, Right));
    }

    // Five nodes can form a path, four single arms, or three arms with one extended arm.
    // The hub always separates its sectors. A tip can blend only with its arm's parent.
    sealed record Star(Vector2 Drift, float Bend, Arm[] Arms, int[] Near, int[] Far, Vector2? Home)
    {
        public Vector2 Warp(Vector2 at, float band)
        {
            float depth = (band - 1f) * ReefField.Band;
            return at + Drift * (depth * 0.30f + 6f * MathF.Sin(depth * 0.046f + Bend))
                + new Vector2(4f * MathF.Sin(at.Y * 0.038f + Bend), 4f * MathF.Cos(at.X * 0.041f - Bend));
        }

        public BiomeBlend At(Vector2 at, float band, IReadOnlyList<BiomeDefinition> definitions)
        {
            Vector2 point = Warp(at, band);
            float limit = Limit(at, band);
            for (int i = 0; i < Arms.Length; i++)
            {
                var arm = Arms[i];
                float reach = MathF.Min(arm.Reach(point), limit);
                if (reach <= Near[i] - Fade) continue;
                if (reach < Near[i] + Fade) return Join(0, arm.Parent, Near[i]);
                if (arm.Tip < 0 || reach <= Far[i] - Fade) return Pure(definitions[arm.Parent]);
                if (reach < Far[i] + Fade) return Join(arm.Parent, arm.Tip, Far[i]);
                return Pure(definitions[arm.Tip]);

                BiomeBlend Join(int from, int to, int cut) =>
                    new(definitions[from], definitions[to], Smooth((reach - cut + Fade) / (2f * Fade)));
            }
            return Pure(definitions[0]);
        }

        public float Limit(Vector2 at, float band)
        {
            if (Home is not { } home) return float.PositiveInfinity;
            float depth = (band - 1f) * ReefField.Band;
            return MathF.Sqrt(Vector2.DistanceSquared(at, home) + depth * depth) - StartRoom;
        }
    }

    static BiomeLayout? PlanStar(FiniteReef reef, ulong seed, BiomeCatalog catalog, BiomeDefinition[]? replay)
    {
        var rng = new Rng(seed).Stream("habitat spokes");
        float baseAngle = rng.Range(0f, MathF.Tau);
        float bend = rng.Range(0f, MathF.Tau);
        float drift = rng.Range(0f, MathF.Tau);
        Vector2 start = reef.Start(1);
        var samples = new List<(Vector2 At, int Band)>();
        for (int band = 1; band < Crossover.FinalDepth; band++)
        for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
        for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
            if (reef.Sample(x, z, band * ReefField.Steps) < 0f)
                samples.Add((new Vector2(x, z) * ReefField.Cell, band));

        var orders = replay is null ? StarOrders(catalog, rng) : new[] { replay };
        // Several bearings let strongly asymmetric cones put a wider sector where an arm needs it.
        // The per-bearing histograms are shared by all authored orders with the same arm count.
        var field = new Dictionary<(int Arms, int Turn, bool Home), (Star Shape, int[][] Water, float[] Start)>();
        foreach (var order in orders)
        {
            bool four = order.Skip(1).All(b => catalog.CanTouch(order[0].Id, b.Id));
            if (!four && !(catalog.CanTouch(order[0].Id, order[1].Id) && catalog.CanTouch(order[1].Id, order[2].Id)
                && catalog.CanTouch(order[0].Id, order[3].Id) && catalog.CanTouch(order[0].Id, order[4].Id))) continue;
            // Replay tries the path field first, so a saved spoke order must not encode a valid path.
            if (IsPath(order, catalog)) continue;
            int sides = four ? 4 : 3;
            for (int turn = 0; turn < 12; turn++)
            {
                bool home = order[0].Id == catalog.Default.Id;
                var key = (sides, turn, home);
                if (!field.TryGetValue(key, out var map))
                {
                    var arms = new Arm[sides];
                    float half = MathF.PI / sides;
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = baseAngle + turn * MathF.Tau / 12f + i * 2f * half;
                        var left = Unit(angle - half + MathF.PI / 2f);
                        var right = Unit(angle + half - MathF.PI / 2f);
                        arms[i] = new Arm(four ? i + 1 : i == 0 ? 1 : i + 2, !four && i == 0 ? 2 : -1, left, right);
                    }
                    var shape = new Star(Unit(drift + turn * 2.4f), bend, arms, new int[sides], new int[sides], home ? start : null);
                    var water = new int[sides][];
                    var arrival = shape.Warp(start, 1f);
                    var startReach = new float[sides];
                    for (int i = 0; i < sides; i++)
                    {
                        water[i] = new int[StarBins + 1];
                        startReach[i] = MathF.Min(arms[i].Reach(arrival), shape.Limit(start, 1f));
                    }
                    foreach (var sample in samples)
                    {
                        var point = shape.Warp(sample.At, sample.Band);
                        float limit = shape.Limit(sample.At, sample.Band);
                        for (int i = 0; i < sides; i++)
                        {
                            int reach = (int)MathF.Floor(MathF.Min(arms[i].Reach(point), limit));
                            if (reach < 0) continue;
                            water[i][Math.Min(reach, StarBins - 1)]++;
                            break;
                        }
                    }
                    foreach (var counts in water)
                        for (int i = StarBins - 1; i >= 0; i--) counts[i] += counts[i + 1];
                    field.Add(key, map = (shape, water, startReach));
                }

                if (FitStar(map.Shape, map.Water, map.Start, samples.Count, order, catalog.Default.Id) is { } fit)
                    return new BiomeLayout(order, catalog.Default, default, [], fit);
            }
        }
        return null;

        static Vector2 Unit(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    }

    static IEnumerable<BiomeDefinition[]> StarOrders(BiomeCatalog catalog, Rng rng)
    {
        var all = catalog.Definitions.OrderBy(b => -MathF.Log(MathF.Max(1e-6f, rng.NextFloat())) / b.Weight).ToArray();
        int tried = 0, found = 0;
        var order = new BiomeDefinition[BiomesPerRun];
        foreach (var candidate in Extend(0))
        {
            yield return candidate;
            if (++found >= MaxOrders) yield break;
        }

        IEnumerable<BiomeDefinition[]> Extend(int slot)
        {
            if (++tried > MaxSearchSteps) yield break;
            if (slot == order.Length)
            {
                if (order.Any(b => b.Id == catalog.Default.Id) && order.Sum(b => b.MinShare) <= 1f && order.Sum(b => b.MaxShare) >= 1f
                    && !IsPath(order, catalog)) yield return (BiomeDefinition[])order.Clone();
                yield break;
            }
            foreach (var next in all)
            {
                if (tried >= MaxSearchSteps) yield break;
                if (Array.IndexOf(order, next, 0, slot) >= 0) continue;
                if (slot == 0 && next.Neighbors.Count < 3) continue;
                if (slot > 0 && !catalog.CanTouch(order[0].Id, next.Id)
                    && !(slot == 2 && catalog.CanTouch(order[1].Id, next.Id))) continue;
                order[slot] = next;
                foreach (var candidate in Extend(slot + 1)) yield return candidate;
            }
        }
    }

    static Star? FitStar(Star shape, int[][] water, float[] arrival, int total, BiomeDefinition[] order, string home)
    {
        var near = new int[shape.Arms.Length];
        var far = new int[shape.Arms.Length];
        for (int bias = 0; bias <= 6; bias++)
        for (int sign = 1; sign >= (bias == 0 ? 1 : -1); sign -= 2)
        {
            int hub = total, hubCore = total;
            bool found = true;
            float target = (1f - Math.Clamp(0.2f - sign * 0.025f * bias, order[0].MinShare, order[0].MaxShare)) / 4f;
            for (int i = 0; i < shape.Arms.Length; i++)
            {
                var counts = water[i];
                var arm = shape.Arms[i];
                var parent = order[arm.Parent];
                bool startHere = parent.Id == home;
                bool startTip = arm.Tip >= 0 && order[arm.Tip].Id == home;
                float best = float.PositiveInfinity;
                for (int n = Fade; n < StarBins - Fade; n++)
                {
                    if (startHere || startTip)
                    {
                        if (n > arrival[i] - StartRoom) break;
                    }
                    else if (n < arrival[i] + StartRoom) continue;
                    if (arm.Tip < 0)
                    {
                        if (Score(parent, counts[n], counts[n + Fade]) is { } score && score < best)
                            (best, near[i]) = (score, n);
                        continue;
                    }
                    for (int f = n + MinimumSpan; f < StarBins - Fade; f++)
                    {
                        if (counts[f] == 0 || startTip && f > arrival[i] - StartRoom) break;
                        if (startHere && f < arrival[i] + StartRoom) continue;
                        var a = Score(parent, counts[n] - counts[f], counts[n + Fade] - counts[f - Fade]);
                        var b = Score(order[arm.Tip], counts[f], counts[f + Fade]);
                        if (a is { } first && b is { } second && first + second < best)
                            (best, near[i], far[i]) = (first + second, n, f);
                    }
                }
                if (float.IsPositiveInfinity(best)) { found = false; break; }
                hub -= counts[near[i]];
                hubCore -= counts[near[i] - Fade];
            }
            if (found && Score(order[0], hub, hubCore) is not null) return shape with { Near = near, Far = far };

            float? Score(BiomeDefinition biome, int amount, int core)
            {
                float share = amount / (float)total;
                if (share < biome.MinShare || share > biome.MaxShare || core < Math.Max(40, amount * 0.35f)) return null;
                float error = share - Math.Clamp(target, biome.MinShare, biome.MaxShare);
                return error * error;
            }
        }
        return null;
    }
}
