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
        "longshot_lens" => $"Shots hit harder the farther they fly, up to ×{N(LensTuning.Most)}.",
        "mitosis" => "On impact, a round splits into two weaker shots.",
        "pistol_shrimp" => "Rounds give a small pressure burst when they pop.",
        "grenade_launcher" => "Fire light grenades that slow, flash, and burst with heavy damage and a knockback ripple.",
        "deep_lens" => $"Her beam reaches {Pct(OpticsPearls.DeepReach)} as far.",
        "split_beam" => $"Three beams: ahead, and {N(OpticsPearls.SplitAngle)}° to each side.",
        "mirror_light" => $"Her beam reflects off rock once, with {Pct(OpticsPearls.MirrorShare)} of its light: it shows and wakes what is round the corner.",
        "stern_light" => $"A second beam shines behind her, {Pct(OpticsPearls.SternBright)} as bright and {Pct(OpticsPearls.SternReach)} as long: hunters cannot slip round to her back.",
        "ghost_light" => $"Her beam passes through walls up to {N(OpticsPearls.GhostThick)} m thick, with {Pct(OpticsPearls.GhostShare)} of its light.",
        "afterglow" => $"Where her beam ended, light stays for {N(OpticsPearls.PoolLife)} s. It shows creatures and wakes none.",
        "burning_glass" => $"Held on one creature for {N(OpticsPearls.BurnFocus)} s, her beam burns away up to {Pct(OpticsPearls.BurnMost)} of its corruption.",
        "ember_glass" => "Her beam is a deep red that wakes nobody.",
        "lumen_magnet" => $"Lumens come to her from {N(SpeckTuning.Magnet + BodyPearls.MagnetReach)} m, not {N(SpeckTuning.Magnet)}.",
        "slipstream" => $"Her dash is {Pct(BodyPearls.SlipLength)} longer, ready {Pct(BodyPearls.SlipSooner)} sooner, and goes through creatures.",
        "regrowth" => $"{Pct(BodyPearls.RegrowShare)} of the light a hit knocks out of her floats near for {N(BodyPearls.RegrowTime)} s: gather it back.",
        "slow_pulse" => $"Her lamp uses her light {Pct(BodyPearls.PulseFade)} slower.",
        "thick_mesoglea" => $"A hit takes {Pct(BodyPearls.GelHits)} less of her light.",
        "cast_off_light" => $"A dash leaves a glowing double for {N(BodyPearls.DoubleTime)} s, and hunters within {N(BodyPearls.DoubleDraw)} m go for it.",
        "tide_pulse" => $"Three waves push everything loose {N(item.Active!.Radius)} m away from her.",
        "maelstrom" => $"She whirls ever faster, {N(item.Active!.Duration)} s at full speed: her beam shines all round and the water throws everything away from her.",
        "bubble_shield" => $"Nothing can touch her for {N(item.Active!.Duration)} s.",
        "daybreak" => $"A burst of light: everything within {N(item.Active!.Radius)} m stands still for {N(item.Active!.Duration)} s.",
        "prism_pearl" => $"Three Clementines for {N(item.Active!.Duration)} s, each shooting at {Pct(ActivePearls.PrismShare)}.",
        "sounding" => $"Charts the reef within {N(item.Active!.Radius)} m, its hidden room too.",
        _ => item.Tagline,
    };

    /// <summary>What a pearl's modifier, if it has one, adds to one of its numbers.</summary>
    static float Of(ItemDef item, Boost boost) => item.Modifier?.Boosts.GetValueOrDefault(boost) ?? 0f;
    static string Less(string what, float share, string how) => share < 0.999f ? $"{what} {Pct(share)} {how}." : "";
    static string Faster(float share) => share > 0.001f ? $"Her lamp uses her light {Pct(share)} faster." : "";

    /// <summary>What the pearl costs her, its modifier counted in (empty: nothing).</summary>
    public static string Price(ItemDef item) => item.Id switch
    {
        "triple_tentacle" => "Twice the light a volley, and 18 m range, not 33.",
        "hammerhead" => "13 m range, a hard kick back, a longer wait.",
        "double_helix" => "13 m range, slower shots.",
        "sardine_run" => $"{N(PlaneCombatTuning.SpinUp)} s to spin up, strays {N(PlaneCombatTuning.MinigunJitterDeg)}°, burns light as fast as it fires.",
        "pearl_diver" => $"{N(PlaneCombatTuning.ChargeSeconds)} s of charging for a full shot.",
        "mirror_scale" => $"Each bounce leaves {Pct(PlaneCombatTuning.BounceKeep)} of its force.",
        "swordfish_bill" => "Shots no longer push creatures away.",
        "cannonball" => "Slower shots, a longer wait.",
        "longshot_lens" => $"Starts at ×{N(LensTuning.Start)}: weak up close.",
        "mitosis" => $"A shot costs {N(PlaneCombatTuning.SplitCost)}× the light.",
        "pistol_shrimp" => $"The bang wakes sleepers within {N(PlaneCombatTuning.BangWakes)} m.",
        "grenade_launcher" => $"Slow, with a {N(GrenadeTuning.Fuse)} s fuse: it misses what moves.",
        "deep_lens" => Less("Her beam is", OpticsPearls.DeepWidth + Of(item, Boost.LampWidth), "as wide"),
        "split_beam" => $"Each beam is {Pct(OpticsPearls.SplitBright + Of(item, Boost.SideBright))} as bright and {Pct(OpticsPearls.SplitReach + Of(item, Boost.SideReach))} as long: it wakes sleepers slower, and hunters slip round it sooner.",
        "mirror_light" => Faster(OpticsPearls.MirrorFade + Of(item, Boost.LampFade)),
        "stern_light" => $"Her main beam is {Pct(OpticsPearls.SternLoss + Of(item, Boost.SternLoss))} shorter.",
        "ghost_light" => Faster(OpticsPearls.GhostFade + Of(item, Boost.LampFade)),
        "afterglow" => Faster(OpticsPearls.PoolFade + Of(item, Boost.LampFade)),
        "burning_glass" => "Burning costs lumens as shots of the same damage do, and the creature wakes at once.",
        "ember_glass" => (OpticsPearls.EmberReach + Of(item, Boost.EmberReach) is < 0.999f and var reach ? $"Her beam is {Pct(reach)} as long and " : "Her beam ")
            + (Of(item, Boost.EmberHold) is > 0f and var hold ? $"holds hunters back only {Pct(hold)} as well." : "does not hold hunters back."),
        "lumen_magnet" => BodyPearls.MagnetCarry + Of(item, Boost.MagnetCarry) is < -0.001f and var fewer ? $"She carries {N(-fewer)} lumens less." : "",
        "slipstream" => BodyPearls.SlipCost + Of(item, Boost.SlipCost) is > 0.0001f and var dash ? $"Each dash costs {N(dash)} lumens." : "",
        "regrowth" => $"A hit takes {Pct(BodyPearls.RegrowHits + Of(item, Boost.RegrowHits))} more.",
        "slow_pulse" => BodyPearls.PulseSwim + Of(item, Boost.PulseSwim) is > 0.001f and var slow ? $"She swims {Pct(slow)} slower." : "",
        "thick_mesoglea" => Join(BodyPearls.GelSwim + Of(item, Boost.GelSwim) is > 0.001f and var heavy ? $"She swims {Pct(heavy)} slower" : "",
            BodyPearls.GelDash + Of(item, Boost.GelDash) is > 0.001f and var shorter ? $"her dash is {Pct(shorter)} shorter" : ""),
        "cast_off_light" => BodyPearls.DoubleDark + Of(item, Boost.DoubleDark) is > 0.001f and var dark ? $"Her own lamp is out for {N(dark)} s after a dash." : "",
        "tide_pulse" or "maelstrom" => $"{Uses(item)}.",
        "bubble_shield" => $"{Uses(item)}{(Of(item, Boost.FilmOpen) > 0f ? "" : "; she cannot shoot inside")}.",
        "daybreak" => $"{Uses(item)}{(Of(item, Boost.UseQuiet) > 0f ? "" : "; every sleeper it reaches wakes after")}.",
        "prism_pearl" => $"{Uses(item)}; any of the three can be hit.",
        "sounding" => $"{Uses(item)}{(Of(item, Boost.UseQuiet) > 0f ? "" : $"; the ping turns hunters within {N(ActivePearls.PingHeard)} m toward her")}.",
        _ => "",
    };

    static string Uses(ItemDef item) => $"{N(item.Active!.Cost + Of(item, Boost.UseCost))} lumens a use";

    /// <summary>The prices there are, as one sentence.</summary>
    static string Join(params string[] prices) => string.Join(", ", prices.Where(p => p.Length > 0)) is { Length: > 0 } all ? all + "." : "";

    /// <summary>What a pearl's modifier does, in numbers against the pearl's own ("full charge in 0.8 s, not 1").</summary>
    public static string Modifier(PearlModifier modifier) =>
        string.Join("; ", modifier.Boosts.Where(b => b.Key != Boost.CritDamage).Select(b => BoostLine(b.Key, b.Value, modifier)));

    static string BoostLine(Boost boost, float v, PearlModifier of)
    {
        // A share: "×2 damage" from doubling on, else "+25% damage".
        string Share(string what) => (v >= 1f ? $"×{N(1f + v)} " : $"+{Pct(v)} ") + what;
        string Now(string what, float own, string unit) => $"{what} {N(own + v)}{unit}, not {N(own)}";
        string Own(string what, float own, string unit) => $"{what} {Pct(own + v)}{unit}, not {Pct(own)}";
        string Fade(float less, float own) => own + less > 0.001f ? $"her lamp uses her light only {Pct(own + less)} faster, not {Pct(own)}"
            : own + less < -0.001f ? $"her lamp uses her light {Pct(-own - less)} slower" : "her lamp uses her light no faster";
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
            Boost.BounceDamage => $"each bounce leaves {Pct(PlaneCombatTuning.BounceKeep + v)} of its force, not {Pct(PlaneCombatTuning.BounceKeep)}",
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
            Boost.LensStart => LensTuning.Start + v >= LensTuning.Most ? $"the full ×{N(LensTuning.Most)} damage from the start" : $"starts at ×{N(LensTuning.Start + v)} damage, not ×{N(LensTuning.Start)}",
            Boost.WaveReach => Now("shove wave", GrenadeTuning.HeavyImpactRadius, " m"),
            Boost.WaveShove => v >= 1f ? $"its wave ×{N(1f + v)} as hard" : Share("shove of its wave"),
            Boost.UseTime => Now(of.Of!.Active!.Action switch
            {
                ActiveAction.Whirl => "full speed for",
                ActiveAction.Daybreak => "everything stands still for",
                _ => "lasts",
            }, of.Of.Active.Duration, " s"),
            Boost.UseCost => Now("costs", of.Of!.Active!.Cost, " lumens"),
            Boost.UseReach => Now("reaches", of.Of!.Active!.Radius, " m"),
            Boost.FilmOpen => "she can shoot inside",
            Boost.FilmThrow => "throws off what touches it",
            Boost.UseQuiet => of.Of!.Active!.Action == ActiveAction.Sounding ? "no hunter hears it" : "wakes nobody",
            Boost.PrismShare => $"each shoots at {Pct(ActivePearls.PrismShare + v)}, not {Pct(ActivePearls.PrismShare)}",
            Boost.PingMarks => $"creatures it finds stay on the map for {N(v)} s",
            Boost.PingWhole => "charts the whole depth",
            Boost.LampReach => $"her beam reaches {Pct(OpticsPearls.DeepReach + v)} as far, not {Pct(OpticsPearls.DeepReach)}",
            Boost.LampWidth => OpticsPearls.DeepWidth + v >= 1f ? "her beam keeps its full width" : $"her beam is {Pct(OpticsPearls.DeepWidth + v)} as wide, not {Pct(OpticsPearls.DeepWidth)}",
            Boost.LampFade => Fade(v, of.Id switch
            {
                "cool_glass" or "perfect_mirror" => OpticsPearls.MirrorFade,
                "thrifty_ghost" => OpticsPearls.GhostFade,
                "thrifty_glow" => OpticsPearls.PoolFade,
                _ => 0f,
            }),
            Boost.SideBright => Own("each beam", OpticsPearls.SplitBright, " as bright"),
            Boost.SideReach => Own("each beam", OpticsPearls.SplitReach, " as long"),
            Boost.SideAngle => Now("the side beams", OpticsPearls.SplitAngle, "° off her aim"),
            Boost.SideBeams => $"{N(3f + v)} beams, not 3",
            Boost.MirrorShare => $"a reflection keeps {Pct(OpticsPearls.MirrorShare + v)} of its light, not {Pct(OpticsPearls.MirrorShare)}",
            Boost.MirrorTimes => $"{N(1f + v)} reflections, not 1",
            Boost.SternBright => OpticsPearls.SternBright + v >= 1f ? "the rear beam as bright as the front" : Own("the rear beam", OpticsPearls.SternBright, " as bright"),
            Boost.SternReach => Own("the rear beam", OpticsPearls.SternReach, " as long"),
            Boost.SternLoss => $"her main beam only {Pct(OpticsPearls.SternLoss + v)} shorter, not {Pct(OpticsPearls.SternLoss)}",
            Boost.Broadside => "two more beams, to her sides",
            Boost.GhostThick => Now("passes through walls up to", OpticsPearls.GhostThick, " m"),
            Boost.GhostShare => $"{Pct(OpticsPearls.GhostShare + v)} of its light beyond, not {Pct(OpticsPearls.GhostShare)}",
            Boost.GlowTime => Now("light stays", OpticsPearls.PoolLife, " s"),
            Boost.GlowWide => $"its pools {Pct(v)} wider",
            Boost.GlowSlow => $"creatures in it are {Pct(v)} slower",
            Boost.BurnFocus => Now("burns after", OpticsPearls.BurnFocus, " s"),
            Boost.BurnRate => v >= 1f ? $"burns ×{N(1f + v)} as fast" : $"burns {Pct(v)} faster",
            Boost.BurnKeep => $"keeps its focus {N(v)} s off the creature",
            Boost.BurnMost => $"burns up to {Pct(OpticsPearls.BurnMost + v)}, not {Pct(OpticsPearls.BurnMost)}",
            Boost.EmberReach => OpticsPearls.EmberReach + v >= 1f ? "her beam keeps its full length" : Own("her beam", OpticsPearls.EmberReach, " as long"),
            Boost.EmberHold => $"holds hunters back {Pct(v)} as well as her plain beam",
            Boost.DeepSleep => "asleep in it, her touch does not wake them either",
            Boost.MagnetReach => $"lumens come from {N(SpeckTuning.Magnet + BodyPearls.MagnetReach + v)} m, not {N(SpeckTuning.Magnet + BodyPearls.MagnetReach)}",
            Boost.MagnetPull => $"lumens come {Pct(v)} faster",
            Boost.MagnetCarry => BodyPearls.MagnetCarry + v >= -0.001f ? "she carries as many lumens as before" : $"she carries only {N(-BodyPearls.MagnetCarry - v)} lumens less, not {N(-BodyPearls.MagnetCarry)}",
            Boost.SlipLength => $"her dash is {Pct(BodyPearls.SlipLength + v)} longer, not {Pct(BodyPearls.SlipLength)}",
            Boost.SlipSooner => $"ready {Pct(BodyPearls.SlipSooner + v)} sooner, not {Pct(BodyPearls.SlipSooner)}",
            Boost.SlipCost => BodyPearls.SlipCost + v <= 0.0001f ? "a dash costs nothing" : $"a dash costs {N(BodyPearls.SlipCost + v)} lumens, not {N(BodyPearls.SlipCost)}",
            Boost.SlipStrokes => $"{N(1f + v)} dashes in a row before the wait",
            Boost.RegrowShare => $"{Pct(BodyPearls.RegrowShare + v)} of the light floats, not {Pct(BodyPearls.RegrowShare)}",
            Boost.RegrowTime => Now("it floats for", BodyPearls.RegrowTime, " s"),
            Boost.RegrowHits => $"a hit takes only {Pct(BodyPearls.RegrowHits + v)} more, not {Pct(BodyPearls.RegrowHits)}",
            Boost.RegrowBurst => $"gathering it pushes everything within {N(BodyPearls.BurstReach)} m away",
            Boost.PulseFade => $"her lamp uses her light {Pct(BodyPearls.PulseFade + v)} slower, not {Pct(BodyPearls.PulseFade)}",
            Boost.PulseSwim => BodyPearls.PulseSwim + v <= 0.001f ? "she swims at her full speed" : $"she swims only {Pct(BodyPearls.PulseSwim + v)} slower, not {Pct(BodyPearls.PulseSwim)}",
            Boost.PulseSpark => $"her last spark shines at {Pct(LumenTuning.BeamReserveStrength + v)}, not {Pct(LumenTuning.BeamReserveStrength)}",
            Boost.GelHits => $"a hit takes {Pct(BodyPearls.GelHits + v)} less, not {Pct(BodyPearls.GelHits)}",
            Boost.GelSwim => BodyPearls.GelSwim + v <= 0.001f ? "she swims at her full speed" : $"she swims only {Pct(BodyPearls.GelSwim + v)} slower, not {Pct(BodyPearls.GelSwim)}",
            Boost.GelDash => "her dash keeps its full length",
            Boost.DoubleTime => Now("the double stays", BodyPearls.DoubleTime, " s"),
            Boost.DoubleDark => BodyPearls.DoubleDark + v <= 0.001f ? "her own lamp stays on" : Now("her own lamp is out for", BodyPearls.DoubleDark, " s"),
            Boost.DoubleDraw => Now("draws hunters from", BodyPearls.DoubleDraw, " m"),
            Boost.DoubleFlash => $"the double ends in a flash that stills everything within {N(BodyPearls.FlashReach)} m for {N(BodyPearls.FlashStills)} s",
            _ => boost.ToString(),
        };
    }
}
