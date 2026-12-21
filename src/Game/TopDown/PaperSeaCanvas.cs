using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.TopDown;

/// <summary>Submerged paper sheets drawn back to front on a 2D canvas. Its texture carries depth
/// into the main viewport so actors, shadows and the water compositor share one depth test.</summary>
public partial class PaperSeaCanvas : Node3D
{
    // (How far over the deep the eye stands for the sheets' parallax: nearer since 0.281.0 (was 110), so a sheet 8 m down
    // lags a tenth behind her plane as the view moves.)
    const float ParallaxDistance = 70f;
    readonly Dictionary<(int X, int Z, int Band), MeshInstance2D> _cuts = new();
    readonly Dictionary<(int X, int Z, int Band), MeshInstance2D> _lips = new();
    readonly Dictionary<(int Band, int Sheet), Node2D> _layers = new();
    readonly Dictionary<(int X, int Z, int Band), List<MeshInstance2D>> _pieces = new();
    SubViewport _canvas = null!;
    /// <summary>(0.355.0) The sheets over her plane, on a canvas of their own: each covers those under it (the highest
    /// drawn last, replacing), so under a massif only its own outline shows and a lower sheet only where it sticks out.</summary>
    SubViewport _aboveCanvas = null!;
    PaperWaterCanvas? _water;
    PaperShoreline? _shoreline;
    static readonly bool CanvasTerrain = PaperWaterCanvas.Requested;
    public bool NativeTerrainActive => _shoreline is { Visible: true };
    bool _above;
    float _parallax;
    MeshInstance3D _depth = null!;
    Shader _ink = null!, _inkAbove = null!, _inkCut = null!;
    static QuadMesh? _cutQuad;
    record struct FrameState(Transform2D View, Vector2I Pixels, int Slice, float Descent,
        float ReefY, float SecretY, bool Parallax);
    FrameState? _lastFrame;

    public override void _Ready()
    {
        _canvas = new SubViewport { Disable3D = true, World2D = new World2D(), TransparentBg = true,
            UseHdr2D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        if (PaperWaterCanvas.Requested)
        {
            _water = new PaperWaterCanvas { Disable3D = true, World2D = new World2D(), TransparentBg = true,
                UseHdr2D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
            AddChild(_water);
            _water.AddChild(_canvas);
        }
        else AddChild(_canvas);
        _aboveCanvas = new SubViewport { Disable3D = true, World2D = new World2D(), TransparentBg = true,
            UseHdr2D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        _canvas.GetParent().AddChild(_aboveCanvas);
        _ink = GD.Load<Shader>("res://assets/shaders/paper_sea_layer.gdshader");
        _inkAbove = GD.Load<Shader>("res://assets/shaders/paper_sea_layer_above.gdshader");
        _inkCut = GD.Load<Shader>("res://assets/shaders/paper_sea_cut.gdshader");
        var compose = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/paper_sea_depth.gdshader") };
        compose.SetShaderParameter("sheet_depth", _canvas.GetTexture());
        _depth = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = compose,
            Visible = false, ExtraCullMargin = 16384, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Layers = 1u | CameraRig.DiveLayer };
        AddChild(_depth);
        if (CanvasTerrain) AddChild(_shoreline = new PaperShoreline());
    }

    public override void _ExitTree()
    {
        if (!_above) return;
        RenderingServer.GlobalShaderParameterSet("paper_sheets_above", false);
        RenderingServer.GlobalShaderParameterSet("paper_sheet_parallax", 0f);
        _above = false;
    }

    public void RemoveTile((int X, int Z, int Band) key)
    {
        _shoreline?.RemoveTile(key);
        if (_cuts.Remove(key, out var cut)) cut.QueueFree();
        if (_lips.Remove(key, out var lip)) lip.QueueFree();
        if (!_pieces.Remove(key, out var pieces)) return;
        _lastFrame = null;
        foreach (var piece in pieces)
        {
            var layer = piece.GetParent<Node2D>();
            layer.RemoveChild(piece);
            piece.QueueFree();
            if (layer.GetChildCount() != 0) continue;
            _layers.Remove((key.Band, layer.GetMeta("sheet").AsInt32()));
            layer.QueueFree();
        }
    }

    public void AddTile((int X, int Z, int Band) key, Vector3[] source, Color[] tags, Texture2D density)
    {
        RemoveTile(key);
        _lastFrame = null;
        _shoreline?.AddTile(key, density);
        var pieces = new List<MeshInstance2D>();
        _pieces[key] = pieces;
        var cutInk = new ShaderMaterial { Shader = _inkCut };
        cutInk.SetShaderParameter("density_field", density);
        _cutQuad ??= new QuadMesh { Size = Vector2.One * ReefField.Tile };
        var cut = new MeshInstance2D { Mesh = _cutQuad, Material = cutInk, Visible = false,
            Position = new Vector2((key.X + 0.5f) * ReefField.Tile, (key.Z + 0.5f) * ReefField.Tile) };
        _canvas.AddChild(cut);
        _cuts.Add(key, cut);
        if (CanvasTerrain)
        {
            var lip = new MeshInstance2D { Mesh = _cutQuad, Material = cutInk, Visible = false, Position = cut.Position, ZIndex = 1 };
            _canvas.AddChild(lip);
            lip.SetInstanceShaderParameter("upper_lip", true);
            _lips.Add(key, lip);
        }
        var ink = new ShaderMaterial { Shader = _ink };
        ink.SetShaderParameter("density_field", density);
        ink.SetShaderParameter("subdivisions", (float)PaperReefMask.Subdivisions);
        // (The sheets over her plane are a faint veil added over what is under them: a shader of their own.)
        var inkAbove = (ShaderMaterial)ink.Duplicate();
        inkAbove.Shader = _inkAbove;
        // PaperGeometry emits adjacent quads in sheet order and ends with the moving cap.
        int last = source.Length - 4;
        for (int first = 0; first < last;)
        {
            int end = first + 4;
            while (end < last && source[end].Y == source[first].Y) end += 4;
            int sheet = Mathf.RoundToInt(-source[first].Y * PaperReefMask.Sheets / ReefField.Band);
            if (!_layers.TryGetValue((key.Band, sheet), out var layer))
            {
                _layers[(key.Band, sheet)] = layer = new Node2D();
                layer.SetMeta("sheet", sheet);
                _canvas.AddChild(layer);
            }
            int count = end - first;
            var vertices = new Vector2[count];
            var colors = new Color[count];
            var sheets = new Vector2[count];
            var indices = new int[count / 4 * 6];
            for (int i = 0; i < count; i++)
            {
                var v = source[first + i];
                vertices[i] = new Vector2(v.X, v.Z);
                // (White: the layer's modulate alone reaches the shader, its depth and whether it is her plane's.)
                colors[i] = new Color(1f, 1f, 1f, tags[first + i].A);
                // (Its sheet rides in the UV, which reaches the shader as it is: a colour is converted to linear on the
                // way, which put a sheet's contour at another depth and dropped whole patches in squares. 0.281.0.)
                sheets[i] = new Vector2(sheet, tags[first + i].R);
            }
            for (int v = 0, k = 0; v < count; v += 4, k += 6)
            {
                indices[k] = indices[k + 3] = v;
                indices[k + 1] = v + 1;
                indices[k + 2] = indices[k + 4] = v + 2;
                indices[k + 5] = v + 3;
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Color] = colors;
            arrays[(int)Mesh.ArrayType.TexUV] = sheets;
            arrays[(int)Mesh.ArrayType.Index] = indices;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUse2DVertices);
            var piece = new MeshInstance2D { Mesh = mesh, Material = layer.GetMeta("above", false).AsBool() ? inkAbove : ink,
                Position = new Vector2(key.X * ReefField.Tile, key.Z * ReefField.Tile) };
            piece.SetMeta("ink", ink);
            piece.SetMeta("above_ink", inkAbove);
            layer.AddChild(piece);
            pieces.Add(piece);
            first = end;
        }
    }

    public float SecretY { get; set; } = -1000f;

    public void Frame(Camera3D camera, bool enabled, int slice, float descent, bool parallax)
    {
        _depth.Visible = enabled;
        float distance = enabled && parallax ? ParallaxDistance : 0f;
        if (_parallax != distance)
            RenderingServer.GlobalShaderParameterSet("paper_sheet_parallax", _parallax = distance);
        if (enabled != _above)
        {
            if (enabled)
            {
                RenderingServer.GlobalShaderParameterSet("paper_sheet_canvas", _canvas.GetTexture());
                RenderingServer.GlobalShaderParameterSet("paper_sheet_above_canvas", _aboveCanvas.GetTexture());
            }
            RenderingServer.GlobalShaderParameterSet("paper_sheets_above", _above = enabled);
        }
        if (!enabled)
        {
            _water?.Stop();
            if (_shoreline is not null) _shoreline.Visible = false;
            _canvas.RenderTargetUpdateMode = _aboveCanvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            _lastFrame = null;
            return;
        }
        var viewport = camera.GetViewport();
        var origin = GlobalPosition;
        var projection = PaperCameraFrame.From(camera, origin.Y);
        // Match the world render size so the swimming-plane cut meets the full-resolution beam and rim.
        var pixels = (Vector2I)(projection.ViewSize * Mathf.Min(1f, viewport.Scaling3DScale)).Ceil();
        if (_canvas.Size != pixels) _canvas.Size = _aboveCanvas.Size = pixels;
        if (camera.GetParent() is CameraRig rig)
        {
            rig.PresentActorSheets();
            _water?.Frame(rig, projection, pixels, _canvas.GetTexture());
        }
        var worldOrigin = new Vector2(origin.X, origin.Z);
        _shoreline?.Frame(projection, worldOrigin, slice, descent);
        var centre = projection.Eye - origin;
        var transform = projection.ToViewport(pixels, worldOrigin);
        var frame = new FrameState(transform, pixels, slice, descent, origin.Y, SecretY, parallax);
        if (_lastFrame == frame) return;
        _lastFrame = frame;
        _canvas.CanvasTransform = _aboveCanvas.CanvasTransform = transform;
        _canvas.RenderTargetUpdateMode = _aboveCanvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        float step = ReefField.Band / PaperReefMask.Sheets;
        foreach (var (key, cut) in _cuts)
        {
            float height = descent - (key.Band - slice) * ReefField.Band;
            cut.Visible = height >= 0f && height < ReefField.Band;
            if (cut.Visible) cut.SetInstanceShaderParameter("cut_height", height);
        }
        foreach (var (key, lip) in _lips)
        {
            float height = descent - (key.Band - slice) * ReefField.Band - ReefStreamer.ViewAbove;
            lip.Visible = height >= 0f && height < ReefField.Band;
            if (lip.Visible) lip.SetInstanceShaderParameter("cut_height", height);
        }
        foreach (var (key, layer) in _layers)
        {
            float under = (key.Band - slice) * ReefField.Band + key.Sheet * step - descent;
            bool above = under < -0.01f;
            layer.Visible = Mathf.Abs(under) > 0.01f && Mathf.Abs(under) <= ReefStreamer.ViewBelow;
            if (!layer.Visible) continue;
            if (layer.GetMeta("above", false).AsBool() != above)
            {
                layer.SetMeta("above", above);
                layer.GetParent().RemoveChild(layer);
                (above ? _aboveCanvas : _canvas).AddChild(layer);
                foreach (var child in layer.GetChildren())
                    if (child is MeshInstance2D piece) piece.Material = piece.GetMeta(above ? "above_ink" : "ink").As<Material>();
            }
            layer.ZIndex = above ? 2 + Mathf.FloorToInt(-under / step) : -1 - Mathf.FloorToInt(under / step);
            float scale = parallax ? ParallaxDistance / (ParallaxDistance + under) : 1f;
            layer.Scale = Vector2.One * scale;
            layer.Position = new Vector2(centre.X, centre.Z) * (1f - scale);
            layer.Modulate = new Color(1f, 1f, 1f, 0.5f + 0.5f * under / ReefStreamer.ViewBelow);
        }
    }
}
