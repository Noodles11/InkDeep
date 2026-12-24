using System.Collections.Generic;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.428.0) The lost swarm's lights (LostSwarm): her family's, sinking away under her as a dive begins; the far pulses
/// and the answers in the dark; a few of them through the Hollow Moon's ink as each of its gonads goes out; and all of
/// them out of it at the end, one by one, rising past her. Only drawn, on the paper canvas, additively.
/// </summary>
public partial class LostSwarmView : Node3D
{
    const int Most = 48;
    /// <summary>The strongest light of the family (the display canvas's scale): under her bell's.</summary>
    const float Bright = 0.7f;
    /// <summary>How deep they sink as a dive begins, and how far under her plane a pulse lies (m).</summary>
    const float SinkTo = 6.5f, PulseUnder = 1.2f;
    /// <summary>The Moon's gonad gone out: how many lights show there, and how long they take to fade (s).</summary>
    const int Embers = 3;
    const float EmberFall = 2.4f;
    /// <summary>The end (s): the first light leaves the Moon, the time between two, how long one takes to rise past her, and how high it goes (m); and how much brighter they are than before.</summary>
    const float First = 1.1f, Apart = 0.36f, Rising = 3.4f, RiseTo = 9f, Freed = 1.4f;
    /// <summary>How long the end plays before the dive's summary (s).</summary>
    public const float EndSeconds = First + 11f * Apart + Rising;

    MultiMeshInstance2D? _under, _over;
    int _underCount, _overCount;
    object? _level;
    LostSwarm _swarm = null!;
    IReadOnlyList<LostSwarm.Kin> _family = null!;
    float _sinking = -1f, _freed, _ember = -1f;
    int _phase, _beats;
    SVec _start;

    /// <summary>A frame (<paramref name="origin"/>: the window's corner, sea metres; <paramref name="beats"/>: how often her bell has closed).</summary>
    public void Sync(PlaneWorld world, OpenSea? sea, SVec origin, Camera3D camera, ulong seed, int depth, int beats, float dt)
    {
        var her = world.Player.Position + origin;
        if (!ReferenceEquals(_level, world))
        {
            _level = world;
            _swarm = new LostSwarm(seed, depth);
            _family = LostSwarm.Family(seed);
            // (Not as a dive is taken up again.)
            _sinking = depth == 1 && world.Tick < 30 ? 0f : -1f;
            _start = her;
            _freed = 0f;
            _ember = -1f;
            _phase = world.Boss?.Phase ?? 0;
            _beats = beats;
        }
        _underCount = _overCount = 0;
        _under = Mesh(_under, PaperLayers.Order(1));
        _over = Mesh(_over, PaperLayers.Order(-1));
        float view = camera.Size;

        if (_sinking >= 0f)
        {
            _sinking += dt;
            Sink(origin, view);
            if (_sinking > LostSwarm.SinkSeconds + 0.1f) _sinking = -1f;
        }
        if (sea is { Finite: not null } && !world.Map.FinalArena && !world.Map.SilentApproach)
        {
            _swarm.Step(dt, her, world.Player.Velocity, !world.BeamOn && !world.Defeated, beats != _beats, view * 0.5f, p => world.Clear(p - origin, 1.2f));
            foreach (var light in _swarm.Lights)
            {
                // (Out from her the screen goes out of focus, passage_frame's defocus: there a light must be wider and
                // stronger, or it blurs away to nothing.)
                float soft = Mathf.SmoothStep(0.2f, 0.55f, SVec.Distance(light.At, her) / view);
                Draw(light.At - origin, light.Tone, light.Glow * (1f + 0.9f * soft), light.Size * (1f + soft), PulseUnder, view);
            }
        }
        _beats = beats;
        if (world.Boss is { HollowMoon: not null } moon) InTheMoon(world, moon, view, dt);

        if (_under is not null) _under.Multimesh.VisibleInstanceCount = _underCount;
        if (_over is not null) _over.Multimesh.VisibleInstanceCount = _overCount;
    }

    /// <summary>The family sinking away under the place she landed at, going out one by one.</summary>
    void Sink(SVec origin, float view)
    {
        for (int i = 0; i < _family.Count; i++)
        {
            var kin = _family[i];
            float t = _sinking / kin.Out;
            if (t >= 1f) continue;
            float glow = Mathf.SmoothStep(0f, 0.5f, _sinking) * (1f - Mathf.SmoothStep(0.7f, 1f, t));
            var sway = new SVec(Mathf.Sin(_sinking * 0.9f + i * 2.1f), Mathf.Cos(_sinking * 0.7f + i * 1.3f)) * 0.35f;
            Draw(_start - origin + kin.Offset * (1f - 0.25f * t) + sway, kin.Tone, kin.Strength * glow, kin.Size * (1f - 0.55f * t), Mathf.Lerp(0.6f, SinkTo, t * (2f - t)), view);
        }
    }

    /// <summary>What shows of the family in the Hollow Moon: a few as a gonad goes out, all of them as it is freed.</summary>
    void InTheMoon(PlaneWorld world, PlaneBoss moon, float view, float dt)
    {
        if (moon.Phase != _phase)
        {
            if (moon.Phase > _phase && _phase > 0) _ember = 0f;
            _phase = moon.Phase;
        }
        if (_ember >= 0f && !moon.Freed)
        {
            // Where the gonad was (hollow_moon_bell_shared: they go out from the last).
            float a = Mathf.Pi * (0.25f + 0.5f * (5 - _phase));
            var gonad = moon.Position + new SVec(Mathf.Cos(a), Mathf.Sin(a)) * moon.Radius * 0.43f;
            for (int i = 0; i < Embers; i++)
            {
                var kin = _family[(_phase * Embers + i) % _family.Count];
                float turn = i * Mathf.Tau / Embers + _ember * 0.5f;
                float glow = LostSwarm.Glow(_ember - 0.25f * i, EmberFall);
                Draw(gonad + new SVec(Mathf.Cos(turn), Mathf.Sin(turn)) * (0.4f + 0.12f * _ember), kin.Tone, Freed * glow, 0.75f, 0f, view);
            }
            _ember += dt;
            if (_ember > EmberFall + LostSwarm.Rise + 0.25f * Embers) _ember = -1f;
        }
        if (!moon.Freed) return;
        _freed += dt;
        var her = world.Player.Position;
        var way = her - moon.Position;
        way = way.LengthSquared() > 4f ? SVec.Normalize(way) : -SVec.UnitY;
        var side = new SVec(-way.Y, way.X);
        for (int i = 0; i < _family.Count; i++)
        {
            var kin = _family[i];
            float t = (_freed - First - i * Apart) / Rising;
            if (t is <= 0f or >= 1f) continue;
            // Out of the ink where it was, by her on its own side, and on up over her.
            var from = moon.Position + SVec.Normalize(kin.Offset) * moon.Radius * 0.4f;
            float beside = (i % 2 == 0 ? 1f : -1f) * (1.1f + 0.35f * kin.Offset.Length());
            var to = her + way * 5f + side * beside;
            float along = t * t * (3f - 2f * t);
            var at = SVec.Lerp(from, to, along) + side * (0.5f * Mathf.Sin(t * 5f + i));
            float glow = Mathf.SmoothStep(0f, 0.12f, t) * (1f - Mathf.SmoothStep(0.72f, 1f, t));
            Draw(at, kin.Tone, Freed * glow * Mathf.Max(kin.Strength, 0.6f), kin.Size * 0.8f, -RiseTo * t * t, view);
        }
    }

    void Draw(SVec at, int tone, float glow, float size, float under, float view)
    {
        bool over = under <= 0f;
        ref int count = ref over ? ref _overCount : ref _underCount;
        if ((over ? _over : _under)?.Multimesh is not { } mesh || glow <= 0.003f || count == Most) return;
        float half = size + PaperLayers.Blur(under, view);
        var colour = LostSwarm.Tones[tone];
        mesh.SetInstanceTransform2D(count, PaperLayers.Seen(new Transform2D(0f, new Vector2(at.X, at.Y)).ScaledLocal(Vector2.One * 2f * half), under));
        mesh.SetInstanceColor(count, new Color(colour.X, colour.Y, colour.Z));
        mesh.SetInstanceCustomData(count++, new Color(glow * Bright, size / half, under, 0f));
    }

    /// <summary>One of its two meshes on the paper canvas (under her and over her; none while it does not draw).</summary>
    MultiMeshInstance2D? Mesh(MultiMeshInstance2D? had, int order)
    {
        var root = PaperActorCanvas.Root(this);
        if (had is not null && IsInstanceValid(had))
        {
            if (had.GetParent() == root) return had;
            had.QueueFree();
        }
        if (root is null) return null;
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseColors = true, UseCustomData = true,
            Mesh = PlanarEffects.Quad, InstanceCount = Most, VisibleInstanceCount = 0,
            // (Its lights are strewn over the whole sea: never culled by where the first of them were.)
            CustomAabb = new Aabb(new Vector3(-100000f, -100000f, -1f), new Vector3(200000f, 200000f, 2f)) };
        var made = new MultiMeshInstance2D { Multimesh = mesh, ZIndex = order,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_swarm_light.gdshader") } };
        root.AddChild(made);
        return made;
    }
}
