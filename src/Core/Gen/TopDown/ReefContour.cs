using System;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>
/// The reef's edge at a depth's swim plane exactly as its line is drawn (reef_shoreline's section_density: Catmull-Rom
/// across the 2 m lattice): the wall she and the creatures meet, and where light stops.
/// </summary>
public sealed class ReefContour
{
    const int Width = FiniteReef.MaxCellX - FiniteReef.MinCellX + 3;
    const int Height = FiniteReef.MaxCellZ - FiniteReef.MinCellZ + 3;
    readonly float[] _hidden = new float[Width * Height], _opened = new float[Width * Height];

    internal ReefContour(FiniteReef reef, int band)
    {
        for (int z = 0; z < Height; z++)
        for (int x = 0; x < Width; x++)
        {
            int cx = FiniteReef.MinCellX + x - 1, cz = FiniteReef.MinCellZ + z - 1;
            _hidden[z * Width + x] = reef.VisiblePlaneSample(cx, cz, band, false);
            _opened[z * Width + x] = reef.VisiblePlaneSample(cx, cz, band, true);
        }
    }

    /// <summary>The density at a point (reef metres), rock from 0 up; <paramref name="opened"/>: the hidden chamber's rock cut away.</summary>
    public float At(Vector2 at, bool opened)
    {
        var density = opened ? _opened : _hidden;
        var cell = at / ReefField.Cell - new Vector2(FiniteReef.MinCellX - 1, FiniteReef.MinCellZ - 1);
        int x = (int)MathF.Floor(cell.X), z = (int)MathF.Floor(cell.Y);
        if (x < 1 || x + 2 >= Width || z < 1 || z + 2 >= Height) return OpenSea.Top;
        float u = cell.X - x, v = cell.Y - z;
        int i = z * Width + x;
        return Cubic(Row(density, i - Width, u), Row(density, i, u), Row(density, i + Width, u), Row(density, i + 2 * Width, u), v);
    }

    static float Row(float[] density, int i, float u) => Cubic(density[i - 1], density[i], density[i + 1], density[i + 2], u);

    static float Cubic(float a, float b, float c, float d, float t) =>
        b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));
}
