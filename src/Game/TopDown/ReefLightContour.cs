using System;
using OctoShoots.Core.Gen.TopDown;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>The rounded swim-plane shoreline also drawn by reef_plane_line.</summary>
sealed class ReefLightContour(LevelMap map, FiniteReef reef, int band)
{
    const int Width = FiniteReef.MaxCellX - FiniteReef.MinCellX + 3;
    const int Height = FiniteReef.MaxCellZ - FiniteReef.MinCellZ + 3;
    readonly float[] _density = new float[Width * Height];
    bool? _opened;

    public void Sync()
    {
        bool opened = map.SecretFound;
        if (_opened == opened) return;
        for (int z = 0; z < Height; z++)
        for (int x = 0; x < Width; x++)
            _density[z * Width + x] = reef.VisiblePlaneSample(FiniteReef.MinCellX + x - 1, FiniteReef.MinCellZ + z - 1, band, opened);
        _opened = opened;
    }

    public bool Blocks(SVec at) => at.X < 0f || at.Y < 0f || at.X > map.Size || at.Y > map.Size || Density(at) >= 0f;

    public bool NearEdge(SVec at, float metres)
    {
        const float step = 0.25f;
        float density = Density(at);
        float dx = Density(at + new SVec(step, 0f)) - density;
        float dz = Density(at + new SVec(0f, step)) - density;
        return MathF.Abs(density) * step <= metres * MathF.Sqrt(dx * dx + dz * dz);
    }

    float Density(SVec at)
    {
        var cell = (at + map.SeaOrigin) / ReefField.Cell - new SVec(FiniteReef.MinCellX - 1, FiniteReef.MinCellZ - 1);
        int x = (int)MathF.Floor(cell.X), z = (int)MathF.Floor(cell.Y);
        if (x < 1 || x + 2 >= Width || z < 1 || z + 2 >= Height) return OpenSea.Top;
        float u = cell.X - x, v = cell.Y - z;
        return Cubic(Row(z - 1), Row(z), Row(z + 1), Row(z + 2), v);

        float Row(int j)
        {
            int i = j * Width + x;
            return Cubic(_density[i - 1], _density[i], _density[i + 1], _density[i + 2], u);
        }
    }

    static float Cubic(float a, float b, float c, float d, float t) =>
        b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));
}
