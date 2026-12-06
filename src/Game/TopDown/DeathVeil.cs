using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The screen fades to black behind a centred silhouette of Clementine, then the silhouette dissolves.
/// A second camera sees only her body on <see cref="Layer"/>.
/// </summary>
public partial class DeathVeil : Control
{
    /// <summary>The render layer only her body is on while she dies.</summary>
    const int Layer = 20;
    const float BlackSeconds = 1.1f, DissolveAt = 2.1f, DissolveSeconds = 1.8f;

    ColorRect _black = null!;
    SubViewport _view = null!;
    Camera3D _eye = null!;
    TextureRect _shape = null!;
    ShaderMaterial _material = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        _black = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
        _black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_black);
        _view = new SubViewport { TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        _eye = new Camera3D
        {
            CullMask = 1u << (Layer - 1),
            // (Its own clear background, not the sea's: only her body leaves any alpha.)
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor },
        };
        _view.AddChild(_eye);
        AddChild(_view);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/death_silhouette.gdshader") };
        _shape = new TextureRect
        {
            Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, Material = _material, MouseFilter = MouseFilterEnum.Ignore,
        };
        _shape.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_shape);
    }

    /// <summary>She dies: her body goes on its own layer, the black and her shape start coming in.</summary>
    public void Begin(Node her)
    {
        OnLayer(her);
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _shape.Visible = true;
        _black.Color = Colors.Transparent;
        _material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("shown"), 0f);
        Modulate = Colors.White;
        Visible = true;
    }

    /// <summary>Her shape is gone (a new reef is being made under the black); the black stays until <see cref="End"/>.</summary>
    public void Gone()
    {
        _shape.Visible = false;
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    public void End()
    {
        Gone();
        Visible = false;
    }

    /// <summary>Updates the silhouette after the main camera moves. Returns true once the silhouette is gone.</summary>
    public bool Step(float time, Camera3D main, Vector3 her)
    {
        float k = Ease(time / BlackSeconds);
        _black.Color = new Color(0f, 0f, 0f, k);
        if (time >= DissolveAt + DissolveSeconds)
        {
            Gone();
            return true;
        }

        var viewport = main.GetViewport().GetVisibleRect();
        var size = (Vector2I)viewport.Size;
        if (_view.Size != size) _view.Size = size;
        _eye.GlobalTransform = main.GlobalTransform;
        float depth = (main.GlobalPosition - her).Dot(main.GlobalBasis.Z);
        _eye.GlobalPosition += her - main.ProjectPosition(viewport.GetCenter(), depth);
        _eye.Projection = main.Projection;
        _eye.KeepAspect = main.KeepAspect;
        _eye.Fov = main.Fov;
        _eye.Size = main.Size;
        _eye.Near = main.Near;
        _eye.Far = main.Far;
        _eye.HOffset = main.HOffset;
        _eye.VOffset = main.VOffset;
        _material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("shown"), k);
        _material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("dissolve"), Ease((time - DissolveAt) / DissolveSeconds));
        return false;
    }

    static void OnLayer(Node node)
    {
        if (node is GeometryInstance3D g) g.SetLayerMaskValue(Layer, true);
        foreach (var child in node.GetChildren()) OnLayer(child);
    }

    static float Ease(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
