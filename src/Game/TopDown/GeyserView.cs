using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Bubble geysers: a seabed vent with a warning ring that spreads over the floor when its current pushes outward.
/// </summary>
public partial class GeyserView : Node3D
{
    sealed class Vent
    {
        public System.Numerics.Vector2 At;
        public MeshInstance3D Ring = null!;
        public StandardMaterial3D Material = null!;
        public float RingAge = -1f;
    }

    readonly List<Vent> _vents = new();
    StandardMaterial3D _ventMat = null!;

    public override void _Ready()
    {
        _ventMat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f };
    }

    /// <summary>A new level: its vents.</summary>
    public void Show(PlaneWorld world)
    {
        foreach (var v in _vents) v.Ring.GetParent()?.QueueFree();
        _vents.Clear();
        foreach (var at in world.Director.Geysers)
        {
            float floor = Mathf.Min(world.Map.HeightAt(at), LevelMap.BlockHeight);
            var root = new Node3D { Position = new Vector3(at.X, floor, at.Y) };
            AddChild(root);
            // The vent: a low cone of pale sand round a dark hole.
            var cone = BossMeshes.Lathe(t =>
            {
                float r = Mathf.Lerp(0.18f, 0.9f, t);
                float h = 0.12f * Mathf.Sin(Mathf.Clamp(t * 1.6f, 0f, 1f) * Mathf.Pi) - (t < 0.12f ? 0.15f : 0f);
                return new Vector2(r, h);
            }, 10, 24, (p, u, v) => v < 0.15f ? new Color(0.06f, 0.07f, 0.08f) : new Color(0.72f, 0.68f, 0.58f).Lerp(new Color(0.55f, 0.52f, 0.45f), v));
            root.AddChild(new MeshInstance3D { Mesh = cone, MaterialOverride = _ventMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            };
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1f, Rings = 48, RingSegments = 4 },
                MaterialOverride = material, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 0.15f, 0f),
            };
            root.AddChild(ring);
            _vents.Add(new Vent { At = at, Ring = ring, Material = material });
        }
    }

    public void Sync(PlaneWorld world, float dt)
    {
        for (int i = 0; i < _vents.Count; i++)
        {
            var vent = _vents[i];
            foreach (var ev in world.Events)
                if (ev.Type == PlaneEventType.GeyserSpray && System.Numerics.Vector2.DistanceSquared(ev.Position, vent.At) < 0.01f)
                    vent.RingAge = 0f;
            // The push's ring running out over the floor.
            if (vent.RingAge >= 0f)
            {
                vent.RingAge += dt;
                float k = vent.RingAge / 0.6f;
                vent.Ring.Visible = k < 1f;
                vent.Ring.Scale = new Vector3(0.6f + GeyserTuning.Reach * k, 0.4f, 0.6f + GeyserTuning.Reach * k);
                vent.Material.AlbedoColor = new Color(0.85f, 0.97f, 1f, 0.55f * (1f - k));
                if (k >= 1f) vent.RingAge = -1f;
                continue;
            }

            vent.Ring.Visible = false;
            foreach (var active in world.Director.Active)
            {
                if (active.Kind != ReefEventKind.GeyserSpray || active.Geyser != i) continue;
                Geysers.Envelope(active, world.Time, out float time);
                if (time >= 0f) continue;
                vent.Ring.Visible = true;
                vent.Ring.Scale = new Vector3(1f, 0.4f, 1f);
                vent.Material.AlbedoColor = new Color(0.85f, 0.97f, 1f, 0.32f);
                break;
            }
        }
    }
}

/// <summary>Rising bubble particles for combat effects.</summary>
public static class BubbleFx
{
    /// <summary>The surface they rise to (m, world).</summary>
    public const float Surface = 18f;

    /// <summary>One bubble from a point with an initial velocity: it climbs to the surface, swelling as it goes.</summary>
    public static void Rise(FxParticles fx, Vector3 from, Vector3 velocity, float size, Color color)
    {
        float climb = Mathf.Max(Surface - from.Y, 2f);
        // Long enough to reach the surface at about its rising speed (buoyancy keeps it accelerating gently).
        float life = Mathf.Clamp(climb / Mathf.Max(velocity.Y, 0.8f) * 0.85f, 1.5f, 9f);
        fx.Emit(from, velocity, life, size, size * 2.4f, color, color with { A = 0f }, drag: 0.35f, buoyancy: 0.9f);
    }
}
