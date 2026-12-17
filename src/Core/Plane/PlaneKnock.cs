using System;
using System.Numerics;
using OctoShoots.Core.Items;

namespace OctoShoots.Core.Plane;

/// <summary>
/// Her light's hits shove a corrupted creature a little along the shot (docs/CORRUPTION.md): the smaller it is, the
/// further. A creature of Reference radius takes Speed metres a second, a smaller or bigger one Reference/radius times
/// that (within Least–Most of it), easing off at Decay (about Speed/Decay metres all told); hits in quick succession
/// add up to at most Stack shoves' worth. Rooted creatures (Blightroots, Lashjaws) are not moved. A shot's shove also
/// follows how hard it hit (0.219.0): the square root of its light over a plain shot's, within Weakest–Hardest.
/// </summary>
public static class KnockTuning
{
    public const float Speed = 4f, Reference = 0.5f, Least = 0.25f, Most = 1.4f, Decay = 9f, Stack = 1.5f;
    public const float Weakest = 0.6f, Hardest = 2.2f;
    /// <summary>(0.321.0) No shot or run of shots (blasts aside) shoves a creature faster than this (m/s): about Fastest/Decay metres.</summary>
    public const float Fastest = 16f;

    /// <summary>A shot's shove for the light it struck with (a plain shot's 1).</summary>
    public static float ForHit(float light) =>
        Math.Clamp(MathF.Sqrt(MathF.Max(light, 0f) / PlaneCombatTuning.ShotDamage), Weakest, Hardest);
}

public sealed partial class PlaneWorld
{
    /// <summary>The shove (m/s) a shot of her light gives a creature of this radius (her knockback stat included).</summary>
    public float KnockFor(float radius) =>
        KnockTuning.Speed * Math.Clamp(KnockTuning.Reference / MathF.Max(radius, 0.05f), KnockTuning.Least, KnockTuning.Most) * Run.Loadout.Stats[Stat.Knockback];

    /// <summary>A shot along <paramref name="dir"/> shoves a creature of this radius (its knock velocity, capped).</summary>
    void Shove(ref Vector2 knock, Vector2 dir, float radius, float scale = 1f, bool blast = false)
    {
        if (dir.LengthSquared() < 1e-8f) return;
        // (scale: a gun's shot shoves harder, PlaneShot.Knock.)
        float speed = KnockFor(radius) * scale;
        knock += Vector2.Normalize(dir) * speed;
        float most = blast ? speed * KnockTuning.Stack : MathF.Min(speed * KnockTuning.Stack, KnockTuning.Fastest);
        if (knock.LengthSquared() > most * most) knock = Vector2.Normalize(knock) * most;
    }

    /// <summary>Every shoved creature drifts with its knock as it eases off; stopped dead by rock (never pushed into it).</summary>
    void StepKnocks()
    {
        foreach (var m in Murklings)
            if (m.Present && !m.Clinging && !m.Budding && !m.Dividing) Drift(ref m.Position, ref m.Knock, m.Body);
        foreach (var b in Blotters)
            if (b.Alive && b.Rise <= 0f) Drift(ref b.Position, ref b.Knock, BlotterTuning.Radius);
        foreach (var w in Inkwardens)
            if (w.Alive) Drift(ref w.Position, ref w.Knock, WardenTuning.Radius);
        foreach (var t in Thumpsquirts)
            if (t.Alive && !t.Airborne) Drift(ref t.Position, ref t.Knock, ThumpTuning.Body);
        foreach (var f in Flounders)
        {
            if (!f.Corrupted || f.Freed || f.Gone || f.Knock == Vector2.Zero) continue;
            var before = f.Position;
            Drift(ref f.Position, ref f.Knock, FlounderTuning.Radius);
            f.Home += f.Position - before;
        }
    }

    void Drift(ref Vector2 position, ref Vector2 knock, float radius)
    {
        if (knock.LengthSquared() < 1e-4f)
        {
            knock = Vector2.Zero;
            return;
        }
        // A small probe: big bodies may already brush the rock they live by; they only move where the water is open.
        var next = position + knock * Dt;
        if (Clear(next, MathF.Min(radius, 0.5f))) position = next;
        else knock = Vector2.Zero;
        knock *= MathF.Exp(-KnockTuning.Decay * Dt);
    }
}
