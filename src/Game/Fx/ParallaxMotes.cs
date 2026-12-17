using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// Tiny motes on layers over her plane (0.304.0, water_motes.gdshader): the flat view has no parallax of its own, so
/// each layer is slid faster than the reef the nearer the eye it stands, and her movement reads. Over the 3D picture,
/// under the frame pass (Fisheye's layer -1). Cosmetic only.
/// </summary>
public partial class ParallaxMotes : CanvasLayer
{
    ShaderMaterial _material = null!;
    float _time;

    public override void _Ready()
    {
        Layer = -2;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/water_motes.gdshader") };
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = _material };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(rect);
    }

    /// <summary>The view this frame: where its middle and its pixels fall on her plane (height <paramref name="planeY"/>).</summary>
    public void Track(Camera3D camera, float planeY, float dt)
    {
        _time += dt;
        var middle = GetViewport().GetVisibleRect().Size * 0.5f;
        if (OnPlane(camera, middle, planeY) is not { } c || OnPlane(camera, middle + Vector2.Right, planeY) is not { } r
            || OnPlane(camera, middle + Vector2.Down, planeY) is not { } d) return;
        _material.SetShaderParameter(SN.Of("centre"), new Vector2(c.X, c.Z));
        _material.SetShaderParameter(SN.Of("right_m"), new Vector2(r.X - c.X, r.Z - c.Z));
        _material.SetShaderParameter(SN.Of("down_m"), new Vector2(d.X - c.X, d.Z - c.Z));
        _material.SetShaderParameter(SN.Of("drift_time"), _time);
    }

    static Vector3? OnPlane(Camera3D camera, Vector2 at, float y)
    {
        var from = camera.ProjectRayOrigin(at);
        var way = camera.ProjectRayNormal(at);
        if (Mathf.Abs(way.Y) < 1e-4f) return null;
        float t = (y - from.Y) / way.Y;
        return t < 0f ? null : from + way * t;
    }
}
