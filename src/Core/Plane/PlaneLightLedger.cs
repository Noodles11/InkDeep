using System;
using System.Collections.Generic;
using System.Linq;

namespace InkDeep.Core.Plane;

/// <summary>What her light came from (Gathered, Healed) and went to (the rest).</summary>
public enum LightUse { Gathered, Healed, Banked, Shots, Pearl, Beam, Faded, Hit, Cut }

/// <summary>
/// The balance of a dive (0.427.0): every change of her light, in health, by what it was for. What she started with and
/// gained less what she banked, spent and lost is always what she holds. Kept with the run and its saves; the end of the
/// dive shows it.
/// </summary>
public sealed class LightLedger
{
    /// <summary>What she had as the dive began (null: it has not).</summary>
    public double? Started { get; set; }
    public Dictionary<LightUse, double> Uses { get; set; } = new();
    /// <summary>What the hits and the drinking took, by what did it (their sum is Uses' Hit).</summary>
    public Dictionary<DamageSource, double> Hits { get; set; } = new();
    /// <summary>The last blow (or drinking), and the light she had before it.</summary>
    public DamageSource Blow { get; set; }
    public double BeforeBlow { get; set; }

    public double Of(LightUse use) => Uses.GetValueOrDefault(use);
    public double Gained => (Started ?? 0) + Of(LightUse.Gathered) + Of(LightUse.Healed);
    public double Held => Gained - Uses.Where(u => u.Key is not (LightUse.Gathered or LightUse.Healed)).Sum(u => u.Value);

    /// <summary>What took the most of her light (banking it is no loss; a hit by what dealt it), and how much; null if nothing did.</summary>
    public (LightUse Use, DamageSource Source, double Hp)? Largest()
    {
        (LightUse, DamageSource, double Hp)? most = null;
        foreach (var (use, hp) in Uses)
            if (use is not (LightUse.Gathered or LightUse.Healed or LightUse.Banked or LightUse.Hit) && hp > (most?.Hp ?? 0)) most = (use, DamageSource.None, hp);
        foreach (var (source, hp) in Hits)
            if (hp > (most?.Hp ?? 0)) most = (LightUse.Hit, source, hp);
        return most;
    }

    /// <summary>How her dive ended, in a sentence: the last blow, what she had before it, and what cost her the most.</summary>
    public string Ending()
    {
        string blow = $"{NameOf(Blow)} took her last {LumenTuning.Of((float)BeforeBlow):0.00} lumens";
        if (Largest() is not { } most) return blow + ".";
        string cost = $"{LumenTuning.Of((float)most.Hp):0.00}";
        if (most.Use == LightUse.Hit && most.Source == Blow) return $"{blow}, and more of her light on this dive than anything else: {cost}.";
        string what = most.Use switch
        {
            LightUse.Hit => char.ToLowerInvariant(NameOf(most.Source)[0]) + NameOf(most.Source)[1..],
            LightUse.Shots => "her own shots",
            LightUse.Pearl => "her active pearl",
            LightUse.Beam => "her beam",
            LightUse.Cut => "the crab's price",
            _ => "her light's fading",
        };
        return $"{blow}; what cost her the most was {what}: {cost}.";
    }

    static string NameOf(DamageSource source) => source switch
    {
        DamageSource.Murkling => "A Murkling",
        DamageSource.MurkShot => "A Murkling's shot",
        DamageSource.HollowMoon => "The Hollow Moon",
        DamageSource.Leak or DamageSource.LeakWater => "A leak",
        DamageSource.Curse => "The curse",
        DamageSource.Debris => "Falling rock",
        DamageSource.Dart => "A dart",
        DamageSource.Mantis => "A mantis shrimp",
        DamageSource.PufferNeedle or DamageSource.PufferSpines => "A Pufferling",
        DamageSource.LightBomb => "Her own light bomb",
        DamageSource.Blightroot or DamageSource.Blotter or DamageSource.Thumpsquirt or DamageSource.Lashjaw or DamageSource.Hearthguard => $"A {source}",
        DamageSource.BossPearl or DamageSource.RoyalPearl or DamageSource.BossSnap or DamageSource.BossContact or DamageSource.BossTentacle => "The boss",
        _ => "The ink",
    };

    /// <summary>As it stands now (the run's record at a level's start: the run goes on changing its own).</summary>
    public LightLedger Copy() => new() { Started = Started, Uses = new(Uses), Hits = new(Hits), Blow = Blow, BeforeBlow = BeforeBlow };
}

public sealed partial class PlaneWorld
{
    /// <summary>Her light changed, and told to the dive's balance: every change of it goes through here.</summary>
    void SetLight(float hp, LightUse use, DamageSource source = DamageSource.None)
    {
        var ledger = Run.Light;
        ledger.Started ??= Player.Hp;
        double by = (double)hp - Player.Hp;
        if (use is not (LightUse.Gathered or LightUse.Healed)) by = -by;
        ledger.Uses[use] = ledger.Of(use) + by;
        if (use == LightUse.Hit) ledger.Hits[source] = ledger.Hits.GetValueOrDefault(source) + by;
        Player.Hp = hp;
        Run.Hp = hp;
    }

    /// <summary>A blow takes this much of what she has (at most all of it).</summary>
    void Lose(float hp, DamageSource source, bool drain = false)
    {
        // (A creature's drinking is one blow from its first drop.)
        if (!drain || Run.Light.Blow != source || _drainIdle >= 0.25f) Run.Light.BeforeBlow = Player.Hp;
        Run.Light.Blow = source;
        SetLight(MathF.Max(0f, Player.Hp - hp), LightUse.Hit, source);
    }
}
