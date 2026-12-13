using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Gen;

/// <summary>Voronoi cells of seeds within a convex outline (the shards a defeated creature breaks into, ShatterView).</summary>
public static class VoronoiCells
{
    /// <summary>Each seed's cell, in its order: the outline cut by the bisector to every other seed (convex, counter-clockwise as the outline).</summary>
    public static List<Vector2[]> Of(IReadOnlyList<Vector2> seeds, IReadOnlyList<Vector2> outline)
    {
        var cells = new List<Vector2[]>(seeds.Count);
        var poly = new List<Vector2>();
        var next = new List<Vector2>();
        for (int i = 0; i < seeds.Count; i++)
        {
            poly.Clear();
            poly.AddRange(outline);
            for (int j = 0; j < seeds.Count && poly.Count > 2; j++)
            {
                if (j == i) continue;
                // Keep the side nearer seed i: dot(n, p) <= c.
                var n = seeds[j] - seeds[i];
                float c = Vector2.Dot(n, (seeds[i] + seeds[j]) * 0.5f);
                next.Clear();
                for (int k = 0; k < poly.Count; k++)
                {
                    Vector2 a = poly[k], b = poly[(k + 1) % poly.Count];
                    float da = Vector2.Dot(n, a) - c, db = Vector2.Dot(n, b) - c;
                    if (da <= 0f) next.Add(a);
                    if (da < 0f && db > 0f || da > 0f && db < 0f) next.Add(a + (b - a) * (da / (da - db)));
                }
                (poly, next) = (next, poly);
            }
            cells.Add(poly.ToArray());
        }
        return cells;
    }
}
