using System.Linq;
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
    /// <summary>Every lumen's heart (m), loose or dropped, and a dormant murkling's gold core: one look (0.237.0).</summary>
    public const float LumenHeart = Heart * 0.9f;
    /// <summary>A lumen's clip (m): any clip draws a core's dithered heart and wide spill (light_mote); this one is past
    /// the mote's edge, so nothing is cut (0.238.0).</summary>
    public const float LumenClip = 1f;
    /// <summary>Above the swim band, as a lumen floats.</summary>
    public const float Lift = 0.15f;
    public const float Steady = 0.9f;
    const float HalfSize = 0.6f;
    static ShaderMaterial? _material;
    static QuadMesh? _mesh;

    public static MeshInstance3D Make()
    {
        var view = new MeshInstance3D { ExtraCullMargin = 2f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Dress(view);
        return view;
    }

    /// <summary>Makes a mesh instance a mote (its quad and material): a grenade's shot borrows a light bomb's look so.</summary>
    public static void Dress(MeshInstance3D view)
    {
        _material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_mote.gdshader"), RenderPriority = 3 };
        _material.SetShaderParameter("half_size", HalfSize);
        _mesh ??= new QuadMesh { Size = Vector2.One * HalfSize * 2f };
        view.Mesh = _mesh;
        view.MaterialOverride = _material;
    }

    /// <summary>The pulse of a triggered core.</summary>
    public static float Twinkle(float time, float seed) => 0.8f + 0.2f * Mathf.Sin(time * 3.3f + seed * 7f) + 0.1f * Mathf.Sin(time * 7.9f + seed);

    /// <summary>A light bomb's heart (m): twice a lumen's (0.247.0).</summary>
    public const float BombHeart = LumenHeart * 2f;

    /// <summary>
    /// A light bomb's pulse at that age (0 → 1 its flash): pulses coming faster and faster, once a second as it is dropped
    /// up to eight a second as its fuse runs out, each a brief flash.
    /// </summary>
    public static float BombFlash(float age)
    {
        const float slow = 1f, fast = 8f;
        float t = Mathf.Clamp(age, 0f, LightBombTuning.Fuse);
        float rate = slow + (fast - slow) * t / LightBombTuning.Fuse;
        float phase = slow * t + (fast - slow) * t * t / (2f * LightBombTuning.Fuse);
        float since = (phase - Mathf.Floor(phase)) / rate;
        return 1f - Mathf.SmoothStep(0.03f, 0.09f, since);
    }

    /// <summary>A light bomb's look: a lumen twice the size, violet, an X on it; flash (0–1) turns it a lumen's gold-white, its X black.</summary>
    public static void SetBomb(MeshInstance3D view, Vector3 at, float flash, bool dormant = false)
    {
        Set(view, at, 0f, BombHeart, Steady * (1f + 0.5f * flash), LumenClip);
        view.SetInstanceShaderParameter("bomb", 1f);
        view.SetInstanceShaderParameter("flash", flash);
        view.SetInstanceShaderParameter("dormant", dormant ? 1f : 0f);
    }

    /// <summary>
    /// A corrupted lumen (0.254.0): a creature's throw drawn as a red lumen this big; over her beam its heart shows the
    /// beam's colour negated (light_mote's cut).
    /// </summary>
    public static void SetCorrupt(MeshInstance3D view, Vector3 at, float heart, float bright)
    {
        Set(view, at, 1f, heart, bright);
        view.SetInstanceShaderParameter("cut", 1f);
    }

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
/// The loose lumens are steady warm dots that float with the simulation. A dormant murkling's core looks like one.
/// </summary>
public partial class SpeckView : Node3D
{
    readonly Dictionary<LightSpeck, MeshInstance3D> _shown = new();
    readonly HashSet<LightSpeck> _seen = new();
    /// <summary>Her light bombs, ticking where she dropped them (drawn as lumens are: LightMote.SetBomb).</summary>
    readonly Dictionary<LightBomb, MeshInstance3D> _bombs = new();

    public void Clear()
    {
        foreach (var v in _shown.Values) v.QueueFree();
        _shown.Clear();
        foreach (var v in _bombs.Values) v.QueueFree();
        _bombs.Clear();
    }

    public void Sync(PlaneWorld world)
    {
        foreach (var b in world.LightBombs)
        {
            if (!_bombs.TryGetValue(b, out var view))
            {
                view = LightMote.Make();
                AddChild(view);
                _bombs[b] = view;
            }
            LightMote.SetBomb(view, new Vector3(b.Position.X, LevelMap.SwimBand + LightMote.Lift, b.Position.Y), b.Dormant ? 0f : LightMote.BombFlash(b.Age), b.Dormant);
        }
        foreach (var b in _bombs.Keys.Where(b => !world.LightBombs.Contains(b)).ToList())
        {
            _bombs[b].QueueFree();
            _bombs.Remove(b);
        }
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
            LightMote.Set(view, new Vector3(s.Position.X, LevelMap.SwimBand + LightMote.Lift, s.Position.Y),
                0f, LightMote.LumenHeart, LightMote.Steady, LightMote.LumenClip);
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
