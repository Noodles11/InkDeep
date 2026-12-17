using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;


public partial class BlightView
{
    /// <summary>How long a flash takes to fade, and the least time between two on one creature (a beam held on it blinks).</summary>
    const float FlashTime = 0.2f, FlashEvery = 0.3f;

    readonly Dictionary<Node3D, (float Flash, float Cool)> _flashes = new();
    ShaderMaterial? _flashMat;

    /// <summary>Her light struck a creature at <paramref name="at"/>: it is tinted red for a beat (0.334.0).</summary>
    public void Flash(PlaneWorld world, System.Numerics.Vector2 at)
    {
        if (MobNodeAt(world, at) is not { } node) return;
        if (_flashes.TryGetValue(node, out var was) && was.Cool > 0f) return;
        _flashes[node] = (1f, FlashEvery);
    }

    /// <summary>
    /// A shot of hers landed at <paramref name="at"/>, flying along <paramref name="dir"/> (0.242.0): a murkling there
    /// flashes even unseen (her light touched it: its shell shows for the flash, Glimpse) and recoils from the shot
    /// (Squash); any other creature seen there flashes.
    /// </summary>
    public void Hit(PlaneWorld world, System.Numerics.Vector2 at, System.Numerics.Vector2 dir)
    {
        int best = -1;
        float near = 0.5f * 0.5f; // (a murkling's hit is reported where it is)
        for (int i = 0; i < _murks.Count && i < world.Murklings.Count; i++)
        {
            var m = world.Murklings[i];
            float d = System.Numerics.Vector2.DistanceSquared(m.Position, at);
            if (m.Present && !m.Budding && d < near) (near, best) = (d, i);
        }
        if (best < 0)
        {
            Flash(world, at);
            return;
        }
        var look = _rubyLooks.GetOrCreateValue(world.Murklings[best]);
        look.Glimpse = FlashTime;
        look.Squash = 1f;
        if (dir.LengthSquared() > 1e-6f)
        {
            look.SquashDir = new Vector3(dir.X, 0f, dir.Y).Normalized();
            // (0.310.0) Its core knocked on from where it is, along this shot's way (BlightView.Eye).
            look.KickFrom = look.KickT < 0f ? look.Gaze : look.Kick;
            look.KickDir = look.SquashDir;
            look.KickT = 0f;
            look.KickBack = false;
        }
        var node = _murks[best];
        if (!_flashes.TryGetValue(node, out var was) || was.Cool <= 0f) _flashes[node] = (1f, FlashEvery);
    }

    Node3D? MobNodeAt(PlaneWorld world, System.Numerics.Vector2 at)
    {
        Node3D? best = null;
        float near = 1.5f * 1.5f;
        void Try(Node3D? n)
        {
            if (n is null || !IsInstanceValid(n) || !n.Visible) return;
            var p = n.GlobalPosition;
            float d = new System.Numerics.Vector2(p.X - at.X, p.Z - at.Y).LengthSquared();
            if (d < near) (near, best) = (d, n);
        }
        for (int i = 0; i < _murks.Count && i < world.Murklings.Count; i++)
            if (RubyVisible(world.Murklings[i])) Try(_murks[i]);
        foreach (var v in _wardens.Values) Try(v.Node);
        foreach (var v in _flounders.Values) Try(v.Node);
        foreach (var v in _jaws.Values) Try(v.Node);
        foreach (var v in _tubes.Values) Try(v.Node);
        foreach (var r in _roots) Try(r.Node);
        return best;
    }

    void StepFlashes(float dt)
    {
        if (_flashes.Count == 0) return;
        _flashMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/hit_flash.gdshader"), RenderPriority = 2 };
        foreach (var node in new List<Node3D>(_flashes.Keys))
        {
            var (flash, cool) = _flashes[node];
            if (!IsInstanceValid(node))
            {
                _flashes.Remove(node);
                continue;
            }
            flash = Mathf.Max(0f, flash - dt / FlashTime);
            cool -= dt;
            LayFlash(node, flash);
            if (flash <= 0f && cool <= 0f) _flashes.Remove(node);
            else _flashes[node] = (flash, cool);
        }
    }

    /// <summary>The flash laid over every mesh of a creature (none at 0).</summary>
    void LayFlash(Node node, float flash)
    {
        // The ruby shader applies the flash to the shell while preserving its animated shape.
        if (node is GeometryInstance3D { MaterialOverride: { } material } rg &&
            (material == _rubyMurkling || material == _paperMurkling))
        {
            rg.MaterialOverlay = null;
            rg.SetInstanceShaderParameter("hit", flash);
        }
        else if (node is GeometryInstance3D g)
        {
            g.MaterialOverlay = flash > 0f ? _flashMat : null;
            if (flash > 0f) g.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("hit_flash"), flash);
        }
        foreach (var child in node.GetChildren()) LayFlash(child, flash);
    }
}
