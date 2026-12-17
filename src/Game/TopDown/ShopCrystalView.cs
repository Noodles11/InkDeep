using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A reef shop's four crystals (0.292.0, Poi.Crystals): clusters of cut shards by its chamber's wall, each glowing its
/// own colour and lighting the round room (an omni light each, and a stamp in the reef's darkness: ReefDarkness).
/// Kept dimmer than her: she stays the warm light in the scene.
/// </summary>
public partial class ShopCrystalView : Node3D
{
    const float Emission = 2.6f, LightEnergy = 0.55f, LightRange = 6.5f;

    sealed record Shop(Node3D Root, List<CrystalCluster> Crystals);

    readonly Dictionary<Poi, Shop> _shown = new();
    readonly HashSet<Poi> _seen = new();

    public void Sync(PlaneWorld world)
    {
        bool planar = PlanarEffects.LandmarksActive(GetViewport().GetCamera3D());
        _seen.Clear();
        foreach (var poi in world.Map.Pois)
        {
            if (poi.Crystals is null) continue;
            _seen.Add(poi);
            if (!_shown.TryGetValue(poi, out var shop)) _shown[poi] = shop = Build(poi, planar);
            shop.Root.Position = new Vector3(poi.Position.X, 0f, poi.Position.Y);
            foreach (var crystal in shop.Crystals) crystal.SetSheet(planar);
        }
        List<Poi>? gone = null;
        foreach (var poi in _shown.Keys)
            if (!_seen.Contains(poi)) (gone ??= new()).Add(poi);
        if (gone is null) return;
        foreach (var poi in gone)
        {
            _shown[poi].Root.QueueFree();
            _shown.Remove(poi);
        }
    }

    Shop Build(Poi poi, bool planar)
    {
        var root = new Node3D();
        AddChild(root);
        var crystals = new List<CrystalCluster>();
        int n = 0;
        foreach (var (offset, rgb) in poi.Crystals!)
        {
            var colour = new Color(rgb.X, rgb.Y, rgb.Z);
            var foot = new Vector3(offset.X, LevelMap.SwimBand - 0.3f, offset.Y);
            // Leaning in from the wall and up.
            var inward = -new Vector3(offset.X, 0f, offset.Y).Normalized();
            var rng = new RandomNumberGenerator { Seed = (ulong)(17 + n++ * 7919 + (int)(offset.X * 131f) + (int)(offset.Y * 37f)) };
            var shards = new Transform3D[4 + rng.RandiRange(0, 2)];
            for (int k = 0; k < shards.Length; k++)
            {
                var lean = (inward * rng.RandfRange(0.3f, 0.8f) + Vector3.Up * rng.RandfRange(0.6f, 1.2f)
                    + new Vector3(rng.RandfRange(-0.5f, 0.5f), 0f, rng.RandfRange(-0.5f, 0.5f))).Normalized();
                var basis = new Basis(new Quaternion(Vector3.Up, lean)).Scaled(Vector3.One * rng.RandfRange(1.2f, 2.4f));
                var at = new Vector3(rng.RandfRange(-0.25f, 0.25f), rng.RandfRange(-0.1f, 0.15f), rng.RandfRange(-0.25f, 0.25f));
                shards[k] = new Transform3D(basis, at);
            }
            crystals.Add(new CrystalCluster(root, foot, shards, colour, colour, Emission, planar));
            root.AddChild(new OmniLight3D
            {
                LightColor = colour, LightEnergy = LightEnergy, OmniRange = LightRange, OmniAttenuation = 1.4f, ShadowEnabled = false,
                LightSpecular = 0.3f, Position = foot + Vector3.Up * 0.6f + inward * 0.4f,
            });
        }
        return new Shop(root, crystals);
    }
}
