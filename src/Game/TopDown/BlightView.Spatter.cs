using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A murkling's death and a creature's hit, as seen. Freed, a murkling bursts into dots of its ink, flung out over
/// SpatterReach times its radius; they lie there, black and glossy, till her light (her glow or her beam) falls on them,
/// and then each burns away into magic particles. Struck, a creature flashes: the whole of it filled for a beat with her
/// light's colour, flat (hit_flash.gdshader, laid over its own material).
/// </summary>
public partial class BlightView
{
    /// <summary>The burst: dots for a murkling of the common size (more for a bigger one), how far out (× its radius), how long they take to land, and how soon after her light may burn them.</summary>
    const int SpatterDots = 26, SpatterMost = 900;
    const float SpatterReach = 1.5f, SpatterSettle = 0.3f, SpatterBurnAfter = 0.3f;
    /// <summary>How much of her light burns a dot away (LightQuery brightness).</summary>
    const float SpatterLit = 0.05f;

    sealed class InkFleck
    {
        public Vector3 From, To;
        public float Age, Size;
    }

    readonly List<InkFleck> _flecks = new();
    MultiMeshInstance3D? _fleckView;

    /// <summary>A murkling freed at <paramref name="at"/> (its radius): its ink bursts out in dots.</summary>
    void Spatter(Vector3 at, float radius)
    {
        int n = Mathf.RoundToInt(SpatterDots * Mathf.Clamp(radius / BlightTuning.MurkRadius, 1f, 4f));
        for (int k = 0; k < n; k++)
        {
            if (_flecks.Count >= SpatterMost) _flecks.RemoveAt(0);
            float a = _droplets.RandRange(0f, Mathf.Tau), r = radius * SpatterReach * Mathf.Sqrt(_droplets.RandRange(0.05f, 1f));
            var to = at + new Vector3(Mathf.Cos(a) * r, _droplets.RandRange(-0.1f, 0.15f), Mathf.Sin(a) * r);
            _flecks.Add(new InkFleck { From = at, To = to, Size = _droplets.RandRange(0.035f, 0.07f) });
        }
    }

    void StepFlecks(PlaneWorld world, float dt)
    {
        if (_fleckView is null)
        {
            var mat = new StandardMaterial3D { AlbedoColor = new Color(0.01f, 0.008f, 0.015f), Roughness = 0.12f, MetallicSpecular = 0.9f };
            _fleckView = new MultiMeshInstance3D
            {
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 8, Rings = 4, Material = mat } },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_fleckView);
        }
        var aura = world.Aura;
        var beam = world.Beam;
        for (int k = _flecks.Count - 1; k >= 0; k--)
        {
            var f = _flecks[k];
            f.Age += dt;
            if (f.Age < SpatterBurnAfter) continue;
            var at = new System.Numerics.Vector2(f.To.X, f.To.Z);
            if (world.BrightnessAt(aura, at) + world.BrightnessAt(beam, at) < SpatterLit) continue;
            // Burnt away: into magic particles, rising.
            for (int i = 0; i < 2; i++)
                _peel.Emit(f.To, new Vector3(_peel.RandRange(-0.5f, 0.5f), _peel.RandRange(0.4f, 1.1f), _peel.RandRange(-0.5f, 0.5f)), _peel.RandRange(0.5f, 0.9f), _peel.RandRange(0.12f, 0.2f));
            _flecks.RemoveAt(k);
        }
        var mm = _fleckView.Multimesh;
        if (mm.InstanceCount < _flecks.Count) mm.InstanceCount = Mathf.Max(_flecks.Count, Mathf.Max(mm.InstanceCount * 2, 64));
        mm.VisibleInstanceCount = _flecks.Count;
        for (int k = 0; k < _flecks.Count; k++)
        {
            var f = _flecks[k];
            float t = Mathf.Clamp(f.Age / SpatterSettle, 0f, 1f);
            var p = f.From.Lerp(f.To, 1f - (1f - t) * (1f - t));
            mm.SetInstanceTransform(k, new Transform3D(Basis.Identity.Scaled(Vector3.One * f.Size), p));
        }
    }

    /// <summary>The open sea's window moved (by: the world's shift): the dots lying in it move with it.</summary>
    public void Shift(Vector3 by)
    {
        foreach (var f in _flecks)
        {
            f.From += by;
            f.To += by;
        }
    }

    // ───────────────────────── the hit's flash ─────────────────────────

    /// <summary>How long a flash takes to fade, and the least time between two on one creature (a beam held on it blinks).</summary>
    const float FlashTime = 0.12f, FlashEvery = 0.3f;

    readonly Dictionary<Node3D, (float Flash, float Cool)> _flashes = new();
    ShaderMaterial? _flashMat;

    /// <summary>Her light struck a creature at <paramref name="at"/>: it flashes in her light's colour.</summary>
    public void Flash(PlaneWorld world, System.Numerics.Vector2 at)
    {
        if (MobNodeAt(world, at) is not { } node) return;
        if (_flashes.TryGetValue(node, out var was) && was.Cool > 0f) return;
        _flashes[node] = (1f, FlashEvery);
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
        for (int i = 0; i < _murks.Count && i < world.Murklings.Count; i++) Try(_murks[i]);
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
        // (0.155.0) A ruby murkling's shell takes the fill in its own shader (its bend and tear kept, its core left out:
        // BlightView.DrawRubyMurkling flashes the core a lumen's colour on top).
        if (node is GeometryInstance3D rg && _rubyMurkling is not null && rg.MaterialOverride == _rubyMurkling)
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
