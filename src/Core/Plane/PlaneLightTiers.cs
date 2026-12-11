using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// Her light's tiers (0.226.0, docs/GAME.md): the lumens she gathers this dive (PlaneRun.Gathered, never spent) raise
/// her light through Thresholds.Length tiers, each reaching her glow GlowStep further, her beam BeamStep further and
/// AngleStepDeg wider, and her shots' neon tails TailStep longer (the view). A new dive starts at tier 0.
/// </summary>
public static class LightTierTuning
{
    public static readonly float[] Thresholds = { 1f, 2.5f, 4.5f, 7f, 10f, 14f };
    public const float GlowStep = 0.08f, BeamStep = 0.06f, AngleStepDeg = 1.5f, TailStep = 0.15f;
    public static int Top => Thresholds.Length;

    /// <summary>The tier these lumens gathered reach (0 below the first threshold).</summary>
    public static int TierOf(float gathered)
    {
        int tier = 0;
        while (tier < Thresholds.Length && gathered >= Thresholds[tier]) tier++;
        return tier;
    }

    /// <summary>How far toward the next tier (0..1; 1 at the top).</summary>
    public static float Progress(float gathered)
    {
        int tier = TierOf(gathered);
        if (tier >= Top) return 1f;
        float from = tier == 0 ? 0f : Thresholds[tier - 1], to = Thresholds[tier];
        return Math.Clamp((gathered - from) / (to - from), 0f, 1f);
    }
}

public sealed partial class PlaneWorld
{
    /// <summary>Her light's tier this dive (LightTierTuning).</summary>
    public int LightTier => LightTierTuning.TierOf(Run.Gathered);

    /// <summary>She gathers light worth this (a speck, a flower's gift): her energy (this dive's, 0.243.0), and this dive's count, a tier's event for each crossed.</summary>
    void GatherLight(float worth, Vector2 at)
    {
        int before = LightTier;
        Run.Energy += worth;
        Run.Gathered += worth;
        for (int tier = before + 1; tier <= LightTier; tier++)
            Events.Add(new PlaneEvent(PlaneEventType.LightTierReached, at, Vector2.Zero, tier));
    }
}
