using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

/// <summary>
/// How a sized murkling goes for her (0.151.0, docs/CORRUPTION.md, Murklings): no throws, no ring round her. Within
/// DashReach of her and in sight, it winds up as it used to before a throw (the slingshot bend) and flings its whole body
/// at her along its locked aim, again DashEvery seconds later. What its dash does is its grade
/// (PlaneMurkSize.cs):
/// <list type="bullet">
/// <item>lesser: it sticks to her and drinks her light (a cling, as a seeker's);</item>
/// <item>regular: it rolls in discrete hops and charges in a straight line. The charge knocks her away and it bounces off;</item>
/// <item>elite: it swims with alternating paddles and folds into a stationary horseshoe to pull her (PlaneMagnet.cs).</item>
/// </list>
/// First guesses, tuned in play.
/// </summary>
public static class MurkStrikeTuning
{
    public const float DashReach = 6f, DashSpeed = 23f, DashSeconds = 0.29f, DashEvery = 2.2f;
    /// <summary>(0.354.0) A regular ram's hit on the first depth: 0.07 of a lumen (×1.5 from 7).</summary>
    public const float DashDamage = 10.5f, Knock = 11f, Bounce = 4f;
    public const float HopSeconds = 0.46f, HopCooldown = 0.13f, RamDashSeconds = 0.25f;
    // The edge of a regular tetrahedron with this circumradius, before the shell's small bevel.
    public static float TetrahedronEdge(float full) => full * 1.6329932f;
    public static float HopDistance(float full) => TetrahedronEdge(full) * 1.65f;
    public static float RamDashDistance(float full) => TetrahedronEdge(full) * 5.6f;
    public const float SuckReach = 5f, SuckSpeed = 4f, SuckLeast = 0.85f, SuckOverSwim = 0.55f, SuckShove = 8f, SuckSense = 6f;
    /// <summary>Pull starts at the lightest elite's reach and strength, and scales up with shell size.</summary>
    public static float PullScale(float full) => 1f + 1.2f * MathF.Max(0f, full - MurkSizeTuning.BigAbove);
    public static float PullReach(float full) => SuckReach * PullScale(full) + full;
    /// <summary>(0.155.0) A murkling clinging to her circles her this far off her body (m), this fast round her (m/s).</summary>
    public const float ClingGap = 0.9f, ClingSpin = 2f;
}

public sealed partial class PlaneWorld
{
    /// <summary>
    /// A lesser-grade murkling that sees her: its dash (wound up, flung, clinging). False when she is not its to go
    /// for now (unsensed, unseen, out of reach, round the rock): it goes about its kind's ways.
    /// </summary>
    bool StepStrike(Murkling m)
    {
        if (!m.Sized) return false;
        if (m.Dash > 0f)
        {
            StepDash(m);
            return true;
        }
        var p = Player;
        var to = p.Position - m.Position;
        float d = to.Length();
        var dir = SafeNormalize(to);
        // (Woken by her light and locked on her, it knows where she is; else, where she has no glow, PlaneOptions.Glow
        // off, it sees her only by a light of hers.)
        float sense = m.Sense;
        bool sees = (m.LockedLight is not null
            || !Unseen && !Charmed(m) && d < sense && (Options.Glow || SeekLight(m.Position, sense) is { } l && l.Owner == Her));
        if (m.Windup > 0f)
        {
            // Bending back: it hangs in the water, its aim on her till the snap.
            m.Velocity = MoveToward(m.Velocity, Vector2.Zero, BlightTuning.MurkAcceleration * Dt);
            Move(ref m.Position, ref m.Velocity, m.Body, report: false);
            StepWindup(m);
            return true;
        }
        if (!sees || d > MurkStrikeTuning.DashReach + m.Radius || !LineOfSight(m.Position, p.Position)) return false;
        m.Target = p.Position;
        Touch(m, dir, d);
        if (m.Dash > 0f || !m.Alive || m.Clinging) return true;
        // In reach: it rushes her and begins the wind-up as soon as its attack is ready.
        m.Velocity = MoveToward(m.Velocity, WayToHer(m.Position) * MurkSwimSpeed(m), BlightTuning.MurkAcceleration * Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        m.ThrowTimer -= Dt;
        if (m.Windup <= 0f && m.ThrowTimer <= 0f) BeginThrow(m);
        return true;
    }

    /// <summary>The snap: it flings itself along its aim.</summary>
    void LaunchDash(Murkling m)
    {
        m.Dash = m.IsRam ? MurkStrikeTuning.RamDashSeconds : MurkStrikeTuning.DashSeconds;
        m.Velocity = m.IsRam ? Vector2.Zero : m.Aim * MurkStrikeTuning.DashSpeed;
        m.ThrowTimer = MurkStrikeTuning.DashEvery / (1f + BlightTuning.ThrowRatePerMenace * Menace) * _blightRng.Range(0.8f, 1.2f);
        Events.Add(new PlaneEvent(PlaneEventType.MurklingDash, m.Position, m.Aim));
    }

    void StepRam(Murkling m)
    {
        if (m.Dash > 0f)
        {
            StepRamDash(m);
            return;
        }
        if (m.Windup > 0f)
        {
            m.Target = Player.Position;
            m.Velocity = Vector2.Zero;
            StepWindup(m);
            return;
        }

        m.ThrowTimer -= Dt;
        var light = m.LockedLight ?? SeekLight(m.Position, m.Sense, blind: Unseen || Charmed(m));
        bool her = light is null ? Options.Glow && !Unseen && !Charmed(m) : light.Owner == Her;
        var target = her ? Player.Position : light?.Position ?? m.Position;
        var to = target - m.Position;
        float distance = to.Length();
        bool hasTarget = m.LockedLight is not null || (her || light is not null) && distance < m.Sense;
        m.Target = hasTarget ? target : m.Position;

        if (!her && light is { Drinkable: true } && distance < m.Radius + BlightTuning.Grab)
        {
            m.Feeding = light;
            m.Light = null;
            m.ClingOffset = -to;
            m.HopTime = 0f;
            m.Velocity = Vector2.Zero;
            return;
        }
        if (m.HopTime <= 0f)
        {
            m.Velocity = Vector2.Zero;
            if (m.HopRest > 0f)
            {
                m.HopRest -= Dt;
                return;
            }
            if (her && hasTarget && m.ThrowTimer <= 0f && distance <= MurkStrikeTuning.DashReach + m.Radius
                && LineOfSight(m.Position, target))
            {
                BeginThrow(m);
                return;
            }
            Vector2 course = Vector2.Zero;
            if (hasTarget)
            {
                if (!her) course = SafeNormalize(to);
                else if (distance >= Touching(m)) course = WayToHer(m.Position);
            }
            else if (m.Home is { } home && Vector2.Distance(m.Position, home) > m.HomeRadius)
                course = SafeNormalize(home - m.Position);
            if (course == Vector2.Zero) return;
            m.HopDirection = course;
            m.HopTime = MurkStrikeTuning.HopSeconds;
        }

        const float duration = MurkStrikeTuning.HopSeconds;
        float from = 1f - m.HopTime / duration;
        m.HopTime = MathF.Max(0f, m.HopTime - Dt);
        float toProgress = 1f - m.HopTime / duration;
        float travel = MurkStrikeTuning.HopDistance(m.Full) * (EaseHop(toProgress) - EaseHop(from));
        var previous = m.Position;
        m.Velocity = m.HopDirection * (travel / Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        float advance = Math.Clamp(Vector2.Dot(m.Position - previous, m.HopDirection), 0f, travel);
        m.HopTravel += advance;
        if (m.HopTime <= 0f || advance < travel * 0.4f) RestRam(m);
    }

    static float EaseHop(float t) => t * t * (3f - 2f * t);
    static float EaseRam(float t) => t * (0.55f + 0.45f * t);

    void StepRamDash(Murkling m)
    {
        const float duration = MurkStrikeTuning.RamDashSeconds;
        float from = 1f - MathF.Min(m.Dash, duration) / duration;
        float remaining = m.Dash <= Dt + 1e-6f ? 0f : MathF.Min(m.Dash, duration) - Dt;
        float to = 1f - remaining / duration;
        var travel = m.Aim * (MurkStrikeTuning.RamDashDistance(m.Full) * (EaseRam(to) - EaseRam(from)));
        var previous = m.Position;
        m.Target = Player.Position;
        m.Velocity = travel / Dt;
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        float contact = Geo.SegmentDistance(Player.Position, previous, m.Position);
        if (TouchesHer(m, contact) && LineOfSight(m.Position, Player.Position))
        {
            var direction = SafeNormalize(Player.Position - previous);
            Touch(m, direction, contact);
            m.Knock += m.Velocity;
            RestRam(m);
            return;
        }
        m.Dash = remaining;
        if (remaining <= 0f || Vector2.DistanceSquared(m.Position, previous + travel) > 0.02f * 0.02f)
            RestRam(m);
    }

    static void RestRam(Murkling m)
    {
        m.HopTime = m.Dash = 0f;
        m.HopRest = MurkStrikeTuning.HopCooldown;
        m.Velocity = Vector2.Zero;
    }

    /// <summary>Flung at her: straight on along its aim until its dash is spent or it meets her.</summary>
    void StepDash(Murkling m)
    {
        m.Dash -= Dt;
        m.Target = Player.Position;
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        var to = Player.Position - m.Position;
        Touch(m, SafeNormalize(to), to.Length());
        if (m.Dash <= 0f)
        {
            m.Dash = 0f;
            m.Velocity *= 0.3f;
        }
    }

    /// <summary>A dashing (or idling) lesser or regular murkling meeting her: it sticks, or it strikes and bounces off.</summary>
    void Touch(Murkling m, Vector2 dir, float d)
    {
        if (!TouchesHer(m, d)) return;
        var p = Player;
        if (m.IsSucker && Options.Leeches)
        {
            if (p.ShieldTimer <= 0f && p.DashInvulnerableTimer <= 0f && Clingers < BlightTuning.MaxClingers)
            {
                m.Clinging = true;
                m.Dash = m.Windup = 0f;
                m.ClingOffset = -dir * (Radius * 0.8f);
                Events.Add(new PlaneEvent(PlaneEventType.MurklingCling, m.Position, Vector2.Zero));
                return;
            }
        }
        else if (m.Dash > 0f && HurtBy(m, MurkStrikeTuning.DashDamage * MurklingDamageScale(m), dir))
            Push(dir * MurkStrikeTuning.Knock * m.Radius);
        // (Struck, or kept off her: it bounces back.)
        m.Dash = 0f;
        m.Velocity = -dir * MurkStrikeTuning.Bounce;
    }
}
