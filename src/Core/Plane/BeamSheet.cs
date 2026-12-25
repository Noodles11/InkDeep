using System;
using System.Collections.Generic;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>What the optics pearls do to her beam and cost her (docs/PEARLS.md, "Optics"). Shares are against her plain beam. (tune)</summary>
public static class OpticsPearls
{
    public const float DeepReach = 1.6f, DeepWidth = 0.5f;
    public const float SplitAngle = 50f, SplitBright = 0.6f, SplitReach = 0.75f;
    /// <summary>Stern Light: the beam behind her, and what it takes off the reach of the one ahead.</summary>
    public const float SternBright = 0.6f, SternReach = 0.75f, SternLoss = 0.25f;
    public const float MirrorShare = 0.6f, GhostThick = 3f, GhostShare = 0.5f;
    public const float PoolLife = 2.5f, PoolReach = 1.8f;
    /// <summary>Burning Glass: seconds on one creature before it burns, the share of its corruption a second, and the most in all.</summary>
    public const float BurnFocus = 1.5f, BurnRate = 0.1f, BurnMost = 0.3f;
    public const float EmberReach = 0.7f;
    /// <summary>How much faster her light fades (shares; they add up), and the least it can come down to.</summary>
    public const float MirrorFade = 0.25f, GhostFade = 0.25f, PoolFade = 0.2f, LeastFade = 0.2f;
}

/// <summary>One of her beams, against her plain one: its angle off her aim (radians), and its reach, width and brightness (×).</summary>
public readonly record struct BeamRay(float Offset, float Reach, float Width, float Bright);

/// <summary>
/// What her beam is with the optics pearls she holds (docs/PEARLS.md, "Optics"). The one place both the game and a
/// pearl's card read it from. Her shot pearls are not in it: the families do not overlap.
/// </summary>
public sealed record BeamSheet
{
    /// <summary>Her beams; the first is along her aim.</summary>
    public IReadOnlyList<BeamRay> Rays { get; init; } = new[] { new BeamRay(0f, 1f, 1f, 1f) };
    /// <summary>How often a beam of hers reflects off rock, and what share of its light each time.</summary>
    public int Mirrors { get; init; }
    public float MirrorShare { get; init; }
    /// <summary>The thickest wall her light passes through (m), and what share of it comes out.</summary>
    public float GhostThick { get; init; }
    public float GhostShare { get; init; }
    /// <summary>How long light stays where a beam of hers ended (s; 0: it does not), how wide (m), and how much it slows a creature.</summary>
    public float PoolLife { get; init; }
    public float PoolReach { get; init; }
    public float PoolSlow { get; init; }
    /// <summary>
    /// Held on one creature this long (s; 0: never), her beam burns it: this share of its corruption a second, this much
    /// in all; her focus holds this long off it.
    /// </summary>
    public float BurnFocus { get; init; }
    public float BurnRate { get; init; }
    public float BurnMost { get; init; }
    public float BurnKeep { get; init; }
    /// <summary>Its light is deep red and wakes nobody; nor, asleep in it, does her touch.</summary>
    public bool Ember { get; init; }
    public bool DeepSleep { get; init; }
    /// <summary>How well it holds hunters out of it (1: as her plain beam, 0: not at all).</summary>
    public float Hold { get; init; } = 1f;
    /// <summary>How fast her lamp uses her light (× her plain lamp's).</summary>
    public float Fade { get; init; } = 1f;

    public static BeamSheet Of(Loadout loadout)
    {
        float B(Boost boost) => loadout.Boosted(boost);
        bool mirror = loadout.Holds("mirror_light"), ghost = loadout.Holds("ghost_light"), glow = loadout.Holds("afterglow"),
            burn = loadout.Holds("burning_glass"), ember = loadout.Holds("ember_glass");
        return new BeamSheet
        {
            Rays = RaysOf(loadout),
            Mirrors = mirror ? 1 + (int)B(Boost.MirrorTimes) : 0,
            MirrorShare = mirror ? OpticsPearls.MirrorShare + B(Boost.MirrorShare) : 0f,
            GhostThick = ghost ? OpticsPearls.GhostThick + B(Boost.GhostThick) : 0f,
            GhostShare = ghost ? OpticsPearls.GhostShare + B(Boost.GhostShare) : 0f,
            PoolLife = glow ? OpticsPearls.PoolLife + B(Boost.GlowTime) : 0f,
            PoolReach = glow ? OpticsPearls.PoolReach * (1f + B(Boost.GlowWide)) : 0f,
            PoolSlow = B(Boost.GlowSlow),
            BurnFocus = burn ? OpticsPearls.BurnFocus + B(Boost.BurnFocus) : 0f,
            BurnRate = burn ? OpticsPearls.BurnRate * (1f + B(Boost.BurnRate)) : 0f,
            BurnMost = burn ? OpticsPearls.BurnMost + B(Boost.BurnMost) : 0f,
            BurnKeep = B(Boost.BurnKeep),
            Ember = ember,
            DeepSleep = B(Boost.DeepSleep) > 0f,
            Hold = ember ? B(Boost.EmberHold) : 1f,
            Fade = MathF.Max(OpticsPearls.LeastFade, 1f + (mirror ? OpticsPearls.MirrorFade : 0f) + (ghost ? OpticsPearls.GhostFade : 0f)
                + (glow ? OpticsPearls.PoolFade : 0f) + B(Boost.LampFade)
                // (Slow Pulse, a biology pearl, takes off what they put on.)
                - (loadout.Holds("slow_pulse") ? BodyPearls.PulseFade + B(Boost.PulseFade) : 0f)),
        };
    }

    static List<BeamRay> RaysOf(Loadout loadout)
    {
        float B(Boost boost) => loadout.Boosted(boost);
        bool deep = loadout.Holds("deep_lens"), split = loadout.Holds("split_beam"), stern = loadout.Holds("stern_light");
        // The lenses go before every beam of hers.
        float reach = (deep ? OpticsPearls.DeepReach + B(Boost.LampReach) : 1f) * (loadout.Holds("ember_glass") ? OpticsPearls.EmberReach + B(Boost.EmberReach) : 1f);
        float width = deep ? OpticsPearls.DeepWidth + B(Boost.LampWidth) : 1f;
        float bright = split ? OpticsPearls.SplitBright + B(Boost.SideBright) : 1f, each = split ? OpticsPearls.SplitReach + B(Boost.SideReach) : 1f;
        float front = each * (stern ? 1f - OpticsPearls.SternLoss - B(Boost.SternLoss) : 1f);
        var rays = new List<BeamRay> { new(0f, reach * front, width, bright) };
        if (split)
        {
            float angle = (OpticsPearls.SplitAngle + B(Boost.SideAngle)) * MathUtil.Deg2Rad;
            for (int i = 1; i <= 1 + (int)B(Boost.SideBeams) / 2; i++)
                foreach (float side in new[] { angle * i, -angle * i }) rays.Add(new(side, reach * each, width, bright));
        }
        if (stern)
        {
            var ways = B(Boost.Broadside) > 0f ? new[] { MathF.PI, MathF.PI / 2f, -MathF.PI / 2f } : new[] { MathF.PI };
            foreach (float way in ways) rays.Add(new(way, reach * (OpticsPearls.SternReach + B(Boost.SternReach)), width, OpticsPearls.SternBright + B(Boost.SternBright)));
        }
        return rays;
    }
}
