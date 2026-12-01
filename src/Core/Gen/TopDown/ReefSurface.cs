using System;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// The reef's surface seen from above her plane, a column of a tile at a time: the rock's top below her plane (what the
/// camera looks down on), or a wall where her plane is rock. For the decoration that grows on it. Pure: any thread.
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
        float gx = Math.Clamp(x / ReefField.Cell, -1f, ReefField.TileCells + 0.999f);
        float gz = Math.Clamp(z / ReefField.Cell, -1f, ReefField.TileCells + 0.999f);
        bool Rock(float depth) => ReefMesher.Interpolate(density, new Vector3(gx, depth / ReefField.VerticalCell, gz)) >= 0f;
        if (Rock(0f)) return Top;
        for (float water = 0f; water < ReefField.Band; water += Step)
        {
            float rock = MathF.Min(water + Step, ReefField.Band);
            if (!Rock(rock)) continue;
            while (rock - water > Tolerance)
            {
                float mid = 0.5f * (water + rock);
                if (Rock(mid)) rock = mid; else water = mid;
            }
            return -0.5f * (water + rock);
        }
        return -ReefField.Band;
    }
}
