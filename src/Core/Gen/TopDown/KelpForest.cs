using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>
/// One kelp strand of the Kelp Forest (KelpForest.Grow): rooted on the rock under its column, standing straight up
/// through the open water. Root is in sea metres; Top and Bottom are depths in metres from the reef's top (band 0's
/// plane), Top the shallower; its blade's width (metres) and its own phase in the water's sway.
/// </summary>
public readonly record struct KelpStrand(Vector2 Root, float Top, float Bottom, float Width, float Phase, int Id);

/// <summary>
/// (0.385.0) The Kelp Forest's groves: wherever a level's biome is the Kelp Forest, kelp stands in clumps with clearings
/// between them (a noise field over the sea, the same on every level), each strand rooted on the rock under its column
/// as deep as it reaches (at most <see cref="Longest"/>) and rising past the forest's highest plane by
/// <see cref="Canopy"/>, never through rock. The strands are cosmetic (KelpView draws
/// and sways them); where the groves lie the sim reads too: she hides among them (PlaneBiomeRules.cs).
/// </summary>
public static class KelpForest
{
    /// <summary>The strands' grid spacing and how far each may stray from its point (metres).</summary>
    public const float Spacing = 1.4f, Jitter = 0.5f;
    /// <summary>The groves' noise scale (metres) and the level above which a point is grove (noise in -1..1), fading in over Fade.</summary>
    public const float GroveScale = 21f, GroveFrom = 0.02f, Fade = 0.22f;
    /// <summary>How far a strand rises over the forest's highest plane, and its longest reach from root to tip (metres).</summary>
    public const float Canopy = 14f, Longest = 54.5f;
    /// <summary>The depth search's step and the tolerance it refines a rock surface to (metres).</summary>
    const float Step = 0.75f, Tolerance = 0.1f;

    /// <summary>The strands rooted in one tile (ReefField.Tile metres square, tile x z), in a fixed order.</summary>
    public static List<KelpStrand> Grow(FiniteReef reef, int tileX, int tileZ, ulong seed)
    {
        var strands = new List<KelpStrand>();
        int per = (int)(ReefField.Tile / Spacing);
        uint grove = Groves(seed);
        for (int j = 0; j < per; j++)
        for (int i = 0; i < per; i++)
        {
            long gx = (long)tileX * per + i, gz = (long)tileZ * per + j;
            float Unit(long salt) => ReefField.Hash(gx, gz, salt, (long)seed) / 2147483647f;
            var at = new Vector2((gx + 0.5f) * Spacing + (Unit(1) * 2f - 1f) * Jitter, (gz + 0.5f) * Spacing + (Unit(2) * 2f - 1f) * Jitter);
            if (!InGrove(at, grove, Unit(3))) continue;
            if (Column(reef, at) is not { } span) continue;
            int id = (int)(((gx & 0xFFFF) << 16) | (gz & 0xFFFF));
            strands.Add(new KelpStrand(at, span.Top, span.Bottom, 0.26f + 0.22f * Unit(4), Unit(5) * MathF.Tau, id));
        }
        return strands;
    }

    /// <summary>The groves' own seed on a reef.</summary>
    public static uint Groves(ulong seed) => (uint)(seed ^ 0x6B31F00Du);

    /// <summary>Whether a point is in a grove: the noise over GroveFrom, thinned at the grove's edge by the point's own roll.</summary>
    public static bool InGrove(Vector2 at, uint seed, float roll)
    {
        float n = SdfMath.Noise(new Vector3(at.X / GroveScale, 0.5f, at.Y / GroveScale), seed)
            + 0.35f * SdfMath.Noise(new Vector3(at.X / (GroveScale * 0.33f), 1.5f, at.Y / (GroveScale * 0.33f)), seed ^ 0x51u);
        float keep = Math.Clamp((n - GroveFrom) / Fade, 0f, 1f);
        return roll < keep * keep * (3f - 2f * keep);
    }

    /// <summary>
    /// A strand's span in a column: from the forest's highest plane over it (the first Kelp Forest level going down,
    /// its plane in open water) up to Canopy over it or the rock over it, down to the rock under it or Longest from
    /// its top, and never past the plane of the first level under the forest (it stays out of the next biome's
    /// levels: a level under the forest sees none of it). Null where no Kelp Forest level is open water in the column.
    /// </summary>
    public static (float Top, float Bottom)? Column(FiniteReef reef, Vector2 at)
    {
        for (int level = 1; level <= Crossover.FinalDepth; level++)
        {
            if (reef.BiomeAt(at, level) != Biome.KelpForest) continue;
            float plane = level * ReefField.Band;
            if (Rock(reef, at, plane)) continue;
            float top = plane - Canopy;
            if (Surface(reef, at, plane, top) is { } roof) top = roof + Tolerance * 3f;
            int last = level;
            while (last < Crossover.FinalDepth && reef.BiomeAt(at, last + 1) == Biome.KelpForest) last++;
            float deepest = MathF.Min(top + Longest, (last + 1) * ReefField.Band - 0.05f);
            float bottom = Surface(reef, at, plane, deepest) ?? deepest;
            return bottom - top < 2f ? null : (top, bottom);
        }
        return null;
    }

    /// <summary>The first rock from water at <paramref name="from"/> toward <paramref name="to"/> (either way), refined; null if none.</summary>
    static float? Surface(FiniteReef reef, Vector2 at, float from, float to)
    {
        float dir = MathF.Sign(to - from);
        for (float water = from; dir * (to - water) > 0f; water += dir * Step)
        {
            float solid = dir > 0f ? MathF.Min(water + Step, to) : MathF.Max(water - Step, to);
            if (!Rock(reef, at, solid)) continue;
            while (MathF.Abs(solid - water) > Tolerance)
            {
                float mid = 0.5f * (water + solid);
                if (Rock(reef, at, mid)) solid = mid; else water = mid;
            }
            return 0.5f * (water + solid);
        }
        return null;
    }

    /// <summary>Whether the reef is rock at a point (sea metres) and depth (metres): its lattice, interpolated.</summary>
    public static bool Rock(FiniteReef reef, Vector2 at, float depth)
    {
        float fx = at.X / ReefField.Cell, fz = at.Y / ReefField.Cell, fy = depth / ReefField.VerticalCell;
        long x = (long)MathF.Floor(fx), z = (long)MathF.Floor(fz), y = (long)MathF.Floor(fy);
        float tx = fx - x, tz = fz - z, ty = fy - y;
        float Layer(long yy) =>
            Lerp(Lerp(reef.Sample(x, z, yy), reef.Sample(x + 1, z, yy), tx), Lerp(reef.Sample(x, z + 1, yy), reef.Sample(x + 1, z + 1, yy), tx), tz);
        return Lerp(Layer(y), Layer(y + 1), ty) >= 0f;
    }

    static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
