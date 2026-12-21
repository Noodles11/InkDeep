using System;

namespace OctoShoots.Core.Plane;

/// <summary>How much of a threat a Murkling is to her, rated once as it buds (0.259.0): easy, normal or hard.</summary>
public enum MurkThreat { Easy, Normal, Hard }

/// <summary>
/// A Murkling's threat rating (0.259.0, GAME.md "Threat ratings"): T = (H / I) × (M / D) / L, the share of her light a
/// fight to the end would cost her, where H is its hit on her, I the seconds between its hits, M its meter, D her fire
/// power (damage a second) and L her light, all as they stand as it buds. Rated once: it never changes in a fight.
/// </summary>
public static class MurkThreatTuning
{
    public const float Phi = 1.6180340f;
    /// <summary>The bands: normal from NormalFrom, hard from HardFrom (× 1.5 in 0.354.0 with every Murkling's hit, so
    /// the bands still split them as before).</summary>
    public const float NormalFrom = 0.225f, HardFrom = 0.675f;
    /// <summary>Seconds between its hits: a basic one's touch then cling, the dashing kinds' strike.</summary>
    public const float BasicInterval = 1.5f, StrikeInterval = 2.2f;
    /// <summary>By band: how long her beam must rest on it to wake it (s), and what its specks are worth (× 1, φ, φ²).</summary>
    public static readonly float[] WakeSeconds = { 2f, 1.2f, 0.5f };
    public static readonly float[] Reward = { 1f, Phi, Phi * Phi };

    public static float Of(float hit, float interval, float meter, float herDps, float herHp) =>
        hit / MathF.Max(interval, 0.01f) * (meter / MathF.Max(herDps, 0.01f)) / MathF.Max(herHp, 1f);

    public static MurkThreat Band(float threat) => threat >= HardFrom ? MurkThreat.Hard : threat >= NormalFrom ? MurkThreat.Normal : MurkThreat.Easy;
}

public sealed partial class PlaneWorld
{
    /// <summary>The Menace as a factor (0.259.0): × φ every four depths (Menace 0.4 a step), on Murklings' hits and meters (× √ on their numbers).</summary>
    public static float MenaceScaleOf(float menace) => MathF.Pow(MurkThreatTuning.Phi, 2.5f * menace);
    public float MenaceScale => MenaceScaleOf(Menace);
    float CountScale => MathF.Sqrt(MenaceScale);

    /// <summary>Her fire power: a plain shot's damage over the time between shots, with her damage and fire-rate stats.</summary>
    public float HerFirePower => PlaneCombatTuning.ShotDamage * DamageScale * FireScale / PlaneCombatTuning.ShotInterval;

    static int WakeTicksFor(Murkling m) => (int)(MurkThreatTuning.WakeSeconds[(int)m.Threat] * TickRate);

    /// <summary>Rates a Murkling once, as it buds (its first step): from its hit, its kind's tempo, its meter, her fire power and her light.</summary>
    void RateMurkling(Murkling m)
    {
        m.Rated = true;
        bool strikes = m.Kind is MurkKind.Thrower or MurkKind.Backwake or MurkKind.Teleporter;
        float hit = (strikes ? MurkStrikeTuning.DashDamage : BlightTuning.ContactDamage * (m.Prime ? BlightTuning.PrimeHit : 1f)) * MurklingDamageScale(m);
        m.ThreatValue = MurkThreatTuning.Of(hit, strikes ? MurkThreatTuning.StrikeInterval : MurkThreatTuning.BasicInterval,
            m.Corruption.Max, HerFirePower, Player.Hp);
        m.Threat = MurkThreatTuning.Band(m.ThreatValue);
    }
}
