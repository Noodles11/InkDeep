using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A defeated creature's ink shell breaking apart (0.269.0): its own body, as it was posed when it fell (0.273.0: a
/// magnet's horseshoe or straight tube, a Lashjaw's head), cut into Voronoi pieces by its triangles; a body not given,
/// its round outline cut into Voronoi shards (VoronoiCells), each a slab domed like the shell. (0.398.0) No longer flung
/// apart: its freed core burns it out from the inside where it fell, dithered away behind a front of light
/// (shatter.gdshader), the core's light swelling and pouring out into the lumen cloud. One mesh and one draw a burst, built
/// once (a body's pieces on a worker, 0.277.0: the burst waits at age 0 till they are cut); each frame only its age is set. The lumen it held is freed at its middle that same step (the sim's speck,
/// PlaneWorld.StepSpecks, left there to gather); here only its flare as the shell breaks (a LightMote over it), and its
/// light on the shards (shatter.gdshader's sh_lumen).
/// </summary>
public partial class ShatterView : Node3D
{
    const float Life = 0.9f;
    const int Most = 16, Rim = 14;
    /// <summary>The shell's height over the swim band (m).</summary>
    const float Above = 0.35f;

    sealed class Burst
    {
        public required MeshInstance3D Node;
        public required ShaderMaterial Material;
        public required MeshInstance3D Lumen;
        public float Age, Radius;
        public bool Planar;
        /// <summary>Its pieces still being cut on a worker (0.277.0): it waits at age 0, its lumen flaring, till they are.</summary>
        public System.Threading.Tasks.Task<Parts>? Pending;
    }

    readonly List<Burst> _bursts = new();
    readonly RandomNumberGenerator _rng = new();
    static Shader? _shader;

    /// <summary>
    /// A creature of this radius (m) defeated at a point, the blow going this way (or zero); its body's meshes, posed as it
    /// fell, if they are known.
    /// </summary>
    public void Break(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 push, IReadOnlyList<MeshInstance3D>? body = null)
    {
        if (_bursts.Count >= Most)
        {
            _bursts[0].Node.QueueFree();
            _bursts.RemoveAt(0);
        }
        radius = Mathf.Clamp(radius, 0.3f, 2.5f);
        bool planar = PlanarEffects.Active(GetViewport().GetCamera3D());
        var material = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://assets/shaders/shatter.gdshader") };
        material.SetShaderParameter(SN.Of("paper_sheet"), planar);
        material.SetShaderParameter(SN.Of("life"), Life);
        material.SetShaderParameter(SN.Of("size"), radius);
        if (push.LengthSquared() > 1e-6f) push = System.Numerics.Vector2.Normalize(push);
        material.SetShaderParameter(SN.Of("push"), new Vector2(push.X, push.Y));
        var origin = new Vector3(at.X, LevelMap.SwimBand + Above, at.Y);
        var triangles = body is null ? null : Triangles(body, origin, planar);
        // (A body's pieces cost too much for the frame it falls in, above all in a debug build: cut on a worker.)
        System.Threading.Tasks.Task<Parts>? pending = null;
        if (triangles is { Count: > 0 })
        {
            int seed = (int)_rng.Randi();
            pending = System.Threading.Tasks.Task.Run(() => BodyShards(triangles, new System.Random(seed)));
        }
        var node = new MeshInstance3D
        {
            Mesh = pending is null ? Shards(radius, planar) : null, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = origin,
            // (It flies past its own outline: never culled while it does.)
            ExtraCullMargin = radius * 3f,
        };
        AddChild(node);
        PaperActorCanvas.Track(node);
        var lumen = LightMote.Make(planar);
        node.AddChild(lumen);
        ShowLumen(lumen, 0f);
        _bursts.Add(new Burst { Node = node, Material = material, Lumen = lumen, Radius = radius, Planar = planar, Pending = pending });
    }

    public override void _Process(double delta)
    {
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            var b = _bursts[i];
            if (b.Pending is { } pending)
            {
                if (!pending.IsCompleted) continue;
                // (A body that could not be cut breaks as a round shell.)
                b.Node.Mesh = pending.IsCompletedSuccessfully ? pending.Result.Mesh(b.Planar) : Shards(b.Radius, b.Planar);
                b.Pending = null;
            }
            b.Age += (float)delta;
            if (b.Age >= Life)
            {
                b.Node.QueueFree();
                _bursts.RemoveAt(i);
                continue;
            }
            b.Material.SetShaderParameter(SN.Of("age"), b.Age);
            ShowLumen(b.Lumen, b.Age);
        }
    }

    /// <summary>The freed lumen's flare at that age, over the speck itself (at a lumen's float): (0.398.0) swelling as it
    /// burns the shell out, its light pouring out wide, then gone into the lumen cloud.</summary>
    static void ShowLumen(MeshInstance3D view, float age)
    {
        float t = age / Life;
        float flare = Mathf.SmoothStep(0f, 0.35f, t) * (1f - Mathf.SmoothStep(0.55f, 1f, t));
        LightMote.Set(view, new Vector3(0f, LightMote.Lift - Above, 0f), 0f, LightMote.LumenHeart * (1f + 1.2f * flare),
            LightMote.Steady * 1.5f * flare, LightMote.LumenClip);
    }

    /// <summary>The body's visible triangles as they are now (blend shapes and pose applied), round this origin.</summary>
    static List<Vector3> Triangles(IReadOnlyList<MeshInstance3D> body, Vector3 origin, bool planar)
    {
        var points = new List<Vector3>();
        foreach (var part in body)
        {
            if (!IsInstanceValid(part) || !part.IsVisibleInTree() || part.Mesh is null or QuadMesh or PlaneMesh) continue;
            var (vertices, indices) = BlightView.PosedSurface(part);
            var to = part.GlobalTransform;
            int count = indices.Length > 0 ? indices.Length : vertices.Length;
            Vector3 At(int k) => to * vertices[indices.Length > 0 ? indices[k] : k] - origin;
            for (int i = 0; i + 2 < count && points.Count < 90000; i += 3)
            {
                var a = At(i);
                var b = At(i + 1);
                var c = At(i + 2);
                // Only cut the faces seen from above when the shell becomes paper fragments.
                if (planar && (c - a).Cross(b - a).Y <= 1e-7f) continue;
                points.Add(a);
                points.Add(b);
                points.Add(c);
            }
        }
        return points;
    }

    /// <summary>
    /// A piece of a body is about this wide (m), the triangles it is cut from split to about this edge (m) first, and a
    /// burst has at most so many triangles (a big body's are split coarser, its pieces a little wider).
    /// </summary>
    const float Piece = 0.25f, Fine = 0.09f, Budget = 4000f;
    /// <summary>
    /// A burst has at most so many pieces (a big body's are wider: a prime's about a metre); it is built in the frame the
    /// creature falls, so its cost is kept to a few milliseconds.
    /// </summary>
    const int MostPieces = 120;

    /// <summary>
    /// The body itself in small pieces about Piece across: its triangles split fine and shaded smooth (each corner's normal
    /// the mean of the faces round it), cut by the seeds strewn over its surface into rounded chips (each
    /// drawn to a smooth border a little inside its Voronoi cell, so the cracks show between them). No crack light on its
    /// faces: ink lit only by the lumen.
    /// </summary>
    static Parts BodyShards(List<Vector3> points, System.Random random)
    {
        // (On a worker: System.Random, not Godot's generator.)
        int RandiRange(int from, int to) => random.Next(from, to + 1);
        float Randf() => (float)random.NextDouble();
        float RandfRange(float from, float to) => from + (to - from) * Randf();
        // Smooth normals: the faces round each corner (keyed by its place to a few millimetres), weighted by their size.
        // (Godot's front faces wind clockwise: (c − a) × (b − a) is outward, so the lumen lights the shell's inside.)
        var round = new Dictionary<(int, int, int), Vector3>();
        static (int, int, int) Key(Vector3 v) => (Mathf.RoundToInt(v.X * 300f), Mathf.RoundToInt(v.Y * 300f), Mathf.RoundToInt(v.Z * 300f));
        float area = 0f;
        for (int t = 0; t + 2 < points.Count; t += 3)
        {
            var (a, b, c) = (points[t], points[t + 1], points[t + 2]);
            var face = (c - a).Cross(b - a);
            foreach (var v in new[] { a, b, c })
                round[Key(v)] = round.GetValueOrDefault(Key(v)) + face;
            area += face.Length() * 0.5f;
        }
        Vector3 NormalAt(Vector3 v) => round.GetValueOrDefault(Key(v)).Normalized();
        // (An equilateral triangle of edge e covers 0.433 e².)
        float edge = Mathf.Max(Fine, Mathf.Sqrt(area / (0.433f * Budget)));
        float wide = Mathf.Max(Mathf.Max(Piece, 2.5f * edge), Mathf.Sqrt(area / MostPieces));
        // Split fine (each triangle into four until its edges are short), its normals carried along.
        var fine = new List<(Vector3 P, Vector3 N)>(points.Count * 4);
        void Split(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, int depth)
        {
            float longest = Mathf.Max(a.DistanceTo(b), Mathf.Max(b.DistanceTo(c), c.DistanceTo(a)));
            if (longest <= edge || depth >= 6 || fine.Count >= 3 * Budget)
            {
                fine.Add((a, na));
                fine.Add((b, nb));
                fine.Add((c, nc));
                return;
            }
            Vector3 ab = (a + b) * 0.5f, bc = (b + c) * 0.5f, ca = (c + a) * 0.5f;
            Vector3 nab = (na + nb).Normalized(), nbc = (nb + nc).Normalized(), nca = (nc + na).Normalized();
            Split(a, ab, ca, na, nab, nca, depth + 1);
            Split(ab, b, bc, nab, nb, nbc, depth + 1);
            Split(ca, bc, c, nca, nbc, nc, depth + 1);
            Split(ab, bc, ca, nab, nbc, nca, depth + 1);
        }
        for (int t = 0; t + 2 < points.Count; t += 3)
            Split(points[t], points[t + 1], points[t + 2], NormalAt(points[t]), NormalAt(points[t + 1]), NormalAt(points[t + 2]), 0);

        int triangles = fine.Count / 3;
        var middleOf = new Vector3[triangles];
        for (int t = 0; t < triangles; t++) middleOf[t] = (fine[3 * t].P + fine[3 * t + 1].P + fine[3 * t + 2].P) / 3f;
        // Seeds over its surface, one in each cell of a grid a piece wide that the surface passes through (a triangle's
        // middle there, chosen at random), so a big shell breaks into more pieces, not bigger ones; each triangle to the
        // nearest in space (among the cells round its own): pieces of its surface, never a strip down a flank.
        (int, int, int) Cell(Vector3 v) => (Mathf.FloorToInt(v.X / wide), Mathf.FloorToInt(v.Y / wide), Mathf.FloorToInt(v.Z / wide));
        var seedOf = new Dictionary<(int, int, int), int>();
        var seeds = new List<Vector3>();
        var seen = new List<int>();
        for (int t = 0; t < triangles; t++)
        {
            var cell = Cell(middleOf[t]);
            if (!seedOf.TryGetValue(cell, out int i))
            {
                seedOf[cell] = i = seeds.Count;
                seeds.Add(middleOf[t]);
                seen.Add(0);
            }
            // (Reservoir sampling: each middle in the cell equally likely to be its seed.)
            if (RandiRange(0, seen[i]++) == 0) seeds[i] = middleOf[t];
        }
        int count = seeds.Count;
        // The seeds round a point (its own cell's and the 26 about it).
        var round3 = new List<int>(32);
        void Near(Vector3 v)
        {
            round3.Clear();
            var (cx, cy, cz) = Cell(v);
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
                if (seedOf.TryGetValue((cx + dx, cy + dy, cz + dz), out int i)) round3.Add(i);
            // (A triangle split coarser than a piece may have none round it: then all of them.)
            if (round3.Count == 0)
                for (int i = 0; i < count; i++) round3.Add(i);
        }
        // The nearest of the seeds round the triangle it is on (Near, once a triangle).
        int Owner(Vector3 v)
        {
            int best = round3[0];
            foreach (int i in round3)
                if (v.DistanceSquaredTo(seeds[i]) < v.DistanceSquaredTo(seeds[best])) best = i;
            return best;
        }
        // How far inside its piece a point is: to the nearest bisector with another seed (round its corners: a soft
        // minimum, so a piece is a rounded chip, not a polygon), negative past it.
        float soft = 0.18f * wide;
        float Inside(Vector3 v, int piece)
        {
            float inside = wide;
            foreach (int q in round3)
            {
                if (q == piece) continue;
                var across = seeds[q] - seeds[piece];
                float d = (v.DistanceSquaredTo(seeds[q]) - v.DistanceSquaredTo(seeds[piece])) / (2f * Mathf.Max(across.Length(), 1e-4f));
                // (A polynomial soft minimum: cheap, and as round as an exponential one here.)
                float h = Mathf.Max(soft - Mathf.Abs(inside - d), 0f) / soft;
                inside = Mathf.Min(inside, d) - h * h * soft * 0.25f;
            }
            return inside;
        }
        var marks = new float[count];
        for (int i = 0; i < count; i++) marks[i] = Randf() * 100f;
        // Each triangle goes to the piece of each of its corners (once each): one straddling a border is in both, each
        // drawing only its own side of it (the shader's cut along Inside, carried in COLOR.r). A piece flies from its seed.
        var vertices = new List<Vector3>(fine.Count + fine.Count / 3);
        var normals = new List<Vector3>(vertices.Capacity);
        var middles = new List<Vector2>(vertices.Capacity);
        var cracks = new List<Vector2>(vertices.Capacity);
        var cuts = new List<Color>(vertices.Capacity);
        var owners = new int[3];
        var seams = new List<int>();
        for (int t = 0; t < triangles; t++)
        {
            Near(middleOf[t]);
            for (int c = 0; c < 3; c++) owners[c] = Owner(fine[3 * t + c].P);
            if (owners[0] != owners[1] || owners[1] != owners[2]) seams.Add(t);
            for (int o = 0; o < 3; o++)
            {
                int piece = owners[o];
                if (o > 0 && piece == owners[0] || o > 1 && piece == owners[1]) continue;
                var mid = new Vector2(seeds[piece].X, seeds[piece].Z);
                for (int c = 0; c < 3; c++)
                {
                    var (v, n) = fine[3 * t + c];
                    vertices.Add(v);
                    normals.Add(n);
                    middles.Add(mid);
                    cracks.Add(new Vector2(marks[piece], 0f));
                    // (Inside, as a share of a piece's width round a half: the cut at 0.5; alpha 0 marks a cut piece.)
                    cuts.Add(new Color(Mathf.Clamp(0.5f + 0.5f * Inside(v, piece) / wide, 0f, 1f), 0f, 0f, 0f));
                }
            }
        }
        // And grit between them: a couple of tiny flakes per piece (1-3.5 cm) off its cracks, each flying on its own.
        int grit = Mathf.Clamp(2 * count, 8, 240);
        for (int g = 0; g < grit; g++)
        {
            int t = seams.Count > 0 ? seams[RandiRange(0, seams.Count - 1)] : RandiRange(0, triangles - 1);
            var n = fine[3 * t].N;
            var side = n.Cross(Mathf.Abs(n.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
            var up = n.Cross(side);
            var at = middleOf[t] + (side * RandfRange(-1f, 1f) + up * RandfRange(-1f, 1f)) * 0.03f;
            float size = RandfRange(0.01f, 0.035f), turn = Randf() * Mathf.Tau, mark = Randf() * 100f;
            for (int c = 0; c < 3; c++)
            {
                float a = turn + c * Mathf.Tau / 3f + RandfRange(-0.5f, 0.5f);
                vertices.Add(at + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * size * RandfRange(0.6f, 1.2f));
                normals.Add(n);
                middles.Add(new Vector2(at.X, at.Z));
                cracks.Add(new Vector2(mark, 0f));
                // (Not cut: whole.)
                cuts.Add(new Color(1f, 0f, 0f, 1f));
            }
        }
        return new Parts(vertices.ToArray(), normals.ToArray(), middles.ToArray(), cracks.ToArray(), cuts.ToArray());
    }

    /// <summary>A body's pieces, built on a worker (BodyShards), made a mesh on the main thread.</summary>
    sealed record Parts(Vector3[] Vertices, Vector3[] Normals, Vector2[] Middles, Vector2[] Cracks, Color[] Cuts)
    {
        public ArrayMesh Mesh(bool planar)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = Vertices;
            arrays[(int)Godot.Mesh.ArrayType.Normal] = Normals;
            arrays[(int)Godot.Mesh.ArrayType.TexUV] = Middles;
            arrays[(int)Godot.Mesh.ArrayType.TexUV2] = Cracks;
            if (Cuts.Length != 0) arrays[(int)Godot.Mesh.ArrayType.Color] = Cuts;
            if (planar) return PlanarEffects.Sheet(arrays);
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    /// <summary>The shell's shards: its ragged round outline cut into 6-12 Voronoi cells, each a slab with a domed top.</summary>
    ArrayMesh Shards(float radius, bool planar)
    {
        var outline = new System.Numerics.Vector2[Rim];
        for (int i = 0; i < Rim; i++)
        {
            float a = i * Mathf.Tau / Rim, r = radius * (0.88f + 0.12f * _rng.Randf());
            outline[i] = new System.Numerics.Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        int count = Mathf.Clamp(Mathf.RoundToInt(6f + 4f * radius), 6, 12);
        var seeds = new List<System.Numerics.Vector2>(count);
        while (seeds.Count < count)
        {
            var p = new System.Numerics.Vector2(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f));
            if (p.LengthSquared() <= 0.8f) seeds.Add(p * radius);
        }
        var cells = VoronoiCells.Of(seeds, outline);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var middles = new List<Vector2>();
        var marks = new List<Vector2>();
        float half = 0.04f * radius;
        // The shell's dome over a point, and its normal there.
        float Dome(System.Numerics.Vector2 p) => 0.22f * Mathf.Sqrt(Mathf.Max(radius * radius - p.LengthSquared(), 0f));
        Vector3 Up(System.Numerics.Vector2 p) => new Vector3(p.X, radius * 1.2f, p.Y).Normalized();
        for (int c = 0; c < cells.Count; c++)
        {
            var cell = cells[c];
            if (cell.Length < 3) continue;
            var mid = System.Numerics.Vector2.Zero;
            foreach (var p in cell) mid += p;
            mid /= cell.Length;
            // (0.398.0: whole, edge to edge: it burns out where it fell, no cracks between its pieces.)
            float seed = _rng.Randf() * 100f;
            void Add(Vector3 v, Vector3 n, float crack)
            {
                vertices.Add(v);
                normals.Add(n);
                middles.Add(new Vector2(mid.X, mid.Y));
                marks.Add(new Vector2(seed, crack));
            }
            Vector3 Top(System.Numerics.Vector2 p) => new(p.X, half + Dome(p), p.Y);
            Vector3 Bottom(System.Numerics.Vector2 p) => new(p.X, -half, p.Y);
            for (int k = 0; k < cell.Length; k++)
            {
                var a = cell[k];
                var b = cell[(k + 1) % cell.Length];
                // Its top (the shell's face), fanned from its middle (0 there, 1 at its edge: the shader's rim), and its
                // bottom (the shell's inside: ink, no rim).
                Add(Top(mid), Up(mid), 0f); Add(Top(a), Up(a), 1f); Add(Top(b), Up(b), 1f);
                if (planar) continue;
                Add(Bottom(mid), Vector3.Down, 0f); Add(Bottom(b), Vector3.Down, 0f); Add(Bottom(a), Vector3.Down, 0f);
                // Its side: the fracture face.
                var side = new Vector3(b.Y - a.Y, 0f, a.X - b.X).Normalized();
                Add(Top(a), side, 2f); Add(Bottom(a), side, 2f); Add(Bottom(b), side, 2f);
                Add(Top(a), side, 2f); Add(Bottom(b), side, 2f); Add(Top(b), side, 2f);
            }
        }
        return new Parts(vertices.ToArray(), normals.ToArray(), middles.ToArray(), marks.ToArray(),
            System.Array.Empty<Color>()).Mesh(planar);
    }
}
