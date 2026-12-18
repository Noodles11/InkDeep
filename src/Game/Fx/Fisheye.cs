using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// The frame pass over the finished picture, under the HUD (passage_frame.gdshader): radial focus, the sheets over her
/// plane, her bubble of light and the ink flood under a menu. Undistorted: Source and Shown pass screen points through.
/// </summary>
public partial class Fisheye : CanvasLayer
{
    ShaderMaterial? _material;

    public override void _Ready()
    {
        Layer = -1;
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        rect.Material = _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/passage_frame.gdshader") };
        AddChild(rect);
    }

    /// <summary>The ink overlay's flood under a menu (0 none → 1 the whole picture blurred and darkened; passage_frame).</summary>
    public void SetOverlay(float amount)
    {
        _material?.SetShaderParameter(SN.Of("overlay"), amount);
    }

    public void TrackFocus(Camera3D camera, Vector3 point)
    {
        if (_material is null) return;
        var size = GetViewport().GetVisibleRect().Size;
        size = new Vector2(Mathf.Max(size.X, 1f), Mathf.Max(size.Y, 1f));
        var screen = camera.UnprojectPosition(point) / size;
        var center = screen.Clamp(new Vector2(0.29f, 0.30f), new Vector2(0.71f, 0.70f));
        _material.SetShaderParameter(SN.Of("focus_center"), center);
        // (0.350.0) Her bubble of light round her (passage_frame): where she is, and a metre across in screen heights.
        _material.SetShaderParameter(SN.Of("her_at"), screen);
        var side = camera.UnprojectPosition(point + camera.GlobalBasis.X) / size;
        _material.SetShaderParameter(SN.Of("metre"), ((side - screen) * size).Length() / size.Y);
    }

    /// <summary>The screen point shown at this one (the frame is undistorted).</summary>
    public static Vector2 Source(Vector2 shown, Vector2 size) => shown;

    /// <summary>Where a screen point is shown (the frame is undistorted).</summary>
    public static Vector2 Shown(Vector2 source, Vector2 size) => source;
}
