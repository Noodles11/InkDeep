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

    void ShowSea(LevelShape shape)
    {
        _seaRoot = new Node3D();
        AddChild(_seaRoot);
        _seaShown.Clear();
        _seaMeshes.Clear();
        _seaDecorShown.Clear();
        _seaCanopies.Clear();
        _seaKept.Clear();
        _seaKeptBy.Clear();
        SetSeaOrigin(shape.SeaOrigin);
        foreach (var (chunk, ground, _) in shape.SeaChunks) ShowSeaChunk(chunk, ground);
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
    /// decoration, arches and roofs) goes.
    /// </summary>
    public void MorphSea(LevelShape below)
    {
        if (_seaRoot is null) return;
        var to = below.SeaChunks.Where(c => c.Ground is not null).ToDictionary(c => c.Chunk.Key, c => c.Ground!);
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
        if (Cap(-1, (x, y) => SeaGround(c, c.Heights, x + c.Min.X, y + c.Min.Y), 0, 0, (int)(c.Max.X - c.Min.X), (int)(c.Max.Y - c.Min.Y)) is { } cap)
            mesh.AddChild(new MeshInstance3D { Mesh = ToMesh(cap), MaterialOverride = _ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _seaRoot.AddChild(mesh);
        _seaMeshes[c.Key] = mesh;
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
