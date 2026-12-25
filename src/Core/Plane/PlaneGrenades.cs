using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

public static class GrenadeTuning
{
    /// <summary>The least wait after a volley of grenades (s).</summary>
    public const float Wait = 0.42f;
    public const float Fuse = 0.7f, ArmTime = 0.18f, Range = 18f, Radius = 2.6f;
    public const float Damage = 2.5f, Knock = 7f, EdgeDamage = 0.25f;
    public const float SmallRange = 0.65f, SmallRadius = 0.65f, SmallDamage = 0.45f;
    public const float RifleRange = 1.6f, RifleRadius = 1.5f, RifleDamage = 2f, RifleKnock = 1.6f;
    public const float FastPart = 0.2f, EndSpeed = 0.1f, Weave = 0.55f;
    public const float HeavyKnock = 1.4f, ConcussionReach = 1.3f;
    public const float HeavyImpactRadius = 1.7f, HeavyImpactKnock = 3.5f;
}

internal sealed class GrenadeVolley(bool spread)
{
    public bool Spread { get; } = spread;
    public readonly Dictionary<object, float> Damage = new();
    public readonly HashSet<object> Shoved = new();
}

internal sealed class GrenadeFlight(GrenadeVolley volley, float radius, float knock, bool pierces)
{
    public GrenadeVolley Volley { get; } = volley;
    public float Radius { get; } = radius;
    public float Knock { get; } = knock;
    public bool Pierces = pierces;
    public object? Passed;
    public bool Parked;
    public Vector2 Heading;
}

internal sealed class HeavyImpact
{
    public bool Spent;
}

public sealed partial class PlaneWorld
{
    int _grenadeStream;
    float _lastGrenadeVolley = float.NegativeInfinity;
    readonly List<PlaneShot> _grenadeBursts = new();
    bool GrenadeMode => Options.Gun && Has("grenadeLauncher");

    bool LaunchGrenades(bool stream)
    {
        if (!GrenadeMode) return false;
        if (!stream) return true;
        if (Player.Spin < 0.999f)
        {
            _grenadeStream = 0;
            return false;
        }
        if (++_grenadeStream % 3 != 0 || Time < _lastGrenadeVolley + GrenadeTuning.Fuse) return false;
        _lastGrenadeVolley = Time;
        return true;
    }

    internal static int GrenadeVolleySize(float charge, bool triShot, bool shotgun, bool weave) =>
        charge >= 0.999f ? 1 : shotgun || triShot ? 3 : weave ? 2 : 1;

    int GrenadeVolleyAt(Vector2 aim, Vector2 from, float charge, PrismHue hue, bool triShot, bool shotgun, bool weave, bool heavy)
    {
        var spec = Run.Loadout.Shot;
        bool full = charge >= 0.999f;
        int count = GrenadeVolleySize(charge, triShot, shotgun, weave);
        bool spread = count > 1;
        float spreadDegrees = (shotgun ? (triShot ? 17f : 13f) : triShot ? 8f : 0f) + (triShot ? Boosted(Boost.FanSpread) : 0f);
        var salvo = new GrenadeVolley(spread);
        float reach = GrenadeTuning.Range * (1f + Boosted(Boost.Range)) * (spread ? GrenadeTuning.SmallRange : 1f + (GrenadeTuning.RifleRange - 1f) * charge);
        float radius = (GrenadeTuning.Radius + Boosted(Boost.Blast)) * (spread ? GrenadeTuning.SmallRadius : 1f + (GrenadeTuning.RifleRadius - 1f) * charge);
        float damage = PlaneCombatTuning.ShotDamage * GrenadeTuning.Damage * DamageScale * SparkScale * (1f + Boosted(Boost.Damage))
            * (spread ? GrenadeTuning.SmallDamage : 1f + (GrenadeTuning.RifleDamage - 1f) * charge);
        float knock = GrenadeTuning.Knock * (spread ? GrenadeTuning.SmallRadius : 1f + (GrenadeTuning.RifleKnock - 1f) * charge);
        int first = Shots.Count;
        for (int i = 0; i < count; i++)
        {
            var dir = Rotate(aim, (i - (count - 1) * 0.5f) * spreadDegrees * MathUtil.Deg2Rad);
            var at = from + dir * (Radius * (Prism ? PrismTuning.Size : 1f) * 0.6f);
            float size = (spread ? 0.22f : 0.32f + 0.17f * charge) * Run.Loadout.Stats[Stat.ShotSize];
            Shots.Add(new PlaneShot
            {
                Grenade = new GrenadeFlight(salvo, radius, knock * (heavy ? GrenadeTuning.HeavyKnock * (1f + Boosted(Boost.WaveShove)) : 1f), spec.Pierce) { Heading = dir },
                Position = at, Line = at, FromPlayer = true, Gun = true,
                Range = reach, Life = GrenadeTuning.Fuse, Radius = size, BaseRadius = size,
                Hue = hue == PrismHue.None && Prism ? PrismHue.Green : hue,
                Damage = damage, Charged = charge, Volley = _volleys,
                Split = spec.Split, Cavitation = Has("cavitation"),
                BouncesLeft = spec.Bounces > 0 ? 1 + (int)Boosted(Boost.Bounces) : 0,
                Wave = weave && !full, WavePhase = MathF.Tau * i / count,
            });
        }
        ShapeOpticsVolley(first);
        for (int i = first; i < Shots.Count; i++)
        {
            var shot = Shots[i];
            // Integrate the constant launch and the linear braking ramp to cover Range over the fuse.
            const float meanSpeed = GrenadeTuning.FastPart + (1f - GrenadeTuning.FastPart) * (1f + GrenadeTuning.EndSpeed) * 0.5f;
            shot.Speed0 = shot.Range / (GrenadeTuning.Fuse * meanSpeed);
            shot.Velocity = shot.Grenade!.Heading * shot.Speed0;
            LastVolleyDamage += shot.Damage;
        }
        Kick(-(aim * (shotgun && spread ? GunTuning.PelletKick : GunTuning.RecoilMost)));
        _lastVolleyGrenades = true;
        return count;
    }

    static float GrenadeSpeed(float age)
    {
        float braking = Math.Clamp((age / GrenadeTuning.Fuse - GrenadeTuning.FastPart) / (1f - GrenadeTuning.FastPart), 0f, 1f);
        return 1f - (1f - GrenadeTuning.EndSpeed) * braking;
    }

    void StepGrenade(PlaneShot shot, GrenadeFlight flight)
    {
        float before = shot.Age;
        shot.Age = MathF.Min(shot.Age + Dt, GrenadeTuning.Fuse);
        shot.Life = GrenadeTuning.Fuse - shot.Age;
        shot.From = shot.Position;
        if (!flight.Parked)
        {
            var dir = flight.Heading;
            float speed = shot.Speed0 * (GrenadeSpeed(before) + GrenadeSpeed(shot.Age)) * 0.5f;
            shot.Velocity = dir * (shot.Speed0 * GrenadeSpeed(shot.Age));
            var line = shot.Line + dir * (speed * (shot.Age - before));
            var side = new Vector2(-dir.Y, dir.X);
            float phase = shot.WavePhase + shot.Age * PlaneCombatTuning.WaveTurns * MathF.Tau;
            var goal = shot.Wave ? line + side * (MathF.Sin(phase) * MathF.Min(shot.Age * 8f, 1f) * GrenadeTuning.Weave * (1f + Boosted(Boost.Weave) / PlaneCombatTuning.WaveAmplitude)) : line;
            var next = FastShotEnd(shot, FirstBlocked(shot.Position, goal, shot.Radius), shot.Position);
            if (shot.GrenadeArmed && GrenadeContact(shot, flight, next) is { } hit)
            {
                FlyGrenade(shot, hit, hit);
                QueueGrenadeBurst(shot);
                return;
            }
            if (shot.PendingObstacle is { } wall)
            {
                shot.PendingObstacle = null;
                FlyGrenade(shot, next, next);
                if (shot.BouncesLeft > 0)
                {
                    shot.BouncesLeft--;
                    Bounced(shot, own: true);
                    var normal = OpticCrossed(wall.From, wall.At, out _)?.Normal ?? SafeNormalize(Map.Gradient(wall.At));
                    flight.Heading = normal == Vector2.Zero || MathF.Abs(Vector2.Dot(dir, normal)) < 0.01f
                        ? -dir : Vector2.Reflect(dir, normal);
                    shot.Velocity = flight.Heading * shot.Velocity.Length();
                    shot.WavePhase = -shot.Age * PlaneCombatTuning.WaveTurns * MathF.Tau;
                }
                else if (shot.GrenadeArmed)
                {
                    QueueGrenadeBurst(shot);
                    return;
                }
                else
                {
                    flight.Parked = true;
                    shot.Velocity = Vector2.Zero;
                }
            }
            else FlyGrenade(shot, next, line);
        }
        if (shot.Life <= 0f) QueueGrenadeBurst(shot);
    }

    void FlyGrenade(PlaneShot shot, Vector2 at, Vector2 line)
    {
        float before = shot.Traveled;
        shot.Traveled += Vector2.Distance(shot.Position, at);
        ShotThroughWater(shot, before, shot.Traveled);
        shot.Position = at;
        shot.Line = line;
    }

    Vector2? GrenadeContact(PlaneShot shot, GrenadeFlight flight, Vector2 end)
    {
        var from = shot.Position;
        object? first = null, second = null;
        float t = float.PositiveInfinity, next = float.PositiveInfinity;
        void Consider(object target, Vector2 at, float radius)
        {
            if (target == flight.Passed || ContactAlong(from, end, at, radius + shot.Radius) is not { } entry) return;
            if (entry < t)
            {
                (second, next) = (first, t);
                (first, t) = (target, entry);
            }
            else if (entry < next) (second, next) = (target, entry);
        }
        foreach (var m in Mobs) if (m.Alive) Consider(m, m.Position, m.Radius);
        foreach (var m in Murklings) if (m.Present) Consider(m, m.Position, m.ShellRadius);
        foreach (var b in Blotters) if (b.Alive && b.Rise <= 0f) Consider(b, b.Position, BlotterTuning.Radius);
        foreach (var w in Inkwardens) if (w.Alive) Consider(w, w.Position, WardenTuning.Radius);
        foreach (var l in Lashjaws) if (l.Alive) Consider(l, l.Position, LashTuning.Head);
        foreach (var f in Flounders) if (f.Corrupted) Consider(f, f.Position, FlounderTuning.Radius);
        foreach (var s in Thumpsquirts) if (s.Alive && !s.Airborne) Consider(s, s.Position, ThumpTuning.Radius);
        foreach (var r in Blightroots) if (r.Alive) Consider(r, r.Position, BlightTuning.SacRadius);
        if (Boss is { Stage: BossStage.Fight, Aloft: false } boss)
        {
            foreach (var sac in boss.Sacs) if (sac.Alive) Consider(sac, boss.SacAt(sac), PlaneBossTuning.SacRadius);
            if (boss.Open && !boss.Hidden) Consider(boss, boss.LightAt, boss.LightReach);
            else if (boss.Spec.Exposure != Bosses.Exposure.CoaxOut) Consider(boss, boss.Position, boss.Radius);
        }
        if (first is not null && flight.Pierces)
        {
            flight.Pierces = false;
            flight.Passed = first;
            (first, t) = (second, next);
        }
        return first is null ? null : Vector2.Lerp(from, end, t);
    }

    void QueueGrenadeBurst(PlaneShot shot)
    {
        if (shot.Life < -100f) return;
        shot.Life = -1000f;
        _grenadeBursts.Add(shot);
    }

    void ResolveGrenadeBursts()
    {
        foreach (var shot in _grenadeBursts)
        {
            var flight = shot.Grenade!;
            var at = shot.Position;
            // (Her other pearls' modifiers on a blast: a bang or a heavy round's wave carries its push farther, a bang's
            // share, a creature passed and a critical hit add to its damage. What it splits into takes none of that.)
            float pushReach = flight.Radius * (shot.Cavitation ? GrenadeTuning.ConcussionReach * (1f + Boosted(Boost.BangReach) / PlaneCombatTuning.CavitationRadius) : 1f)
                * (1f + Boosted(Boost.WaveReach) / GrenadeTuning.HeavyImpactRadius);
            float push = flight.Knock * (1f + Boosted(Boost.BangShove)), own = shot.Damage;
            shot.Damage *= (1f + Boosted(Boost.BangDamage)) * Run.Loadout.Growth(Boost.PassDamage, flight.Passed is null ? 0 : 1) * CritRoll();
            float DamageAt(object target, Vector2 center, float size)
            {
                float fraction = RadialStrength(at, center, size, flight.Radius);
                if (fraction <= 0f) return 0f;
                float damage = shot.Damage * (GrenadeTuning.EdgeDamage + (1f - GrenadeTuning.EdgeDamage) * fraction);
                if (flight.Volley.Spread)
                {
                    float spent = flight.Volley.Damage.GetValueOrDefault(target);
                    damage = Math.Clamp(shot.Damage / GrenadeTuning.SmallDamage - spent, 0f, damage);
                    flight.Volley.Damage[target] = spent + damage;
                }
                return damage;
            }
            ShoveWave(at, pushReach, push, flight.Volley.Shoved);
            BurstOnCorruption(at, flight.Radius, shot.Damage, cleanse: false, damageAt: DamageAt);
            foreach (var mob in Mobs)
                if (mob.Alive && DamageAt(mob, mob.Position, mob.Radius) is > 0f and var damage)
                    DamageMob(mob, damage, Vector2.Zero);
            BlastBoss(at, flight.Radius, shot.Damage, DamageAt);
            BlastVases(at, flight.Radius, blocked: true);
            Events.Add(new PlaneEvent(PlaneEventType.GrenadeBurst, at, Vector2.Zero, pushReach));
            FlashBlast(at, flight.Radius);
            if (shot.Cavitation) WakeWithin(at, PlaneCombatTuning.BangWakes);
            shot.Damage = own;
            SplitBubble(shot, flight.Heading);
        }
        _grenadeBursts.Clear();
    }

    /// <summary>
    /// A blast's shove at this strength (RadialStrength: 1 at its heart, 0 at its reach), × its knock (0.252.0): the
    /// pressure falls off steeply, so right by it the push is firm (twice the knock) and out at the edge only a nudge.
    /// </summary>
    static float PressureShove(float strength) => 0.12f + 1.88f * strength * strength;

    float RadialStrength(Vector2 at, Vector2 target, float size, float reach)
    {
        float distance = MathF.Max(0f, Vector2.Distance(at, target) - size);
        return distance < reach && BlastPathOpen(at, target) ? 1f - distance / reach : 0f;
    }

    bool BlastPathOpen(Vector2 at, Vector2 target)
    {
        int steps = (int)MathF.Ceiling(Vector2.Distance(at, target) / 0.2f);
        for (int i = 1; i < steps; i++)
        {
            var p = Vector2.Lerp(at, target, (float)i / steps);
            if (!Map.IsOpen(p) || _rocks.Exists(r => r.Contains(p))) return false;
        }
        return OpticWalls.Count == 0 || OpticCrossed(at, target, out _) is null;
    }

    void ShoveWave(Vector2 at, float radius, float knock, HashSet<object>? shoved = null)
    {
        void Push(object target, Vector2 center, float size, ref Vector2 velocity)
        {
            float strength = RadialStrength(at, center, size, radius);
            if (strength > 0f && (shoved is null || shoved.Add(target)))
                Shove(ref velocity, center - at, size, knock * PressureShove(strength), blast: true);
        }
        foreach (var m in Mobs) if (m.Alive) Push(m, m.Position, m.Radius, ref m.Knock);
        foreach (var m in Murklings) if (m.Present && !m.Clinging) Push(m, m.Position, m.Radius, ref m.Knock);
        foreach (var b in Blotters) if (b.Alive && b.Rise <= 0f) Push(b, b.Position, BlotterTuning.Radius, ref b.Knock);
        foreach (var w in Inkwardens) if (w.Alive) Push(w, w.Position, WardenTuning.Radius, ref w.Knock);
        foreach (var t in Thumpsquirts) if (t.Alive && !t.Airborne) Push(t, t.Position, ThumpTuning.Radius, ref t.Knock);
    }
}
