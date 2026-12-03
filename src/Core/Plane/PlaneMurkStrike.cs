using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// How a sized murkling goes for her (0.151.0, docs/CORRUPTION.md, Murklings): no throws, no ring round her. Within
/// DashReach of her and in sight, it winds up as it used to before a throw (the slingshot bend) and flings its whole body
/// at her along its locked aim, DashSpeed for DashSeconds, again DashEvery seconds later. What its dash does is its grade
/// (PlaneMurkSize.cs):
/// <list type="bullet">
/// <item>lesser: it sticks to her and drinks her light (a cling, as a seeker's);</item>
/// <item>regular: it strikes her (DashDamage) and knocks her away, Knock m/s for each metre of its radius, bouncing off;</item>
/// <item>elite: it never dashes; it holds where it is, and within SuckReach draws her in, SuckSpeed at its body
/// (SuckLeast of that at the edge of its reach); touching it hurts and shoves her off at SuckShove.</item>
/// </list>
/// First guesses, tuned in play.
/// </summary>
public static class MurkStrikeTuning
{
    public const float DashReach = 6f, DashSpeed = 15f, DashSeconds = 0.38f, DashEvery = 2.2f;
    public const float DashDamage = 7f, Knock = 11f, Bounce = 4f;
    public const float SuckReach = 8f, SuckSpeed = 3f, SuckLeast = 0.3f, SuckShove = 8f;
    /// <summary>(0.155.0) A murkling clinging to her circles her this far off her body (m), this fast round her (m/s).</summary>
    public const float ClingGap = 0.9f, ClingSpin = 1.4f;
}

public sealed partial class PlaneWorld
{
    /// <summary>
    /// A sized murkling that sees her: its dash (wound up, flung, striking) or its pull. False when she is not its to go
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
        bool sees = (m.LockedLight is not null
            || !Unseen && !Charmed(m) && d < m.Sense && (Options.Glow || SeekLight(m.Position, m.Sense) is { } l && l.Owner == Her));
        if (m.Grade == MurkGrade.Elite)
        {
            if (!sees) return false;
            m.Target = p.Position;
            m.Velocity = MoveToward(m.Velocity, Vector2.Zero, 4f * Dt);
            Move(ref m.Position, ref m.Velocity, m.Body, report: false);
            if (d < m.Radius + Radius)
            {
                // (Never drawn into it: she is pushed back out to its edge, whether it can hurt her now or not.)
                if (HurtPlayer(BlightTuning.ContactDamage, dir, DamageSource.Murkling)) p.Velocity += dir * MurkStrikeTuning.SuckShove;
                var outward = dir * ((m.Radius + Radius - d) / Dt);
                Move(ref p.Position, ref outward, Radius, report: false, soft: true);
            }
            else if (d < MurkStrikeTuning.SuckReach + m.Radius && LineOfSight(m.Position, p.Position))
            {
                m.Sucking = true;
                float near = 1f - MathF.Min(MathF.Max(d - m.Radius, 0f) / MurkStrikeTuning.SuckReach, 1f);
                var pull = -dir * MurkStrikeTuning.SuckSpeed * (MurkStrikeTuning.SuckLeast + (1f - MurkStrikeTuning.SuckLeast) * near);
                Move(ref p.Position, ref pull, Radius, report: false, soft: true);
            }
            return true;
        }
        if (m.Windup > 0f)
        {
            // Bending back: it hangs in the water, its aim on her till the snap.
            m.Velocity = MoveToward(m.Velocity, Vector2.Zero, 8f * Dt);
            Move(ref m.Position, ref m.Velocity, m.Body, report: false);
            StepWindup(m);
            return true;
        }
        if (!sees || d > MurkStrikeTuning.DashReach + m.Radius || !LineOfSight(m.Position, p.Position)) return false;
        m.Target = p.Position;
        Touch(m, dir, d);
        if (m.Dash > 0f || !m.Alive || m.Clinging) return true;
        // In reach: it edges toward her (round the rock), and dashes when it is ready.
        float pace = (BlightTuning.MurkSpeed + BlightTuning.MurkSpeedPerMenace * Menace) * PaceOf(m) * 0.6f;
        m.Velocity = MoveToward(m.Velocity, WayToHer(m.Position) * pace, 4f * Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        m.ThrowTimer -= Dt;
        if (m.Windup <= 0f && m.ThrowTimer <= 0f) BeginThrow(m);
        return true;
    }

    /// <summary>The snap: it flings itself along its aim.</summary>
    void LaunchDash(Murkling m)
    {
        m.Dash = MurkStrikeTuning.DashSeconds;
        m.Velocity = m.Aim * MurkStrikeTuning.DashSpeed;
        m.ThrowTimer = MurkStrikeTuning.DashEvery / (1f + BlightTuning.ThrowRatePerMenace * Menace) * _blightRng.Range(0.8f, 1.2f);
        Events.Add(new PlaneEvent(PlaneEventType.MurklingDash, m.Position, m.Aim));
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
        if (d >= m.Radius + Radius) return;
        var p = Player;
        if (m.Grade == MurkGrade.Lesser)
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
        else if (m.Dash > 0f && HurtPlayer(MurkStrikeTuning.DashDamage, dir, DamageSource.Murkling))
            p.Velocity += dir * MurkStrikeTuning.Knock * m.Radius;
        // (Struck, or kept off her: it bounces back.)
        m.Dash = 0f;
        m.Velocity = -dir * MurkStrikeTuning.Bounce;
    }
}
