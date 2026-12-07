using System;
using System.Collections.Generic;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Plane;

/// <summary>A streamed habitat fixture. Its world state stays with the tile when the window moves.</summary>
public sealed class BiomeLandmark : ILightOwner
{
    public BiomeLandmarkKind Kind { get; }
    public string Name { get; }
    public Vector2 Position { get; internal set; }
    public float Radius { get; }
    public bool Found { get; internal set; }
    public bool Opened { get; internal set; }
    public bool Active => CloudTime > 0f;
    public bool Warning => Kind == BiomeLandmarkKind.SporeNursery && !Active && Charge >= 0.4f;
    public float Progress => Opened ? 1f : (Receiver + Charge) / ReceiverCount;
    public int ReceiverCount => Kind == BiomeLandmarkKind.SunkenTreasury ? 3 : 1;
    public int Receiver { get; internal set; }
    public Vector2 Focus => Position + (ReceiverCount == 1 ? Vector2.Zero : Receiver switch
    {
        0 => new Vector2(-1.75f, 0.8f),
        1 => new Vector2(0f, -1.65f),
        _ => new Vector2(1.75f, 0.8f),
    });
    public LightHue Band => Receiver switch { 1 => LightHue.Green, 2 => LightHue.Blue, _ => _band };

    readonly LightHue _band;
    internal readonly float Sensitivity, HoldSeconds;
    internal readonly int ShellReward;
    internal float Charge, CloudTime, RestTime;
    internal bool WaitForDark;
    internal LightEmitter? Light;

    internal BiomeLandmark(Vector2 at, BiomeLandmarkDefinition definition)
    {
        Kind = definition.Kind;
        Name = definition.Name;
        Position = at;
        Radius = definition.Radius;
        _band = definition.Band;
        Sensitivity = definition.Sensitivity;
        HoldSeconds = definition.HoldSeconds;
        ShellReward = definition.Shells;
    }

    public float Energy => Opened ? 1f : 0f;
    public float Absorb(float amount) => 0f;
}

public sealed partial class PlaneWorld
{
    public List<BiomeLandmark> BiomeLandmarks { get; } = new();

    // At a seam, choose the local population in proportion to the same blend used for the view.
    BiomeDefinition? HabitatForSpawn(Vector2 at, float roll) => Map.BiomeBlendAt(at) is { } blend
        ? roll < blend.SecondWeight ? blend.Second : blend.First
        : null;

    void PlaceBiomeLandmarks(Vector2 min, Vector2 max)
    {
        if (Map.Barren || Map.Reef is not { } reef) return;
        foreach (var site in reef.BiomeLandmarks(Map.ReefBand))
        {
            var at = site.At - Map.SeaOrigin;
            if (at.X < min.X || at.Y < min.Y || at.X >= max.X || at.Y >= max.Y) continue;
            var landmark = new BiomeLandmark(at, site.Definition);
            if (landmark.Kind == BiomeLandmarkKind.BeaconWell)
                landmark.Light = Lights.Add(new LightEmitter
                {
                    Owner = landmark, Position = at, Active = false,
                    Colour = new Vector3(0.65f, 0.73f, 1f), Range = 10f, Intensity = 0.8f,
                });
            BiomeLandmarks.Add(landmark);
        }
    }

    void StepBiomeLandmarks()
    {
        foreach (var landmark in BiomeLandmarks)
        {
            if (!landmark.Found && Vector2.DistanceSquared(Player.Position, landmark.Position) < 23f * 23f
                && LineOfSight(Player.Position, landmark.Position)) landmark.Found = true;
            if (landmark.Opened) continue;
            if (landmark.Kind == BiomeLandmarkKind.SporeNursery)
            {
                StepSporeNursery(landmark);
                continue;
            }
            float light = LandmarkLight(landmark);
            float speed = light < landmark.Sensitivity ? -0.75f : Math.Clamp(light / landmark.Sensitivity, 1f, 2.4f);
            landmark.Charge = Math.Clamp(landmark.Charge + speed * Dt / landmark.HoldSeconds, 0f, 1f);
            if (landmark.Charge < 1f) continue;
            if (landmark.Receiver + 1 < landmark.ReceiverCount)
            {
                landmark.Receiver++;
                landmark.Charge = 0f;
                continue;
            }

            landmark.Opened = true;
            if (landmark.Light is { } beacon) beacon.Active = true;
            for (int i = 0; i < landmark.ShellReward; i++)
            {
                float angle = MathF.Tau * i / landmark.ShellReward;
                var radial = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Shells.Add(new PlaneShell { Position = landmark.Position + radial * 0.4f, Velocity = radial * 1.2f });
            }
            Events.Add(new PlaneEvent(PlaneEventType.BiomeLandmarkOpened, landmark.Position, Vector2.Zero, landmark.ShellReward));
        }
    }

    void StepSporeNursery(BiomeLandmark landmark)
    {
        const float Duration = 2.4f, Rest = 4f;
        if (landmark.Active)
        {
            landmark.CloudTime -= Dt;
            if (Vector2.DistanceSquared(Player.Position, landmark.Position) < landmark.Radius * landmark.Radius
                && LineOfSight(landmark.Position, Player.Position))
                Player.SlowTimer = MathF.Max(Player.SlowTimer, 0.35f);
            return;
        }
        if (landmark.RestTime > 0f)
        {
            landmark.RestTime -= Dt;
            return;
        }
        bool lit = LandmarkLight(landmark) >= landmark.Sensitivity;
        if (landmark.WaitForDark)
        {
            if (!lit) landmark.WaitForDark = false;
            return;
        }
        landmark.Charge = Math.Clamp(landmark.Charge + (lit ? 1f : -2f) * Dt / landmark.HoldSeconds, 0f, 1f);
        if (landmark.Charge < 1f) return;
        landmark.Charge = 0f;
        landmark.CloudTime = Duration;
        landmark.RestTime = Rest;
        landmark.WaitForDark = true;
        Events.Add(new PlaneEvent(PlaneEventType.SporeBloomReleased, landmark.Position, Vector2.Zero, landmark.Radius));
    }

    float LandmarkLight(BiomeLandmark landmark)
    {
        if (Vector2.DistanceSquared(Player.Position, landmark.Position) > 64f * 64f) return 0f;
        float received = 0f;
        Vector2 focus = landmark.Focus;
        foreach (var (beam, worth) in HerBeams)
        {
            if (!beam.Shining) continue;
            float light = BeamLight(beam, focus, 0f, 0.3f, landmark);
            if (light <= 0f) continue;
            var spectrum = HerSpectrum;
            var hue = RayHue(beam);
            float band = landmark.Band switch
            {
                LightHue.Red => spectrum.R / Spectrum.Hers.R,
                LightHue.Green => spectrum.G / Spectrum.Hers.G,
                _ => spectrum.B / Spectrum.Hers.B,
            };
            if (hue != LightHue.None && !hue.HasFlag(landmark.Band)) band *= 0.45f;
            if (landmark.Kind == BiomeLandmarkKind.DrownedOrrery && BornOf(beam) is { } born
                && (born.Taken & (PathWord.Bounce | PathWord.Mirror)) != 0) band *= 2.5f;
            received += light * worth * band / (LightTuning.NearLight * HerLightTuning.BeamShots);
        }
        return received;
    }
}
