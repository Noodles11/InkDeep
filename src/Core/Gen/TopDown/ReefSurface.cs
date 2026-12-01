using System;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// The reef's surface seen from above her plane, a column of a tile at a time: the rock's top below her plane (what the
/// camera looks down on), or where her plane is rock the wall's own top under the view's cap (from the band above). For
/// the decoration that grows on it. Pure: any thread.
/// </summary>
public static class ReefSurface
{
    /// <summary>The height given where her plane is rock (a wall, rising into the band above).</summary>
    public const float Top = 3f;

    /// <summary>The march's step down a column and the refined surface's tolerance, metres.</summary>
    const float Step = 0.5f, Tolerance = 0.05f;

    /// <summary>
    /// The height of a tile's column (x, z in tile metres) against her plane: <see cref="Top"/> where her plane is rock,
    /// else minus the depth of the first rock below it (on the mesher's tetrahedra, as its mesh lies), at most a band down.
    /// </summary>
    public static float Height(float[] density, float x, float z)
    {
        var rock = Column(density, x, z);
        if (rock(0f)) return Top;
        return Down(rock, 0f, ReefField.Band) is { } depth ? -depth : -ReefField.Band;
    }

    /// <summary>
    /// The top of a wall seen from above (x, z in tile metres; <paramref name="above"/> the lattice of the band over her
    /// band's tile): metres over her plane of the highest rock under <paramref name="cap"/> metres up, or null where the
    /// rock reaches the cap (the view cuts it there: no top to see).
    /// </summary>
    public static float? WallTop(float[] above, float x, float z, float cap)
    {
        var rock = Column(above, x, z);
        // (The band above's depth from its top: her plane is a band down.)
        float from = ReefField.Band - cap;
        if (rock(from)) return null;
        return Down(rock, from, ReefField.Band) is { } depth ? ReefField.Band - depth : 0f;
    }

    /// <summary>
    /// The surface the camera sees in a tile's column (x, z in tile metres): <see cref="Height"/> below her plane; where her
    /// plane is rock, the wall's top (<see cref="WallTop"/> from <paramref name="above"/>, the band above's lattice) or
    /// <paramref name="cap"/> where the rock reaches it; <see cref="Top"/> with no band above given.
    /// </summary>
    public static float Seen(float[] density, float[]? above, float x, float z, float cap)
    {
        float h = Height(density, x, z);
        return h == Top && above is not null ? WallTop(above, x, z, cap) ?? cap : h;
    }

    /// <summary>Whether a tile's column is rock at a depth (metres from its band's top).</summary>
    static Func<float, bool> Column(float[] density, float x, float z)
    {
        float gx = Math.Clamp(x / ReefField.Cell, -1f, ReefField.TileCells + 0.999f);
        float gz = Math.Clamp(z / ReefField.Cell, -1f, ReefField.TileCells + 0.999f);
        return depth => ReefMesher.Interpolate(density, new Vector3(gx, depth / ReefField.VerticalCell, gz)) >= 0f;
    }

    /// <summary>The first rock going down a column from water at <paramref name="from"/> to <paramref name="to"/> (depths), refined; null if none.</summary>
    static float? Down(Func<float, bool> rock, float from, float to)
    {
        for (float water = from; water < to; water += Step)
        {
            float solid = MathF.Min(water + Step, to);
            if (!rock(solid)) continue;
            while (solid - water > Tolerance)
            {
                float mid = 0.5f * (water + solid);
                if (rock(mid)) solid = mid; else water = mid;
            }
            return 0.5f * (water + solid);
        }
        return null;
    }
}
