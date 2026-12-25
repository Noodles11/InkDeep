using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// Her whirl (0.412.0): Clementine turning about her own axis, faster and faster, till her beam runs together into one
/// round light; then holding, then slowing at the pace she sped up. The Maelstrom pearl does it for her; turning her aim
/// round and round fast enough by hand (the mouse or a stick) does the same, for as long as the hand keeps on: once
/// caught, she needs much less of it to stay up. The water she turns pushes everything loose away from her, the harder
/// the faster she turns, and heavier things only once she is fast. (tune)
/// </summary>
public static class WhirlTuning
{
    /// <summary>Full speed (rad/s: about four turns a second), how long she takes to reach it from rest, and to stop from it (s).</summary>
    public const float TopSpeed = 26f, SpinUp = 1.2f;
    /// <summary>By hand: the hand's speed (rad/s) and whole turns one way that set her whirling; the speed that keeps her at
    /// it; and how long the hand's speed is averaged over (s).</summary>
    public const float Catch = 10f, CatchTurns = 1.25f, Keep = 5f, Smooth = 0.2f;
    /// <summary>The slowest she turns while slowing: at it she comes round to where she aims, and stops there.</summary>
    public const float Settle = 5f;
    /// <summary>How far the water she turns reaches (m; half of it as she begins), how hard it pushes out at her bell (m/s),
    /// and how much of that carries things round her.</summary>
    public const float Reach = 6f, Push = 16f, Round = 0.6f;
    /// <summary>How quickly a creature's shot takes on the water's way (per s).</summary>
    public const float Bend = 6f;
    /// <summary>The share of full speed past which each kind of thing begins to give.</summary>
    public const float Light = 0f, Creature = 0.15f, Strong = 0.4f, Heavy = 0.55f;
    /// <summary>The share of full speed from which her beam begins to run together (whole at full speed).</summary>
    public const float BlurFrom = 0.8f;
    /// <summary>The Lighthouse build: how long her beams keep turning once the pearl's whirl is over (s), how fast (rad/s: a
    /// turn in two seconds), and how long what a beam falls on stands still (s: till the next one comes round to it).</summary>
    public const float Lighthouse = 5f, LighthouseTurn = MathF.PI, LighthouseHold = 1.25f;

    public static float Ease(float u) => u * u * (3f - 2f * u);
    /// <summary>Ease undone: how far along she is at this share of full speed.</summary>
    public static float Unease(float share) => 0.5f - MathF.Sin(MathF.Asin(1f - 2f * Math.Clamp(share, 0f, 1f)) / 3f);
}

public enum WhirlPhase { None, Up, Full, Down }

public sealed partial class PlaneWorld
{
    /// <summary>Where the hand last aimed (rad), its speed (rad/s, averaged) and how far it has turned one way.</summary>
    float _handAt, _handRate, _handTurned;
    bool _handSeen;

    /// <summary>How fast she whirls, as a share of full speed (0..1).</summary>
    public float WhirlPower => Defeated ? 0f : WhirlTuning.Ease(Player.WhirlUp);
    /// <summary>How far her beam has run together into a round light (0 a cone → 1).</summary>
    public float WhirlBlur
    {
        get
        {
            float t = Math.Clamp((WhirlPower - WhirlTuning.BlurFrom) / (1f - WhirlTuning.BlurFrom), 0f, 1f);
            return WhirlTuning.Ease(t);
        }
    }
    /// <summary>How far round her the water she turns reaches now (m).</summary>
    public float WhirlReach => _whirlReach * (0.5f + 0.5f * WhirlPower);

    /// <summary>Whether the pearl is turning her now, not slowing yet (using it again then would be wasted).</summary>
    bool PearlWhirls => Player is { WhirlByHand: false, WhirlPhase: WhirlPhase.Up or WhirlPhase.Full };

    /// <summary>The reach of the water she turns at full speed: the pearl's with its modifier, by hand the plain one.</summary>
    float _whirlReach = WhirlTuning.Reach;
    /// <summary>How quickly the pearl's wider water draws in (m/s) once the hand carries the whirl on.</summary>
    const float WhirlDrawIn = 5f;

    void BeginWhirl(float seconds)
    {
        var p = Player;
        _whirlReach = WhirlTuning.Reach + Boosted(Items.Boost.UseReach);
        if (p.WhirlPhase == WhirlPhase.None) StartWhirl(_handRate < 0f ? -1f : 1f, WhirlTuning.TopSpeed * WhirlPower);
        else p.WhirlPhase = WhirlPhase.Up;
        p.Lighthouse = 0f;
        p.WhirlByHand = false;
        p.WhirlLeft = seconds;
    }

    void StartWhirl(float turn, float speed)
    {
        var p = Player;
        p.WhirlPhase = WhirlPhase.Up;
        p.WhirlTurn = turn;
        p.WhirlUp = WhirlTuning.Unease(speed / WhirlTuning.TopSpeed);
        p.WhirlAngle = MathF.Atan2(p.Aim.Y, p.Aim.X);
    }

    /// <summary>Her whirl this step: the way she aims, the hand's own unless she is whirling.</summary>
    Vector2 StepWhirl(Vector2 hand)
    {
        var p = Player;
        FollowHand(hand);
        if (p.Lighthouse > 0f)
        {
            // (Its time runs once her light has come apart into beams again.)
            if (WhirlBlur <= 0f) p.Lighthouse = MathF.Max(0f, p.Lighthouse - Dt);
            p.LighthouseAngle = Wrap(p.LighthouseAngle + p.WhirlTurn * WhirlTuning.LighthouseTurn * Dt);
        }
        bool caught = MathF.Abs(_handRate) >= WhirlTuning.Catch && MathF.Abs(_handTurned) >= WhirlTuning.CatchTurns * MathF.Tau;
        if (p.WhirlPhase == WhirlPhase.None)
        {
            // (What is left of the water's turning as she stops dies down.)
            p.WhirlUp = MathF.Max(0f, p.WhirlUp - Dt / WhirlTuning.SpinUp);
            if (!caught) return hand;
            StartWhirl(MathF.Sign(_handRate), MathF.Abs(_handRate));
            p.WhirlByHand = true;
            _whirlReach = WhirlTuning.Reach;
        }
        if (p is { WhirlByHand: true, WhirlPhase: not WhirlPhase.Down }) _whirlReach = MathF.Max(WhirlTuning.Reach, _whirlReach - WhirlDrawIn * Dt);
        bool kept = _handRate * p.WhirlTurn >= WhirlTuning.Keep;
        switch (p.WhirlPhase)
        {
            case WhirlPhase.Up:
                p.WhirlUp = MathF.Min(1f, p.WhirlUp + Dt / WhirlTuning.SpinUp);
                if (p.WhirlByHand && !kept) p.WhirlPhase = WhirlPhase.Down;
                else if (p.WhirlUp >= 1f)
                {
                    p.WhirlPhase = WhirlPhase.Full;
                    Events.Add(new PlaneEvent(PlaneEventType.Whirled, p.Position, p.Aim, p.WhirlByHand ? 1f : 0f));
                }
                break;
            case WhirlPhase.Full:
                if (!p.WhirlByHand && (p.WhirlLeft -= Dt) > 0f) break;
                // (The pearl's time up, the hand may carry it on.)
                if (!p.WhirlByHand && Run.Loadout.Has("lighthouse")) (p.Lighthouse, p.LighthouseAngle) = (WhirlTuning.Lighthouse, p.WhirlAngle);
                p.WhirlByHand = true;
                if (!kept) p.WhirlPhase = WhirlPhase.Down;
                break;
            case WhirlPhase.Down:
                p.WhirlUp = MathF.Max(0f, p.WhirlUp - Dt / WhirlTuning.SpinUp);
                if (caught && kept)
                {
                    p.WhirlByHand = true;
                    p.WhirlPhase = WhirlPhase.Up;
                }
                break;
        }
        float step = MathF.Max(WhirlTuning.TopSpeed * WhirlPower, WhirlTuning.Settle) * Dt;
        if (p.WhirlPhase == WhirlPhase.Down && step <= WhirlTuning.Settle * Dt)
        {
            // Slow enough: she comes to rest as she passes the way she is aimed.
            float to = _handSeen ? Wrap((_handAt - p.WhirlAngle) * p.WhirlTurn) : 0f;
            if (to >= 0f && to <= step)
            {
                p.WhirlPhase = WhirlPhase.None;
                _handTurned = 0f;
                return hand;
            }
        }
        p.WhirlAngle = Wrap(p.WhirlAngle + p.WhirlTurn * step);
        return new Vector2(MathF.Cos(p.WhirlAngle), MathF.Sin(p.WhirlAngle));
    }

    /// <summary>The hand's turning: its speed, and how far it has gone one way without stopping or turning back.</summary>
    void FollowHand(Vector2 hand)
    {
        float turned = 0f;
        if (hand.LengthSquared() > 1e-6f)
        {
            float at = MathF.Atan2(hand.Y, hand.X);
            if (_handSeen) turned = Wrap(at - _handAt);
            _handAt = at;
            _handSeen = true;
        }
        _handRate += (turned / Dt - _handRate) * (1f - MathF.Exp(-Dt / WhirlTuning.Smooth));
        if (turned * _handTurned < 0f || MathF.Abs(_handRate) < 0.6f * WhirlTuning.Catch) _handTurned = 0f;
        _handTurned += turned;
    }

    static float Wrap(float angle) => MathF.IEEERemainder(angle, MathF.Tau);

    /// <summary>The water she turns: everything loose in its reach is pushed out and round her, the nearer the harder.</summary>
    void StepWhirlPush()
    {
        float power = WhirlPower;
        if (power <= 0.02f) return;
        var her = Player.Position;
        float reach = WhirlReach;
        // The water's push on a thing here that gives from this share of full speed on (m/s; none past its reach).
        Vector2 Flow(Vector2 at, float gives)
        {
            var off = at - her;
            float d = off.Length();
            if (d >= reach || power <= gives) return Vector2.Zero;
            var way = d > 1e-4f ? off / d : -Player.Aim;
            float push = WhirlTuning.Push * (power - gives) / (1f - gives) * (1f - d / reach);
            return (way + new Vector2(-way.Y, way.X) * (Player.WhirlTurn * WhirlTuning.Round)) * push;
        }
        bool Carry(ref Vector2 at, float radius, float gives)
        {
            var flow = Flow(at, gives);
            if (flow == Vector2.Zero) return false;
            Move(ref at, ref flow, MathF.Min(radius, 0.5f), report: false);
            return true;
        }

        // (Fast enough, she throws off whatever clings to her.)
        if (power > 0.5f) ShakeOff();
        foreach (var mob in Mobs)
            if (mob.Alive) Carry(ref mob.Position, PufferlingTuning.CalmRadius, WhirlTuning.Creature);
        foreach (var m in Murklings)
            if (m.Present && !m.Clinging && m.Bud <= 0f)
                Carry(ref m.Position, m.Body, m.Prime || m.Elite != EliteMod.None ? WhirlTuning.Strong : WhirlTuning.Creature);
        foreach (var b in Blotters)
            if (b.Alive && b.Rise <= 0f) Carry(ref b.Position, BlotterTuning.Radius, WhirlTuning.Creature);
        foreach (var w in Inkwardens)
            if (w.Alive) Carry(ref w.Position, WardenTuning.Radius, WhirlTuning.Heavy);
        foreach (var t in Thumpsquirts)
            if (t.Alive && !t.Airborne) Carry(ref t.Position, ThumpTuning.Body, WhirlTuning.Heavy);
        foreach (var fish in Fish) Carry(ref fish.Position, PufferlingTuning.CalmRadius, WhirlTuning.Light);
        foreach (var fish in ReefFish)
            if (!fish.Gone) Carry(ref fish.Position, 0.25f, WhirlTuning.Light);
        foreach (var shell in Shells)
            if (!shell.Taken) Carry(ref shell.Position, 0.1f, WhirlTuning.Light);
        foreach (var pearl in Pearls)
            if (!pearl.Taken && !pearl.Absorbing) Carry(ref pearl.Position, 0.2f, WhirlTuning.Light);
        foreach (var bomb in LightBombs) Carry(ref bomb.Position, LightBombTuning.HitRadius, WhirlTuning.Light);
        // Their shots and throws are carried too, and bent away from her.
        foreach (var shot in Shots)
        {
            if (shot.FromPlayer) continue;
            var was = shot.Position;
            if (!Carry(ref shot.Position, shot.Radius, WhirlTuning.Light)) continue;
            shot.Line += shot.Position - was;
            shot.Velocity += Flow(shot.Position, WhirlTuning.Light) * (WhirlTuning.Bend * Dt);
        }
        foreach (var s in MurkShots)
            if (Carry(ref s.Position, s.Radius, WhirlTuning.Light))
                s.Velocity += Flow(s.Position, WhirlTuning.Light) * (WhirlTuning.Bend * Dt);
        foreach (var vase in Vases)
            if (!vase.Broken && Flow(vase.Position, WhirlTuning.Heavy) is { } flow && flow != Vector2.Zero)
                SweepVase(vase, her, Vector2.Distance(vase.Position, her) - vase.Radius + flow.Length() * Dt);
    }
}
