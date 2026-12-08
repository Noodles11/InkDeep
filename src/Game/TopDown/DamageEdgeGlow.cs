using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>A localized flash where an incoming hit meets the screen edge.</summary>
public partial class DamageEdgeGlow : ColorRect
{
    const float DamageForScale = 12f;

    ShaderMaterial _material = null!;
    float _remaining;

    protected virtual string ShaderPath => "res://assets/shaders/damage_edge.gdshader";
    protected virtual float Duration => 0.4f;
    /// <summary>Its opacity by how much of its life is left (1 → 0): a hit's flash fades from full.</summary>
    protected virtual float Opacity(float life) => life * life;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        Material = _material;
        Hide();
    }

    public void Flash(Vector2 player, Vector2 towardSource, float damage)
    {
        if (damage > 0f) Glow(player, towardSource, damage / (DamageForScale + damage));
    }

    /// <summary>A glow (strength 0..1) where the line from <paramref name="player"/> (screen pixels) toward the source meets the edge.</summary>
    public void Glow(Vector2 player, Vector2 towardSource, float strength)
    {
        if (towardSource.IsZeroApprox()) return;
        var size = GetViewportRect().Size;
        var origin = (player / size).Clamp(Vector2.One * 0.01f, Vector2.One * 0.99f);
        var ray = towardSource.Normalized() / size;
        float x = ray.X > 0f ? 1f : 0f, y = ray.Y > 0f ? 1f : 0f;
        float tx = ray.X == 0f ? float.PositiveInfinity : (x - origin.X) / ray.X;
        float ty = ray.Y == 0f ? float.PositiveInfinity : (y - origin.Y) / ray.Y;
        bool side = tx < ty;
        var anchor = origin + ray * Mathf.Min(tx, ty);
        if (side) anchor.X = x;
        else anchor.Y = y;

        _material.SetShaderParameter(SN.Of("anchor"), anchor);
        _material.SetShaderParameter(SN.Of("side_edge"), side);
        _material.SetShaderParameter(SN.Of("strength"), Mathf.Clamp(strength, 0f, 1f));
        _material.SetShaderParameter(SN.Of("opacity"), Opacity(1f));
        _remaining = Duration;
        Show();
    }

    public void Stop()
    {
        _remaining = 0f;
        Hide();
    }

    public void Step(float dt)
    {
        if (_remaining <= 0f) return;
        _remaining = Mathf.Max(0f, _remaining - dt);
        if (_remaining == 0f) Hide();
        else _material.SetShaderParameter(SN.Of("opacity"), Opacity(_remaining / Duration));
    }
}

