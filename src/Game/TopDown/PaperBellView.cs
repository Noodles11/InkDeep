using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Rasterizes the animated bell on a small HDR 2D canvas. Its sprite enters the world at the
/// original draw priority, before bloom and the watercolour frame. The light still comes from BellView.</summary>
public partial class PaperBellView : Node3D
{
    const float Span = 1.65f;
    static ArrayMesh? _surface;
    static readonly QuadMesh SpriteMesh = new() { Size = Vector2.One * Span };
    SubViewport _canvas = null!;
    MeshInstance3D _sprite = null!;
    /// <summary>(0.385.0) Her outline when something covers her (BellView.Covered): the sprite's silhouette edge, over the kelp.</summary>
    MeshInstance3D _outline = null!;
    readonly ShaderMaterial _outlineInk = new() { Shader = GD.Load<Shader>("res://assets/shaders/paper_bell_outline.gdshader") };
    public float Outline { get; set; }

    public MeshInstance3D Source { get; set; } = null!;
    internal bool AllowProjectedView { get; init; }
    public ShaderMaterial Ink { get; } = new() { Shader = GD.Load<Shader>("res://assets/shaders/paper_bell.gdshader") };
    public bool Enabled { get; set; } = true;

    public override void _Ready()
    {
        ProcessPriority = 51;
        _canvas = new SubViewport { Size = new Vector2I(128, 128), World2D = new World2D(), Disable3D = true,
            UseHdr2D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        if (_surface is null)
        {
            // At gameplay size the silhouette covers only a few dozen pixels. Keep the shading procedural.
            using var guide = BellView.BakeBell(16, 64);
            _surface = Flatten(guide);
        }
        _canvas.AddChild(new MeshInstance2D { Mesh = _surface, Material = Ink });
        AddChild(_canvas);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/paper_actor_sprite.gdshader"),
            RenderPriority = 2 };
        material.SetShaderParameter("sprite", _canvas.GetTexture());
        _sprite = new MeshInstance3D { Mesh = SpriteMesh, MaterialOverride = material, TopLevel = true, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_sprite);
        PaperActorCanvas.Track(_sprite);
        _outlineInk.SetShaderParameter("sprite", _canvas.GetTexture());
        _outline = new MeshInstance3D { Mesh = SpriteMesh, MaterialOverride = _outlineInk, TopLevel = true, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_outline);
        PaperActorCanvas.Track(_outline);
    }

    public override void _Process(double delta)
    {
        var camera = GetViewport().GetCamera3D();
        bool use = Enabled && IsVisibleInTree() && camera is not null &&
            (AllowProjectedView || PaperCameraFrame.Supports(camera));
        Source.Visible = !use;
        _sprite.Visible = use;
        _outline.Visible = use && Outline > 0.001f;
        _canvas.RenderTargetUpdateMode = use ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (!use || camera is null) return;

        Transform3D subject = Source.GlobalTransform;
        Basis eye = camera.GlobalBasis.Orthonormalized();
        float scale = Mathf.Max(0.001f, subject.Basis.X.Length());
        Basis at = eye.Inverse() * subject.Basis;
        Vector3 ToCanvas(Vector3 v) => new Vector3(v.X, -v.Y, v.Z) / scale;
        Ink.SetShaderParameter("pose", new Basis(ToCanvas(at.X), ToCanvas(at.Y), ToCanvas(at.Z)));
        Ink.SetShaderParameter("span", Span);
        float distance = eye.Z.Dot(camera.GlobalPosition - subject.Origin);
        float viewHeight = CameraRig.ViewHeight(camera, distance);
        float px = Span * scale * GetViewport().GetVisibleRect().Size.Y / Mathf.Max(viewHeight, 0.001f);
        int size = px <= 64f ? 64 : px <= 128f ? 128 : 256;
        if (_canvas.Size.X != size) _canvas.Size = new Vector2I(size, size);
        Ink.SetShaderParameter("sprite_size", Vector2.One * size);
        _sprite.GlobalTransform = new Transform3D(eye.Scaled(Vector3.One * scale), subject.Origin);
        _sprite.Layers = Source.Layers;
        if (!_outline.Visible) return;
        _outline.GlobalTransform = _sprite.GlobalTransform;
        _outline.Layers = Source.Layers;
        _outlineInk.SetShaderParameter("shown", Outline);
    }

    public void RestoreSource()
    {
        Enabled = false;
        Source.Visible = true;
        _sprite.Visible = _outline.Visible = false;
    }

    internal static ArrayMesh Flatten(Mesh source)
    {
        using var original = source.SurfaceGetArrays(0);
        var positions = original[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = original[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var plan = original[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        var vertices = new Vector2[positions.Length];
        // Canvas custom channels are numerical data. Canvas COLOR would colour-convert the geometry attributes.
        var shape = new float[positions.Length * 3];
        var facing = new float[positions.Length * 3];
        for (int i = 0; i < positions.Length; i++)
        {
            vertices[i] = new Vector2(positions[i].X, positions[i].Z);
            shape[i * 3] = positions[i].Y;
            shape[i * 3 + 1] = plan[i].X;
            shape[i * 3 + 2] = plan[i].Y;
            facing[i * 3] = normals[i].X;
            facing[i * 3 + 1] = normals[i].Y;
            facing[i * 3 + 2] = normals[i].Z;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.TexUV] = original[(int)Mesh.ArrayType.TexUV];
        arrays[(int)Mesh.ArrayType.Custom0] = shape;
        arrays[(int)Mesh.ArrayType.Custom1] = facing;
        arrays[(int)Mesh.ArrayType.Index] = original[(int)Mesh.ArrayType.Index];
        var mesh = new ArrayMesh();
        const ulong rgbFloat = (ulong)Mesh.ArrayCustomFormat.RgbFloat;
        var flags = Mesh.ArrayFormat.FlagUse2DVertices | (Mesh.ArrayFormat)((rgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift) | (rgbFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags);
        // The shader expands the metre-size source to a pixel rectangle in the viewport.
        mesh.CustomAabb = new Aabb(Vector3.Zero, new Vector3(256f, 256f, 1f));
        return mesh;
    }
}
