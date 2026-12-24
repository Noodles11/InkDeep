using System;
using InkDeep.Core.Gen.TopDown;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>The rounded swim-plane shoreline also drawn by reef_plane_line.</summary>
sealed class ReefLightContour(LevelMap map, FiniteReef reef, int band)
{
    readonly ReefContour _contour = reef.Contour(band);

    public bool Blocks(SVec at) => at.X < 0f || at.Y < 0f || at.X > map.Size || at.Y > map.Size || Density(at) >= 0f;

    public bool NearEdge(SVec at, float metres)
    {
        const float step = 0.25f;
        float density = Density(at);
        float dx = Density(at + new SVec(step, 0f)) - density;
        float dz = Density(at + new SVec(0f, step)) - density;
        return MathF.Abs(density) * step <= metres * MathF.Sqrt(dx * dx + dz * dz);
    }

    float Density(SVec at) => _contour.At(at + map.SeaOrigin, map.SecretFound);
}
