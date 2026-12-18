using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Rasterizes an enclosed reef surface on a 2D canvas. A receiver applies the
/// scene's lighting and depth at the height sampled from that canvas, while the original mesh casts shadows.</summary>
partial class PaperLevelSheet : Node3D
{
    public enum SurfaceKind { Floor, Roof, Cap, Wall, Cover }

    internal static readonly bool Requested = PaperWaterCanvas.Requested;
    static readonly bool Profile = Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-perf") >= 0;

    static readonly Mesh.ArrayFormat SurfaceFormat = Mesh.ArrayFormat.FlagUse2DVertices |
        (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
    static readonly StringName Height = new("ground_height");
    static readonly StringName GroundZero = new("ground_zero");
    static readonly StringName GroundRight = new("ground_right");
    static readonly StringName GroundDown = new("ground_down");
    static readonly StringName SheetRect = new("sheet_rect");
    static readonly StringName SampleOrigin = new("sheet_sample_origin");
    static readonly StringName SampleX = new("sheet_sample_x");
    static readonly StringName SampleY = new("sheet_sample_y");
    static readonly StringName Fade = new("fade");
    static readonly StringName Sink = new("sink");
    static readonly StringName CoverCenter = new("cover_center");
    static readonly StringName Drop = new("drop");

    readonly SubViewport _canvas = new()
    {
        Disable3D = true, World2D = new World2D(), TransparentBg = true, UseHdr2D = true,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
    };
    readonly MeshInstance3D _receiver;
    readonly (MeshInstance3D Instance, Mesh Mesh, GeometryInstance3D.ShadowCastingSetting Shadow)[] _sources;
    readonly Vector2 _localHeight;
    readonly Rect2 _bounds;
    readonly SurfaceKind _kind;
    readonly ShaderMaterial? _sourcePaint;
    readonly ShaderMaterial _heightPaint;
    Transform2D? _lastView;
    Transform2D _rasterView;
    Rect2 _rasterPixels;
    Rect2 _lastRect;
    Vector2 _lastSize;
    float? _lastY;
    float _lastFade = 1f;
    float _lastSink;
    bool _lastPortal;
    bool _native;
    bool _reported;
    public Vector4 Portal { get; set; }
    public ShaderMaterial Material { get; }

    public PaperLevelSheet(IReadOnlyList<LevelShape.Surface> surfaces, IReadOnlyList<MeshInstance3D> sources,
        SurfaceKind kind, ShaderMaterial? sourcePaint = null, Vector2[]? coverUv = null)
    {
        _kind = kind;
        _sourcePaint = sourcePaint;
        _sources = new (MeshInstance3D, Mesh, GeometryInstance3D.ShadowCastingSetting)[sources.Count];
        for (int i = 0; i < sources.Count; i++)
            _sources[i] = (sources[i], sources[i].Mesh, sources[i].CastShadow);
        ProcessPriority = 55;
        AddChild(_canvas);
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        var min = Vector2.One * float.PositiveInfinity;
        var max = Vector2.One * float.NegativeInfinity;
        void Include(Vector3 vertex)
        {
            low = Mathf.Min(low, vertex.Y);
            high = Mathf.Max(high, vertex.Y);
            var xz = new Vector2(vertex.X, vertex.Z);
            min = min.Min(xz);
            max = max.Max(xz);
        }
        foreach (var surface in surfaces)
        {
            if (kind is SurfaceKind.Wall or SurfaceKind.Roof)
            {
                // The generator leaves its full grid in the arrays, even where it emitted no triangles.
                foreach (int i in surface.Indices) Include(surface.Vertices[i]);
            }
            else foreach (var vertex in surface.Vertices) Include(vertex);
        }
        bool cover = kind == SurfaceKind.Cover;
        var shaderPath = cover ? "paper_cover_height" : "paper_enclosed_ground";
        _heightPaint = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{shaderPath}.gdshader") };
        if (cover && sourcePaint is not null)
        {
            var centre = sourcePaint.GetShaderParameter(CoverCenter).AsVector2();
            float radius = (max - centre).Abs().Max((min - centre).Abs()).Length();
            min = centre - Vector2.One * radius;
            max = centre + Vector2.One * radius;
            var drop = sourcePaint.GetShaderParameter(Drop);
            low -= drop.AsSingle() + 1.4f;
            _heightPaint.SetShaderParameter(CoverCenter, centre);
            _heightPaint.SetShaderParameter(Drop, drop);
        }
        _bounds = new Rect2(min, max - min);
        // A cleared canvas pixel has alpha zero. The height range leaves room for that coverage value.
        _localHeight = new Vector2(low - 1f, high - low + 2f);
        _heightPaint.SetShaderParameter(Height, _localHeight);
        foreach (var surface in surfaces)
            _canvas.AddChild(new MeshInstance2D { Mesh = MakeSheet(surface, kind == SurfaceKind.Cap, coverUv), Material = _heightPaint });

        string shader = kind switch
        {
            SurfaceKind.Roof => "paper_roof_receiver",
            SurfaceKind.Cap => "paper_cap_receiver",
            SurfaceKind.Cover => "paper_cover_receiver",
            _ => "paper_enclosed_ground_receiver"
        };
        Material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{shader}.gdshader") };
        _receiver = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) }, MaterialOverride = Material, Visible = false,
            ExtraCullMargin = 16384, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_receiver);
    }

    public override void _Ready()
    {
        Material.SetShaderParameter("ground_surface", _canvas.GetTexture());
        if (_kind == SurfaceKind.Cover) VisibilityChanged += Sync;
        if (_kind != SurfaceKind.Wall) return;
        // Tweened seals move after node processing. Refresh the receiver with the movement of its shadow caster.
        SetNotifyTransform(true);
        VisibilityChanged += Sync;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTransformChanged && _kind == SurfaceKind.Wall && IsNodeReady()) Sync();
    }

    static ArrayMesh MakeSheet(LevelShape.Surface surface, bool cap, Vector2[]? uv)
    {
        int count = surface.Vertices.Length;
        var vertices = new Vector2[count];
        var shape = new float[count * 4];
        for (int i = 0; i < count; i++)
        {
            var vertex = surface.Vertices[i];
            var normal = surface.Normals[i];
            vertices[i] = new Vector2(vertex.X, vertex.Z);
            shape[i * 4] = vertex.Y;
            shape[i * 4 + 1] = cap ? Mathf.Round(surface.Colors[i].R * 255f) / 255f : normal.X;
            shape[i * 4 + 2] = normal.Y;
            shape[i * 4 + 3] = normal.Z;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Custom0] = shape;
        arrays[(int)Mesh.ArrayType.Index] = surface.Indices;
        if (uv is not null) arrays[(int)Mesh.ArrayType.TexUV] = uv;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: SurfaceFormat);
        return mesh;
    }

    public override void _Process(double delta) => Sync();

    void Sync()
    {
        var viewport = GetViewport();
        var camera = viewport.GetCamera3D();
        if (!IsVisibleInTree() || camera is null || !PaperCameraFrame.Supports(camera))
        {
            ShowReceiver(false);
            return;
        }
        if (_kind == SurfaceKind.Roof && _sourcePaint is not null)
        {
            var fade = _sourcePaint.GetShaderParameter(Fade);
            float alpha = fade.VariantType == Variant.Type.Nil ? 1f : fade.AsSingle();
            if (_lastFade != alpha)
            {
                _lastFade = alpha;
                Material.SetShaderParameter(Fade, alpha);
            }
            if (alpha <= 0f || !_sources[0].Instance.Visible)
            {
                ShowReceiver(false, native: true);
                return;
            }
        }
        var frame = PaperCameraFrame.From(camera, GlobalPosition.Y);
        var screenSize = (frame.ViewSize * Mathf.Min(1f, viewport.Scaling3DScale)).Ceil();
        var origin = new Vector2(GlobalPosition.X, GlobalPosition.Z);
        var canvasView = frame.ToViewport(screenSize, origin);
        var area = new Rect2(Vector2.Zero, screenSize).Intersection(ProjectBounds(canvasView, _bounds));
        if (Portal.W >= 1.5f)
        {
            // The portal's ordered dither extends three metres past the iris radius.
            float radius = Mathf.Max(0f, Portal.Z + 3f);
            var centre = new Vector2(Portal.X, Portal.Y) - origin;
            var bounds = new Rect2(centre - Vector2.One * radius, Vector2.One * (radius * 2f));
            area = area.Intersection(ProjectBounds(canvasView, bounds));
        }
        if (area.Size.X < 2 || area.Size.Y < 2)
        {
            ShowReceiver(false, native: true);
            return;
        }
        var localView = canvasView with { Origin = canvasView.Origin - area.Position };
        bool portal = Portal.W >= 0.5f;
        if (_lastView != localView || _lastRect != area || _lastSize != frame.ViewSize || _lastY != GlobalPosition.Y || _lastPortal != portal)
        {
            _lastView = localView;
            _lastRect = area;
            _lastSize = frame.ViewSize;
            _lastY = GlobalPosition.Y;
            _lastPortal = portal;
            var sample = RasterFromScreen(canvasView, area, portal);
            Material.SetShaderParameter(SampleOrigin, sample.Origin / _rasterPixels.Size);
            Material.SetShaderParameter(SampleX, sample.X * screenSize.X / _rasterPixels.Size);
            Material.SetShaderParameter(SampleY, sample.Y * screenSize.Y / _rasterPixels.Size);

            var world = frame.ScreenFromWorld.AffineInverse();
            Material.SetShaderParameter(GroundZero, world.Origin);
            Material.SetShaderParameter(GroundRight, world.X * frame.ViewSize.X);
            Material.SetShaderParameter(GroundDown, world.Y * frame.ViewSize.Y);
            Material.SetShaderParameter(Height, new Vector2(GlobalPosition.Y + _localHeight.X, _localHeight.Y));
            Material.SetShaderParameter(SheetRect, new Vector4(area.Position.X / screenSize.X, area.Position.Y / screenSize.Y,
                area.End.X / screenSize.X, area.End.Y / screenSize.Y));
        }
        if (_kind == SurfaceKind.Cover && _sourcePaint is not null)
        {
            float sink = _sourcePaint.GetShaderParameter(Sink).AsSingle();
            if (_lastSink != sink)
            {
                _lastSink = sink;
                _heightPaint.SetShaderParameter(Sink, sink);
                _canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            }
        }
        ShowReceiver(true, native: true);
        if (Profile && !_reported)
        {
            _reported = true;
            GD.Print($"Paper {_kind}: {_sources.Length} chunks, {area.Size.X:0}x{area.Size.Y:0} target");
        }
    }

    static Rect2 ProjectBounds(Transform2D canvasView, Rect2 bounds)
    {
        var a = canvasView * bounds.Position;
        var b = canvasView * bounds.End;
        var c = canvasView * new Vector2(bounds.Position.X, bounds.End.Y);
        var d = canvasView * new Vector2(bounds.End.X, bounds.Position.Y);
        var min = a.Min(b).Min(c).Min(d).Floor() - Vector2.One;
        var max = a.Max(b).Max(c).Max(d).Ceil() + Vector2.One;
        return new Rect2(min, max - min);
    }

    Transform2D RasterFromScreen(Transform2D canvasView, Rect2 area, bool portal)
    {
        var rasterFromScreen = _rasterView * canvasView.AffineInverse();
        bool sameScale = rasterFromScreen.X.DistanceSquaredTo(Vector2.Right) < 1e-8f &&
            rasterFromScreen.Y.DistanceSquaredTo(Vector2.Down) < 1e-8f;
        // During the iris zoom, keep a raster while its sampling density stays close to the screen's.
        bool scaledIris = portal && rasterFromScreen.X.DistanceSquaredTo(Vector2.Right) < 0.0225f &&
            rasterFromScreen.Y.DistanceSquaredTo(Vector2.Down) < 0.0225f;
        if ((sameScale || scaledIris) && _rasterPixels.Encloses(ProjectBounds(rasterFromScreen, area))) return rasterFromScreen;
        // Keep a small margin around the visible area so panning samples the same raster for several frames.
        var sample = area.Grow(48f);
        _rasterPixels = new Rect2(Vector2.Zero, sample.Size);
        _rasterView = canvasView with { Origin = canvasView.Origin - sample.Position };
        var pixels = (Vector2I)sample.Size;
        if (_canvas.Size != pixels) _canvas.Size = pixels;
        _canvas.CanvasTransform = _rasterView;
        _canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        return new Transform2D(Vector2.Right, Vector2.Down, -sample.Position);
    }

    void ShowReceiver(bool visible, bool native = false)
    {
        if (_receiver.Visible != visible) _receiver.Visible = visible;
        if (_native == native) return;
        _native = native;
        foreach (var (instance, mesh, shadow) in _sources)
        {
            if (shadow == GeometryInstance3D.ShadowCastingSetting.Off) instance.Mesh = native ? null : mesh;
            else instance.CastShadow = native ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : shadow;
        }
    }
}
