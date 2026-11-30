using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// An open level's ground (OpenSea): no ground of its own, only the sea's chunks, each one's mesh made off the main thread
/// (<see cref="SeaSurface"/>) and shown when it arrives (<see cref="ShowSeaChunk"/>), all under one node that sits where
/// the sea's window puts them (<see cref="SetSeaOrigin"/>).
/// </summary>
public partial class LevelView
{
    Node3D? _seaRoot;
    readonly HashSet<(int X, int Y)> _seaShown = new();
    readonly Dictionary<(int X, int Y), MeshInstance3D> _seaMeshes = new();
    readonly HashSet<(int X, int Y)> _seaDecorShown = new();
    /// <summary>The chunks' arches and roofs (sea metres), those of sealed secret rooms (kept whole till they open), and where the window lies.</summary>
    readonly HashSet<Canopy> _seaCanopies = new();
    readonly Dictionary<(int X, int Y), Canopy> _seaKeptBy = new();
    readonly HashSet<Canopy> _seaKept = new();
    System.Numerics.Vector2 _seaAt;

    /// <summary>A chunk's decoration (its flora, its biome's things), grown with it on its worker.</summary>
    public sealed record SeaDecor(List<FloraItem> Flora, List<BiomePropView.Part> Props);

    /// <summary>A chunk's decoration, on its own ground in sea metres (the same every visit, meeting its neighbours'). Pure: any thread.</summary>
    internal static SeaDecor GrowSeaDecor(OpenSea sea, OpenSea.Chunk c)
    {
        var flora = new List<FloraItem>();
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nodecor")) return new SeaDecor(flora, new List<BiomePropView.Part>());
        var ground = DecorGround.Of(sea, c);
        // (Its plants on the reef's sides alone, its things off the deep: there is no floor.)
        var sides = ground.Keeping(p => ground.Height(p) is > -5f and < 2.2f && ground.Gradient(p).Length() > 0.9f);
        Scatter(sides, flora);
        if (ReefLook.Painted) Gardens(sides, flora);
        return new SeaDecor(flora, BiomePropView.Scatter(ground.Keeping(p => ground.Height(p) > -1.5f)));
    }

    /// <summary>A chunk's decoration shown (once), with its chunk: its flora in the level's flora skins, its things as made.</summary>
    public void ShowSeaDecor(OpenSea.Chunk c, SeaDecor decor, Node3D props)
    {
        if (_seaRoot is null || !_seaDecorShown.Add(c.Key))
        {
            props.QueueFree();
            return;
        }
        var node = new Node3D();
        _seaRoot.AddChild(node);
        _flora.AddTo(node, decor.Flora);
        node.AddChild(props);
    }

    /// <summary>A chunk's ground, in its own coordinates (its corner at 0): its padding read for the spline and the normals at its edge, so neighbouring chunks meet without a seam. Pure: any thread.</summary>
    internal static LevelShape.Surface? SeaSurface(OpenSea.Chunk c)
    {
        // (The sampler clamps both axes to one size: the longer side's, each axis clamped again to its own by Grid.)
        int size = System.Math.Max(c.Stride, c.Rows) - 1;
        float Grid(int i, int j) => c.Shown(c.Heights, System.Math.Clamp(j, 0, c.Rows - 1) * c.Stride + System.Math.Clamp(i, 0, c.Stride - 1));
        return SurfaceMesh(size, (x, y) => SmoothSample(Grid, x + OpenSea.Pad, y + OpenSea.Pad, size), 0, 0, (int)(c.Max.X - c.Min.X), (int)(c.Max.Y - c.Min.Y), null, new Vector2(c.Min.X, c.Min.Y));
    }

    /// <summary>The level below's chunks not shown yet (ShowPendingSea: a few a frame while it is hidden, not all in one).</summary>
    readonly Queue<(OpenSea.Chunk Chunk, LevelShape.Surface? Ground)> _seaPendingShow = new();

    /// <summary>Up to <paramref name="most"/> of the chunks still to show shown; whether any are left.</summary>
    public bool ShowPendingSea(int most)
    {
        for (int i = 0; i < most && _seaPendingShow.TryDequeue(out var c); i++) ShowSeaChunk(c.Chunk, c.Ground);
        return _seaPendingShow.Count > 0;
    }

    void ShowSea(LevelShape shape, bool later = false)
    {
        _seaRoot = new Node3D();
        AddChild(_seaRoot);
        _seaShown.Clear();
        _seaMeshes.Clear();
        _seaChunks.Clear();
        _seaDecorShown.Clear();
        _seaCanopies.Clear();
        _seaKept.Clear();
        _seaKeptBy.Clear();
        SetSeaOrigin(shape.SeaOrigin);
        _seaPendingShow.Clear();
        foreach (var (chunk, ground, _) in shape.SeaChunks)
            if (later) _seaPendingShow.Enqueue((chunk, ground));
            else ShowSeaChunk(chunk, ground);
    }

    public bool HasSeaChunk((int X, int Y) k) => _seaShown.Contains(k);

    /// <summary>The chunks of the sea it shows.</summary>
    public IEnumerable<(int X, int Y)> SeaShown => _seaShown;

    /// <summary>A chunk mesh's second shape (CUSTOM0: height and normal, CUSTOM1: colour), what the ground's slide morphs it to.</summary>
    static readonly Mesh.ArrayFormat MorphFormat = (Mesh.ArrayFormat)(((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)
        | ((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift));

    /// <summary>
    /// The dive's reef slide: each chunk it shows given the next slice's shape of it (the level below's same chunk: the
    /// same vertices, so the slide ends on exactly its ground), to morph into with SetSlide; what does not morph (its
    /// decoration, arches and roofs) goes. Its cap goes with it: drawn afresh over the whole chunk with both shapes' rock
    /// under it (MorphCap), so its outline and hatching follow the rock's line as it slides.
    /// </summary>
    public void MorphSea(LevelShape below)
    {
        if (_seaRoot is null) return;
        var to = below.SeaChunks.Where(c => c.Ground is not null).ToDictionary(c => c.Chunk.Key, c => c.Ground!);
        var chunksBelow = below.SeaChunks.ToDictionary(c => c.Chunk.Key, c => c.Chunk);
        // (The caps' two shapes worked out for all the chunks at once, across the cores: one by one it was a hitch.)
        var caps = _seaMeshes.Keys.Where(_seaChunks.ContainsKey).AsParallel()
            .Select(key => (key, cap: MorphCap(_seaChunks[key], chunksBelow.GetValueOrDefault(key)))).ToList();
        foreach (var (key, cap) in caps)
        {
            var view = _seaMeshes[key];
            foreach (var child in view.GetChildren()) child.QueueFree();
            if (cap is { } arrays)
            {
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, MorphFormat);
                view.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
        }
        foreach (var child in _seaRoot.GetChildren())
            if (child is Node3D node && !(node is MeshInstance3D m && _seaMeshes.ContainsValue(m))) node.Visible = false;
        foreach (var (key, view) in _seaMeshes)
        {
            if (view.Mesh is not ArrayMesh mesh || mesh.GetSurfaceCount() == 0) continue;
            var arrays = mesh.SurfaceGetArrays(0);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            bool has = to.TryGetValue(key, out var target) && target.Vertices.Length == verts.Length;
            var shape = new float[verts.Length * 4];
            var tint = new float[verts.Length * 4];
            for (int i = 0; i < verts.Length; i++)
            {
                float y = has ? target!.Vertices[i].Y : verts[i].Y;
                var n = has ? target!.Normals[i] : normals[i];
                var c = has ? target!.Colors[i] : colors[i];
                (shape[i * 4], shape[i * 4 + 1], shape[i * 4 + 2], shape[i * 4 + 3]) = (y, n.X, n.Y, n.Z);
                (tint[i * 4], tint[i * 4 + 1], tint[i * 4 + 2], tint[i * 4 + 3]) = (c.R, c.G, c.B, c.A);
            }
            arrays[(int)Mesh.ArrayType.Custom0] = shape;
            arrays[(int)Mesh.ArrayType.Custom1] = tint;
            var morph = new ArrayMesh();
            morph.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, MorphFormat);
            view.Mesh = morph;
        }
    }

    /// <summary>How far its reef has slid into the next slice's (0 its own, 1 the level below's).</summary>
    public void SetSlide(float t)
    {
        var slide = OctoShoots.Game.Fx.SN.Of("slide");
        _ground.SetShaderParameter(slide, t);
        if (_ground.NextPass is ShaderMaterial shoreline) shoreline.SetShaderParameter(slide, t);
    }

    /// <summary>A chunk of the sea shown (once; <paramref name="again"/>: drawn afresh, its heights changed).</summary>
    public void ShowSeaChunk(OpenSea.Chunk c, LevelShape.Surface? ground, bool again = false)
    {
        if (_seaRoot is null || ground is null) return;
        bool first = _seaShown.Add(c.Key);
        if (!first && !again) return;
        if (first) ShowSeaCanopies(c);
        if (_seaMeshes.Remove(c.Key, out var old)) old.QueueFree();
        var mesh = new MeshInstance3D { Mesh = ToMesh(ground), MaterialOverride = _ground, Position = new Vector3(c.Min.X, 0f, c.Min.Y) };
        // Its cap (the cutout's hatched fill inside its rock at the cut's height), with it.
        if (SeaCap(c, fresh: again) is { } cap)
            mesh.AddChild(new MeshInstance3D { Mesh = ToMesh(cap), MaterialOverride = _ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _seaRoot.AddChild(mesh);
        _seaMeshes[c.Key] = mesh;
        _seaChunks[c.Key] = c;
    }

    /// <summary>The chunks shown, by key (for their caps' slide).</summary>
    readonly Dictionary<(int X, int Y), OpenSea.Chunk> _seaChunks = new();

    /// <summary>
    /// A chunk's cap for the dive's slide: flat at CapHeight over the whole chunk (green 1 marks it), each vertex keeping
    /// the rock's height over the cap and that height's slope now (CUSTOM0.xy) and in the next slice (.zw, the same chunk
    /// of the level below, or its own where it has none). topdown_ground mixes them by the slide and keeps the cap only
    /// where the rock stands over it, as the ground's own vertices mix: the cap's line is the sliding rock's at all times.
    /// </summary>
    static Godot.Collections.Array? MorphCap(OpenSea.Chunk c, OpenSea.Chunk? next)
    {
        int x1 = (int)(c.Max.X - c.Min.X), y1 = (int)(c.Max.Y - c.Min.Y);
        float Now(float x, float y) => SeaGround(c, c.Heights, x + c.Min.X, y + c.Min.Y) - CapHeight;
        float Then(float x, float y) => next is { } n ? SeaGround(n, n.Heights, x + n.Min.X, y + n.Min.Y) - CapHeight : Now(x, y);
        int w = x1 * Sub + 1, h = y1 * Sub + 1;
        var verts = new Vector3[w * h];
        var colors = new Color[w * h];
        var shape = new float[w * h * 4];
        var inside = new bool[w * h];
        // The rock's height over the cap at each vertex in both shapes (sampled once each), its slope from the grid's own
        // neighbours.
        var now = new float[w * h];
        var then = new float[w * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            float x = i / (float)Sub, y = j / (float)Sub;
            now[j * w + i] = Now(x, y);
            then[j * w + i] = next is null ? now[j * w + i] : Then(x, y);
        }
        float Slope(float[] f, int i, int j)
        {
            int l = Math.Max(i - 1, 0), r = Math.Min(i + 1, w - 1), d = Math.Max(j - 1, 0), u = Math.Min(j + 1, h - 1);
            float gx = (f[j * w + r] - f[j * w + l]) * Sub / Math.Max(r - l, 1), gy = (f[u * w + i] - f[d * w + i]) * Sub / Math.Max(u - d, 1);
            return Mathf.Max(Mathf.Sqrt(gx * gx + gy * gy), 0.05f);
        }
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            int k = j * w + i;
            float a = now[k], b = then[k];
            verts[k] = new Vector3(i / (float)Sub, CapHeight, j / (float)Sub);
            colors[k] = CapColour with { G = 1f };
            (shape[k * 4], shape[k * 4 + 1], shape[k * 4 + 2], shape[k * 4 + 3]) = (a, Slope(now, i, j), b, Slope(then, i, j));
            inside[k] = a > 0f || b > 0f;
        }
        // Only the squares the rock stands over in either shape (or touches): the rest is never cap.
        var indices = new List<int>();
        for (int j = 0; j + 1 < h; j++)
        for (int i = 0; i + 1 < w; i++)
        {
            int a = j * w + i, b = a + 1, cc = a + w, d = cc + 1;
            if (!inside[a] && !inside[b] && !inside[cc] && !inside[d]) continue;
            indices.AddRange(new[] { a, b, cc, b, d, cc });
        }
        if (indices.Count == 0) return null;
        var normals = new Vector3[verts.Length];
        Array.Fill(normals, Vector3.Up);
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Custom0] = shape;
        arrays[(int)Mesh.ArrayType.Custom1] = new float[verts.Length * 4];
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        return arrays;
    }

    /// <summary>Each chunk's cap as last worked out (made with the chunk off the main thread: working it out there was a hitch).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OpenSea.Chunk, LevelShape.Surface?[]> SeaCaps = new();

    /// <summary>A chunk's cap: the one worked out with it, or afresh (<paramref name="fresh"/>: its heights changed). Pure: any thread.</summary>
    internal static LevelShape.Surface? SeaCap(OpenSea.Chunk c, bool fresh = false)
    {
        if (!fresh && SeaCaps.TryGetValue(c, out var known)) return known[0];
        var cap = Cap(-1, (x, y) => SeaGround(c, c.Heights, x + c.Min.X, y + c.Min.Y), 0, 0, (int)(c.Max.X - c.Min.X), (int)(c.Max.Y - c.Min.Y));
        SeaCaps.AddOrUpdate(c, new[] { cap });
        return cap;
    }

    /// <summary>Where the sea's window lies (its corner, sea metres): the chunks are drawn in its coordinates.</summary>
    public void SetSeaOrigin(System.Numerics.Vector2 w)
    {
        _seaAt = w;
        if (_seaRoot is not null) _seaRoot.Position = new Vector3(-w.X, 0f, -w.Y);
    }

    /// <summary>A chunk's ground (sea metres), as its mesh draws it.</summary>
    static float SeaGround(OpenSea.Chunk c, float[] heights, float x, float y)
    {
        int size = System.Math.Max(c.Stride, c.Rows) - 1;
        float Grid(int i, int j) => heights[System.Math.Clamp(j, 0, c.Rows - 1) * c.Stride + System.Math.Clamp(i, 0, c.Stride - 1)];
        return SmoothSample(Grid, x - c.Origin.X, y - c.Origin.Y, size);
    }

    /// <summary>
    /// A chunk's arches and its room's roof (OpenSea's canopies), drawn with it as a template level's are: an arch's span
    /// from its footings, a roof as the rock carried on over the room (and its copy under it that only the sun sees);
    /// each fades while she is under it (UpdateCanopy). A sealed secret room's roof stays whole till its seal opens.
    /// </summary>
    void ShowSeaCanopies(OpenSea.Chunk c)
    {
        foreach (var canopy in c.Canopies)
        {
            if (canopy.Kind == CanopyKind.Arch)
            {
                var material = Rock(0.25f);
                _seaRoot!.AddChild(new MeshInstance3D { Mesh = ArchMesh(canopy, (x, y) => SeaGround(c, c.Heights, x, y)), MaterialOverride = material });
                _canopies.Add((canopy, material, 1f));
            }
            else if (c.Lid is { } lid)
            {
                // (Over its room's own ground, a secret room's without its walls: they are its ground's, and go when it opens.)
                var heights = c.Unsealed ?? c.Heights;
                var roof = new float[lid.Length];
                for (int k = 0; k < lid.Length; k++) roof[k] = float.IsNaN(lid[k]) ? heights[k] : lid[k];
                var surface = SurfaceMesh(System.Math.Max(c.Stride, c.Rows) - 1, (x, y) => SeaGround(c, roof, x + c.Min.X, y + c.Min.Y), 0, 0,
                    (int)(c.Max.X - c.Min.X), (int)(c.Max.Y - c.Min.Y),
                    (x, y) => SeaGround(c, roof, x + c.Min.X, y + c.Min.Y) > SeaGround(c, heights, x + c.Min.X, y + c.Min.Y) + 0.05f, new Vector2(c.Min.X, c.Min.Y));
                if (surface is null) continue;
                var material = Rock(0f);
                AddLid(ToMesh(surface), material, true, _seaRoot, new Vector3(c.Min.X, 0f, c.Min.Y));
                _canopies.Add((canopy, material, 1f));
                if (c.Sealed)
                {
                    _seaKept.Add(canopy);
                    _seaKeptBy[c.Key] = canopy;
                }
            }
            _seaCanopies.Add(canopy);
        }
    }

    /// <summary>A secret room opened: its roof fades as any other's.</summary>
    public void OpenSeaRoof((int X, int Y) key)
    {
        if (_seaKeptBy.Remove(key, out var roof)) _seaKept.Remove(roof);
    }
}
