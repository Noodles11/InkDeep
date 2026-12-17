using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>A moving pressure front, in world metres and seconds. Positive snap expands, negative snap draws in.</summary>
public readonly record struct WaterRipple(Vector2 Position, Vector2 Heading, float Strength, float Reach, float Life,
    float Snap, float StartRadius, float[]? Outline, int Id, float Age = 0f)
{
    public const int OutlineSamples = 16;
    /// <summary>How much an outward ripple's push has lost by its reach: e^−Damping of it (topdown_post's swells alike).</summary>
    public const float Damping = 1.6f;
    public bool Inward => Snap < 0f;
    public float Progress => Math.Clamp(Age / Life, 0f, 1f);

    public float OriginRadius(Vector2 direction)
    {
        if (Outline is null) return StartRadius;
        float sample = MathF.Atan2(direction.Y, direction.X) * (OutlineSamples / MathF.Tau);
        if (sample < 0f) sample += OutlineSamples;
        int i = (int)sample;
        return MathUtil.Lerp(Outline[i % OutlineSamples], Outline[(i + 1) % OutlineSamples], sample - i);
    }

    public Vector2 FlowAt(Vector2 point)
    {
        var off = point - Position;
        float distance = off.Length();
        if (distance < 1e-4f || distance > Reach + 3f) return Vector2.Zero;
        var radial = off / distance;
        float t = Progress, left = 1f - t, power = MathF.Abs(Snap);
        float start = OriginRadius(radial);
        float moving = 1f - MathF.Pow(left, power);
        float front = MathUtil.Lerp(start, Reach + (start - StartRadius) * 0.62f, moving);
        if (Inward)
        {
            front = MathUtil.Lerp(Reach, 0.05f, MathF.Pow(t, 1f / power));
            if (power >= 8f) front = MathF.Abs(Reach * (1f - (1f + left * left * (1.55f - 2.55f * left)))) + 0.05f;
        }
        float width = (0.35f + 0.55f * t) * MathF.Sqrt(Reach / 2.6f);
        float across = (distance - front) / (width * (distance > front ? 0.6f : 1.3f));
        if (MathF.Abs(across) > 2.7f) return Vector2.Zero;
        float directional = Heading == Vector2.Zero ? 1f : 0.45f + 0.55f * MathF.Max(0f, -Vector2.Dot(radial, Heading));
        float decay = Inward ? MathF.Sin(MathF.PI * t) : left * left;
        // Pressure weakens as the front spreads, and the water takes its energy as it runs (0.252.0): out at its reach it
        // carries a fifth of what it set off with. Avoid a point impulse at its centre.
        float spread = MathF.Sqrt(MathF.Max(0.35f, start) / MathF.Max(front, MathF.Max(0.35f, start)));
        float spent = Inward ? 1f : MathF.Exp(-Damping * MathF.Max(front - start, 0f) / Reach);
        float flow = Strength * 1.35f * MathF.Exp(-across * across) * directional * decay * spread * spent * MathUtil.Smoothstep(distance / 0.22f);
        return radial * (Inward ? -flow : flow);
    }
}

public readonly record struct WakeStroke(object Body, Vector2 Head, Vector2 Tail, Vector2 Direction, float HeadSpeed, float TailSpeed, float Width)
{
    public Vector2 FlowAt(Vector2 point)
    {
        var span = Tail - Head;
        var off = point - Head;
        float t = Math.Clamp(Vector2.Dot(off, span) / MathF.Max(span.LengthSquared(), 1e-6f), 0f, 1f);
        float distance = (off - span * t).Length();
        return Direction * (MathUtil.Smoothstep(1f - distance / Width) * MathUtil.Lerp(HeadSpeed, TailSpeed, t));
    }
}

/// <summary>Local water velocity from moving bodies and pressure waves. The simulation owns its clock and positions.</summary>
public sealed class WaterMotion
{
    public const int MaxRipples = 16;
    // (0.281.0: metre cells over the same 96 m, and a path point every 1/16 s (was 1/32; still every 0.4 m when fast):
    // a body asks a quarter as many strokes as before, the slowest part of the water.)
    const int GridSize = 96;
    const float Cell = 1f, Spread = 0.36f, SampleInterval = 1f / 16f;
    const float LeastSpeed = 0.12f, FullSpeed = 6f;

    sealed class Wake
    {
        public readonly List<(Vector2 At, float AtTime)> Path = new(25);
        public float Radius, Gain, Life;
    }

    readonly Dictionary<object, Wake> _wakes = new();
    readonly Dictionary<object, (Vector2 Velocity, float Time)> _drift = new();
    readonly List<object> _expired = new();
    readonly List<WaterRipple> _ripples = new(MaxRipples);
    readonly List<WakeStroke> _strokes = new();
    readonly List<int>?[] _cells = new List<int>[GridSize * GridSize];
    readonly List<int> _usedCells = new();
    readonly List<int> _cutOff = new();
    Vector2 _origin, _centre;
    float _time, _swimSpeed, _cooldown;
    int _nextRipple;
    Vector2 _swimHeading;
    bool _dashing;

    public IReadOnlyList<WaterRipple> Ripples => _ripples;
    public IReadOnlyList<WakeStroke> Strokes => _strokes;

    public int AddRipple(Vector2 at, float strength, float reach, float life, float snap = 2f,
        float startRadius = 0.25f, float[]? outline = null, Vector2 heading = default)
    {
        if (_ripples.Count == MaxRipples) _ripples.RemoveAt(0);
        int id = ++_nextRipple;
        _ripples.Add(new WaterRipple(at, heading, Math.Clamp(strength, 0f, 2f), MathF.Max(reach, startRadius + 0.18f),
            MathF.Max(life, 0.05f), snap, startRadius, outline, id));
        return id;
    }

    public void FitRipple(int id, Vector2 at, float[] outline)
    {
        int i = _ripples.FindIndex(ripple => ripple.Id == id);
        if (i >= 0) _ripples[i] = _ripples[i] with { Position = at, Outline = outline };
    }

    internal void Tick(float dt, Vector2 centre)
    {
        _time += dt;
        _centre = centre;
        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            var wave = _ripples[i];
            float age = wave.Age + dt;
            if (age >= wave.Life) _ripples.RemoveAt(i);
            else _ripples[i] = wave with { Age = age };
        }
        if (_drift.Count == 0 || (int)(_time - dt) == (int)_time) return;
        foreach (var (body, state) in _drift)
            if (_time - state.Time > 0.5f) _expired.Add(body);
        foreach (var body in _expired) _drift.Remove(body);
        _expired.Clear();
    }

    internal void WatchSwim(Vector2 at, Vector2 velocity, bool dashing, float dt)
    {
        _cooldown -= dt;
        float speed = velocity.Length();
        var dir = speed > 1e-3f ? velocity / speed : Vector2.Zero;
        bool launch = speed > 1.8f && _swimSpeed < 0.8f;
        bool turn = _swimHeading != Vector2.Zero && Vector2.Dot(dir, _swimHeading) < 0.54f;
        if (dashing && !_dashing || _cooldown <= 0f && speed > 1.8f && (launch || turn))
        {
            AddRipple(at, dashing ? 1f : launch ? 0.5f : 0.4f, 2.6f, 0.7f, heading: dir);
            _cooldown = 0.28f;
            _swimHeading = dir;
        }
        if (speed > 1.8f) _swimHeading = Unit(Vector2.Lerp(_swimHeading, dir, MathF.Min(1f, 4f * dt)));
        _swimSpeed = speed;
        _dashing = dashing;
    }

    internal void Track(object body, Vector2 at, float radius, float gain = 0.85f, float life = 0.66f)
    {
        if (Vector2.DistanceSquared(at, _centre) > 44f * 44f) return;
        if (!_wakes.TryGetValue(body, out var wake)) _wakes[body] = wake = new Wake();
        wake.Radius = radius;
        wake.Gain = gain;
        wake.Life = life;
        if (wake.Path.Count > 0)
        {
            var last = wake.Path[^1];
            float elapsed = _time - last.AtTime;
            float distance = Vector2.Distance(at, last.At);
            if (distance < 0.003f) return;
            if (elapsed < SampleInterval && distance < 0.40f) return;
            if (distance > MathF.Max(3f, elapsed * 155f) || elapsed > 0.16f) wake.Path.Clear();
        }
        wake.Path.Add((at, _time));
    }

    internal void BakeWakes()
    {
        _origin = new Vector2(MathF.Floor(_centre.X / Cell), MathF.Floor(_centre.Y / Cell)) * Cell - new Vector2(GridSize * Cell * 0.5f);
        foreach (int i in _usedCells) _cells[i]!.Clear();
        _usedCells.Clear();
        _strokes.Clear();
        foreach (var (body, wake) in _wakes)
        {
            var path = wake.Path;
            int old = 0;
            while (old < path.Count && _time - path[old].AtTime > wake.Life) old++;
            if (old >= path.Count) { _expired.Add(body); continue; }
            if (old > 1) path.RemoveRange(0, old - 1);
            float behind = 0f, width = Math.Clamp(wake.Radius * 0.28f + 0.27f, 0.24f, 1.6f);
            float gain = Math.Clamp(MathF.Sqrt(wake.Radius / 0.55f), 0.32f, 1.25f) * wake.Gain;
            for (int i = path.Count - 1; i > 0; i--)
            {
                var (head, end) = path[i];
                var (tail, start) = path[i - 1];
                var way = head - tail;
                float len = way.Length();
                float speed = len / MathF.Max(end - start, 0.001f);
                if (len < 0.002f || speed <= LeastSpeed) continue;
                var along = way / len;
                var side = new Vector2(-along.Y, along.X);
                float near = wake.Radius * 0.65f + behind * Spread;
                behind += len;
                float far = wake.Radius * 0.65f + behind * Spread;
                float strength = gain * Math.Clamp((speed - LeastSpeed) / (FullSpeed - LeastSpeed), 0f, 1.45f);
                float a = strength * MathUtil.Smoothstep(1f - (_time - end) / wake.Life);
                float b = strength * MathUtil.Smoothstep(1f - (_time - start) / wake.Life);
                Add(new WakeStroke(body, head + side * near, tail + side * far, side, a, b, width));
                Add(new WakeStroke(body, head - side * near, tail - side * far, -side, a, b, width));
                // Entrained water travels with the swimmer, between the opposing lateral flows.
                Add(new WakeStroke(body, head, tail, along, a * 0.32f, b * 0.32f, width * 0.78f));
            }
        }
        foreach (var body in _expired) _wakes.Remove(body);
        _expired.Clear();
    }

    void Add(WakeStroke stroke)
    {
        int id = _strokes.Count;
        _strokes.Add(stroke);
        var low = (Vector2.Min(stroke.Head, stroke.Tail) - new Vector2(stroke.Width) - _origin) / Cell;
        var high = (Vector2.Max(stroke.Head, stroke.Tail) + new Vector2(stroke.Width) - _origin) / Cell;
        for (int y = Math.Max(0, (int)MathF.Floor(low.Y)); y < GridSize && y <= high.Y; y++)
        for (int x = Math.Max(0, (int)MathF.Floor(low.X)); x < GridSize && x <= high.X; x++)
        {
            int cell = y * GridSize + x;
            var strokes = _cells[cell] ??= new List<int>();
            if (strokes.Count == 0) _usedCells.Add(cell);
            strokes.Add(id);
        }
    }

    public Vector2 FlowAt(Vector2 point, object? body = null, Func<Vector2, Vector2, bool>? connected = null)
    {
        Vector2 flow = default, wake = default;
        foreach (var ripple in _ripples)
        {
            var part = ripple.FlowAt(point);
            if (part != Vector2.Zero && (connected?.Invoke(ripple.Position, point) ?? true)) flow += part;
        }
        var grid = (point - _origin) / Cell;
        if (grid.X is >= 0 and < GridSize && grid.Y is >= 0 and < GridSize && _cells[(int)grid.Y * GridSize + (int)grid.X] is { } entries)
        {
            // The strongest stroke that reaches the point. The line test (rock, kelp, pools: costly) is asked of the
            // strongest left, and of the next only if that one is cut off (0.266.0: asked of every stronger stroke met
            // in turn, it cost several milliseconds a frame among many swimmers).
            _cutOff.Clear();
            while (true)
            {
                int best = -1;
                Vector2 strongest = default;
                var strokes = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_strokes);
                foreach (int i in entries)
                {
                    ref readonly var s = ref strokes[i];
                    // (Most strokes in a cell pass well clear of the point: their box, widened by their width, tells.)
                    if (point.X < MathF.Min(s.Head.X, s.Tail.X) - s.Width || point.X > MathF.Max(s.Head.X, s.Tail.X) + s.Width
                        || point.Y < MathF.Min(s.Head.Y, s.Tail.Y) - s.Width || point.Y > MathF.Max(s.Head.Y, s.Tail.Y) + s.Width
                        || ReferenceEquals(s.Body, body) || _cutOff.Contains(i)) continue;
                    var local = s.FlowAt(point);
                    if (local.LengthSquared() > strongest.LengthSquared()) (best, strongest) = (i, local);
                }
                if (best < 0) break;
                if (connected?.Invoke(_strokes[best].Head, point) ?? true)
                {
                    wake = strongest;
                    break;
                }
                _cutOff.Add(best);
            }
        }
        return flow + wake * 0.82f;
    }

    internal Vector2 Drag(object body, Vector2 current, float radius, float dt)
    {
        var previous = _drift.TryGetValue(body, out var state) ? state.Velocity : Vector2.Zero;
        // At similar density, mass scales with volume and exposed area with radius squared.
        float response = 1f - MathF.Exp(-dt * 2.4f / MathF.Max(radius, 0.16f));
        var next = Vector2.Lerp(previous, current, response);
        if (next.LengthSquared() > 0.000016f) _drift[body] = (next, _time);
        else _drift.Remove(body);
        return next;
    }

    internal void Stop(object body) => _drift.Remove(body);

    internal void Clear()
    {
        _wakes.Clear();
        _drift.Clear();
        _ripples.Clear();
        _time = _cooldown = _swimSpeed = 0f;
        _swimHeading = Vector2.Zero;
        _dashing = false;
        BakeWakes();
    }

    internal void Shift(Vector2 by)
    {
        for (int i = 0; i < _ripples.Count; i++) _ripples[i] = _ripples[i] with { Position = _ripples[i].Position + by };
        foreach (var wake in _wakes.Values)
            for (int i = 0; i < wake.Path.Count; i++) wake.Path[i] = (wake.Path[i].At + by, wake.Path[i].AtTime);
        _centre += by;
        BakeWakes();
    }

    static Vector2 Unit(Vector2 v) => v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : Vector2.Zero;
}
