using System;
using System.Collections.Generic;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>One 2D occupancy mask per horizontal paper sheet. Boundary cells retain the exact shader contour.</summary>
public static class PaperReefMask
{
    public const int Subdivisions = 4;
    public const int Sheets = ReefField.Steps * Subdivisions;
    public const byte Water = 0, Boundary = 128, Rock = 255;

    public readonly record struct Patch(int X, int Z, int Width, int Height, int Sheet, bool Solid);

    /// <summary>Merge occupied cells into rectangles. Open water submits no terrain fragments.</summary>
    public static List<Patch> Patches(byte[] mask)
    {
        const int cells = ReefField.TileCells;
        var patches = new List<Patch>();
        Span<byte> occupied = stackalloc byte[cells * cells];
        for (int sheet = 0; sheet < Sheets; sheet++)
        {
            mask.AsSpan(sheet * occupied.Length, occupied.Length).CopyTo(occupied);
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                byte kind = occupied[z * cells + x];
                if (kind == Water) continue;
                int width = 1, height = 1;
                while (x + width < cells && occupied[z * cells + x + width] == kind) width++;
                while (z + height < cells && occupied.Slice((z + height) * cells + x, width).IndexOfAnyExcept(kind) < 0) height++;
                for (int row = z; row < z + height; row++)
                    occupied.Slice(row * cells + x, width).Clear();
                patches.Add(new Patch(x, z, width, height, sheet, kind == Rock));
            }
        }
        return patches;
    }

    public static byte[] Bake(float[] field)
    {
        const int cells = ReefField.TileCells;
        var pixels = new byte[cells * cells * Sheets];
        Span<float> low = stackalloc float[ReefField.Steps + 1];
        Span<float> high = stackalloc float[ReefField.Steps + 1];
        for (int z = 0; z < cells; z++)
        for (int x = 0; x < cells; x++)
        {
            for (int level = 0; level <= ReefField.Steps; level++)
            {
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                for (int row = -1; row <= 2; row++)
                {
                    int start = ReefMesher.Index(x - 1, z + row, level);
                    for (int col = 0; col < 4; col++)
                    {
                        float v = field[start + col];
                        min = Math.Min(min, v);
                        max = Math.Max(max, v);
                    }
                }
                // Catmull-Rom's negative weights sum to at most 1/8 per axis.
                // Their 2D product has at most 2 * (1/8) * (9/8) negative weight.
                float overshoot = (max - min) * (9f / 32f) + 1e-5f;
                low[level] = min - overshoot;
                high[level] = max + overshoot;
            }
            for (int sheet = 0; sheet < Sheets; sheet++)
            {
                int level = sheet / Subdivisions;
                float t = (sheet % Subdivisions) / (float)Subdivisions;
                float min = (1f - t) * low[level] + t * low[level + 1];
                float max = (1f - t) * high[level] + t * high[level + 1];
                pixels[(sheet * cells + z) * cells + x] = min > 0f ? Rock : max < 0f ? Water : Boundary;
            }
        }
        return pixels;
    }
}
