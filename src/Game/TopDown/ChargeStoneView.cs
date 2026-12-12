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
        public StandardMaterial3D Material = null!;
        public OmniLight3D Light = null!;
        public LightHue Lent;
    }

    readonly List<Shown> _shown = new();
    List<ChargeStone>? _for;
    static ArrayMesh? _shard;

    static Color OwnColour(ChargeStone stone)
    {
        var rgb = ChargeStoneTuning.Colours[stone.Colour];
        return new Color(rgb.X, rgb.Y, rgb.Z);
    }

    public static Color GlowColour(ChargeStone stone) => stone.Lent == LightHue.None ? OwnColour(stone) : LightColour.Of(stone.Lent);

    /// <summary>One shard: a six-sided prism with a pointed tip, along +Y, its foot at the origin.</summary>
    static ArrayMesh Shard()
    {
        if (_shard is not null) return _shard;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int Sides = 6;
        const float R = 0.11f, Body = 0.5f, Tip = 0.72f;
        Vector3 Ring(int i, float y) => new(Mathf.Cos(i * Mathf.Tau / Sides) * R, y, Mathf.Sin(i * Mathf.Tau / Sides) * R);
        for (int i = 0; i < Sides; i++)
        {
            Vector3 a0 = Ring(i, 0f), a1 = Ring(i + 1, 0f), b0 = Ring(i, Body), b1 = Ring(i + 1, Body), tip = new(0f, Tip, 0f);
            // A side face, then its facet to the tip (flat, as cut crystal is).
            var n = (a0 + a1).Normalized();
            st.SetNormal(n); st.AddVertex(a0); st.SetNormal(n); st.AddVertex(b1); st.SetNormal(n); st.AddVertex(a1);
            st.SetNormal(n); st.AddVertex(a0); st.SetNormal(n); st.AddVertex(b0); st.SetNormal(n); st.AddVertex(b1);
            var f = (b1 - b0).Cross(tip - b0).Normalized();
            if (f.Dot(n) < 0f) f = -f;
            st.SetNormal(f); st.AddVertex(b0); st.SetNormal(f); st.AddVertex(tip); st.SetNormal(f); st.AddVertex(b1);
        }
        return _shard = st.Commit();
    }

    /// <summary>Its charge stones drawn again (an open level's come and go with their chunks).</summary>
    public void Show(PlaneWorld world) => Build(world);

    void Build(PlaneWorld world)
    {
        var crystals = world.ChargeStones;
        foreach (var child in GetChildren()) child.QueueFree();
        _shown.Clear();
        _for = crystals;
        var shard = Shard();
        foreach (var c in crystals)
        {
            var glowColour = GlowColour(c);
            var material = new StandardMaterial3D
            {
                AlbedoColor = OwnColour(c).Darkened(0.55f), Roughness = 0.12f, Metallic = 0.25f, EmissionEnabled = true, Emission = glowColour,
                EmissionEnergyMultiplier = LitEmission, RimEnabled = true, Rim = 0.7f, RimTint = 0.6f,
            };
            var face = new Vector3(c.Face.X, LevelMap.SwimBand - 0.1f, c.Face.Y);
            var outward = new Vector3(c.Out.X, 0f, c.Out.Y);
            var rng = new RandomNumberGenerator { Seed = (ulong)(c.Seed * 1e6f) + 7 };
            int shards = 3 + rng.RandiRange(0, 2);
            for (int k = 0; k < shards; k++)
            {
                // Leaning out of the wall and up, splayed a little, each its own size.
                var lean = (outward * rng.RandfRange(0.5f, 1f) + Vector3.Up * rng.RandfRange(0.4f, 1.1f)
                    + new Vector3(rng.RandfRange(-0.6f, 0.6f), 0f, rng.RandfRange(-0.6f, 0.6f))).Normalized();
                var basis = new Basis(new Quaternion(Vector3.Up, lean)).Scaled(Vector3.One * rng.RandfRange(1.0f, 1.9f));
                var at = face + new Vector3(rng.RandfRange(-0.18f, 0.18f), rng.RandfRange(-0.15f, 0.2f), rng.RandfRange(-0.18f, 0.18f));
                AddChild(new MeshInstance3D { Mesh = shard, MaterialOverride = material, Transform = new Transform3D(basis, at) });
            }
            var light = new OmniLight3D
            {
                LightColor = glowColour, LightEnergy = LightEnergy, OmniRange = ChargeStoneTuning.ShownReach, OmniAttenuation = 1.6f, ShadowEnabled = false,
                LightSpecular = 0.3f, Position = new Vector3(c.Position.X, LevelMap.SwimBand + 0.2f, c.Position.Y),
            };
            AddChild(light);
            _shown.Add(new Shown { Material = material, Light = light, Lent = c.Lent });
        }
    }

    public void Sync(PlaneWorld world)
    {
        // (Rebuilt when one is gone too: a shattered crystal, 0.255.0.)
        if (!ReferenceEquals(world.ChargeStones, _for) || _shown.Count != world.ChargeStones.Count) Build(world);
        for (int i = 0; i < _shown.Count && i < world.ChargeStones.Count; i++)
        {
            var c = world.ChargeStones[i];
            var s = _shown[i];
            if (s.Lent == c.Lent) continue;
            var shown = GlowColour(c);
            s.Lent = c.Lent;
            s.Material.Emission = shown;
            s.Light.LightColor = shown;
        }
    }
}
