using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A mote of trapped light (light_mote.gdshader, 0.153.0): a lumen's look, and a murkling's core's, drawn alike so a
/// murkling whose shell is not seen passes for a lumen. Drawn after the ink look (its own light, never greyed).
/// </summary>
public static class LightMote
{
    /// <summary>Its heart (m): a lumen's, a dormant murkling's core; a woken core grows to HeartWoken.</summary>
    public const float Heart = 0.11f, HeartWoken = 0.22f;
    /// <summary>Above the swim band, as a lumen floats.</summary>
    public const float Lift = 0.15f;
    const float HalfSize = 0.6f;
    static ShaderMaterial? _material;
    static QuadMesh? _mesh;

    public static MeshInstance3D Make()
    {
        _material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_mote.gdshader"), RenderPriority = 3 };
        _material.SetShaderParameter("half_size", HalfSize);
        _mesh ??= new QuadMesh { Size = Vector2.One * HalfSize * 2f };
        return new MeshInstance3D { Mesh = _mesh, MaterialOverride = _material, ExtraCullMargin = 2f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>Its twinkle (about 0.7–1.1), the same for a lumen and a core.</summary>
    public static float Twinkle(float time, float seed) => 0.8f + 0.2f * Mathf.Sin(time * 3.3f + seed * 7f) + 0.1f * Mathf.Sin(time * 7.9f + seed);

    public static void Set(MeshInstance3D view, Vector3 at, float red, float heart, float bright, float clip = 0f)
    {
        view.Position = at;
        view.SetInstanceShaderParameter("red", red);
        view.SetInstanceShaderParameter("radius", heart);
        view.SetInstanceShaderParameter("bright", bright);
        view.SetInstanceShaderParameter("clip", clip);
    }
}

/// <summary>
/// The light specks, the lumens (PlaneSpecks.cs): each a light mote (LightMote), twinkling, faint but seen from across
/// the level, wandering as the sim moves it. A murkling's core in the dark looks just like one.
/// </summary>
public partial class SpeckView : Node3D
{
    readonly Dictionary<LightSpeck, MeshInstance3D> _shown = new();
    readonly HashSet<LightSpeck> _seen = new();
    float _time;

    public void Clear()
    {
        foreach (var v in _shown.Values) v.QueueFree();
        _shown.Clear();
    }

    public void Sync(PlaneWorld world, float dt)
    {
        _time += dt;
        _seen.Clear();
        foreach (var s in world.Specks)
        {
            _seen.Add(s);
            if (!_shown.TryGetValue(s, out var view))
            {
                view = LightMote.Make();
                AddChild(view);
                _shown[s] = view;
            }
            // (A speck worth more is drawn no bigger than a full one's: fewer, richer specks stay small lights.)
            float worth = Mathf.Clamp(0.55f + 0.45f * s.Value, 0.3f, 1f);
            LightMote.Set(view, new Vector3(s.Position.X, LevelMap.SwimBand + LightMote.Lift, s.Position.Y), 0f, LightMote.Heart * worth, LightMote.Twinkle(_time, s.Seed));
        }
        List<LightSpeck>? gone = null;
        foreach (var s in _shown.Keys)
            if (!_seen.Contains(s)) (gone ??= new()).Add(s);
        if (gone is null) return;
        foreach (var s in gone)
        {
            _shown[s].QueueFree();
            _shown.Remove(s);
        }
    }
}
