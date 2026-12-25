using System;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>What the biology pearls do to her body and cost her (docs/PEARLS.md, "Biology"). Shares are against her plain body. (tune)</summary>
public static class BodyPearls
{
    /// <summary>Lumen Magnet: how much farther lumens come to her (m), and how many fewer she carries.</summary>
    public const float MagnetReach = 5f, MagnetCarry = -0.5f;
    /// <summary>Slipstream: how much longer a dash, how much sooner the next, what one costs (lumens).</summary>
    public const float SlipLength = 0.5f, SlipSooner = 0.3f, SlipCost = 0.01f;
    /// <summary>Regrowth: the share of a hit's light left in the water, how long (s), how much more a hit takes; how far off it is thrown (m).</summary>
    public const float RegrowShare = 0.5f, RegrowTime = 4f, RegrowHits = 0.25f, RegrowThrow = 5f;
    /// <summary>It cannot be gathered for this long (s): it has to leave her first. Burst Back's push reaches this far (m), in this long (s), and throws this hard (m/s).</summary>
    public const float RegrowLeaves = 0.45f, BurstReach = 4f, BurstTime = 0.2f, BurstKick = 5f;
    /// <summary>Slow Pulse: how much slower her lamp fades, and she swims.</summary>
    public const float PulseFade = 0.5f, PulseSwim = 0.12f;
    /// <summary>Thick Mesoglea: how much less a hit takes, how much slower she swims, how much shorter a dash.</summary>
    public const float GelHits = 0.35f, GelSwim = 0.15f, GelDash = 0.25f;
    /// <summary>Cast-Off Light: how long the double stays and her own lamp is out (s), and from how far hunters go for it (m).</summary>
    public const float DoubleTime = 3f, DoubleDark = 3f, DoubleDraw = 8f;
    /// <summary>The double's light (its reach, m, and its strength); Last Flash's reach (m) and how long it stills (s).</summary>
    public const float DoubleReach = 4.5f, DoubleLight = 1.1f, FlashReach = 5f, FlashStills = 2f;
}

/// <summary>
/// What her body is with the biology pearls she holds (docs/PEARLS.md, "Biology"). The one place both the game and a
/// pearl's card read it from. What Slow Pulse does to her lamp's fade is in BeamSheet.Fade, with the optics': they add up.
/// </summary>
public sealed record BodySheet
{
    /// <summary>How fast she swims, how long a dash carries her and how long she waits for the next (× plain).</summary>
    public float Swim { get; init; } = 1f;
    public float DashLength { get; init; } = 1f;
    public float DashWait { get; init; } = 1f;
    /// <summary>What a dash costs (lumens), how many come before the wait, and whether it goes through creatures.</summary>
    public float DashCost { get; init; }
    public int Strokes { get; init; } = 1;
    public bool Through { get; init; }
    /// <summary>What a hit takes (× plain).</summary>
    public float Hits { get; init; } = 1f;
    /// <summary>The share of a hit's light left for her to gather back (0: none), how long, and whether gathering it pushes.</summary>
    public float Regrow { get; init; }
    public float RegrowTime { get; init; }
    public bool BurstBack { get; init; }
    /// <summary>How much farther lumens come to her (m), how fast (× plain), and how many more she carries (negative: fewer).</summary>
    public float Magnet { get; init; }
    public float Pull { get; init; } = 1f;
    public float Carry { get; init; }
    /// <summary>How bright her beam is at her last spark.</summary>
    public float Spark { get; init; } = LumenTuning.BeamReserveStrength;
    /// <summary>How long a dash's double stays (s; 0: none), how long her lamp is out for it, from how far it draws hunters (m), and whether it ends in a flash.</summary>
    public float Double { get; init; }
    public float DoubleDark { get; init; }
    public float DoubleDraw { get; init; }
    public bool LastFlash { get; init; }

    public static BodySheet Of(Loadout loadout)
    {
        float B(Boost boost) => loadout.Boosted(boost);
        // (Where she holds it, the pearl's own number and what its modifier adds.)
        float If(string pearl, float own, Boost boost) => loadout.Holds(pearl) ? own + B(boost) : 0f;
        return new BodySheet
        {
            Swim = 1f - If("slow_pulse", BodyPearls.PulseSwim, Boost.PulseSwim) - If("thick_mesoglea", BodyPearls.GelSwim, Boost.GelSwim),
            DashLength = 1f + If("slipstream", BodyPearls.SlipLength, Boost.SlipLength) - If("thick_mesoglea", BodyPearls.GelDash, Boost.GelDash),
            DashWait = 1f - If("slipstream", BodyPearls.SlipSooner, Boost.SlipSooner),
            DashCost = MathF.Max(0f, If("slipstream", BodyPearls.SlipCost, Boost.SlipCost)),
            Strokes = 1 + (int)B(Boost.SlipStrokes),
            Through = loadout.Holds("slipstream"),
            Hits = 1f - If("thick_mesoglea", BodyPearls.GelHits, Boost.GelHits) + If("regrowth", BodyPearls.RegrowHits, Boost.RegrowHits),
            Regrow = If("regrowth", BodyPearls.RegrowShare, Boost.RegrowShare),
            RegrowTime = If("regrowth", BodyPearls.RegrowTime, Boost.RegrowTime),
            BurstBack = B(Boost.RegrowBurst) > 0f,
            Magnet = If("lumen_magnet", BodyPearls.MagnetReach, Boost.MagnetReach),
            Pull = 1f + B(Boost.MagnetPull),
            Carry = If("lumen_magnet", BodyPearls.MagnetCarry, Boost.MagnetCarry),
            Spark = LumenTuning.BeamReserveStrength + B(Boost.PulseSpark),
            Double = If("cast_off_light", BodyPearls.DoubleTime, Boost.DoubleTime),
            DoubleDark = MathF.Max(0f, If("cast_off_light", BodyPearls.DoubleDark, Boost.DoubleDark)),
            DoubleDraw = If("cast_off_light", BodyPearls.DoubleDraw, Boost.DoubleDraw),
            LastFlash = B(Boost.DoubleFlash) > 0f,
        };
    }
}
