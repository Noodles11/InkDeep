using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// A budded murkling's native size sets its grade. The core fills the shell as corruption
/// is removed. In the dark, corruption recovers after Grace seconds.
/// </summary>
public static class MurkSizeTuning
{
    /// <summary>The visible, hittable shell relative to the radius used for movement and attacks.</summary>
    public const float ShellScale = 1.5f;

    /// <summary>Its glowing core's radius (the size of the core of light it leaves, CoreView's new core).</summary>
    public const float Core = 0.275f;
    /// <summary>(0.151.0) Bigger: the least as a regular one was, the most a big blot (a lesser one, an elite one, as large a share as before).</summary>
    public const float Least = 0.5f, Most = 1.5f, Skew = 1.4f;
    public const float LesserBelow = 0.69f, BigAbove = 1.25f;
    public const float StandardShell = 0.9f;
    /// <summary>(0.354.0) Its body against its full size: a regular one's shell (StandardShell × BodyShare × ShellScale)
    /// is twice her starting radius, 0.7 m. Full keeps its scale for grades, loot, hits and strikes.</summary>
    public const float BodyShare = 0.7f / (StandardShell * ShellScale);
    /// <summary>Its meter keeps the sizes' span before they grew (0.151.0): a big one is no tougher than it was.</summary>
    public const float MeterLeast = 0.36f, MeterMost = 0.68f;
    public const float Grace = 1f, Regrow = 0.12f;

    /// <summary>A full size from its seed (0..100): even, steady, and drawing nothing from the level's dice.</summary>
    public static float FullOf(float seed)
    {
        float h = MathF.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
        float t = h - MathF.Floor(h);
        return Least + (Most - Least) * MathF.Pow(t, Skew);
    }

    public static MurkGrade GradeOf(float full) => full < LesserBelow ? MurkGrade.Lesser : full > BigAbove ? MurkGrade.Big : MurkGrade.Regular;

    /// <summary>Its meter against a plain murkling's: its ink round its core against a plain one's, as big as its full size (× growth) was before the sizes grew.</summary>
    public static float MeterScale(float full, float growth = 1f)
    {
        float was = (MeterLeast + (full / growth - Least) * (MeterMost - MeterLeast) / (Most - Least)) * growth;
        return (was - Core) / (BlightTuning.MurkRadius - Core);
    }
}

/// <summary>A sized murkling's grade, by its full size: what it leaves when freed.</summary>
public enum MurkGrade { Regular, Lesser, Big }

public sealed partial class PlaneWorld
{
    /// <summary>A murkling budded from the ink is given its full size (× growth: the Menace's, in the adventure), its grade and its meter (Bud).</summary>
    void Size(Murkling m, float menaceMeter)
    {
        float native = MurkSizeTuning.FullOf(m.Seed);
        m.Full = native * MurkGrowth;
        m.Grade = MurkSizeTuning.GradeOf(Options.LumenGrowth ? native : m.Full);
        m.Corruption.Max = m.Corruption.Value = Options.LumenGrowth
            ? BlightTuning.MurkCorruption
            : menaceMeter * MurkSizeTuning.MeterScale(m.Full, MurkGrowth);
        m.Radius = m.Body = m.Full * MurkSizeTuning.BodyShare;
    }

    /// <summary>The grade a murkling of this seed is sized to (as Size grades it).</summary>
    MurkGrade GradeFor(float seed)
    {
        float native = MurkSizeTuning.FullOf(seed);
        return MurkSizeTuning.GradeOf(Options.LumenGrowth ? native : native * MurkGrowth);
    }

    static float MurklingSizeFactor(Murkling m) => m.Sized
        ? m.GrownRadius / MurkSizeTuning.StandardShell : MathF.Max(1f, m.FixedGrowth);

    static float LegacyMurklingDamageScale(Murkling m) => m.Sized ? 0.45f + 0.6f * m.GrownRadius : 1f;

    /// <summary>(0.259.0) Its hit and meter against a plain one's: its own size (its native one, the Menace's growth taken
    /// out) × the Menace's golden-ratio factor, over her body.</summary>
    public float MurklingDamageScale(Murkling m) => (Options.LumenGrowth
        ? Threat(m, BodyScale) : LegacyMurklingDamageScale(m)) * HitMul(m);

    float Threat(Murkling m, float body) => MurklingSizeFactor(m) / SizeGrowth(m) * MenaceScale / body;

    /// <summary>How much the Menace grew it (its size is drawn so; its hit and meter take MenaceScale instead).</summary>
    float SizeGrowth(Murkling m) => m.Sized ? MurkGrowth : MathF.Max(1f, m.FixedGrowth);

    public float MurklingDrainRate(Murkling m) => m.ClingDrain * MurklingDamageScale(m);

    void SyncMurklingThreats()
    {
        if (!Options.LumenGrowth) return;
        float body = BodyScale;
        foreach (var m in Murklings)
            if (m.Alive) ApplyMurklingThreat(m, body);
    }

    void ApplyMurklingThreat(Murkling m, float body)
    {
        float threat = Threat(m, body);
        if (m.AppliedThreat == threat) return;
        float change = threat / m.AppliedThreat;
        m.Corruption.Max *= change;
        m.Corruption.Value *= change;
        m.Corruption.LastHit *= change;
        m.AppliedThreat = threat;
    }

    /// <summary>How long a creature has been out of every light of hers (long, if her light never found it).</summary>
    float DarkFor(object kin) => _glare.TryGetValue(kin, out var g) ? g.Dark : float.MaxValue;

    /// <summary>
    /// Restores corruption in the dark and keeps the shell and collision size at their full radius.
    /// </summary>
    void StepMurkSizes()
    {
        foreach (var m in Murklings)
        {
            if (!m.Alive || !m.Sized) continue;
            var meter = m.Corruption;
            if (!m.Budding && !m.Dividing && meter.Value < meter.Max && DarkFor(m) >= MurkSizeTuning.Grace && meter.Since >= MurkSizeTuning.Grace)
                meter.Value = MathF.Min(meter.Max, meter.Value + MurkSizeTuning.Regrow * meter.Max * Dt);
            m.Radius = m.Body = m.GrownRadius * MurkSizeTuning.BodyShare * BodyMul(m);
        }
    }
}
