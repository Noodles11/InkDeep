using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.385.0) The Kelp Forest's groves (KelpForest.Grow), drawn on the paper actor canvas: every strand a ribbon from
/// its root on the rock up past the forest's plane, each point seen with the reef sheets' parallax, so from above the
/// tips stand out of the depth and inside the forest the ribbons run from the deep up over her. One mesh, drawn twice:
/// kelp_under (the parts under her plane, under every actor, hidden by the rock above them) and kelp_over (the parts
/// over her plane, over her). The water sways every strand (in the shader); what swims through stirs the strands near
/// her (the old KelpView's water: dragged along and pushed aside by every swimmer, the faster the wider, and kept out
/// of their bodies), as offsets per point in a small texture. Cosmetic: the sim never reads it.
/// </summary>
public partial class KelpView : Node3D
{
    /// <summary>A strand's points (at most) and their spacing along it (metres).</summary>
    public const int MaxNodes = 32;
    const float Segment = KelpForest.Longest / (MaxNodes - 1);
    /// <summary>Strands within Reach of her are drawn (the mesh rebuilt once she has gone Rebuild from where it was built); within Awake they are stirred.</summary>
    const float Reach = 52f, Rebuild = 12f, Awake = 14f;
    /// <summary>The water's pull back to rest (1/s², root → tip), its drag (1/s, root → tip), and the blades' half thickness for bodies.</summary>
    const float SpringRoot = 4f, SpringTip = 0.8f, DragRoot = 2f, DragTip = 3.4f, Thick = 0.12f;
    /// <summary>What a swimmer stirs (the old KelpView's): dragged along, pushed out, within its radius plus Stir (plus StirPerSpeed a m/s).</summary>
    const float Drag = 0.85f, Push = 0.35f, Stir = 1.2f, StirPerSpeed = 0.15f;
    /// <summary>The steady drift the forest leans into (sea xz, normalised) and its sway (kelp_sway in canvas_kelp.gdshaderinc).</summary>
    static readonly SVec Drift = SVec.Normalize(new SVec(0.8f, 0.6f)), Across = new(-0.6f, 0.8f);

    sealed class Strand
    {
        public KelpStrand S;
        public int Nodes, Slot;
    }

    sealed class Motion
    {
        public readonly SVec[] P = new SVec[MaxNodes], Q = new SVec[MaxNodes];
        public int Slot = -1;
    }

    sealed record Built(SVec Centre, List<Strand> Strands, Vector2[] Vertices, float[] Shape, float[] Place, int[] Indices);

    readonly record struct Mover(SVec At, SVec Velocity, float Radius);

    readonly Dictionary<(int X, int Z), Task<List<KelpStrand>>> _tiles = new();
    readonly Dictionary<int, Motion> _moving = new();
    readonly List<Mover> _movers = new();
    readonly List<int> _settled = new();
    List<Strand> _strands = new();
    Task<Built>? _build;
    SVec _builtAt = new(float.NaN, float.NaN);
    FiniteReef? _reef;
    ulong _seed;
    ArrayMesh _mesh = new();
    MeshInstance3D _under = null!, _over = null!;
    ShaderMaterial _underInk = null!, _overInk = null!;
    Image? _image;
    ImageTexture? _offsets;
    float[] _texels = Array.Empty<float>();
    byte[] _bytes = Array.Empty<byte>();
    bool _dirty;
    float _time;

    public override void _Ready()
    {
        _underInk = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/kelp_under.gdshader") };
        _overInk = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/kelp_over.gdshader") };
        foreach (var (ink, name) in new[] { (_underInk, "under"), (_overInk, "over") })
        {
            var node = new MeshInstance3D { Name = name, Mesh = _mesh, MaterialOverride = ink, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                ExtraCullMargin = 16384f };
            AddChild(node);
            PaperActorCanvas.Track(node);
            if (name == "under") _under = node; else _over = node;
        }
        Visible = false;
    }

    /// <summary>Everything gone (a new run or a level without the finite reef).</summary>
    public void Clear()
    {
        _tiles.Clear();
        _moving.Clear();
        _strands = new();
        _build = null;
        _builtAt = new SVec(float.NaN, float.NaN);
        _mesh.ClearSurfaces();
        _reef = null;
        Visible = false;
    }

    /// <summary>
    /// One frame: the groves round her streamed in and drawn, the strands near her stirred. herDepth: her plane's
    /// depth from the reef's top (metres); planeY: her plane's world height; seaW: the sea's offset from the world.
    /// </summary>
    public void Sync(PlaneWorld world, OpenSea? sea, SVec seaW, float herDepth, float planeY, Camera3D camera, float dt)
    {
        if (sea?.Finite is not { } reef)
        {
            if (_reef is not null) Clear();
            return;
        }
        if (!ReferenceEquals(reef, _reef) || _seed != sea.ReefSeed) Clear();
        _reef = reef;
        _seed = sea.ReefSeed;
        var her = world.Player.Position + seaW;
        Stream(reef, her);
        Assemble(her);
        dt = Mathf.Min(dt, 1f / 30f);
        _time += dt;
        Position = new Vector3(-seaW.X, planeY, -seaW.Y);
        Visible = _strands.Count > 0;
        if (!Visible) return;
        Stirred(world, seaW, her, herDepth, dt);
        if (_dirty && _image is not null && _offsets is not null)
        {
            Buffer.BlockCopy(_texels, 0, _bytes, 0, _bytes.Length);
            _image.SetData(MaxNodes, _texels.Length / (MaxNodes * 2), false, Image.Format.Rgf, _bytes);
            _offsets.Update(_image);
            _dirty = false;
        }
        var eye = camera.GlobalPosition;
        foreach (var ink in new[] { _underInk, _overInk })
        {
            ink.SetShaderParameter(SN.Of("kelp_eye"), new Vector2(eye.X + seaW.X, eye.Z + seaW.Y));
            ink.SetShaderParameter(SN.Of("kelp_world"), new Vector2(-seaW.X, -seaW.Y));
            ink.SetShaderParameter(SN.Of("kelp_depth"), herDepth);
            ink.SetShaderParameter(SN.Of("kelp_time"), _time);
        }
    }

    /// <summary>The tiles within reach of her grown (on workers), the far ones let go.</summary>
    void Stream(FiniteReef reef, SVec her)
    {
        float tile = ReefField.Tile;
        int x0 = (int)MathF.Floor((her.X - Reach) / tile), x1 = (int)MathF.Floor((her.X + Reach) / tile);
        int z0 = (int)MathF.Floor((her.Y - Reach) / tile), z1 = (int)MathF.Floor((her.Y + Reach) / tile);
        ulong seed = _seed;
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (!_tiles.ContainsKey((x, z)))
            {
                int tx = x, tz = z;
                _tiles[(x, z)] = Task.Run(() => KelpForest.Grow(reef, tx, tz, seed));
            }
        List<(int, int)>? far = null;
        foreach (var key in _tiles.Keys)
            if (key.X < x0 - 1 || key.X > x1 + 1 || key.Z < z0 - 1 || key.Z > z1 + 1) (far ??= new()).Add(key);
        if (far is not null) foreach (var key in far) _tiles.Remove(key);
    }

    /// <summary>The mesh rebuilt (on a worker) once she has moved on and the tiles round her are grown; a finished build taken in.</summary>
    void Assemble(SVec her)
    {
        if (_build is { IsCompleted: true } done)
        {
            _build = null;
            if (done.IsFaulted) GD.PushError(done.Exception?.ToString());
            else Take(done.Result);
        }
        if (_build is not null || (!float.IsNaN(_builtAt.X) && SVec.Distance(her, _builtAt) < Rebuild)) return;
        var lists = new List<List<KelpStrand>>();
        foreach (var task in _tiles.Values)
        {
            if (!task.IsCompleted) return;
            if (task.IsCompletedSuccessfully) lists.Add(task.Result);
        }
        _builtAt = her;
        _build = Task.Run(() => Build(her, lists));
    }

    static Built Build(SVec centre, List<List<KelpStrand>> lists)
    {
        var strands = new List<Strand>();
        foreach (var list in lists)
        foreach (var s in list)
            if (SVec.DistanceSquared(s.Root, centre) <= Reach * Reach)
                strands.Add(new Strand { S = s, Slot = strands.Count, Nodes = Math.Clamp((int)MathF.Ceiling((s.Bottom - s.Top) / Segment) + 1, 2, MaxNodes) });
        int vertexCount = 0, indexCount = 0;
        foreach (var st in strands)
        {
            vertexCount += st.Nodes * 2;
            indexCount += (st.Nodes - 1) * 6;
        }
        var vertices = new Vector2[vertexCount];
        var shape = new float[vertexCount * 4];
        var place = new float[vertexCount * 4];
        var indices = new int[indexCount];
        int v = 0, n = 0;
        foreach (var st in strands)
        {
            int first = v;
            for (int k = 0; k < st.Nodes; k++)
            for (int side = -1; side <= 1; side += 2)
            {
                vertices[v] = new Vector2(st.S.Root.X, st.S.Root.Y);
                shape[v * 4] = st.S.Top;
                shape[v * 4 + 1] = st.S.Bottom;
                shape[v * 4 + 2] = k;
                shape[v * 4 + 3] = st.Nodes;
                place[v * 4] = st.Slot;
                place[v * 4 + 1] = side;
                place[v * 4 + 2] = st.S.Width;
                place[v * 4 + 3] = st.S.Phase;
                v++;
            }
            for (int k = 0; k < st.Nodes - 1; k++)
            {
                int a = first + k * 2;
                indices[n++] = a; indices[n++] = a + 2; indices[n++] = a + 1;
                indices[n++] = a + 1; indices[n++] = a + 2; indices[n++] = a + 3;
            }
        }
        return new Built(centre, strands, vertices, shape, place, indices);
    }

    void Take(Built built)
    {
        _strands = built.Strands;
        _mesh.ClearSurfaces();
        int slots = Math.Max(1, _strands.Count);
        _texels = new float[slots * MaxNodes * 2];
        _bytes = new byte[_texels.Length * sizeof(float)];
        _image = Image.CreateEmpty(MaxNodes, slots, false, Image.Format.Rgf);
        if (_offsets is null || _offsets.GetHeight() != slots)
        {
            _offsets = ImageTexture.CreateFromImage(_image);
            _underInk.SetShaderParameter(SN.Of("kelp_offsets"), _offsets);
            _overInk.SetShaderParameter(SN.Of("kelp_offsets"), _offsets);
        }
        // The strands still moving keep their offsets in their new rows.
        foreach (var m in _moving.Values) m.Slot = -1;
        foreach (var st in _strands)
            if (_moving.TryGetValue(st.S.Id, out var m)) m.Slot = st.Slot;
        _settled.Clear();
        foreach (var (id, m) in _moving) if (m.Slot < 0) _settled.Add(id);
        foreach (var id in _settled) _moving.Remove(id);
        _dirty = true;
        if (built.Vertices.Length == 0) return;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = built.Vertices;
        arrays[(int)Mesh.ArrayType.Custom0] = built.Shape;
        arrays[(int)Mesh.ArrayType.Custom1] = built.Place;
        arrays[(int)Mesh.ArrayType.Index] = built.Indices;
        const ulong rgba = (ulong)Mesh.ArrayCustomFormat.RgbaFloat;
        var flags = Mesh.ArrayFormat.FlagUse2DVertices | (Mesh.ArrayFormat)((rgba << (int)Mesh.ArrayFormat.FormatCustom0Shift) | (rgba << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags);
        _mesh.CustomAabb = new Aabb(new Vector3(-100000f, -100000f, -1f), new Vector3(200000f, 200000f, 2f));
    }

    /// <summary>A point's sway in the water (sea metres): kelp_sway in canvas_kelp.gdshaderinc.</summary>
    SVec Sway(in KelpStrand s, float u)
    {
        float len = s.Bottom - s.Top;
        float lean = 0.55f + 0.35f * MathF.Sin(_time * 0.55f + s.Phase * 0.3f + s.Root.X * 0.12f + s.Root.Y * 0.08f);
        return Drift * (lean * 0.06f * len * u * u) + Across * (0.5f * u * MathF.Sin(_time * 0.9f + s.Phase * 1.7f + u * 2.4f));
    }

    /// <summary>The strands near her stirred by what swims (her, the creatures, the fish), stepped until they settle.</summary>
    void Stirred(PlaneWorld world, SVec seaW, SVec her, float herDepth, float dt)
    {
        _movers.Clear();
        _movers.Add(new Mover(her, world.Player.Velocity, world.Radius));
        bool Near(SVec p) => SVec.DistanceSquared(p + seaW, her) < (Awake + 4f) * (Awake + 4f);
        foreach (var m in world.Murklings) if (m.Present && Near(m.Position)) _movers.Add(new Mover(m.Position + seaW, m.Velocity, m.Body));
        foreach (var m in world.Mobs) if (m.Alive && Near(m.Position)) _movers.Add(new Mover(m.Position + seaW, m.Velocity, m.Radius));
        foreach (var f in world.ReefFish) if (Near(f.Position)) _movers.Add(new Mover(f.Position + seaW, f.Velocity, 0.25f));
        const int Steps = 2;
        float h = dt / Steps;
        if (h <= 0f) return;
        foreach (var st in _strands)
        {
            bool near = SVec.DistanceSquared(st.S.Root, her) < Awake * Awake && st.S.Top < herDepth + 2.5f && st.S.Bottom > herDepth - 2.5f;
            if (!_moving.TryGetValue(st.S.Id, out var m))
            {
                if (!near) continue;
                _moving[st.S.Id] = m = new Motion { Slot = st.Slot };
            }
            for (int i = 0; i < Steps; i++) Step(st, m, herDepth, h);
            float most = 0f;
            for (int k = 0; k < st.Nodes; k++)
            {
                most = MathF.Max(most, m.P[k].LengthSquared());
                int t = (st.Slot * MaxNodes + k) * 2;
                _texels[t] = m.P[k].X;
                _texels[t + 1] = m.P[k].Y;
            }
            _dirty = true;
            if (!near && most < 1e-4f)
            {
                for (int k = 0; k < st.Nodes; k++) _texels[(st.Slot * MaxNodes + k) * 2] = _texels[(st.Slot * MaxNodes + k) * 2 + 1] = 0f;
                _moving.Remove(st.S.Id);
            }
        }
    }

    /// <summary>One strand's step: its offsets pulled back to rest and dragged by the water (verlet), held together and out of the bodies near.</summary>
    void Step(Strand st, Motion m, float herDepth, float h)
    {
        var s = st.S;
        int n = st.Nodes;
        float seg = (s.Bottom - s.Top) / (n - 1);
        for (int k = 1; k < n; k++)
        {
            float u = k / (float)(n - 1);
            float depth = s.Bottom - seg * k;
            var at = s.Root + Sway(s, u) + m.P[k];
            var v = (m.P[k] - m.Q[k]) / h;
            var water = Water(at, depth, herDepth);
            var acc = -m.P[k] * Mathf.Lerp(SpringRoot, SpringTip, u) + (water - v) * Mathf.Lerp(DragRoot, DragTip, u);
            var next = m.P[k] + (m.P[k] - m.Q[k]) * 0.99f + acc * (h * h);
            m.Q[k] = m.P[k];
            m.P[k] = next;
        }
        for (int it = 0; it < 3; it++)
        {
            m.P[0] = SVec.Zero;
            // Never bent across more than most of a segment between two points (a strand, not loose beads), nor kinked.
            for (int k = 1; k < n; k++)
            {
                var d = m.P[k] - m.P[k - 1];
                float len = d.Length(), most = seg * 0.85f;
                if (len > most) m.P[k] = m.P[k - 1] + d * (most / len);
            }
            for (int k = 1; k < n - 1; k++) m.P[k] += ((m.P[k - 1] + m.P[k + 1]) * 0.5f - m.P[k]) * 0.2f;
            // Pushed aside by what swims through it, at its depth.
            foreach (var b in _movers)
            {
                float r = b.Radius + Thick;
                for (int k = 1; k < n; k++)
                {
                    float wv = Vertical(s.Bottom - seg * k, herDepth, b.Radius);
                    if (wv <= 0f) continue;
                    var d = s.Root + Sway(s, k / (float)(n - 1)) + m.P[k] - b.At;
                    float len2 = d.LengthSquared();
                    if (len2 >= r * r || len2 < 1e-8f) continue;
                    float len = MathF.Sqrt(len2);
                    m.P[k] += d / len * ((r - len) * wv);
                }
            }
        }
    }

    /// <summary>How much of a body at her plane reaches a point at a depth (1 within its radius over or under the plane, fading 1.5 m past it).</summary>
    static float Vertical(float depth, float herDepth, float radius) => Math.Clamp(1f - (MathF.Abs(depth - herDepth) - radius) / 1.5f, 0f, 1f);

    /// <summary>The water every swimmer near stirs at a point and depth (m/s): dragged along behind it, pushed out to its sides.</summary>
    SVec Water(SVec at, float depth, float herDepth)
    {
        var w = SVec.Zero;
        foreach (var b in _movers)
        {
            float wv = Vertical(depth, herDepth, b.Radius + 0.5f);
            if (wv <= 0f) continue;
            float speed = b.Velocity.Length();
            float reach = b.Radius + Stir + StirPerSpeed * speed;
            var d = at - b.At;
            float dist = d.Length();
            if (dist >= reach) continue;
            float k = 1f - dist / reach;
            k *= k * wv;
            var outward = dist > 1e-3f ? d / dist : SVec.Zero;
            w += b.Velocity * (Drag * k) + outward * (speed * Push * k);
        }
        return w;
    }

    /// <summary>Whether a blade passes over her now: a strand rising past her plane whose point just over it is within her radius plus half its width.</summary>
    public bool Covers(PlaneWorld world, SVec seaW, float herDepth)
    {
        if (!Visible) return false;
        var her = world.Player.Position + seaW;
        float reach = world.Radius * 1.05f;
        foreach (var st in _strands)
        {
            var s = st.S;
            if (s.Top > herDepth - 1.5f || s.Bottom < herDepth || SVec.DistanceSquared(s.Root, her) > 16f) continue;
            _moving.TryGetValue(s.Id, out var m);
            // (Just over her the blades are pushed out of her body: what covers her is the blade higher up.)
            for (float over = 1.5f; over <= 4.5f; over += 1.5f)
            {
                if (s.Top > herDepth - over) break;
                float u = Math.Clamp((s.Bottom - (herDepth - over)) / (s.Bottom - s.Top), 0f, 1f);
                int k = Math.Clamp((int)MathF.Round(u * (st.Nodes - 1)), 0, st.Nodes - 1);
                var at = s.Root + Sway(s, u) + (m?.P[k] ?? SVec.Zero);
                if (SVec.Distance(at, her) < reach + s.Width * 0.5f) return true;
            }
        }
        return false;
    }
}
