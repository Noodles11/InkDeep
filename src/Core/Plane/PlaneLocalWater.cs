using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    [field: NonSerialized] public WaterMotion LocalWater { get; } = new();
    [NonSerialized] readonly List<Vector2> _waterExits = new();
    [NonSerialized] readonly List<Murkling> _waterMagnets = new();
    [NonSerialized] readonly List<PlaneVault> _waterVaults = new();
    [NonSerialized] readonly List<WaterPocket> _waterVents = new();
    [NonSerialized] readonly object _armWake = new();
    [NonSerialized] Func<Vector2, Vector2, bool>? _waterConnection;
    [NonSerialized] Vector2 _armJetAt, _armJetDirection;
    [NonSerialized] float _armJetLength, _armJetTime;

    void ClearLocalWater()
    {
        LocalWater.Clear();
        _waterExits.Clear();
        _waterMagnets.Clear();
        _waterVaults.Clear();
        _waterVents.Clear();
        _armJetTime = 0f;
    }

    void StepLocalWater()
    {
        if (!Options.LocalWater) return;
        LocalWater.Tick(Dt, Player.Position);
        LocalWater.WatchSwim(Player.Position, Player.Velocity, Player.DashTimer > 0f, Dt);
        TrackWaterWakes();
        LocalWater.BakeWakes();
        TrackCurrentSources();

        Carry(Player, ref Player.Position, Radius, soft: true);
        foreach (var m in Murklings)
            if (Solid(m)) Carry(m, ref m.Position, HullOf(m));
        foreach (var m in Mobs)
            if (m.Alive) Carry(m, ref m.Position, m.Radius);
        foreach (var m in Blotters)
            if (m.Alive && m.Rise <= 0f) Carry(m, ref m.Position, BlotterTuning.Radius);
        foreach (var m in Inkwardens)
            if (m.Alive) Carry(m, ref m.Position, WardenTuning.Radius);
        foreach (var m in Thumpsquirts)
            if (m.Alive && !m.Airborne) Carry(m, ref m.Position, ThumpTuning.Body);
        foreach (var m in ReefFish)
            if (!m.Gone) Carry(m, ref m.Position, 0.27f);
        foreach (var m in Fish)
            if (!m.Gone) Carry(m, ref m.Position, 0.35f);
        foreach (var m in Flounders)
            if (!m.Gone) Carry(m, ref m.Position, FlounderTuning.Radius);
        foreach (var m in Fauna) Carry(m, ref m.Position, 0.30f);
        foreach (var school in Schools)
            Carry(school, ref school.Position, ReefFishTuning.SchoolRadius * 0.6f);

        foreach (var s in Specks)
        {
            if (s.Gone) continue;
            var before = s.Position;
            Carry(s, ref s.Position, 0.12f, swim: false);
            s.Home += s.Position - before;
            if (s.Light is not null) s.Light.Position = s.Position;
        }
        foreach (var s in Shells)
            if (!s.Taken) Carry(s, ref s.Position, 0.14f, swim: false);
        foreach (var p in Pearls)
            if (!p.Taken && !p.Placed && !p.Deal && !p.Absorbing && p.Choice == 0) Carry(p, ref p.Position, 0.20f, swim: false);
        foreach (var v in Vaults)
            if (v.Reachable && !v.Burst) Carry(v, ref v.Position, v.Radius);

        foreach (var s in Shots)
        {
            // A fast shot is light on a direct path. The current can carry the slower bubbles and ink.
            if (s.Fast || s.Life <= 0f) continue;
            var before = s.Position;
            Carry(s, ref s.Position, s.Radius, swim: false);
            s.Line += s.Position - before;
        }
        foreach (var s in MurkShots)
            if (s.Life > 0f) Carry(s, ref s.Position, s.Radius, swim: false);
        foreach (var cloud in Clouds) Carry(cloud, ref cloud.Position, 0.3f, swim: false);
    }

    void TrackWaterWakes()
    {
        LocalWater.Track(Player, Player.Position, Radius, 0.94f, 0.75f);
        if (SnapPose is { Weight: > 0.01f } arm)
            LocalWater.Track(_armWake, HerBody + arm.Direction * arm.Reach, OralArmSnapTuning.TipRadius, 0.63f, 0.30f);
        foreach (var m in Murklings)
            if (m.Present && !m.Budding) LocalWater.Track(m, m.Position, m.Radius, 0.90f);
        foreach (var m in Mobs)
            if (m.Alive) LocalWater.Track(m, m.Position, m.Radius);
        foreach (var m in Inkwardens)
            if (m.Alive) LocalWater.Track(m, m.Position, WardenTuning.Radius);
        foreach (var m in Blotters)
            if (m.Alive && m.Rise <= 0f) LocalWater.Track(m, m.Position, BlotterTuning.Radius);
        foreach (var m in Thumpsquirts)
            if (m.Alive) LocalWater.Track(m, m.Position, ThumpTuning.Radius);
        foreach (var m in Lashjaws)
            if (m.Alive && m.TongueOut) LocalWater.Track(m, m.Tip, 0.16f, 0.64f, 0.32f);
        if (Boss is { Landed: true } boss) LocalWater.Track(boss, boss.Position, boss.Radius, 0.92f, 0.80f);
        if (Prism)
            foreach (var part in PrismParts) LocalWater.Track(part, part.Position, Radius * PrismTuning.Size);
        foreach (var f in Fish)
            if (!f.Gone) LocalWater.Track(f, f.Position, 0.35f, 0.68f);
        foreach (var f in ReefFish)
            if (!f.Gone) LocalWater.Track(f, f.Position, 0.27f, 0.66f);
        foreach (var f in Flounders)
            if (!f.Gone) LocalWater.Track(f, f.Position, FlounderTuning.Radius, 0.68f);
        foreach (var f in Fauna) LocalWater.Track(f, f.Position, 0.30f, 0.60f);
        foreach (var school in Schools)
            LocalWater.Track(school, school.Position, school.Radius, 0.46f, 0.50f);
        // (Her shots are light only: they stir no water and leave no wake of hot air, 0.241.0.)
        foreach (var s in Shots)
            if (s.Life > 0f && !s.FromPlayer) LocalWater.Track(s, s.Position, s.Radius, s.Fast ? 0.44f : 0.66f, s.Fast ? 0.23f : 0.43f);
        foreach (var s in MurkShots)
            if (s.Life > 0f) LocalWater.Track(s, s.Position, s.Radius, 0.73f, 0.40f);
        foreach (var s in Darts)
            if (s.Life > 0f) LocalWater.Track(s, s.Position, s.Ball ? 0.25f : 0.11f, 0.60f, 0.28f);
        foreach (var s in Bombs) LocalWater.Track(s, s.Position, 0.37f, 0.73f);
        foreach (var s in Debris)
            if (!s.Landed || s.Lain < 1.5f) LocalWater.Track(s, s.Position, 0.5f, 0.66f);
        foreach (var v in Vaults)
            if (v.Reachable && !v.Burst) LocalWater.Track(v, v.Position, v.Radius, 0.55f);
        foreach (var s in Shells)
            if (!s.Taken && s.Velocity.LengthSquared() > 0.0144f) LocalWater.Track(s, s.Position, 0.14f, 0.40f, 0.42f);
        foreach (var s in Specks)
            if (!s.Gone && s.Velocity.LengthSquared() > 0.0144f) LocalWater.Track(s, s.Position, 0.12f, 0.33f, 0.36f);
        foreach (var p in Pearls)
            if (!p.Taken) LocalWater.Track(p, p.Position, 0.20f, 0.46f, 0.44f);
    }

    void TrackCurrentSources()
    {
        _waterExits.Clear();
        if (Options.Adventure && !Map.FinalArena && Map.Reef is { } reef)
            foreach (var shaft in reef.DiveSites(Map.ReefBand)) _waterExits.Add(shaft - Map.SeaOrigin);
        for (int i = 0; i < Map.Holes.Count; i++)
            if (!IsCrack(i) && HoleOpen(i)) _waterExits.Add(Map.Holes[i].Shaft.Center);

        _waterMagnets.Clear();
        foreach (var m in Murklings)
            if (m.Present && m.IsMagnet && m.Sucking && m.Magnet is not null) _waterMagnets.Add(m);
        _waterVaults.Clear();
        foreach (var vault in Vaults)
            if (!vault.Burst && !vault.Suppressed && vault.Height > VaultTuning.Band) _waterVaults.Add(vault);
        _waterVents.Clear();
        foreach (var pocket in Pockets)
            if (pocket.Kind == PocketKind.Vent) _waterVents.Add(pocket);

        _armJetTime = MathF.Max(0f, _armJetTime - Dt);
        foreach (var e in Events)
        {
            if (e.Type != PlaneEventType.OralArmSnapped) continue;
            _armJetAt = e.Position - e.Direction * e.Size;
            _armJetDirection = e.Direction;
            _armJetLength = e.Size;
            _armJetTime = OralArmSnapTuning.WaterSeconds;
        }
    }

    void Carry(object body, ref Vector2 at, float radius, bool swim = true, bool soft = false)
    {
        if (Vector2.DistanceSquared(at, Player.Position) > 46f * 46f) return;
        var velocity = LocalWater.Drag(body, LocalFlowAt(at, body), radius, Dt);
        if (velocity.LengthSquared() < 0.000016f) return;
        var before = at;
        if (swim) Move(ref at, ref velocity, radius, report: false, soft: soft);
        else if (Map.IsOpen(at + velocity * Dt)) at += velocity * Dt;
        if (Vector2.DistanceSquared(at, before) < 1e-8f) LocalWater.Stop(body);
    }

    /// <summary>The local disturbance velocity at a point in the swim band.</summary>
    public Vector2 LocalFlowAt(Vector2 at, object? body = null)
    {
        if (!Options.LocalWater) return Vector2.Zero;
        var flow = LocalWater.FlowAt(at, body, _waterConnection ??= LineOfSight);
        if (!ReferenceEquals(body, Player))
        {
            if (body is not (PlaneShot or PlaneInk)) flow += CurrentAt(at);
            flow += FunnelFlow(at);
            foreach (var m in _waterMagnets)
                if (!ReferenceEquals(body, m)) flow += MagnetFlow(m, at);
        }
        // The player already receives the magnet's pull, guide currents and idle funnel drift in her movement rules.
        else flow += FunnelFlow(at) * 0.18f;
        foreach (var leak in Leaks)
            if (!leak.Hidden && !leak.Sealed) flow += RisingFlow(leak.Position, at, 1.45f, 0.32f);
        foreach (var vault in _waterVaults)
        {
            float age = MathUtil.Clamp01((vault.Height - VaultTuning.Band) / 0.9f);
            flow += RisingFlow(vault.Position, at, vault.Radius * 2.2f, 0.48f * (1f - age));
        }
        foreach (var vent in _waterVents)
            flow += RisingFlow(vent.Centre, at, vent.Radius, 0.42f + 0.14f * MathF.Sin(Time * 5f + vent.Seed));
        if (_armJetTime > 0f && _armJetLength > 0.05f && !ReferenceEquals(body, Player))
        {
            var q = at - _armJetAt;
            float along = Vector2.Dot(q, _armJetDirection), progress = along / _armJetLength;
            float across = MathF.Abs(q.X * _armJetDirection.Y - q.Y * _armJetDirection.X);
            float width = 0.09f + along * 0.21f;
            if (progress is > 0f and < 1f && across < width && LineOfSight(_armJetAt, at))
            {
                float fade = _armJetTime / OralArmSnapTuning.WaterSeconds;
                float cone = MathUtil.Smoothstep(progress / 0.18f) * MathUtil.Smoothstep((1f - progress) / 0.24f);
                flow += _armJetDirection * (1.55f * cone * MathUtil.Smoothstep(1f - across / width) * fade * fade);
            }
        }
        float speed = flow.Length();
        return speed > 3.2f ? flow * (3.2f / speed) : flow;
    }

    Vector2 RisingFlow(Vector2 source, Vector2 at, float reach, float strength)
    {
        var off = at - source;
        float distance = off.Length();
        if (distance <= 0.02f || distance >= reach || strength <= 0f || !LineOfSight(source, at)) return Vector2.Zero;
        float pressure = MathUtil.Smoothstep(distance / 0.18f) * MathUtil.Smoothstep(1f - distance / reach);
        return off / distance * (strength * pressure);
    }

    Vector2 FunnelFlow(Vector2 at)
    {
        var to = Vector2.Zero;
        float best = float.PositiveInfinity, second = float.PositiveInfinity;
        foreach (var drain in _waterExits)
        {
            float d = Vector2.DistanceSquared(drain, at);
            if (d < best) { second = best; best = d; to = drain - at; }
            else if (d < second) second = d;
        }
        if (best is < 1e-5f or > 1600f || !LineOfSight(at + to, at)) return Vector2.Zero;
        float distance = MathF.Sqrt(best);
        var inward = to / distance;
        var tangent = new Vector2(inward.Y, -inward.X);
        float near = MathUtil.Smoothstep(1f - distance / ExitCurrentTuning.Reach);
        float shear = MathUtil.Smoothstep((MathF.Sqrt(second) - distance) / 4f);
        float centre = MathUtil.Smoothstep(distance / ExitCurrentTuning.Settle);
        float speed = MathUtil.Lerp(ExitCurrentTuning.Far * 0.3f, ExitCurrentTuning.Near, near * near) * shear * centre;
        return (inward + tangent * (0.75f * MathUtil.Smoothstep(1f - distance / 5f))) * speed;
    }

    Vector2 MagnetFlow(Murkling m, Vector2 at)
    {
        var off = at - m.Position;
        float distance = off.Length(), reach = MurkStrikeTuning.PullReach(m.Full);
        if (distance < 1e-3f || distance >= reach || !LineOfSight(m.Position, at)) return Vector2.Zero;
        var radial = off / distance;
        float angle = m.Magnet!.Heading;
        var opening = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
        float forward = MathUtil.Smoothstep((Vector2.Dot(radial, opening) - 0.05f) / 0.73f);
        float edge = MathUtil.Smoothstep((reach - distance) / (reach * 0.45f));
        float center = MathUtil.Smoothstep((distance - 0.25f) / 0.60f);
        return -radial * (forward * edge * center * 1.8f * MurkStrikeTuning.PullScale(m.Full) * MathUtil.Clamp01(m.Magnet.Curl));
    }
}
