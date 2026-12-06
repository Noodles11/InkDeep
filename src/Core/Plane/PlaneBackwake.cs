using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

public static class BackwakeTuning
{
    public const int FirstDepth = 2;
    public const float Share = 0.22f;
    public const float Reach = 5.5f, RetreatDistance = 17.6f, Bow = 4.8f;
    public const float RetreatSeconds = 1.8f, TightenSeconds = 0.48f, ReturnSeconds = 0.84f, RecoverSeconds = 1.1f;
}

public enum BackwakePhase { Ready, Retreat, Tighten, Return, Recover }

/// <summary>The same curve is used for the retreat, the visible trail, and the return strike.</summary>
public sealed class BackwakeMotion
{
    internal Vector2 Origin, Course, Bend;
    internal float TimeLeft, TravelDuration, TravelStart;
    public float Progress { get; internal set; }
    public BackwakePhase Phase { get; internal set; }
    public bool HasTrail => Phase is BackwakePhase.Retreat or BackwakePhase.Tighten or BackwakePhase.Return;
    public float Tightening => Phase == BackwakePhase.Tighten ? 1f - TimeLeft / BackwakeTuning.TightenSeconds : 0f;
    public float CourseLength => Course.Length();

    public Vector2 PointAt(float progress) => Origin + Course * progress + Bend * (4f * progress * (1f - progress));
    public Vector2 TangentAt(float progress) => Course + Bend * (4f - 8f * progress);

    internal float Advance(float end, float fullDuration)
    {
        // A saved course from before movement was eased starts from its last position.
        if (TravelDuration <= 0f)
        {
            TravelStart = Progress;
            TravelDuration = TimeLeft = MathF.Max(PlaneWorld.Dt, fullDuration * CourseLength / BackwakeTuning.RetreatDistance * MathF.Abs(end - Progress));
        }
        TimeLeft = MathF.Max(0f, TimeLeft - PlaneWorld.Dt);
        float t = 1f - TimeLeft / TravelDuration;
        return TravelStart + (end - TravelStart) * (t * t * (3f - 2f * t));
    }

    internal void Recover(float seconds = BackwakeTuning.RecoverSeconds)
    {
        Phase = BackwakePhase.Recover;
        TimeLeft = seconds;
    }

    internal void Interrupt()
    {
        if (Phase == BackwakePhase.Retreat && Progress <= 0f) Phase = BackwakePhase.Ready;
        else if (HasTrail) Recover();
    }
}

public sealed partial class PlaneWorld
{
    static readonly float[] BackwakeCourseScales = [1f, 0.6f, 0.35f, 0.25f, 0.15f];

    void StepBackwake(Murkling m)
    {
        var motion = m.Backwake ??= new BackwakeMotion();
        if (motion.HasTrail && (Charmed(m) || Vector2.DistanceSquared(m.Position, motion.PointAt(motion.Progress)) > 0.12f * 0.12f))
            motion.Recover();

        switch (motion.Phase)
        {
            case BackwakePhase.Retreat:
                if (!SwimBackwake(m, motion, motion.Advance(1f, BackwakeTuning.RetreatSeconds))) return;
                if (motion.Progress >= 1f)
                {
                    motion.Phase = BackwakePhase.Tighten;
                    motion.TimeLeft = BackwakeTuning.TightenSeconds;
                    m.Velocity = Vector2.Zero;
                }
                return;
            case BackwakePhase.Tighten:
                m.Velocity = Vector2.Zero;
                motion.TimeLeft -= Dt;
                if (motion.TimeLeft <= 0f)
                {
                    motion.Phase = BackwakePhase.Return;
                    motion.TravelDuration = 0f;
                    Events.Add(new PlaneEvent(PlaneEventType.MurklingDash, m.Position, -SafeNormalize(motion.TangentAt(1f))));
                }
                return;
            case BackwakePhase.Return:
                var was = m.Position;
                if (!SwimBackwake(m, motion, motion.Advance(0f, BackwakeTuning.ReturnSeconds))) return;
                bool struck = Geo.SegmentDistance(Player.Position, was, m.Position) < m.Radius + Radius
                    && LineOfSight(m.Position, Player.Position)
                    && HurtPlayer(MurkStrikeTuning.DashDamage * MurklingDamageScale(m), m.Aim, DamageSource.Murkling);
                if (struck) Player.Velocity += m.Aim * MurkStrikeTuning.Knock * m.Radius;
                if (struck || motion.Progress <= 0f)
                {
                    motion.Recover();
                    m.Velocity = Vector2.Zero;
                }
                return;
            case BackwakePhase.Recover:
                m.Velocity = Vector2.Zero;
                motion.TimeLeft -= Dt;
                if (motion.TimeLeft <= 0f) motion.Phase = BackwakePhase.Ready;
                return;
        }

        if (m.LockedLight is not { } target || Charmed(m)) return;
        bool her = target.Owner == Her;
        m.Target = her ? Player.Position : target.Position;
        var to = m.Target - m.Position;
        var dir = SafeNormalize(to);
        if (to.LengthSquared() <= BackwakeTuning.Reach * BackwakeTuning.Reach && LineOfSight(m.Position, m.Target))
        {
            if (ChooseBackwakeCourse(m, motion, -dir))
            {
                m.Aim = SafeNormalize(motion.TangentAt(0f));
                motion.Progress = motion.TravelDuration = 0f;
                motion.Phase = BackwakePhase.Retreat;
                SwimBackwake(m, motion, motion.Advance(1f, BackwakeTuning.RetreatSeconds));
            }
            else motion.Recover(0.35f);
            return;
        }

        var way = her ? WayToHer(m.Position) : dir;
        m.Velocity = MoveToward(m.Velocity, way * MurkSwimSpeed(m), BlightTuning.MurkAcceleration * Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        if (m.Velocity.LengthSquared() > 0.01f) m.Aim = SafeNormalize(m.Velocity);
    }

    bool ChooseBackwakeCourse(Murkling m, BackwakeMotion motion, Vector2 away)
    {
        if (away == Vector2.Zero) away = Vector2.UnitX;
        var side = new Vector2(-away.Y, away.X) * (m.Seed % 2f < 1f ? 1f : -1f);
        motion.Origin = m.Position;
        foreach (float scale in BackwakeCourseScales)
        {
            motion.Course = away * (BackwakeTuning.RetreatDistance * scale);
            motion.Bend = side * (BackwakeTuning.Bow * scale);
            if (BackwakeCourseClear(m, motion, 0f, 1f)) return true;
            motion.Bend = -motion.Bend;
            if (BackwakeCourseClear(m, motion, 0f, 1f)) return true;
        }
        return false;
    }

    bool SwimBackwake(Murkling m, BackwakeMotion motion, float progress)
    {
        var next = motion.PointAt(progress);
        if (!BackwakeCourseClear(m, motion, motion.Progress, progress))
        {
            motion.Recover();
            m.Velocity = Vector2.Zero;
            return false;
        }
        m.Velocity = (next - m.Position) / Dt;
        m.Aim = SafeNormalize(motion.TangentAt(progress)) * (motion.Phase == BackwakePhase.Return ? -1f : 1f);
        m.Position = next;
        motion.Progress = progress;
        return true;
    }

    bool BackwakeCourseClear(Murkling m, BackwakeMotion motion, float from, float to)
    {
        // Bound each step along the curve so a fast return still stops at thin obstacles.
        float maxTangent = MathF.Max(motion.TangentAt(from).Length(), motion.TangentAt(to).Length());
        int samples = Math.Max(1, (int)MathF.Ceiling(maxTangent * MathF.Abs(to - from) / 0.2f));
        for (int i = 1; i <= samples; i++)
            if (!Clear(motion.PointAt(from + (to - from) * i / samples), m.Body)) return false;
        return true;
    }
}
