using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>Something worth finding near a landing: a crab's deal or an elite's nest (Place), or a biome's landmark.</summary>
public sealed record RareSight(Vector2 At, PoiKind? Place, BiomeLandmarkKind? Landmark);

/// <summary>
/// (0.434.0) What a funnel shows of the depth it leads to, all of it read from that depth: the biome she lands in, a
/// creature that lives there, how dangerous it is (0..1: the deeper the more, and more with a nest near), and the nearest
/// rare thing within Near of the landing, if any. Over the last arena there is danger alone.
/// </summary>
public sealed record DiveHint(string BiomeId, Biome Biome, FaunaKind? Animal, bool Throwers, float Danger, bool NestNear, RareSight? Rare, bool Finale)
{
    /// <summary>How far round the landing a nest or a rare thing counts (m).</summary>
    public const float Near = 45f;
    /// <summary>The rock round the landing (FiniteReef.RockBelow): a square map this many samples to a side, and how far it
    /// reaches from its middle (m).</summary>
    public const int Side = 72;
    public const float Reach = 26f;
    const float ByDepth = 0.65f, ByNest = 0.3f;

    internal static float DangerOf(int depth, bool nest) => MathF.Min(1f, ByDepth * (depth - 1) / (Crossover.FinalDepth - 2f) + (nest ? ByNest : 0f));
}

public sealed partial class FiniteReef
{
    /// <summary>What the way down at `shaft` (sea metres) on a depth tells of the next.</summary>
    public DiveHint HintAt(int band, Vector2 shaft)
    {
        int below = band + 1;
        var biome = BiomeBlendAt(shaft, below).Dominant;
        var kind = BiomeAt(shaft, below);
        if (below == Bands) return new DiveHint(biome.Id, kind, null, false, 1f, false, null, Finale: true);
        var near = Places(below).Where(p => p.Kind is PoiKind.Nest or PoiKind.CrabDeal).Select(p => new RareSight(p.At, p.Kind, null))
            .Concat(BiomeLandmarks(below).Select(l => new RareSight(l.At, null, l.Definition.Kind)))
            .Where(s => Vector2.Distance(s.At, shaft) <= DiveHint.Near).OrderBy(s => Vector2.Distance(s.At, shaft)).ToList();
        bool nest = near.Any(s => s.Place == PoiKind.Nest);
        var animal = biome.Fauna.Where(f => !FaunaTuning.Dormant(f.Kind)).OrderByDescending(f => f.Weight).Select(f => (FaunaKind?)f.Kind).FirstOrDefault();
        bool throwers = 2f * biome.Mobs.Where(m => m.Kind == MurkKind.Thrower).Sum(m => m.Weight) > biome.Mobs.Sum(m => m.Weight);
        return new DiveHint(biome.Id, kind, animal, throwers, DiveHint.DangerOf(below, nest), nest, near.FirstOrDefault(), Finale: false);
    }

    /// <summary>The next depth's rock round the spot a way down lands her on: Side × Side samples row by row, over 0 rock (a hidden
    /// chamber shows as the rock it hides in).</summary>
    public float[] RockBelow(int band, Vector2 shaft)
    {
        var rock = Contour(band + 1);
        var map = new float[DiveHint.Side * DiveHint.Side];
        for (int i = 0; i < map.Length; i++)
            map[i] = rock.At(shaft + (new Vector2(i % DiveHint.Side + 0.5f, i / DiveHint.Side + 0.5f) / DiveHint.Side * 2f - Vector2.One) * DiveHint.Reach, opened: false);
        return map;
    }
}
