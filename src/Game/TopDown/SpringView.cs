using System.Collections.Generic;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// The light springs (docs/CORRUPTION.md, 0.420.0): each lies in a cave under a round hole in the overhang
/// (FiniteReef.Well), and the light that falls through the hole is the way to her next upgrade. It is an eclipse the
/// other way round: a disc of light as wide as the spring slides in over it from the north-west as she banks, and only
/// where the two overlap is lit (light_level's reef_well_light, so the reef there is uncovered as by any light); the lit
/// share of the spring is the share of the threshold. Whole, it is an upgrade; the upgrade taken, it calmly goes out.
/// (0.421.0) Her emblem, the four gonads alone, is cut out of that disc and comes in with it: dark openings in the light, that
/// glow only in her beam (canvas_well_emblem). Round the
/// spring's rim a streak of light always runs, a shot's tail behind it and three lumens flickering at its head (to look
/// at, not to gather): once round a second, twice while she banks. Then, too, motes leave her bell and sparkles rise.
/// </summary>
public partial class SpringView : Node3D
{
    sealed class View
    {
        public required LightSpring Spring;
        public MeshInstance2D? Emblem;
        public float Glow, Spark, Halo, Turn;
        public bool Woken;
    }

    /// <summary>The whole circle's going out once its upgrade is taken, and how long it stands whole before the popup (seconds).</summary>
    const float WaneSeconds = 2.6f, WholeSeconds = 0.5f;
    /// <summary>It starts to go out a little after the popup's ink has cleared off it (over 1: whole still).</summary>
    const float WaneFrom = 1.2f;
    /// <summary>How fast the shown share follows the bank (a share a second).</summary>
    const float FillSpeed = 0.6f;
    /// <summary>Where the disc of light comes in from (the light over the reef falls from the north-west).</summary>
    static readonly Vector2 MoonFrom = new Vector2(-0.45f, -0.89f).Normalized();
    /// <summary>The runner: turns a second (twice that while she banks), and its tail's width (a share of a shot's), life
    /// (s) and strength.</summary>
    const float Turns = 1f, TailWidth = 0.9f, TailLife = 0.34f, TailStrength = 1.4f;
    static readonly Color TailInk = new(1f, 0.93f, 0.74f);

    readonly List<View> _views = new();
    ShaderMaterial _emblem = null!;
    FxParticles _sparkles = null!;
    LightTrails _tail = null!;
    GlyphBatch _lumens = null!;
    float _clock;
    float _shown, _wane, _whole;
    int _taken = -1;

    /// <summary>The share of the way to her next upgrade (0..1), or below 0 when every stat is at its top: no light then.</summary>
    public float Progress = -1f;
    /// <summary>The upgrades she has taken: one more, and the whole circle goes out.</summary>
    public int Upgrades;
    /// <summary>The upgrade popup is over the sea: the circle waits whole under it, so its going out is seen.</summary>
    public bool Covered;
    /// <summary>The circle has stood whole long enough to be seen: the upgrade may open.</summary>
    public bool Whole => _whole >= WholeSeconds;
    /// <summary>How much light falls through the hole (0..1), for the glow it throws round it under the overhang (ReefDarkness).</summary>
    public float Falling { get; private set; }
    /// <summary>Where the runner on the rim is (a map's point): it lights the reef round it (ReefDarkness).</summary>
    public System.Numerics.Vector2? Runner { get; private set; }

    public override void _Ready()
    {
        _emblem = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_well_emblem.gdshader") };
        _sparkles = new FxParticles(384, additive: true);
        AddChild(_sparkles);
        AddChild(_tail = new LightTrails());
        _lumens = new GlyphBatch(this, 16, lumens: true);
    }

    /// <summary>An open level's window moved on by <paramref name="by"/> (sea metres): the runner's tail goes with the world.</summary>
    public void Shift(System.Numerics.Vector2 by) => _tail.Shift(new Vector3(-by.X, 0f, -by.Y));

    /// <summary>The runner on the rim: on by this frame's turn, its tail laid behind it, its three lumens at its head.</summary>
    void Run(View v, float dt, Basis facing)
    {
        const float step = 0.12f;
        float turn = Mathf.Tau * Turns * (1f + v.Glow) * dt;
        int steps = Mathf.Clamp(Mathf.CeilToInt(turn / step), 1, 64);
        Vector3 At(float a, float off) => new(v.Spring.Position.X + Mathf.Cos(a) * (SpringTuning.Radius + off), LevelMap.SwimBand + LightMote.Lift,
            v.Spring.Position.Y + Mathf.Sin(a) * (SpringTuning.Radius + off));
        for (int i = 0; i < steps; i++) _tail.Follow(v, At(v.Turn += turn / steps, 0f), TailInk, TailStrength, TailWidth, TailLife);
        v.Turn = Mathf.PosMod(v.Turn, Mathf.Tau);
        Runner = new System.Numerics.Vector2(At(v.Turn, 0f).X, At(v.Turn, 0f).Z);
        // Three lumens in a small huddle, turning slowly, each flickering on its own beat.
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 3; i++)
            {
                float a = _clock * 2.1f + i * Mathf.Tau / 3f;
                float flicker = 0.5f + 0.5f * Mathf.Sin(_clock * (11f + 2.3f * i) + i * 2.1f) * Mathf.Sin(_clock * (4.7f + i));
                var at = At(v.Turn + 0.11f * Mathf.Cos(a), 0.33f * Mathf.Sin(a));
                var ink = (i == 1 ? MagicParticles.Ecru : MagicParticles.White) with { A = 0.35f + 0.65f * flicker };
                if (pass == 0) _lumens.Add(at, facing, 2.8f * (0.85f + 0.15f * flicker), 2, ink);
                else _lumens.Add(at, facing, 0.72f * (0.7f + 0.4f * flicker), i == 1 ? 0 : 1, ink);
            }
    }

    public override void _ExitTree() => Dark();

    static void Dark()
    {
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_well"), Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_well_moon"), Vector4.Zero);
    }

    /// <summary>A new level: its springs, if any.</summary>
    public void Show(PlaneWorld world)
    {
        foreach (var v in _views) v.Emblem?.QueueFree();
        _views.Clear();
        _sparkles.Clear();
        _tail.Clear();
        _lumens.Clear();
        Runner = null;
        foreach (var spring in world.Springs) _views.Add(new View { Spring = spring, Woken = spring.Found });
        Falling = 0f;
        Dark();
    }

    /// <summary>How far apart (in radii) two equal circles stand when they share this much of their area (1 → 0, 0 → 2).</summary>
    static float Apart(float share)
    {
        float near = 0f, far = 1f;
        for (int i = 0; i < 14; i++)
        {
            float x = (near + far) * 0.5f;
            if (2f / Mathf.Pi * (Mathf.Acos(x) - x * Mathf.Sqrt(1f - x * x)) > share) near = x;
            else far = x;
        }
        return near + far;
    }

    void StepCircle(float dt)
    {
        // (The first frame, or another jelly's levels: nothing was earned here.)
        if (_taken >= 0 && Upgrades > _taken && _shown > 0.99f) _wane = WaneFrom;
        _taken = Upgrades;
        if (_wane > 0f)
        {
            if (!Covered) _wane = Mathf.MoveToward(_wane, 0f, dt / WaneSeconds);
            // (What passed the threshold comes in afresh.)
            _shown = _wane > 0f ? 1f : 0f;
        }
        else _shown = Mathf.MoveToward(_shown, Mathf.Max(Progress, 0f), dt * FillSpeed);
        _whole = _wane <= 0f && _shown >= 1f ? _whole + dt : 0f;
    }

    /// <summary>A frame: each spring's emblem and light, and its sparkles (round her bell, at her, while she banks).</summary>
    public void Sync(float dt, Camera3D? camera, Vector3 her, PlaneWorld world)
    {
        StepCircle(dt);
        _clock += dt;
        _lumens.Begin();
        var root = PaperActorCanvas.Root(this);
        foreach (var v in _views)
        {
            var at = v.Spring.Position;
            float r = SpringTuning.Radius;
            v.Glow = Mathf.MoveToward(v.Glow, v.Spring.Banking ? 1f : 0f, dt * 2.5f);
            float bright = _wane > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Min(_wane, 1f)) : 1f;
            var moon = new Vector2(at.X, at.Y) + MoonFrom * (r * Apart(_shown));
            Falling = _shown * bright;
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_well"), new Vector4(at.X, at.Y, r, 1f));
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_well_moon"), new Vector4(moon.X, moon.Y, _shown > 0.001f ? bright * (0.85f + 0.15f * v.Glow) : 0f, 0f));
            Emblem(v, root, moon);
            if (camera is not null) Run(v, dt, camera.GlobalBasis);
            if (v.Spring.Found && !v.Woken)
            {
                // Found: a burst of sparkles.
                v.Woken = true;
                for (int i = 0; i < 60; i++)
                {
                    float a = _sparkles.RandRange(0f, Mathf.Tau), d = Mathf.Sqrt(_sparkles.RandRange(0f, 1f)) * r;
                    var col = _sparkles.RandRange(0f, 1f) < 0.5f ? new Color(1f, 0.88f, 0.55f) : new Color(1f, 0.97f, 0.88f);
                    _sparkles.Emit(new Vector3(at.X + Mathf.Cos(a) * d, LevelMap.SwimBand, at.Y + Mathf.Sin(a) * d), new Vector3(0f, _sparkles.RandRange(1.5f, 3.5f), 0f) + _sparkles.RandDir() * 0.5f,
                        _sparkles.RandRange(1f, 2f), _sparkles.RandRange(0.08f, 0.16f), 0.01f, col, col with { A = 0f }, drag: 0.6f, buoyancy: 0.4f);
                }
            }
            // While she banks (0.256.0), her light leaves her bell as a swarm of moths: motes flitting up and away, fading
            // as they go (only while lumens actually pour out, not as the glow eases off).
            v.Halo += dt * 70f * (v.Spring.Banking ? 1f : 0f);
            while (v.Halo >= 1f)
            {
                v.Halo -= 1f;
                float a = _sparkles.RandRange(0f, Mathf.Tau);
                var round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var c0 = _sparkles.RandRange(0f, 1f) < 0.65f ? new Color(1f, 0.86f, 0.5f) : new Color(1f, 0.97f, 0.85f);
                // Each moth its own way: a slant off her bell, up, with a sideways flit; some spin as they go.
                var flit = round * _sparkles.RandRange(0.6f, 1.6f) + _sparkles.RandDir() * 0.6f;
                _sparkles.Emit(her + round * _sparkles.RandRange(0.1f, 0.4f) + Vector3.Up * 0.2f, flit + Vector3.Up * _sparkles.RandRange(1.8f, 3.2f),
                    _sparkles.RandRange(0.9f, 1.6f), _sparkles.RandRange(0.13f, 0.21f), 0.03f, c0, c0 with { A = 0f }, drag: 0.9f, buoyancy: 0.9f,
                    spin: _sparkles.RandRange(-9f, 9f));
            }
            // Sparkles rise from the floor while she banks.
            v.Spark += dt * 34f * v.Glow;
            while (v.Spark >= 1f)
            {
                v.Spark -= 1f;
                float a = _sparkles.RandRange(0f, Mathf.Tau), d = Mathf.Sqrt(_sparkles.RandRange(0f, 1f)) * r * 0.85f;
                var c0 = _sparkles.RandRange(0f, 1f) < 0.6f ? new Color(1f, 0.85f, 0.5f) : new Color(1f, 0.97f, 0.88f);
                _sparkles.Emit(new Vector3(at.X + Mathf.Cos(a) * d, LevelMap.SwimBand, at.Y + Mathf.Sin(a) * d), new Vector3(0f, _sparkles.RandRange(0.8f, 2.2f), 0f) + _sparkles.RandDir() * 0.25f,
                    _sparkles.RandRange(1.4f, 2.6f), _sparkles.RandRange(0.06f, 0.14f), 0.01f, c0, c0 with { A = 0f }, drag: 0.4f, buoyancy: 0.5f);
            }
        }
        if (camera is not null) _sparkles.Tick(dt, camera.GlobalBasis);
        _lumens.Draw();
        _tail.Step(dt, _clock, camera);
    }

    /// <summary>The emblem in the disc of light's openings, on the paper canvas under everything that swims (none while the camera is tilted).</summary>
    void Emblem(View v, Node2D? root, Vector2 moon)
    {
        if (root is null)
        {
            if (v.Emblem is not null) v.Emblem.Visible = false;
            return;
        }
        if (v.Emblem is null || v.Emblem.GetParent() != root)
        {
            v.Emblem?.QueueFree();
            root.AddChild(v.Emblem = new MeshInstance2D { Mesh = PlanarEffects.Quad, Material = _emblem, ZIndex = -1, Scale = Vector2.One * (2f * SpringTuning.Radius) });
        }
        v.Emblem.Visible = true;
        v.Emblem.Position = moon;
    }
}
