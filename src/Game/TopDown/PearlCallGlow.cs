using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A pearl calling her (0.194.0, in place of the water's ripple): a warm, bright light at the screen's edge on the side
/// it lies, swelling and fading once a call, stronger the nearer it is.
/// </summary>
public partial class PearlCallGlow : DamageEdgeGlow
{
    protected override string ShaderPath => "res://assets/shaders/pearl_call_edge.gdshader";
    protected override float Duration => 1.1f;
    protected override float Opacity(float life)
    {
        float s = Mathf.Sin(Mathf.Pi * (1f - life));
        return s * s;
    }
}
