using System.Linq;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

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
    static ShaderMaterial? _material, _paperLumens;
    static QuadMesh? _mesh;

    public static MeshInstance3D Make(bool planar = false)
    {
        var view = new MeshInstance3D { ExtraCullMargin = 2f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Dress(view, planar);
        PaperActorCanvas.Track(view);
        return view;
    }

    /// <summary>Makes a mesh instance a mote (its quad and material): a grenade's shot borrows a light bomb's look so.</summary>
    public static void Dress(MeshInstance3D view, bool planar = false)
    {
        SelectMesh(view, planar);
        view.MaterialOverride = _material ??= MakeMaterial();
    }

    static ShaderMaterial MakeMaterial()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_mote.gdshader"), RenderPriority = 3 };
        material.SetShaderParameter("half_size", HalfSize);
        return material;
    }

    internal static ShaderMaterial PaperLumens()
    {
        if (_paperLumens is not null) return _paperLumens;
        _paperLumens = MakeMaterial();
        _paperLumens.SetShaderParameter("paper_lumens", true);
        _paperLumens.SetShaderParameter("paper_lumen_clip", LumenClip);
        return _paperLumens;
    }

    /// <summary>
    /// A lumen in her beam (0.291.0): its glow beats four times a second, each beat a quick swell and fall. The heart
    /// grows a little with it.
    /// </summary>
    public static float BeamPulse(float time, float seed)
    {
        float phase = time * 4f + seed;
        float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(Mathf.Tau * (phase - Mathf.Floor(phase))), 3f);
        return 1f + 0.7f * beat;
    }

    /// <summary>A lumen at <paramref name="at"/>: its glow, beating while her beam is on it, in its colour.</summary>
    public static void SetLumen(MeshInstance3D view, PlaneWorld world, SVec at, float seed, LightHue hue = LightHue.White)
    {
        var (radius, bright) = LumenLight(world, at, seed);
        Set(view, new Vector3(at.X, LevelMap.SwimBand + Lift, at.Y), 0f, radius, bright, LumenClip);
        view.SetInstanceShaderParameter("hue", HueTint(hue));
    }

    /// <summary>A lumen's colour as drawn (0.296.0), alpha its strength: a white one keeps the lumen's warm look.</summary>
    public static Color HueTint(LightHue hue) => hue switch
    {
        LightHue.Red => new Color(1f, 0.36f, 0.3f),
        LightHue.Green => new Color(0.36f, 1f, 0.42f),
        LightHue.Blue => new Color(0.32f, 0.56f, 1f),
        _ => new Color(1f, 1f, 1f, 0f),
    };

    internal static (float Radius, float Bright) LumenLight(PlaneWorld world, SVec at, float seed)
    {
        float pulse = world.BeamReaches(at, 0f, LumenHeart) ? BeamPulse(world.Time, seed) : 1f;
        return (LumenHeart * (0.85f + 0.15f * pulse), Steady * pulse);
    }

    public static void SelectMesh(MeshInstance3D view, bool planar)
    {
        var mesh = planar ? (Mesh)PlanarEffects.Mote : _mesh ??= new QuadMesh { Size = Vector2.One * HalfSize * 2f };
        if (view.Mesh != mesh) view.Mesh = mesh;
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
/// Her light bombs, and the lumens: each a cloud of light's particles (LumenClouds, 0.311.0).
/// </summary>
public partial class SpeckView : Node3D
{
    /// <summary>Her light bombs, ticking where she dropped them (drawn as lumens are: LightMote.SetBomb).</summary>
    readonly Dictionary<LightBomb, MeshInstance3D> _bombs = new();
    /// <summary>(0.311.0) The loose and dropped lumens, each a cloud of light's particles.</summary>
    LumenClouds? _clouds;

    /// <summary>An open level's window moved on by <paramref name="by"/> (sea metres).</summary>
    public void Shift(System.Numerics.Vector2 by) => _clouds?.Shift(by);

    public void Clear()
    {
        _clouds?.Clear();
        foreach (var v in _bombs.Values) v.QueueFree();
        _bombs.Clear();
    }

    public void Sync(PlaneWorld world)
    {
        var camera = GetViewport().GetCamera3D();
        bool planar = PlanarEffects.PickupsActive(camera);
        foreach (var b in world.LightBombs)
        {
            if (!_bombs.TryGetValue(b, out var view))
            {
                view = LightMote.Make(planar);
                AddChild(view);
                _bombs[b] = view;
            }
            LightMote.SelectMesh(view, planar);
            LightMote.SetBomb(view, new Vector3(b.Position.X, LevelMap.SwimBand + LightMote.Lift, b.Position.Y), b.Dormant ? 0f : LightMote.BombFlash(b.Age), b.Dormant);
        }
        foreach (var b in _bombs.Keys.Where(b => !world.LightBombs.Contains(b)).ToList())
        {
            _bombs[b].QueueFree();
            _bombs.Remove(b);
        }
        // (0.311.0) Every lumen a cloud of particles, in either view.
        if (_clouds is null) AddChild(_clouds = new LumenClouds());
        if (camera is not null) _clouds.Sync(world, camera.GlobalBasis, (float)GetProcessDeltaTime());
    }
}

/// <summary>Loose and freed light share the same glow shader. The batch touches presentation only.</summary>
sealed class LumenSprites(Node3D owner)
{
    // Include the billboard's whole glow and leave room for camera motion between syncing and drawing.
    const float Margin = 2f;
    readonly PlanarEffectBatch _batch = new(owner, PlanarEffects.Mote, LightMote.PaperLumens());
    readonly List<PlanarEffectBatch.Mark> _marks = new();
    Transform3D _toView;
    Vector2 _half;

    public void Begin(Camera3D camera)
    {
        _marks.Clear();
        var size = camera.GetViewport().GetVisibleRect().Size;
        float aspect = Mathf.Max(size.X, 1f) / Mathf.Max(size.Y, 1f);
        var extent = camera.KeepAspect == Camera3D.KeepAspectEnum.Width ? new Vector2(1f, 1f / aspect) : new Vector2(aspect, 1f);
        _half = extent * (0.5f * camera.Size) + Vector2.One * Margin;
        _toView = camera.GetCameraTransform().AffineInverse() * owner.GlobalTransform;
    }

    public void Add(PlaneWorld world, SVec at, float seed, float height, LightHue hue = LightHue.White)
    {
        var position = new Vector3(at.X, height, at.Y);
        var projected = _toView * position;
        if (Mathf.Abs(projected.X) > _half.X || Mathf.Abs(projected.Y) > _half.Y) return;
        var (radius, bright) = LightMote.LumenLight(world, at, seed);
        _marks.Add(new PlanarEffectBatch.Mark(new Transform3D(Basis.Identity, position), new Vector4(radius, bright, 0f, 0f), LightMote.HueTint(hue)));
    }

    public void Draw() => _batch.Draw(_marks);

    public void Clear()
    {
        _marks.Clear();
        Draw();
    }
}
