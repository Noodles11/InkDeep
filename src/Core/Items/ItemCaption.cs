using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InkDeep.Core.Plane;

namespace InkDeep.Core.Items;

/// <summary>What a pearl does, and what its modifier changes, in words and the tuning's own numbers.</summary>
public static class ItemCaption
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static string N(float v) => v.ToString("0.##", Inv);
    static string Pct(float v) => (v * 100f).ToString("0", Inv) + "%";

    /// <summary>What the pearl does.</summary>
    public static string Describe(ItemDef item) => item.Id switch
    {
        "hammerhead" => "Fire 10–16 short-range pellets in a wide spread with heavy recoil.",
        "triple_tentacle" => "Fire three shots in a narrow fan. With a shotgun, split the spread into three lanes.",
        "double_helix" => "Fire two shots that weave around your aim.",
        "sardine_run" => "Hold fire to accelerate a stream of light rounds.",
        "pearl_diver" => "Hold fire to charge, then release a fast long-range round. Full charge pierces.",
        "mirror_scale" => "Shots gain a guaranteed ricochet off a wall.",
        "swordfish_bill" => "Shots pierce creatures and can hit targets behind them.",
        "cannonball" => "Fire heavier rounds. The first hit of a volley sends out a shove wave.",
        "longshot_lens" => $"Shots gain {Pct(LensTuning.PerMetre)} damage per metre traveled, up to ×{N(LensTuning.Most)}.",
        "mitosis" => "On impact, a round splits into two weaker shots.",
        "pistol_shrimp" => "Rounds give a small pressure burst when they pop.",
        "grenade_launcher" => "Fire light grenades that slow, flash, and burst with heavy damage and a knockback ripple.",
        "tide_pulse" => $"Three waves push everything loose {N(item.Active!.Radius)} m away from her.",
        "maelstrom" => $"She whirls ever faster, {N(item.Active!.Duration)} s at full speed: her beam shines all round and the water throws everything away from her.",
        "bubble_shield" => $"An untouchable bubble round her for {N(item.Active!.Duration)} s.",
        "prism_pearl" => $"Splits her into three smaller Clementines for {N(item.Active!.Duration)} s, each of them shooting.",
        _ => item.Tagline,
    };

    /// <summary>What a pearl's modifier does, in numbers against the pearl's own ("full charge in 0.8 s, not 1").</summary>
    public static string Modifier(PearlModifier modifier) =>
        string.Join("; ", modifier.Boosts.Where(b => b.Key != Boost.CritDamage).Select(b => BoostLine(b.Key, b.Value, modifier)));

    static string BoostLine(Boost boost, float v, PearlModifier of)
    {
        // A share: "×2 damage" from doubling on, else "+25% damage".
        string Share(string what) => (v >= 1f ? $"×{N(1f + v)} " : $"+{Pct(v)} ") + what;
        string Now(string what, float own, string unit) => $"{what} {N(own + v)}{unit}, not {N(own)}";
        return boost switch
        {
            Boost.Damage => Share("damage"),
            Boost.Wait => $"{Pct(v)} less wait between shots",
            Boost.Cost => $"costs {Pct(v)} fewer lumens",
            Boost.Range => Share("range"),
            Boost.ShotSpeed => Share("shot speed"),
            Boost.PelletSpread => Now("spread ±", GunTuning.PelletSpreadDeg, "°").Replace("± ", "±"),
            Boost.Stray => Now("strays ±", PlaneCombatTuning.MinigunJitterDeg, "°").Replace("± ", "±"),
            Boost.FanSpread => $"lanes {N(8f + v)}° apart, not 8°",
            Boost.ChargeTime => Now("full charge in", PlaneCombatTuning.ChargeSeconds, " s"),
            Boost.PierceCharge => v <= -0.5f ? "pierces from half charge" : $"pierces from {Pct(1f + v)} charge",
            Boost.SpinTime => Now("spins up in", PlaneCombatTuning.SpinUp, " s"),
            Boost.TopRate => $"top rate ×{N(PlaneCombatTuning.MinigunMax + v)}, not ×{N(PlaneCombatTuning.MinigunMax)}, for the same lumens a second",
            Boost.Weave => $"weaves {N(PlaneCombatTuning.WaveAmplitude + v)} m to each side, not {N(PlaneCombatTuning.WaveAmplitude)}",
            Boost.Blast => Now("blast", GrenadeTuning.Radius, " m"),
            Boost.Bounces => $"{N(1f + v)} bounces, not 1",
            Boost.BounceDamage => Share("damage after each bounce"),
            Boost.BounceRange => Share("range once it has bounced"),
            Boost.PassDamage => Share("damage for each creature passed"),
            Boost.CritChance => $"{Pct(v)} chance of ×{N(1f + of.Boosts.GetValueOrDefault(Boost.CritDamage))} damage",
            Boost.SplitShare => $"each half {Pct(0.5f + v)} of the shot, not 50%",
            Boost.SplitRange => Now("halves fly", PlaneCombatTuning.SplitRange, " m"),
            Boost.SplitAngle => Now("halves leave at", PlaneCombatTuning.SplitAngleDeg, "°"),
            Boost.SplitPieces => $"splits into {N(2f + v)}, not 2",
            Boost.BangReach => Now("burst", PlaneCombatTuning.CavitationRadius, " m"),
            Boost.BangDamage => $"burst does {Pct(PlaneCombatTuning.CavitationDamage + v)} of the shot's damage, not {Pct(PlaneCombatTuning.CavitationDamage)}",
            Boost.BangShove => Share("shove of its burst"),
            Boost.LensPerMetre => $"+{Pct(LensTuning.PerMetre + v)} damage a metre, not {Pct(LensTuning.PerMetre)}",
            Boost.LensMost => $"up to ×{N(LensTuning.Most + v)} damage, not ×{N(LensTuning.Most)}",
            Boost.LensStart => 1f + v >= LensTuning.Most ? $"the full ×{N(LensTuning.Most)} damage from the start" : $"starts at ×{N(1f + v)} damage",
            Boost.WaveReach => Now("shove wave", GrenadeTuning.HeavyImpactRadius, " m"),
            Boost.WaveShove => v >= 1f ? $"its wave ×{N(1f + v)} as hard" : Share("shove of its wave"),
            Boost.WhirlTime => Now("full speed for", 2f, " s"),
            Boost.UseCost => Now("costs", LumenTuning.Active, " lumens"),
            Boost.WhirlReach => Now("reaches", WhirlTuning.Reach, " m"),
            _ => boost.ToString(),
        };
    }
}
