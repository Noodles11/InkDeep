using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>Local habitat fixtures and the warning and active phases of a spore bloom.</summary>
public partial class BiomeLandmarkView : Node3D
{
    sealed record Fixture(Node3D Root, Node3D Mechanism, StandardMaterial3D Signal,
        MeshInstance3D? Receiver, MeshInstance3D? Cloud);

    readonly Dictionary<BiomeLandmark, Fixture> _shown = new();
    readonly HashSet<BiomeLandmark> _visible = new();
    readonly List<BiomeLandmark> _parked = new();
    ShaderMaterial? _spores;
    float _time;

    public void Clear()
    {
        foreach (var fixture in _shown.Values) fixture.Root.QueueFree();
        _shown.Clear();
        _time = 0f;
    }

    public void Sync(PlaneWorld world, float dt)
    {
        if (_shown.Count == 0 && world.BiomeLandmarks.Count == 0) return;
        _time += dt;
        _visible.Clear();
        foreach (var landmark in world.BiomeLandmarks)
        {
            if (SVec.DistanceSquared(landmark.Position, world.Player.Position) > 68f * 68f) continue;
            _visible.Add(landmark);
            if (!_shown.TryGetValue(landmark, out var fixture))
                _shown.Add(landmark, fixture = Build(landmark));

            var at = landmark.Position;
            fixture.Root.Position = new Vector3(at.X, LevelMap.SwimBand - 1.25f, at.Y);
            float pulse = landmark.Warning ? 0.60f + 0.38f * Mathf.Sin(_time * 9f) : 0f;
            float charge = landmark.Opened ? 0.16f : 0.06f + landmark.Progress * 0.34f;
            if (landmark.Active) charge = 0.38f;
            fixture.Signal.EmissionEnergyMultiplier = Mathf.Max(charge, pulse);
            fixture.Signal.Emission = BandColor(landmark.Band);
            fixture.Mechanism.Rotation = landmark.Kind == BiomeLandmarkKind.DrownedOrrery
                ? new Vector3(0.38f, _time * (landmark.Opened ? 0.19f : 0.11f), 0.06f)
                : new Vector3(0f, 0f, landmark.Opened ? -0.36f : 0f);
            if (fixture.Receiver is { } receiver)
            {
                var focus = landmark.Focus - at;
                receiver.Visible = !landmark.Opened;
                receiver.Position = new Vector3(focus.X, 0.39f, focus.Y);
            }
            if (fixture.Cloud is not { } cloud) continue;
            cloud.Visible = landmark.Warning || landmark.Active;
            cloud.SetInstanceShaderParameter("density", landmark.Active ? 1f : pulse * 0.28f);
        }

        _parked.Clear();
        foreach (var (landmark, fixture) in _shown)
        {
            if (_visible.Contains(landmark)) continue;
            fixture.Root.QueueFree();
            _parked.Add(landmark);
        }
        foreach (var landmark in _parked) _shown.Remove(landmark);
    }

    Fixture Build(BiomeLandmark landmark)
    {
        var root = new Node3D();
        var mechanism = new Node3D();
        root.AddChild(mechanism);
        AddChild(root);
        var (body, light) = landmark.Kind switch
        {
            BiomeLandmarkKind.CanopyNursery => (new Color("294639"), new Color("81c784")),
            BiomeLandmarkKind.SalvageHold => (new Color("514337"), new Color("97b6bd")),
            BiomeLandmarkKind.DrownedOrrery => (new Color("5d6046"), new Color("63c4cb")),
            BiomeLandmarkKind.BeaconWell => (new Color("252c41"), new Color("8799d8")),
            BiomeLandmarkKind.SunkenTreasury => (new Color("64523a"), new Color("d6a960")),
            _ => (new Color("492c53"), new Color("c48fd4")),
        };
        var shell = new StandardMaterial3D { AlbedoColor = body, Roughness = 0.84f };
        var signal = new StandardMaterial3D { AlbedoColor = body.Lerp(light, 0.35f), Roughness = 0.6f,
            EmissionEnabled = true, Emission = light, EmissionEnergyMultiplier = 0.12f };
        MeshInstance3D? receiver = null;
        MeshInstance3D? cloud = null;

        switch (landmark.Kind)
        {
            case BiomeLandmarkKind.CanopyNursery:
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.Tau / 4f;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Part(root, Column(0.07f, 0.19f, 1.45f), shell, direction * 0.54f + Vector3.Up * 0.35f)
                        .Rotation = new Vector3(direction.Z * 0.35f, 0f, -direction.X * 0.35f);
                    Part(mechanism, Dome(0.36f, 0.22f), signal, direction * 0.8f + Vector3.Up * 0.96f);
                }
                break;
            case BiomeLandmarkKind.SalvageHold:
                Part(root, Box(1.85f, 0.72f, 1.22f), shell, Vector3.Up * 0.28f);
                Part(mechanism, Box(1.98f, 0.26f, 1.27f), shell, Vector3.Up * 0.69f);
                Part(root, Box(0.36f, 0.23f, 0.15f), signal, new Vector3(0f, 0.56f, 0.63f));
                for (int i = -1; i <= 1; i += 2)
                    Part(root, Box(0.13f, 0.88f, 1.32f), signal, new Vector3(i * 0.72f, 0.35f, 0f));
                break;
            case BiomeLandmarkKind.DrownedOrrery:
                Part(root, Column(0.72f, 1.06f, 0.46f), shell, Vector3.Up * 0.1f);
                Part(root, Column(0.18f, 0.27f, 0.92f), shell, Vector3.Up * 0.63f);
                Part(mechanism, Rim(0.93f, 0.081f), shell, Vector3.Up * 1.04f).RotationDegrees = new Vector3(51f, 25f, 0f);
                Part(mechanism, Rim(0.71f, 0.056f), signal, Vector3.Up * 1.04f).RotationDegrees = new Vector3(-45f, 0f, 35f);
                Part(mechanism, Dome(0.26f, 0.47f), signal, Vector3.Up * 1.04f);
                break;
            case BiomeLandmarkKind.BeaconWell:
                Part(root, Column(0.8f, 1.25f, 0.51f), shell, Vector3.Up * 0.03f);
                Part(root, Column(0.25f, 0.55f, 1.18f), shell, Vector3.Up * 0.64f);
                Part(mechanism, Dome(0.41f, 0.68f), signal, Vector3.Up * 1.3f);
                Part(root, Rim(0.76f, 0.065f), signal, Vector3.Up * 0.26f);
                break;
            case BiomeLandmarkKind.SunkenTreasury:
                Part(root, Column(0.97f, 1.08f, 0.38f), shell, Vector3.Up * 0.08f);
                Part(mechanism, Dome(0.92f, 0.47f), shell, Vector3.Up * 0.47f);
                for (int i = 0; i < landmark.ReceiverCount; i++)
                {
                    float angle = i * Mathf.Tau / landmark.ReceiverCount - Mathf.Pi * 0.5f;
                    Part(root, Column(0.32f, 0.45f, 0.28f), shell,
                        new Vector3(Mathf.Cos(angle) * 1.8f, 0.14f, Mathf.Sin(angle) * 1.8f));
                }
                receiver = Part(root, Dome(0.24f, 0.21f), signal, Vector3.Zero);
                break;
            case BiomeLandmarkKind.SporeNursery:
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.Tau / 5f;
                    var centre = new Vector3(Mathf.Cos(angle) * 0.71f, 0f, Mathf.Sin(angle) * 0.71f);
                    float height = 0.61f + i % 3 * 0.25f;
                    Part(root, Column(0.07f, 0.21f, height), shell, centre + Vector3.Up * (height * 0.5f));
                    Part(mechanism, Dome(0.39f, 0.24f), i % 2 == 0 ? signal : shell, centre + Vector3.Up * height);
                }
                _spores ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/biome_spores.gdshader"), RenderPriority = 1 };
                cloud = Part(root, new QuadMesh { Size = Vector2.One * landmark.Radius * 2f }, _spores, Vector3.Up * 1.43f);
                cloud.RotationDegrees = new Vector3(-90f, 0f, 0f);
                cloud.Visible = false;
                break;
        }
        return new Fixture(root, mechanism, signal, receiver, cloud);
    }

    static Color BandColor(LightHue band) => band switch
    {
        LightHue.Red => new Color("d88e78"),
        LightHue.Green => new Color("8fd0a3"),
        _ => new Color("8ebbdc"),
    };

    static BoxMesh Box(float x, float y, float z) => new() { Size = new Vector3(x, y, z) };
    static CylinderMesh Column(float top, float bottom, float height) => new()
        { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = 12 };
    static SphereMesh Dome(float radius, float height) => new() { Radius = radius, Height = height, RadialSegments = 12, Rings = 6 };
    static TorusMesh Rim(float radius, float thickness) => new()
        { InnerRadius = radius - thickness, OuterRadius = radius + thickness, Rings = 28, RingSegments = 6 };

    static MeshInstance3D Part(Node3D holder, Mesh mesh, Material material, Vector3 at)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        holder.AddChild(part);
        return part;
    }
}
