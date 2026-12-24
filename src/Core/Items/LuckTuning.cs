using System;

namespace InkDeep.Core.Items;

/// <summary>
/// What her luck does (docs/PEARLS.md, "Luck"), per point, each capped: an extra clam room on a level,
/// a bonus shell on a pickup, a light spring and more healing in it. Luck rolls never draw from the level's own streams, so a run without luck
/// gets the very same levels.
/// </summary>
public static class LuckTuning
{
    /// <summary>A level with no clam room gets one with this chance per point (at most ClamMax).</summary>
    public const float Clam = 0.1f, ClamMax = 0.6f;
    /// <summary>Each shell she picks up counts twice with this chance per point (at most ShellMax).</summary>
    public const float Shell = 0.08f, ShellMax = 0.6f;
    /// <summary>A light spring: this much likelier per point (at most SpringMax); on an adventure level, only by luck.</summary>
    public const float Spring = 0.1f, SpringMax = 0.6f;
    /// <summary>A light spring holds this much more healing per point (a share of SpringTuning.Pool, at most PoolMax).</summary>
    public const float Pool = 0.15f, PoolMax = 1f;

    /// <summary>
    /// A reef level holds one clam with a pearl; a second (guarded) one with SecondClamBase, SecondClamPer more each point
    /// of luck, at most SecondClamMax (0.263.0).
    /// </summary>
    public const float SecondClamBase = 0.08f, SecondClamPer = 0.06f, SecondClamMax = 0.45f;

    /// <summary>A found pearl's class by her luck, 0 to 7: the chance of a Rare and of a Legendary one (the rest are Common).</summary>
    public static readonly float[] Rare = { 0.11f, 0.23f, 0.36f, 0.46f, 0.50f, 0.47f, 0.38f, 0.25f };
    public static readonly float[] Legendary = { 0.01f, 0.03f, 0.07f, 0.14f, 0.25f, 0.40f, 0.55f, 0.70f };

    /// <summary>The class of a roll (0 to 1): more luck never makes the same roll's class worse.</summary>
    public static PearlClass ClassOf(float roll, float luck)
    {
        int i = Math.Clamp((int)MathF.Round(luck), 0, Rare.Length - 1);
        return roll < Legendary[i] ? PearlClass.Legendary : roll < Legendary[i] + Rare[i] ? PearlClass.Rare : PearlClass.Common;
    }

    public static float ClamChance(float luck) => Math.Clamp(Clam * luck, 0f, ClamMax);
    public static float SecondClamChance(float luck) => Math.Clamp(SecondClamBase + SecondClamPer * MathF.Max(luck, 0f), 0f, SecondClamMax);

    /// <summary>Whether this reef level holds a second pearl clam (its own roll, apart from the level's streams).</summary>
    public static bool SecondClam(ulong seed, int depth, float luck) =>
        new InkDeep.Core.Rng(seed ^ 0x5EC0_C1A3UL ^ ((ulong)depth << 40)).NextFloat() < SecondClamChance(luck);
    public static float ShellChance(float luck) => Math.Clamp(Shell * luck, 0f, ShellMax);
    public static float SpringBonus(float luck) => Math.Clamp(Spring * luck, 0f, SpringMax);
    public static float SpringPool(float luck) => Math.Clamp(Pool * luck, 0f, PoolMax);
}
