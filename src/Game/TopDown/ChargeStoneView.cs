using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Charge stones are clusters of hexagonal shards set in the rock at her plane. Their shards and the light they cast
/// stay at full strength. Clementine's light can lend them its hue.
/// </summary>
public partial class ChargeStoneView : Node3D
{
    const float LitEmission = 3.2f, LightEnergy = 1.3f / 3f;

    sealed class Shown
    {
        public CrystalCluster Crystal = null!;
        public OmniLight3D Light = null!;
        public LightHue Lent;
    }

    readonly List<Shown> _shown = new();
    List<ChargeStone>? _for;

    static Color OwnColour(ChargeStone stone)
    {
        var rgb = ChargeStoneTuning.Colours[stone.Colour];
        return new Color(rgb.X, rgb.Y, rgb.Z);
    }

    public static Color GlowColour(ChargeStone stone) => stone.Lent == LightHue.None ? OwnColour(stone) : LightColour.Of(stone.Lent);

    /// <summary>Its charge stones drawn again (an open level's come and go with their chunks).</summary>
    public void Show(PlaneWorld world) => Build(world, PlanarEffects.LandmarksActive(GetViewport().GetCamera3D()));

    void Build(PlaneWorld world, bool planar)
    {
        var crystals = world.ChargeStones;
        foreach (var child in GetChildren()) child.QueueFree();
        _shown.Clear();
        _for = crystals;
        foreach (var c in crystals)
        {
            var glowColour = GlowColour(c);
            var face = new Vector3(c.Face.X, LevelMap.SwimBand - 0.1f, c.Face.Y);
            var outward = new Vector3(c.Out.X, 0f, c.Out.Y);
            var rng = new RandomNumberGenerator { Seed = (ulong)(c.Seed * 1e6f) + 7 };
            var shards = new Transform3D[3 + rng.RandiRange(0, 2)];
            for (int k = 0; k < shards.Length; k++)
            {
                // Leaning out of the wall and up, splayed a little, each its own size.
                var lean = (outward * rng.RandfRange(0.5f, 1f) + Vector3.Up * rng.RandfRange(0.4f, 1.1f)
                    + new Vector3(rng.RandfRange(-0.6f, 0.6f), 0f, rng.RandfRange(-0.6f, 0.6f))).Normalized();
                var basis = new Basis(new Quaternion(Vector3.Up, lean)).Scaled(Vector3.One * rng.RandfRange(1.0f, 1.9f));
                var at = new Vector3(rng.RandfRange(-0.18f, 0.18f), rng.RandfRange(-0.15f, 0.2f), rng.RandfRange(-0.18f, 0.18f));
                shards[k] = new Transform3D(basis, at);
            }
            var crystal = new CrystalCluster(this, face, shards, OwnColour(c), glowColour, LitEmission, planar);
            var light = new OmniLight3D
            {
                LightColor = glowColour, LightEnergy = LightEnergy, OmniRange = ChargeStoneTuning.ShownReach, OmniAttenuation = 1.6f, ShadowEnabled = false,
                LightSpecular = 0.3f, Position = new Vector3(c.Position.X, LevelMap.SwimBand + 0.2f, c.Position.Y),
            };
            AddChild(light);
            _shown.Add(new Shown { Crystal = crystal, Light = light, Lent = c.Lent });
        }
    }

    public void Sync(PlaneWorld world)
    {
        bool planar = PlanarEffects.LandmarksActive(GetViewport().GetCamera3D());
        // (Rebuilt when one is gone too: a shattered crystal, 0.255.0.)
        if (!ReferenceEquals(world.ChargeStones, _for) || _shown.Count != world.ChargeStones.Count) Build(world, planar);
        for (int i = 0; i < _shown.Count && i < world.ChargeStones.Count; i++)
        {
            var c = world.ChargeStones[i];
            var s = _shown[i];
            s.Crystal.SetSheet(planar);
            if (s.Lent == c.Lent) continue;
            var shown = GlowColour(c);
            s.Lent = c.Lent;
            s.Crystal.SetGlow(shown);
            s.Light.LightColor = shown;
        }
    }
}
