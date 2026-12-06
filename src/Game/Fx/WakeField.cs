using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.Fx;

/// <summary>Recent paths of moving bodies, baked as outward water displacement for the camera's refraction pass.</summary>
public sealed class WakeField
{
    const int Resolution = 192;
    const float Period = 0.66f, Spread = 0.36f, SampleInterval = 1f / 32f;
    const float LeastSpeed = 0.12f, FullSpeed = 6f;
    const float Plane = LevelMap.SwimBand + 0.4f;

    sealed class Trail
    {
        public readonly List<(Vector3 At, float Time)> Way = new();
        public float Radius, Gain, Life;
    }

    readonly Dictionary<object, Trail> _trails = new();
    readonly List<object> _expired = new();
    readonly object _armTip = new();
    readonly float[] _push = new float[Resolution * Resolution * 2];
    readonly byte[] _bytes = new byte[Resolution * Resolution * 2];
    Image? _image;
    float _time, _cell;
    SVec _centre, _offset;

    public ImageTexture? Texture { get; private set; }
    public Vector2 Origin { get; private set; }
    public float Span { get; private set; }
    public bool Active { get; private set; }

    public void Clear()
    {
        _trails.Clear();
        _time = 0f;
        Active = false;
    }

    public void Step(PlaneWorld world, Vector3 bell, Vector3? armTip, IEnumerable<(PlanePearl Pearl, Vector3 At)> pearls,
        SVec offset, Camera3D camera, float span, float dt, bool trackBodies)
    {
        _time += dt;
        _offset = offset;
        _centre = new SVec(bell.X, bell.Z);
        // Fit the tilted view while keeping each grid cell anchored in sea coordinates.
        Span = Math.Clamp(MathF.Ceiling(span / 8f) * 8f, 32f, 160f);
        _cell = Span / Resolution;
        if (trackBodies)
        {
            Track(world.Player, bell, world.Radius, 0.94f, Period + 0.09f);
            if (armTip is { } tip) Track(_armTip, tip, 0.16f, 0.63f, 0.30f);
            TrackBodies(world);
            foreach (var (pearl, at) in pearls) Track(pearl, at, 0.20f, 0.46f, 0.44f);
        }
        Bake(camera);
    }

    void TrackBodies(PlaneWorld world)
    {
        if (world.Prism)
            foreach (var part in world.PrismParts) Track(part, part.Position, world.Radius * PrismTuning.Size);

        foreach (var m in world.Murklings)
            if (m.Alive && !m.Budding) Track(m, m.Position, m.Activated ? m.Radius : 0.20f, m.Activated ? 0.90f : 0.42f);
        foreach (var m in world.Mobs)
            if (m.Alive) Track(m, m.Position, m.Radius);
        foreach (var w in world.Inkwardens)
            if (w.Alive) Track(w, w.Position, WardenTuning.Radius);
        foreach (var b in world.Blotters)
            if (b.Alive && b.Rise <= 0f) Track(b, b.Position, BlotterTuning.Radius);
        foreach (var t in world.Thumpsquirts)
            if (t.Alive) Track(t, t.Position, ThumpTuning.Radius, height: Plane + 1.5f * MathF.Sin(t.LeapT * MathF.PI));
        foreach (var l in world.Lashjaws)
            if (l.Alive && l.TongueOut) Track(l, l.Tip, 0.16f, 0.64f, life: 0.32f);
        if (world.Boss is { Landed: true } boss) Track(boss, boss.Position, boss.Radius, 0.92f, life: 0.80f);

        foreach (var f in world.Fish)
            if (!f.Gone) Track(f, f.Position, 0.35f, 0.68f);
        foreach (var f in world.ReefFish)
            if (!f.Gone) Track(f, f.Position, 0.27f, 0.66f, height: LevelMap.SwimBand - 0.25f);
        foreach (var f in world.Flounders)
            if (!f.Gone) Track(f, f.Position, FlounderTuning.Radius, 0.68f, height: LevelMap.SwimBand - 0.25f);
        foreach (var f in world.Fauna) Track(f, f.Position, 0.30f, 0.60f, height: LevelMap.SwimBand - 0.25f);

        foreach (var s in world.Shots)
            if (s.Life > 0f) Track(s, s.Position, s.Radius, s.Fast ? 0.44f : 0.66f, life: s.Fast ? 0.23f : 0.43f);
        foreach (var s in world.MurkShots)
            if (s.Life > 0f) Track(s, s.Position, s.Radius, 0.73f, life: 0.40f);
        foreach (var d in world.Darts)
            if (d.Life > 0f) Track(d, d.Position, d.Ball ? 0.25f : 0.11f, 0.60f, life: 0.28f);
        foreach (var b in world.Bombs)
            Track(b, b.Position, 0.37f, 0.73f, height: Plane + 2f * MathF.Sin(b.T * MathF.PI));
        foreach (var d in world.Debris)
        {
            if (!d.Landed && d.Timer >= 0.5f || d.Landed && d.Lain >= 1.5f) continue;
            float height = d.Landed ? Mathf.Lerp(LevelMap.SwimBand, world.Map.HeightAt(d.Position) + 0.15f, d.Lain / 1.5f)
                : LevelMap.SwimBand + 36f * d.Timer * d.Timer;
            Track(d, d.Position, 0.5f, 0.66f, height: height);
        }

        foreach (var v in world.Vaults)
            if (!v.Burst && !v.Suppressed && v.Height <= VaultTuning.Band) Track(v, v.Position, v.Radius, 0.55f, height: LevelMap.SwimBand + v.Height);
        foreach (var s in world.Shells)
            if (!s.Taken) Track(s, s.Position, 0.14f, 0.40f, life: 0.42f);
        foreach (var s in world.Specks)
            if (!s.Gone) Track(s, s.Position, 0.12f, 0.33f, life: 0.36f);
    }

    void Track(object key, SVec at, float radius, float gain = 0.85f, float life = Period, float height = Plane) =>
        Track(key, new Vector3(at.X, height, at.Y), radius, gain, life);

    void Track(object key, Vector3 at, float radius, float gain, float life)
    {
        float margin = Span * 0.5f + 6f;
        if (MathF.Abs(at.X - _centre.X) > margin || MathF.Abs(at.Z - _centre.Y) > margin) return;
        if (!_trails.TryGetValue(key, out var trail)) _trails[key] = trail = new Trail();
        trail.Radius = radius;
        trail.Gain = gain;
        trail.Life = life;
        at += new Vector3(_offset.X, 0f, _offset.Y);
        if (trail.Way.Count > 0)
        {
            var last = trail.Way[^1];
            float elapsed = _time - last.Time;
            float distance = at.DistanceTo(last.At);
            if (elapsed < SampleInterval && distance < 0.40f) return;
            // Start a new path after a respawn, jump cut, or a gap in observation. Fast shots can cross metres in a frame.
            if (elapsed > 0.15f || distance > MathF.Max(4f, elapsed * 150f)) trail.Way.Clear();
        }
        trail.Way.Add((at, _time));
    }

    void Bake(Camera3D camera)
    {
        var seaCentre = _centre + _offset;
        var corner = new SVec(MathF.Floor((seaCentre.X - Span * 0.5f) / _cell), MathF.Floor((seaCentre.Y - Span * 0.5f) / _cell)) * _cell;
        Origin = new Vector2(corner.X - _offset.X, corner.Y - _offset.Y);
        var eye = camera.GlobalPosition + new Vector3(_offset.X, 0f, _offset.Y);
        var sight = -camera.GlobalBasis.Z;
        bool parallel = camera.Projection == Camera3D.ProjectionType.Orthogonal;
        Active = false;
        Array.Clear(_push);
        foreach (var (key, trail) in _trails)
        {
            var way = trail.Way;
            int old = 0;
            while (old < way.Count && _time - way[old].Time > trail.Life) old++;
            // Keep one sample before the lifetime boundary so the tail end can fade within a segment.
            if (old >= way.Count)
            {
                _expired.Add(key);
                continue;
            }
            if (old > 1) way.RemoveRange(0, old - 1);
            if (way.Count < 2) continue;

            float behind = 0f;
            float width = Math.Clamp(trail.Radius * 0.28f + _cell * 1.1f, 0.24f, 1.60f);
            float gain = Math.Clamp(MathF.Sqrt(trail.Radius / 0.55f), 0.32f, 1.25f) * trail.Gain;
            var head = Project(way[^1].At);
            for (int i = way.Count - 1; i > 0; i--)
            {
                var start = way[i];
                var end = way[i - 1];
                var tail = Project(end.At);
                var direction = head - tail;
                float len = direction.Length();
                float speed = start.At.DistanceTo(end.At) / MathF.Max(start.Time - end.Time, 0.001f);
                if (len > 0.002f && speed > LeastSpeed)
                {
                    var along = direction / len;
                    var side = new SVec(-along.Y, along.X);
                    float near = trail.Radius * 0.65f + behind * Spread;
                    behind += len;
                    float far = trail.Radius * 0.65f + behind * Spread;
                    float strength = gain * MathF.Sqrt(Math.Clamp((speed - LeastSpeed) / (FullSpeed - LeastSpeed), 0f, 1f));
                    float a = strength * Fade(start.Time, trail.Life), b = strength * Fade(end.Time, trail.Life);
                    Stamp(head + side * near, tail + side * far, side, a, b, width);
                    Stamp(head - side * near, tail - side * far, -side, a, b, width);
                    // Soft churn in the middle keeps even a short wake readable as the swimmer sets off.
                    Stamp(head, tail, -along, a * 0.32f, b * 0.32f, width * 0.78f);
                }
                head = tail;
            }
        }
        foreach (var key in _expired) _trails.Remove(key);
        _expired.Clear();
        if (!Active) return;

        for (int i = 0; i < _push.Length; i++)
            _bytes[i] = (byte)Math.Clamp(MathF.Round(128f + _push[i] * 127f), 0f, 255f);
        if (_image is null)
        {
            _image = Image.CreateFromData(Resolution, Resolution, false, Image.Format.Rg8, _bytes);
            Texture = ImageTexture.CreateFromImage(_image);
        }
        else
        {
            _image.SetData(Resolution, Resolution, false, Image.Format.Rg8, _bytes);
            Texture!.Update(_image);
        }

        SVec Project(Vector3 at)
        {
            var ground = parallel ? at + sight * ((Plane - at.Y) / MathF.Min(sight.Y, -0.001f))
                : eye + (at - eye) * ((Plane - eye.Y) / MathF.Min(at.Y - eye.Y, -1.0f));
            return new SVec(ground.X, ground.Z) - corner;
        }
    }

    float Fade(float then, float life)
    {
        float left = Math.Clamp(1f - (_time - then) / life, 0f, 1f);
        return left * left * (3f - 2f * left);
    }

    void Stamp(SVec head, SVec tail, SVec flow, float a, float b, float width)
    {
        var dir = tail - head;
        float len2 = dir.LengthSquared(), width2 = width * width;
        int x0 = Math.Max(0, (int)MathF.Floor((MathF.Min(head.X, tail.X) - width) / _cell));
        int x1 = Math.Min(Resolution - 1, (int)((MathF.Max(head.X, tail.X) + width) / _cell));
        int y0 = Math.Max(0, (int)MathF.Floor((MathF.Min(head.Y, tail.Y) - width) / _cell));
        int y1 = Math.Min(Resolution - 1, (int)((MathF.Max(head.Y, tail.Y) + width) / _cell));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var p = new SVec((x + 0.5f) * _cell, (y + 0.5f) * _cell) - head;
            float t = len2 > 1e-8f ? Math.Clamp(SVec.Dot(p, dir) / len2, 0f, 1f) : 0f;
            float d2 = (p - dir * t).LengthSquared();
            if (d2 >= width2) continue;
            float k = 1f - MathF.Sqrt(d2) / width;
            var push = flow * (k * k * (3f - 2f * k) * (a + (b - a) * t));
            int i = (y * Resolution + x) * 2;
            if (push.LengthSquared() <= _push[i] * _push[i] + _push[i + 1] * _push[i + 1]) continue;
            // Crossed wakes inherit the stronger disturbance rather than adding up to a screen-wide wobble.
            _push[i] = push.X;
            _push[i + 1] = push.Y;
            Active = true;
        }
    }
}
