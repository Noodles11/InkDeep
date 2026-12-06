using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The nearest uncollected pearl sends a brief directional ripple across the water toward Clementine, once every
/// CallEvery seconds (0.162.0: only the nearest, and less dust on its tail).
/// </summary>
public partial class PearlCallView : Node3D
{
    const int MostCalls = 1;
    const float CallEvery = 2f, ScanSpacing = 0.24f, Fade = 0.21f;
    // Keep the arc's geometry in step with the refraction in topdown_post.gdshader.
    const float ArcHalfWidth = 2.8f, ArcSweep = 0.96f;
    const float DustInterval = 0.09f;

    sealed class Ripple(object source, Vector2 start, Vector2 forward, float travel)
    {
        public readonly object Source = source;
        public readonly float Travel = travel;
        public Vector2 Start = start, At = start, Forward = forward;
        public float Age, Dust;
    }

    readonly MagicParticles _dust = new(256);
    readonly List<Ripple> _active = new(MostCalls);
    float _time, _nextScan, _nextCall;

    // x, z, direction angle and strength. One entry per visible arc (sized to topdown_post's pearl_calls[3]).
    public Vector4[] Fronts { get; } = new Vector4[3];
    public int Count { get; private set; }

    public override void _Ready() => AddChild(_dust);

    public void Clear()
    {
        HideCalls();
        _time = _nextScan = _nextCall = 0f;
    }

    public void HideCalls()
    {
        _active.Clear();
        _dust.Clear();
        Count = 0;
        Visible = false;
    }

    public void Shift(Vector3 by)
    {
        var plane = new Vector2(by.X, by.Z);
        foreach (var call in _active)
        {
            call.Start += plane;
            call.At += plane;
        }
        _dust.Shift(by);
    }

    public void Step(PlaneWorld world, Vector3 levelOrigin, Vector3 bell, Camera3D camera, float dt, bool refract)
    {
        Visible = true;
        _time += dt;
        var her = new Vector2(bell.X, bell.Z);
        float height = levelOrigin.Y + LevelMap.SwimBand + 0.4f;
        Count = 0;
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            var call = _active[i];
            call.Age += dt;
            if (!Waiting(call.Source) || call.Age >= call.Travel + Fade)
            {
                _active.RemoveAt(i);
                continue;
            }

            var before = call.At;
            float t = Mathf.Min(call.Age / call.Travel, 1f);
            if (call.Age - dt < call.Travel)
            {
                // Cover most of the gap quickly, then settle as the front reaches her.
                float progress = 1f - (1f - t) * (1f - t);
                call.At = call.Start.Lerp(her, progress);
                var heading = her - call.Start;
                if (heading.LengthSquared() > 0.01f) call.Forward = heading.Normalized();
            }
            float fade = 1f - Mathf.Clamp((call.Age - call.Travel) / Fade, 0f, 1f);
            if (refract)
            {
                float strength = 0.45f * Mathf.SmoothStep(0f, 0.12f, call.Age) * fade * (1f - 0.42f * t);
                Fronts[Count++] = new Vector4(call.At.X, call.At.Y, call.Forward.Angle(), strength);
            }
            call.Dust += dt;
            if (call.Dust >= DustInterval && fade > 0.45f)
            {
                call.Dust %= DustInterval;
                LeaveDust(before.Lerp(call.At, 0.55f), call.Forward, height, fade);
            }
        }
        _dust.Tick(dt, camera.GlobalBasis);

        if (_time >= _nextScan && _active.Count < MostCalls)
            Listen(world, her, levelOrigin, height, camera);
    }

    static bool Waiting(object source) => source switch
    {
        PlanePearl pearl => !pearl.Taken && !pearl.Absorbing,
        ShopStand stand => !stand.Sold && stand.Kind is StandKind.Pearl or StandKind.Deal,
        _ => false,
    };

    void Listen(PlaneWorld world, Vector2 her, Vector3 origin, float height, Camera3D camera)
    {
        _nextScan = _time + ScanSpacing;
        if (_time < _nextCall) return;
        // Only the nearest calls.
        object? next = null;
        Vector2 from = default;
        float best = float.MaxValue;
        void Hear(object source, System.Numerics.Vector2 at)
        {
            if (!Waiting(source)) return;
            var worldAt = new Vector2(at.X + origin.X, at.Y + origin.Z);
            float d = her.DistanceSquaredTo(worldAt);
            if (d < 1f || d >= best) return;
            next = source;
            from = worldAt;
            best = d;
        }
        // A clam's pearl is already in Pearls, even before its shell opens.
        foreach (var pearl in world.Pearls) Hear(pearl, pearl.Position);
        foreach (var stand in world.Stands) Hear(stand, stand.Position);
        if (next is null) return;
        var direction = (from - her).Normalized();
        float distance = her.DistanceTo(from);
        float reach = distance;
        var localHer = her - new Vector2(origin.X, origin.Z);
        // On the open reef, the simulation window moves with her. Its edges are not the reef's edges.
        if (!world.Options.OpenSea)
            reach = Mathf.Min(reach, ReefEdge(localHer, direction, world.Map.Size));
        reach = ScreenEdge(camera, her, direction, height, reach);
        if (reach < distance)
            reach = LastWater(world.Map, localHer, direction, reach);
        if (reach < 0.8f) return;
        _nextCall = _time + CallEvery;
        var call = new Ripple(next, her + direction * reach, -direction, Mathf.Clamp(reach / 27f, 0.35f, 0.92f));
        _active.Add(call);
    }

    static float ReefEdge(Vector2 at, Vector2 direction, float size)
    {
        float x = Mathf.IsZeroApprox(direction.X) ? float.PositiveInfinity : ((direction.X > 0f ? size : 0f) - at.X) / direction.X;
        float y = Mathf.IsZeroApprox(direction.Y) ? float.PositiveInfinity : ((direction.Y > 0f ? size : 0f) - at.Y) / direction.Y;
        return Mathf.Max(0f, Mathf.Min(x, y));
    }

    static float LastWater(LevelMap map, Vector2 at, Vector2 direction, float reach)
    {
        bool Open(float distance)
        {
            var point = at + direction * distance;
            return map.IsOpen(new System.Numerics.Vector2(point.X, point.Y));
        }
        if (Open(reach)) return reach;
        float dry = reach;
        for (float water = reach - 0.35f; water > 0f; water -= 0.35f)
        {
            if (!Open(water))
            {
                dry = water;
                continue;
            }
            for (int i = 0; i < 4; i++)
            {
                float test = (water + dry) * 0.5f;
                if (Open(test)) water = test;
                else dry = test;
            }
            return water;
        }
        return 0f;
    }

    static float ScreenEdge(Camera3D camera, Vector2 her, Vector2 direction, float height, float reach)
    {
        var view = camera.GetViewport().GetVisibleRect();
        // A little inset keeps the first glint visible when the front is travelling flat along an edge.
        float inset = Mathf.Min(12f, Mathf.Min(view.Size.X, view.Size.Y) * 0.025f);
        var within = view.Grow(-inset);
        var coarse = view.Grow(Mathf.Min(view.Size.X, view.Size.Y) * 0.45f);
        bool Seen(float distance)
        {
            var at = her + direction * distance;
            var world = new Vector3(at.X, height, at.Y);
            if (camera.IsPositionBehind(world)) return false;
            var screen = camera.UnprojectPosition(world);
            // Fisheye's inverse is designed for points near the screen, not arbitrarily far into the reef.
            return coarse.HasPoint(screen) && within.HasPoint(Fisheye.Shown(screen, view.Size));
        }
        if (Seen(reach)) return reach;
        float near = 0f, far = reach;
        for (int i = 0; i < 16; i++)
        {
            float test = (near + far) * 0.5f;
            if (Seen(test)) near = test;
            else far = test;
        }
        return near;
    }

    void LeaveDust(Vector2 at, Vector2 forward, float height, float fade)
    {
        var side = new Vector2(-forward.Y, forward.X);
        for (int i = -1; i <= 1; i++)
        {
            float across = (i * 2.6f + _dust.RandRange(-0.3f, 0.3f)) / 3.6f;
            var point = at + side * (across * ArcHalfWidth) - forward * (across * across * ArcSweep + _dust.RandRange(0f, 0.24f));
            var drift = -forward * _dust.RandRange(0.15f, 0.9f) + side * (across * 0.5f);
            _dust.Emit(new Vector3(point.X, height + _dust.RandRange(-0.04f, 0.18f), point.Y),
                new Vector3(drift.X, 0.15f, drift.Y), _dust.RandRange(0.16f, 0.29f),
                fade * _dust.RandRange(0.075f, 0.14f));
        }
    }
}
