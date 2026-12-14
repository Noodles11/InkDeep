using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The creatures' bodies as drawn, seen from above, for her beam's rays in the view (0.275.0, ReefBeamField): each body's
/// posed triangles laid flat onto a fine grid of its own, so a ray stops on its shell's own outline (a comma's hollow, a
/// tetrahedron's corner) and the light runs right up to it and round it. A body whose meshes are not found stops rays as
/// the sim's do (PlaneWorld.LineReach: a round body, 0.85 of its size). The sim's light is unchanged: this is only how it
/// is drawn.
/// </summary>
sealed class DrawnBodies
{
    /// <summary>A grid cell (m) and how far a ray steps through a body's grid (m).</summary>
    const float Cell = 0.04f, Stride = 0.02f;

    sealed class Body
    {
        public SVec Centre, Min;
        public float R;
        public int W, H;
        public bool[] Fill = Array.Empty<bool>();
        public bool Round;
    }

    readonly List<Body> _bodies = new();
    readonly List<(SVec From, float Range)> _cones = new();
    int _used;
    PlaneWorld? _world;
    Func<SVec, bool>? _terrain;

    /// <summary>Lays out every light-stopping body for this tick.</summary>
    public void Update(PlaneWorld world, Func<object, SVec, float, List<MeshInstance3D>?> bodyOf, Func<SVec, bool>? terrain)
    {
        (_world, _terrain, _used) = (world, terrain, 0);
        _cones.Clear();
        foreach (var light in world.Lights.All)
            if (light.Shape == LightShape.Cone && light.Shining && light.Range > 0.1f) _cones.Add((light.Position, light.Range));
        foreach (var (kin, at, r) in world.LightBodies)
        {
            if (_used == _bodies.Count) _bodies.Add(new Body());
            var body = _bodies[_used++];
            body.Centre = at;
            body.R = r * 0.85f;
            // (Only a body a beam can reach is laid out: the rest, round, cost nothing.)
            bool reached = false;
            foreach (var (from, range) in _cones) reached |= SVec.Distance(from, at) < range + r;
            body.Round = !reached || bodyOf(kin, at, r) is not { } parts || !Lay(body, parts);
            if (body.Round) body.R = r * 0.85f;
        }
    }

    /// <summary>Her ray's reach in the view: to the rock (as the sim) or the first drawn body across it.</summary>
    public float Trace(SVec from, SVec dir, float range, out bool hit)
    {
        float len = _world!.LineReach(from, dir, range, out hit, _terrain, bodies: false);
        for (int b = 0; b < _used; b++)
        {
            var body = _bodies[b];
            var to = body.Centre - from;
            float along = SVec.Dot(to, dir);
            float across2 = to.LengthSquared() - along * along;
            if (across2 >= body.R * body.R) continue;
            float half = MathF.Sqrt(body.R * body.R - across2);
            float t0 = MathF.Max(along - half, 0.3f), t1 = MathF.Min(along + half, len);
            if (t0 >= t1) continue;
            if (body.Round)
            {
                (len, hit) = (t0, true);
                continue;
            }
            for (float t = t0; t < t1; t += Stride)
            {
                var p = from + dir * t - body.Min;
                int x = (int)(p.X / Cell), y = (int)(p.Y / Cell);
                if (x < 0 || y < 0 || x >= body.W || y >= body.H || !body.Fill[y * body.W + x]) continue;
                (len, hit) = (t, true);
                break;
            }
        }
        return len;
    }

    /// <summary>Lays a body's triangles flat (seen from above) onto its grid; false if it has none.</summary>
    static bool Lay(Body body, List<MeshInstance3D> parts)
    {
        var low = new SVec(float.PositiveInfinity);
        var high = new SVec(float.NegativeInfinity);
        var flat = new List<SVec>();
        foreach (var part in parts)
        {
            var (vertices, indices) = BlightView.PosedSurface(part);
            var xf = part.GlobalTransform;
            int corners = indices.Length > 0 ? indices.Length : vertices.Length;
            for (int k = 0; k + 2 < corners; k++)
            {
                var w = xf * vertices[indices.Length > 0 ? indices[k] : k];
                var q = new SVec(w.X, w.Z);
                flat.Add(q);
                (low, high) = (SVec.Min(low, q), SVec.Max(high, q));
            }
            // (Whole triangles only.)
            flat.RemoveRange(flat.Count - flat.Count % 3, flat.Count % 3);
        }
        if (flat.Count < 3) return false;
        body.Min = low - new SVec(Cell);
        body.W = (int)((high.X - body.Min.X) / Cell) + 2;
        body.H = (int)((high.Y - body.Min.Y) / Cell) + 2;
        // shortcut: a body more than 8 m across keeps its round stop, raise it for bigger drawn bodies.
        if (body.W * body.H > 200 * 200) return false;
        if (body.Fill.Length < body.W * body.H) body.Fill = new bool[body.W * body.H];
        else Array.Clear(body.Fill, 0, body.W * body.H);
        body.Centre = (low + high) * 0.5f;
        body.R = (high - low).Length() * 0.5f + Cell;
        for (int t = 0; t + 2 < flat.Count; t += 3)
        {
            SVec a = (flat[t] - body.Min) / Cell, b = (flat[t + 1] - body.Min) / Cell, c = (flat[t + 2] - body.Min) / Cell;
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (MathF.Abs(area) < 1e-6f) continue;
            int x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))));
            int x1 = Math.Min(body.W - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
            int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))));
            int y1 = Math.Min(body.H - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                // (The cell's middle, a hair generous so the seams between its triangles leave no gap.)
                float px = x + 0.5f, py = y + 0.5f;
                float wa = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                float wb = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                if (wa >= -0.05f && wb >= -0.05f && 1f - wa - wb >= -0.05f) body.Fill[y * body.W + x] = true;
            }
        }
        return true;
    }
}
