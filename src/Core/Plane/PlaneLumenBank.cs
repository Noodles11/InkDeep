using System;
using System.Collections.Generic;
using System.Numerics;
using OctoShoots.Core.Items;

namespace OctoShoots.Core.Plane;

/// <summary>
/// The lumen bank (0.256.0): in a light spring (the gonad well) she holds the action button and her lumens pour out of
/// her into her jelly's bank, which outlives the dive; it stops at <see cref="Floor"/> so banking never kills her.
/// The spring heals no more. Each time the banked lumens reach the next threshold she picks a stat to raise, there and
/// then (<see cref="WellTuning"/>, 0.282.0).
/// </summary>
public static class LumenBankTuning
{
    /// <summary>Lumens a second she pours in while the button is held, and what she always keeps.</summary>
    public const float Rate = 0.35f, Floor = LumenTuning.Start;
}

/// <summary>
/// Her stat levels for good (0.282.0): each time the lumens banked at the springs reach the next threshold, three stats
/// are offered and the one she picks gains a level at once. (tune)
/// </summary>
public static class WellTuning
{
    public const int MostLevel = 5;
    /// <summary>The next upgrade's threshold: ThresholdBase + ThresholdStep × the upgrades she has taken (4, 6, 8, …; all
    /// 40 levels about 1720 lumens). What passes it carries on to the next.</summary>
    public const float ThresholdBase = 4f, ThresholdStep = 2f;
    /// <summary>Stats offered at once, and how much more likely the one she raised last is to be among them.</summary>
    public const int OfferCount = 3;
    public const float LastWeight = 3f;

    public sealed record WellStat(string Id, string Name, Stat Stat, StatOp Op, float Per);

    /// <summary>Each level adds Per (a share of the stat for a Mult, the amount for an Add).</summary>
    public static readonly WellStat[] Stats =
    {
        new("damage", "Shot damage", Stat.Damage, StatOp.Mult, 0.10f),
        new("rate", "Fire rate", Stat.FireRate, StatOp.Mult, 0.08f),
        new("range", "Shot range", Stat.Range, StatOp.Mult, 0.10f),
        new("speed", "Swim speed", Stat.Speed, StatOp.Mult, 0.05f),
        new("dash", "Dash cooldown", Stat.DashCooldown, StatOp.Mult, -0.08f),
        new("carry", "Lumen carry", Stat.LumenCarry, StatOp.Add, LumenCarryTuning.Per),
        new("magnet", "Lumen magnet", Stat.LumenMagnet, StatOp.Add, SpeckTuning.MagnetPer),
        new("luck", "Luck", Stat.Luck, StatOp.Add, 1f),
    };

    public static float Threshold(int taken) => ThresholdBase + ThresholdStep * taken;

    public static int Taken(IReadOnlyDictionary<string, int> levels)
    {
        int n = 0;
        foreach (var level in levels.Values) n += level;
        return n;
    }

    /// <summary>Up to <paramref name="count"/> different stats below the top, picked at random, the one raised last
    /// weighing LastWeight; none once every stat is at the top.</summary>
    public static List<string> Offer(IReadOnlyDictionary<string, int> levels, string? last, Random rng, int count = OfferCount)
    {
        var pool = new List<string>();
        foreach (var s in Stats)
            if ((levels.TryGetValue(s.Id, out int n) ? n : 0) < MostLevel) pool.Add(s.Id);
        var offer = new List<string>();
        while (offer.Count < count && pool.Count > 0)
        {
            float total = 0f;
            foreach (var id in pool) total += id == last ? LastWeight : 1f;
            float roll = (float)rng.NextDouble() * total;
            int i = 0;
            for (; i < pool.Count - 1; i++)
            {
                roll -= pool[i] == last ? LastWeight : 1f;
                if (roll < 0f) break;
            }
            offer.Add(pool[i]);
            pool.RemoveAt(i);
        }
        return offer;
    }

    public static IEnumerable<StatMod> Mods(IReadOnlyDictionary<string, int> levels)
    {
        foreach (var s in Stats)
            if (levels.TryGetValue(s.Id, out int n) && n > 0)
                yield return new StatMod { Stat = s.Stat, Op = s.Op, Value = s.Op == StatOp.Mult ? 1f + s.Per * n : s.Per * n };
    }

    /// <summary>What so many levels of a stat do, as the well shows it ("+20%", "+0.2 lumens").</summary>
    public static string Effect(string id, int level)
    {
        var s = Array.Find(Stats, x => x.Id == id)!;
        float v = s.Per * level;
        return s.Stat switch
        {
            Stat.LumenCarry => $"{LumenCarryTuning.Base + v:0.0} lumens",
            Stat.LumenMagnet => $"{SpeckTuning.Magnet + v:0.0} m",
            Stat.Luck => $"+{v:0}",
            _ => $"{(v < 0f ? "−" : "+")}{MathF.Abs(v) * 100f:0}%",
        };
    }
}

public sealed partial class PlaneWorld
{
    /// <summary>She is pouring lumens into the bank this step.</summary>
    public bool Banking { get; private set; }
    float _bankStreak;

    /// <summary>The bank's step: held in a spring, her lumens leave her down to the floor; let go, the streak is told (LumensBanked, Size).</summary>
    void StepBank(in PlaneInput input)
    {
        var p = Player;
        LightSpring? at = null;
        if (input.Bank && !Defeated)
            foreach (var s in Springs)
                if (!s.Spent && Vector2.Distance(p.Position, s.Position) <= SpringTuning.Radius) { at = s; break; }
        float take = at is null ? 0f : MathF.Min(LumenBankTuning.Rate * LumenTuning.Hp * Dt, p.Hp - LumenBankTuning.Floor * LumenTuning.Hp);
        Banking = take > 0f;
        foreach (var s in Springs) s.Banking = Banking && s == at;
        if (Banking)
        {
            p.Hp -= take;
            Run.Hp = p.Hp;
            float lumens = take / LumenTuning.Hp;
            Run.Banked += lumens;
            _bankStreak += lumens;
            return;
        }
        if (_bankStreak <= 0f) return;
        Events.Add(new PlaneEvent(PlaneEventType.LumensBanked, p.Position, Vector2.Zero, _bankStreak));
        _bankStreak = 0f;
    }
}
