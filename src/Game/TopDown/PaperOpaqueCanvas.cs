using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Flattens opaque art with a per-pixel depth test, then presents its paint, height and normals to the reef.</summary>
internal partial class PaperOpaqueCanvas : Node3D
{
    static readonly StringName Sources = new("paper_opaque_sources");
    static readonly StringName BoundsOnScreen = new("opaque_rect");
    static readonly StringName SampleFromScreen = new("opaque_sample");
    internal static readonly bool Requested = PaperActorCanvas.Requested;
    static readonly bool Profile = Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-perf") >= 0;
    readonly record struct Style(Vector4 A, Vector4 B, Vector4 C, Vector4 D, Vector4 Flags, bool TwoSided);

    readonly PaperOpaqueRaster _raster = new();
    readonly ConditionalWeakTable<Mesh, PaperOpaqueRaster.Shape[]> _shapes = new();
    readonly Dictionary<GeometryInstance3D, GeometryInstance3D.ShadowCastingSetting> _claimed = new();
    readonly HashSet<GeometryInstance3D> _seen = new();
    readonly List<GeometryInstance3D> _restore = new();
    readonly List<PaperOpaqueRaster.Draw> _draws = new();
    readonly List<Vector4> _paint = new();
    readonly Dictionary<Style, int> _styles = new();
    MeshInstance3D _receiver = null!;
    ShaderMaterial _ink = null!;
    Vector2I _screenSize, _rasterSize;
    bool _bound;
    bool _reported;
    public Camera3D Camera { get; init; } = null!;
    public PaperActorCanvas? Actors { get; init; }
    internal bool Active => _receiver is { Visible: true };

    internal static void Track(GeometryInstance3D source)
    {
        if (Requested && !source.IsInGroup(Sources)) source.AddToGroup(Sources);
    }

    public override void _Ready()
    {
        ProcessPriority = 57;
        _ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/paper_opaque_receiver.gdshader") };
        AddChild(_receiver = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) }, MaterialOverride = _ink,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16384, Visible = false
        });
    }

    public override void _Process(double delta)
    {
        var viewport = GetViewport();
        _draws.Clear();
        _paint.Clear();
        _styles.Clear();
        _seen.Clear();
        var pixels = (Vector2I)(viewport.GetVisibleRect().Size * viewport.Scaling3DScale).Ceil();
        var screen = new Rect2(Vector2.Zero, pixels);
        Rect2 area = default;
        var view = new Projection(Camera.GetCameraTransform().AffineInverse());
        var clip = PaperCameraFrame.WithSceneDepth(Camera) * view;
        if (Camera == viewport.GetCamera3D() && !_raster.Failed && pixels.X >= 2 && pixels.Y >= 2)
        {
            foreach (var node in GetTree().GetNodesInGroup(Sources))
            {
                if (node is not GeometryInstance3D source || source.GetViewport() != viewport ||
                    !source.IsVisibleInTree() || (source.Layers & Camera.CullMask) == 0 ||
                    source.Transparency > 0.001f || source.MaterialOverlay is not null ||
                    source.CastShadow == GeometryInstance3D.ShadowCastingSetting.DoubleSided ||
                    source.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly && !_claimed.ContainsKey(source) ||
                    ReadStyle(source) is not { } style) continue;

                var instances = (source as MultiMeshInstance3D)?.Multimesh;
                var mesh = (source as MeshInstance3D)?.Mesh ?? instances?.Mesh;
                if (mesh is null) continue;
                var shapes = _shapes.GetValue(mesh, Pack);
                if (shapes.Length == 0) continue;
                int count = instances?.VisibleInstanceCount ?? 1;
                if (count < 0) count = instances!.InstanceCount;
                if (count == 0) continue;
                bool knownStyle = _styles.TryGetValue(style, out int id);
                if (!knownStyle) id = _styles.Count + 1;
                int first = _draws.Count;
                float ribs = style.Flags.Y > 1.5f ? style.Flags.X : 0f;
                var model = source.GlobalTransform;
                for (int i = 0; i < count; i++)
                {
                    var pose = instances is null ? model : model * instances.GetInstanceTransform(i);
                    var projected = clip * new Projection(pose);
                    foreach (var shape in shapes)
                    {
                        var footprint = ProjectBounds(projected, ribs > 0f ? shape.Bounds.Grow(0.06f) : shape.Bounds, screen);
                        if (!footprint.HasArea()) continue;
                        area = area.HasArea() ? area.Merge(footprint) : footprint;
                        _draws.Add(new PaperOpaqueRaster.Draw(shape, pose, id, style.TwoSided, ribs));
                    }
                }
                if (_draws.Count == first) continue;
                if (!knownStyle)
                {
                    _styles.Add(style, id);
                    _paint.Add(style.A);
                    _paint.Add(style.B);
                    _paint.Add(style.C);
                    _paint.Add(style.D);
                    _paint.Add(style.Flags);
                }
                _seen.Add(source);
            }
        }

        bool submitted = _draws.Count > 0;
        Vector4 rect = default, sample = default;
        if (submitted)
        {
            if (_screenSize != pixels)
            {
                _screenSize = pixels;
                _rasterSize = Vector2I.Zero;
            }
            // Keep the allocation across small changes to the projected footprint.
            var requested = (Vector2I)((area.Size / 64f).Ceil() * 64f);
            _rasterSize = _rasterSize.Max(requested);
            var scale = screen.Size / _rasterSize;
            var offset = (screen.Size - 2f * area.Position) / _rasterSize - Vector2.One;
            Vector4 Crop(Vector4 v) => new(v.X * scale.X + v.W * offset.X, v.Y * scale.Y - v.W * offset.Y, v.Z, v.W);
            var croppedClip = new Projection(Crop(clip.X), Crop(clip.Y), Crop(clip.Z), Crop(clip.W));
            _raster.Present(_rasterSize, croppedClip, view, _draws.ToArray(), _paint.ToArray());
            var a = area.Position / screen.Size;
            var b = area.End / screen.Size;
            rect = new Vector4(a.X, a.Y, b.X, b.Y);
            var uv = -area.Position / _rasterSize;
            sample = new Vector4(uv.X, uv.Y, scale.X, scale.Y);
            _ink.SetShaderParameter(BoundsOnScreen, rect);
            _ink.SetShaderParameter(SampleFromScreen, sample);
        }
        _receiver.Visible = submitted && _raster.Ready;
        if (_receiver.Visible)
        {
            if (!_bound)
            {
                _ink.SetShaderParameter("opaque_surface", _raster.Surface);
                _ink.SetShaderParameter("opaque_marks", _raster.Marks);
                _ink.SetShaderParameter("opaque_styles", _raster.Styles);
                _bound = true;
            }
            _receiver.Layers = Camera.CullMask;
            Actors?.UseOpaqueDepthThisFrame(_raster.Surface, rect, sample);
            foreach (var source in _seen) RetainShadows(source);
            if (Profile && !_reported)
            {
                _reported = true;
                GD.Print($"Paper opaque canvas: {_draws.Count} surfaces at {_rasterSize.X}x{_rasterSize.Y}");
            }
        }
        _restore.Clear();
        foreach (var source in _claimed.Keys)
            if (!_receiver.Visible || !_seen.Contains(source)) _restore.Add(source);
        foreach (var source in _restore) Restore(source);
    }

    static Rect2 ProjectBounds(Projection clip, Aabb bounds, Rect2 screen)
    {
        var size = bounds.Size * 0.5f;
        var middle = bounds.Position + size;
        var centre = clip * new Vector4(middle.X, middle.Y, middle.Z, 1f);
        var extent = clip.X.Abs() * size.X + clip.Y.Abs() * size.Y + clip.Z.Abs() * size.Z;
        if (centre.W + extent.W <= 0f || centre.Z + extent.Z <= 0f || centre.Z - extent.Z >= centre.W + extent.W)
            return default;
        float near = centre.W - extent.W;
        if (near <= 0.001f) return screen;
        float far = centre.W + extent.W;
        var low = new Vector2(centre.X - extent.X, -centre.Y - extent.Y);
        var high = new Vector2(centre.X + extent.X, -centre.Y + extent.Y);
        var from = ((Vector2.One + (low / near).Min(low / far)) * screen.Size * 0.5f).Floor() - Vector2.One;
        var to = ((Vector2.One + (high / near).Max(high / far)) * screen.Size * 0.5f).Ceil() + Vector2.One;
        return screen.Intersection(new Rect2(from, to - from));
    }

    void RetainShadows(GeometryInstance3D source)
    {
        if (!_claimed.TryGetValue(source, out var shadow))
        {
            shadow = source.CastShadow;
            _claimed.Add(source, shadow);
        }
        if (shadow == GeometryInstance3D.ShadowCastingSetting.Off)
            RenderingServer.InstanceSetVisible(source.GetInstance(), false);
        else
            source.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
    }

    void Restore(GeometryInstance3D source)
    {
        var shadow = _claimed[source];
        _claimed.Remove(source);
        if (!IsInstanceValid(source) || source.IsQueuedForDeletion()) return;
        source.CastShadow = shadow;
        RenderingServer.InstanceSetVisible(source.GetInstance(), source.IsVisibleInTree());
    }

    public override void _ExitTree()
    {
        foreach (var source in _claimed.Keys)
        {
            if (!IsInstanceValid(source) || source.IsQueuedForDeletion()) continue;
            source.CastShadow = _claimed[source];
            RenderingServer.InstanceSetVisible(source.GetInstance(), source.IsVisibleInTree());
        }
        _claimed.Clear();
        _raster.Release();
    }

    static Style? ReadStyle(GeometryInstance3D source)
    {
        if (source.MaterialOverride is not ShaderMaterial paint) return null;
        string path = paint.Shader.ResourcePath;
        if (path == "res://assets/shaders/boss_body.gdshader")
            return new Style(
                Rgb(Colour(paint, "body_color", new Color(0.8f, 0.7f, 0.6f)), Instance(source, "drained", 1f)),
                Rgb(Colour(paint, "accent_color", new Color(0.9f, 0.85f, 0.75f))),
                Rgb(Colour(paint, "ink", new Color(0.022f, 0.016f, 0.03f)), Instance(source, "flash", 0f)),
                Rgb(Colour(paint, "rim_color", new Color(0.5f, 0.32f, 0.85f)), Instance(source, "surge", 0f)),
                new Vector4(Instance(source, "shine", 0.3f), 1f, 0f, 0f), true);

        if (path == "res://assets/shaders/clam_shell.gdshader")
            return new Style(
                Rgb(Colour(paint, "color_a", new Color(0.86f, 0.81f, 0.72f)), Instance(source, "drained", 1f)),
                Rgb(Colour(paint, "color_b", new Color(0.55f, 0.49f, 0.43f))),
                Rgb(Colour(paint, "ink", new Color(0.025f, 0.02f, 0.03f)), Instance(source, "flash", 0f)),
                default, new Vector4(Number(paint, "ribs", 7f), 2f, 0f, 0f), true);

        if (path == "res://assets/shaders/reef_life_paper.gdshader" &&
            !paint.GetShaderParameter("foliage").AsBool() && paint.GetShaderParameter("paint_texture").VariantType == Variant.Type.Nil)
        {
            var colour = Colour(paint, "paint", Colors.White);
            bool unlit = paint.GetShaderParameter("unlit").AsBool();
            return new Style(Rgb(unlit ? Colors.Black : colour), new Vector4(Number(paint, "rough", 0.96f), 0f, unlit ? 0f : 0.5f, 0f),
                unlit ? Rgb(colour, 1f) : Rgb(Colour(paint, "glow", Colors.Black), Number(paint, "glow_energy", 0f)),
                default, default, true);
        }

        if (path is not ("res://assets/shaders/boss_paper_lit.gdshader" or "res://assets/shaders/boss_paper_lit_two_sided.gdshader"
            or "res://assets/shaders/paper_scenery_lit.gdshader" or "res://assets/shaders/paper_scenery_two_sided.gdshader"))
            return null;
        bool tint = paint.GetShaderParameter("vertex_colour").AsBool();
        return new Style(
            Rgb(Colour(paint, "paint", Colors.White), tint ? 1f : 0f),
            new Vector4(Number(paint, "rough", 1f), Number(paint, "metal", 0f), Number(paint, "specular", 0.5f), Number(paint, "rim", 0f)),
            Rgb(Colour(paint, "glow", Colors.Black), Number(paint, "glow_energy", 0f)),
            new Vector4(Number(paint, "rim_tint", 0f), 0f, 0f, 0f), default, path.EndsWith("_two_sided.gdshader", StringComparison.Ordinal));
    }

    static Vector4 Rgb(Color color, float a = 0f)
    {
        var linear = color.SrgbToLinear();
        return new Vector4(linear.R, linear.G, linear.B, a);
    }

    static Color Colour(ShaderMaterial paint, string name, Color fallback)
    {
        var value = paint.GetShaderParameter(SN.Of(name));
        return value.VariantType == Variant.Type.Color ? value.AsColor() : fallback;
    }

    static float Number(ShaderMaterial paint, string name, float fallback)
    {
        var value = paint.GetShaderParameter(SN.Of(name));
        return value.VariantType == Variant.Type.Nil ? fallback : value.AsSingle();
    }

    static float Instance(GeometryInstance3D source, string name, float fallback)
    {
        var value = source.GetInstanceShaderParameter(SN.Of(name));
        return value.VariantType == Variant.Type.Nil ? fallback : value.AsSingle();
    }

    static PaperOpaqueRaster.Shape[] Pack(Mesh mesh)
    {
        var shapes = new PaperOpaqueRaster.Shape[mesh.GetSurfaceCount()];
        for (int j = 0; j < shapes.Length; j++)
        {
            if (mesh is ArrayMesh array && array.SurfaceGetPrimitiveType(j) != Mesh.PrimitiveType.Triangles) return [];
            using var data = mesh.SurfaceGetArrays(j);
            var (plane, heights) = PaperActorCanvas.SurfaceCoordinates(data[(int)Mesh.ArrayType.Vertex], data[(int)Mesh.ArrayType.Custom0]);
            if (plane.Length == 0 || heights.Length != plane.Length) return [];
            var normals = data[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colors = data[(int)Mesh.ArrayType.Color].AsColorArray();
            var packed = new float[plane.Length * 9];
            var low = Vector3.One * float.PositiveInfinity;
            var high = Vector3.One * float.NegativeInfinity;
            for (int i = 0; i < plane.Length; i++)
            {
                var n = normals.Length > i ? normals[i] : Vector3.Up;
                var c = colors.Length > i ? colors[i] : Colors.White;
                int at = i * 9;
                var vertex = new Vector3(plane[i].X, heights[i], plane[i].Y);
                low = low.Min(vertex);
                high = high.Max(vertex);
                packed[at] = plane[i].X;
                packed[at + 1] = heights[i];
                packed[at + 2] = plane[i].Y;
                packed[at + 3] = n.X;
                packed[at + 4] = n.Y;
                packed[at + 5] = n.Z;
                packed[at + 6] = c.R;
                packed[at + 7] = c.G;
                packed[at + 8] = c.B;
            }
            var indices = data[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (indices.Length == 0)
            {
                indices = new int[plane.Length];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
            }
            shapes[j] = new PaperOpaqueRaster.Shape(packed, indices, new Aabb(low, high - low));
        }
        return shapes;
    }
}
