using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>A light of hers left in the water (Cast-Off Light's double, Daybreak's burst): how long it has been there and stays.</summary>
public sealed class LeftLight : ILightOwner
{
    public Vector2 Position;
    public float Age, Life;
    /// <summary>How much of it shows: it comes at once and shrinks away over its last moments.</summary>
    public float Shown => Math.Clamp((Life - Age) / 0.4f, 0f, 1f);
    internal LightEmitter? Emitter;
    float ILightOwner.Energy => 1f;
    float ILightOwner.Absorb(float amount) => 0f;
}

/// <summary>
/// Cast-Off Light (docs/PEARLS.md, "Biology"): a dash leaves a glowing double where it began, and hunters near it go for it
/// in place of her; her own lamp is out for as long. One at a time.
/// </summary>
public sealed partial class PlaneWorld
{
    /// <summary>Her double now (null: none).</summary>
    public LeftLight? Double { get; private set; }

    void LeaveDouble()
    {
        DropDouble();
        Double = new LeftLight { Position = Player.Position, Life = Run.Body.Double };
        // (It shows what is round it and wakes nobody.)
        Double.Emitter = Lights.Add(new LightEmitter
        {
            Owner = Double, Position = Double.Position, Range = BodyPearls.DoubleReach, Intensity = BodyPearls.DoubleLight, Drinkable = false, Wakes = 0f,
        });
        Player.LampOut = Run.Body.DoubleDark;
    }

    void StepDouble()
    {
        Player.LampOut = MathF.Max(0f, Player.LampOut - Dt);
        if (Double is not { } it || (it.Age += Dt) < it.Life) return;
        if (Run.Body.LastFlash)
        {
            Still(it.Position, BodyPearls.FlashReach, BodyPearls.FlashStills);
            Events.Add(new PlaneEvent(PlaneEventType.DoubleFlashed, it.Position, Vector2.Zero, BodyPearls.FlashReach));
        }
        DropDouble();
    }

    void DropDouble()
    {
        if (Double?.Emitter is { } light) Lights.Remove(light);
        Double = null;
    }

    /// <summary>Whether a woken Murkling goes for her double in place of her: it sees it from near enough.</summary>
    bool Lured(Murkling m) => Double is { } it && !m.Prime && m.Fish is null && m.LockedLight?.Owner == Her
        && Vector2.Distance(it.Position, m.Position) <= Run.Body.DoubleDraw + m.ShellRadius && LineOfSight(it.Position, m.Position);

    /// <summary>It swims to her double and stays at it, letting go of any strike it was at.</summary>
    void StepLured(Murkling m)
    {
        m.Backwake?.Interrupt();
        m.Magnet?.Rest();
        m.Windup = m.Dash = m.HopTime = m.HopRest = m.StalkCommit = 0f;
        m.Target = Double!.Position;
        var to = m.Target - m.Position;
        float near = to.Length() - m.ShellRadius - 0.2f;
        m.Velocity = MoveToward(m.Velocity, SafeNormalize(to) * MurkSwimSpeed(m) * Math.Clamp(near, 0f, 1f), BlightTuning.MurkAcceleration * Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
    }

    /// <summary>Everything corrupted this near a point stands still for so long.</summary>
    void Still(Vector2 at, float reach, float seconds)
    {
        foreach (var (kin, where) in CorruptedNow())
        {
            if (Vector2.Distance(at, where) > reach) continue;
            if (!_glare.TryGetValue(kin, out var glare)) _glare[kin] = glare = new Glare();
            glare.Held = Math.Max(glare.Held, Tick + (long)(seconds * TickRate));
            glare.Seen = Tick;
        }
    }
}
