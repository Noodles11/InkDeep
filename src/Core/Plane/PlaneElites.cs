using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Items;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>An elite Murkling's modifiers (docs/GAME.md "Elites"): one violet ring round it for each.</summary>
[Flags]
public enum EliteMod
{
    None = 0,
    Armoured = 1 << 0, Cruel = 1 << 1, Swift = 1 << 2, Tiny = 1 << 3, Vengeful = 1 << 4,
    Regrowing = 1 << 5, Leech = 1 << 6, Splitting = 1 << 7, Shaded = 1 << 8, Spiteful = 1 << 9,
}

/// <summary>
/// (0.358.0) Elites instead of the bosses of depths 1–10: any Murkling may come out with modifiers, more often and with
/// more of them the deeper she is and the higher the danger. Rolled on their own stream (the levels are the same).
/// </summary>
public static class EliteTuning
{
    public const int MaxTiers = 4, Mods = 10;
    public const float Armour = 3f, Cruelty = 3f, Speed = 1.6f, Tiny = 0.6f, ShadedBurn = 0.5f;
    /// <summary>Vengeful: a ring of this many drops on her hit, at most once every RingEvery s; Spiteful's ring as it breaks.</summary>
    public const int VengefulDrops = 6, SpitefulDrops = 10, SplitInto = 2;
    public const float RingEvery = 0.6f;
    /// <summary>Regrowing: after RegrowAfter s unhit, this share of its meter back a second; Leech: this share back a hit (a second clinging).</summary>
    public const float RegrowAfter = 2f, Regrow = 0.08f, Leech = 0.15f;
    /// <summary>Rewards: ShellsMin–ShellsMax shells a modifier; a pearl with PearlPer × n × (1 + PearlLuck × luck), at most PearlMax.</summary>
    public const int ShellsMin = 2, ShellsMax = 4;
    public const float PearlPer = 0.03f, PearlLuck = 0.15f, PearlMax = 0.2f;

    /// <summary>The chance a Murkling out of the nests comes out elite (0.432.0: half of what it was): 1.5% at depth 1, 6% at 2,
    /// +1.75% a depth (20% at 10), × (1 + ¼ danger).</summary>
    public static float Chance(int depth, int danger)
    {
        if (depth < 1 || depth >= Crossover.FinalDepth) return 0f;
        float at = depth == 1 ? 0.015f : 0.06f + 0.0175f * (depth - 2);
        return at * (1f + 0.25f * danger);
    }

    /// <summary>The chance of a second modifier: 25% at depth 1 to 45% at 10, × (1 + ¼ danger), at most 70% (each further one half the last).</summary>
    public static float NextTier(int depth, int danger)
    {
        float at = 0.25f + 0.2f * (Math.Clamp(depth, 1, 10) - 1) / 9f;
        return MathF.Min(0.7f, at * (1f + 0.25f * danger));
    }

    public static int Tier(EliteMod mods) => System.Numerics.BitOperations.PopCount((uint)mods);
}

public sealed partial class PlaneWorld
{
    Rng? _eliteRng;
    Rng EliteRng => _eliteRng ??= new Rng(Map.Seed ^ 0xE1_17E5_0D1CEUL);
    /// <summary>Set while a prime's pieces or a splitting elite's come out: they are never elite.</summary>
    bool _plainBuds;

    /// <summary>A Murkling just made may come out elite (PlaneOptions.Elites).</summary>
    void RollElite(Murkling m)
    {
        if (!Options.Elites || _plainBuds || m.Prime || m.Lesser || m.Kind == MurkKind.Shoal) return;
        var rng = EliteRng;
        if (!_nestling && rng.NextFloat() >= EliteTuning.Chance(Map.Depth, Danger)) return;
        int tiers = 1;
        float next = EliteTuning.NextTier(Map.Depth, Danger);
        while (tiers < EliteTuning.MaxTiers && rng.NextFloat() < next)
        {
            tiers++;
            next *= 0.5f;
        }
        var mods = EliteMod.None;
        while (EliteTuning.Tier(mods) < tiers)
        {
            var mod = (EliteMod)(1 << rng.Int(EliteTuning.Mods));
            // (0.400.0) No leeches: Splitting would have nothing to split into.
            if (mod != EliteMod.Splitting || Options.Leeches) mods |= mod;
        }
        MakeElite(m, mods);
    }

    /// <summary>Makes it elite with these modifiers (verification sets them directly).</summary>
    public void MakeElite(Murkling m, EliteMod mods)
    {
        m.Elite = mods;
        if (mods.HasFlag(EliteMod.Armoured))
        {
            m.Corruption.Max *= EliteTuning.Armour;
            m.Corruption.Value *= EliteTuning.Armour;
        }
        if (mods.HasFlag(EliteMod.Tiny))
        {
            m.Radius *= EliteTuning.Tiny;
            m.Body *= EliteTuning.Tiny;
        }
        m.LastAt = m.Position;
    }

    /// <summary>Swift ones' extra way and Regrowing ones' meter, each step after they moved.</summary>
    void StepElites()
    {
        foreach (var m in Murklings)
        {
            if (!m.Alive || m.Elite == EliteMod.None) continue;
            if (m.Elite.HasFlag(EliteMod.Swift) && m.Present && !m.Clinging && !m.Budding)
            {
                var moved = m.Position - m.LastAt;
                // (A jump (a teleport, a cling) is not swum: only a step's own way is stretched.)
                if (moved.LengthSquared() < 0.25f)
                {
                    var extra = moved * ((EliteTuning.Speed - 1f) / Dt);
                    Move(ref m.Position, ref extra, m.Body, report: false);
                }
            }
            m.LastAt = m.Position;
            var meter = m.Corruption;
            if (m.Elite.HasFlag(EliteMod.Regrowing) && !m.Budding && !meter.Empty && meter.Value < meter.Max && meter.Since >= EliteTuning.RegrowAfter)
                meter.Value = MathF.Min(meter.Max, meter.Value + EliteTuning.Regrow * meter.Max * Dt);
        }
    }

    /// <summary>It hurts her: a Leech heals by what it took.</summary>
    bool HurtBy(Murkling m, float damage, Vector2 dir)
    {
        if (!HurtPlayer(damage, dir, DamageSource.Murkling)) return false;
        if (m.Elite.HasFlag(EliteMod.Leech)) Heal(m, EliteTuning.Leech);
        return true;
    }

    static void Heal(Murkling m, float share) =>
        m.Corruption.Value = MathF.Min(m.Corruption.Max, m.Corruption.Value + share * m.Corruption.Max);

    /// <summary>Her hit on it: a Vengeful one throws its ring back (at most once every RingEvery s).</summary>
    void EliteStruck(Murkling m)
    {
        if (!m.Elite.HasFlag(EliteMod.Vengeful) || Time - m.RingAt < EliteTuning.RingEvery) return;
        m.RingAt = Time;
        ThrowRing(m, EliteTuning.VengefulDrops);
    }

    /// <summary>A ring of its ink drops, flung out all round it (its throw's drops, its hit).</summary>
    void ThrowRing(Murkling m, int drops)
    {
        float speed = BlightTuning.ThrowSpeed + BlightTuning.ThrowSpeedPerMenace * Menace;
        float damage = BlightTuning.ThrowDamage * MurklingSizeFactor(m) / SizeGrowth(m) * MenaceScale * HitMul(m);
        float turn = EliteRng.Range(0f, MathF.Tau);
        for (int i = 0; i < drops; i++)
        {
            float a = turn + i * MathF.Tau / drops;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var at = m.Position + dir * m.Radius;
            MurkShots.Add(new MurkShot { Position = at, From = at, Velocity = dir * speed, FromMurkling = true, Damage = damage });
        }
        Events.Add(new PlaneEvent(PlaneEventType.MurklingThrow, m.Position, Vector2.UnitX));
    }

    /// <summary>Verification and tests: one hit of her light on it, as a shot's (reported, and freeing it if it empties).</summary>
    public void DebugHitMurkling(Murkling m, float light)
    {
        bool emptied = HitMurkling(m, light);
        ReportMurklingHit(m, emptied, Vector2.UnitX, light);
        if (emptied) BurstMurkling(m, ember: true);
    }

    static float HitMul(Murkling m) => m.Elite.HasFlag(EliteMod.Cruel) ? EliteTuning.Cruelty : 1f;
    static float BurnMul(Murkling m) => m.Elite.HasFlag(EliteMod.Shaded) ? EliteTuning.ShadedBurn : 1f;
    static float BodyMul(Murkling m) => m.Elite.HasFlag(EliteMod.Tiny) ? EliteTuning.Tiny : 1f;
    static float SpeedMul(Murkling m) => m.Elite.HasFlag(EliteMod.Swift) ? EliteTuning.Speed : 1f;

    /// <summary>An elite breaks: its last ring or its pieces, and its loot (shells, now and then a pearl).</summary>
    void EliteBurst(Murkling m)
    {
        if (m.Elite == EliteMod.None) return;
        int tier = EliteTuning.Tier(m.Elite);
        var rng = EliteRng;
        if (m.Elite.HasFlag(EliteMod.Spiteful)) ThrowRing(m, EliteTuning.SpitefulDrops);
        if (m.Elite.HasFlag(EliteMod.Splitting))
        {
            _budLater = _plainBuds = true;
            for (int i = 0; i < EliteTuning.SplitInto; i++)
            {
                float a = rng.Range(0f, MathF.Tau);
                var at = m.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * m.Radius * 0.5f;
                MakeMurkling(at, m.Area, prime: false, drink: false, born: true, fit: false, MurkGrade.Lesser, MurkKind.Basic);
            }
            _budLater = _plainBuds = false;
        }
        int shells = tier * EliteTuning.ShellsMin + Enumerable.Range(0, tier).Sum(_ => rng.Int(EliteTuning.ShellsMax - EliteTuning.ShellsMin + 1));
        for (int i = 0; i < shells; i++)
        {
            float a = rng.Range(0f, MathF.Tau);
            Shells.Add(FoundShell(m.Position, ShellWorth.Pot, new Vector2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(2f, 4f), rng));
        }
        float pearl = MathF.Min(EliteTuning.PearlMax, EliteTuning.PearlPer * tier * (1f + EliteTuning.PearlLuck * MathF.Max(Map.Luck, 0f)));
        if (rng.NextFloat() >= pearl) return;
        // (The more modifiers it had, the luckier its pearl's class.)
        if (Run.Draw(rng, BossOffer, extraLuck: tier - 1) is { } found) Pearls.Add(new PlanePearl { ItemId = found, Position = m.Position });
    }

    /// <summary>The bosses' pearls, the elites' too: their pool first, while any of it is left, and none that still lies about.</summary>
    List<string> BossOffer(PearlClass cls)
    {
        var offer = PlaneRun.InPlay.Where(id => Run.CanOffer(id, cls) && Pearls.All(q => ItemDef.PearlOf(q.ItemId) != id || q.Taken)).ToList();
        var boss = offer.Where(id => Run.Catalog is { } catalog && catalog.TryGet(id, out var item) && item.Pools.Contains("boss")).ToList();
        return boss.Count > 0 ? boss : offer;
    }
}
