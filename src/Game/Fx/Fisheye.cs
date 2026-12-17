using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// A slight fisheye over the view (fisheye.gdshader): the finished 3D picture bends toward the screen's edges, the
/// corners staying the corners, drawn under the HUD. What is shown at a screen point lies, undistorted, at Source of it
/// (aiming with the mouse goes through it); a world point projected to the screen is shown at Shown of it (the HUD's
/// markers over the world go through that). Lantern Passage uses a separate, undistorted frame pass.
/// </summary>
public partial class Fisheye : CanvasLayer
{
    const float Strength = 0.08f;
    /// <summary>The ink look's paper grain over the whole picture (docs/proposals/CROSSOVER.md §12).</summary>
    public const float InkGrain = 0.07f;

    ShaderMaterial? _material;

    /// <summary>The paper's grain over the picture: the ink look's, or none.</summary>
    public void SetGrain(bool on)
    {
        if (!VisualStudy.Active) _material?.SetShaderParameter(SN.Of("grain"), on ? InkGrain : 0f);
    }

    public override void _Ready()
    {
        Layer = -1;
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        string shader = VisualStudy.Active ? "res://assets/shaders/passage_frame.gdshader" : "res://assets/shaders/fisheye.gdshader";
        var material = _material = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        if (!VisualStudy.Active)
        {
            material.SetShaderParameter(SN.Of("strength"), Strength);
            material.SetShaderParameter(SN.Of("paper_ink"), new Vector3(0.31f, 0.35f, 0.53f));
        }
        rect.Material = material;
        AddChild(rect);
        // Verification: --dbg-nofisheye shows the view straight (the pointer's sums still assume it; for comparing only).
        if (!VisualStudy.Active && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-nofisheye") >= 0) Visible = false;
    }

    /// <summary>The ink overlay's flood under a menu (0 none → 1 the whole picture blurred and darkened; passage_frame).</summary>
    public void SetOverlay(float amount)
    {
        if (VisualStudy.Active) _material?.SetShaderParameter(SN.Of("overlay"), amount);
    }

    public void TrackFocus(Camera3D camera, Vector3 point)
    {
        if (!VisualStudy.Active || _material is null) return;
        var size = GetViewport().GetVisibleRect().Size;
        size = new Vector2(Mathf.Max(size.X, 1f), Mathf.Max(size.Y, 1f));
        var screen = camera.UnprojectPosition(point) / size;
        var center = screen.Clamp(new Vector2(0.29f, 0.30f), new Vector2(0.71f, 0.70f));
        _material.SetShaderParameter(SN.Of("focus_center"), center);
    }

    /// <summary>The undistorted screen point shown at this one (the shader's sums).</summary>
    public static Vector2 Source(Vector2 shown, Vector2 size)
    {
        if (VisualStudy.Active) return shown;
        var a = new Vector2(size.X / size.Y, 1f);
        var r = (shown / size - new Vector2(0.5f, 0.5f)) * a;
        float rmax2 = (a * 0.5f).LengthSquared(), r2 = r.LengthSquared();
        var src = r * (1f + Strength * r2 * r2) / (1f + Strength * rmax2 * rmax2);
        return (src / a + new Vector2(0.5f, 0.5f)) * size;
    }

    /// <summary>Where an undistorted screen point is shown (Source undone, by a few steps of it).</summary>
    public static Vector2 Shown(Vector2 source, Vector2 size)
    {
        if (VisualStudy.Active) return source;
        var a = new Vector2(size.X / size.Y, 1f);
        var s = (source / size - new Vector2(0.5f, 0.5f)) * a;
        float rmax2 = (a * 0.5f).LengthSquared(), norm = 1f + Strength * rmax2 * rmax2;
        var r = s;
        for (int i = 0; i < 6; i++)
        {
            float r2 = r.LengthSquared();
            r = s * norm / (1f + Strength * r2 * r2);
        }
        return (r / a + new Vector2(0.5f, 0.5f)) * size;
    }
}
