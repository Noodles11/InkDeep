using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Saves;

namespace OctoShoots.Core.Plane;

/// <summary>The open reef's numbers (docs/archive/RPG-PROPOSAL.md): first guesses, tuned in play.</summary>
public static class ReefTuning
{
    /// <summary>How far into a cave's opening (past its threshold, Doorway) she must swim to be taken through it.</summary>
    public const float MouthIn = 1.4f;
    /// <summary>A leak cave is the Leak's own: at least this share of its water starts inked.</summary>
    public const float CaveInk = 0.9f;
    /// <summary>
    /// A leak cave's murklings (no fish live in it, so nothing turns): CaveMurklings + CaveMurklingsPerMenace × Menace wait
    /// along its path at the start, CaveMurkSpacing apart and at least CaveMurkFromStart from its mouth, and a prime waits
    /// CavePrimeBeforeLeak short of the leak.
    /// </summary>
    public const int CaveMurklings = 4;
    public const float CaveMurklingsPerMenace = 3f, CaveMurkSpacing = 9f, CaveMurkFromStart = 14f, CavePrimeBeforeLeak = 9f;
    /// <summary>
    /// While its leak is open, one buds out of its ink every CaveBudEvery s ÷ (1 + 0.6 × Menace), CaveBudNear–CaveBudFar
    /// from her, while fewer than CaveCap + CaveCapPerMenace × Menace are within CaveCapReach of her (never a prime: only
    /// the guard is one). Sealed, it buds no more.
    /// </summary>
    public const float CaveBudEvery = 10f, CaveBudNear = 8f, CaveBudFar = 18f, CaveCapPerMenace = 2f, CaveCapReach = 24f;
    public const int CaveCap = 4;
    /// <summary>A minor leak is worth LeakXpBase × its cave's level^LeakXpPower experience.</summary>
    public const float LeakXpBase = 25f, LeakXpPower = 0.8f;
    /// <summary>A cave mouth's danger is 0 to MostDanger; each step adds MenacePerDanger to its cave's Menace.</summary>
    public const int MostDanger = 2;
    public const float MenacePerDanger = 0.1f;
    public static int LeakXp(int caveLevel) => (int)MathF.Round(LeakXpBase * MathF.Pow(Math.Max(caveLevel, 1), LeakXpPower));

    /// <summary>A pearl's worth in silver shells at the shell shop: PearlWorthBase + PearlWorthPerQuality × its quality.</summary>
    public const int PearlWorthBase = 20, PearlWorthPerQuality = 20;
    public static int PearlWorth(int quality) => PearlWorthBase + PearlWorthPerQuality * Math.Max(quality, 0);

}

public sealed partial class PlaneWorld
{
    /// <summary>
    /// The region's mouths shut now (their caves sealed, not yet corrupted again): each opening stands closed with rock
    /// (Plugged), no way in (the game sets them from her jelly).
    /// </summary>
    public HashSet<int> ShutMouths { get; set; } = new();

    /// <summary>The region's open cave mouth she has swum into (its index), or −1.</summary>
    public int AtMouth()
    {
        if (Defeated) return -1;
        for (int i = 0; i < Map.Mouths.Count; i++)
            if (!ShutMouths.Contains(i) && Map.Mouths[i].Holds(Player.Position, ReefTuning.MouthIn)) return i;
        return -1;
    }

    /// <summary>
    /// The shut mouth whose rock a circle at p runs into (it closes the opening at its threshold): the way into it (the
    /// wall's uphill), or null.
    /// </summary>
    Vector2? Plug(Vector2 p, float radius)
    {
        foreach (int i in ShutMouths)
        {
            if (i >= Map.Mouths.Count) continue;
            var door = Map.Mouths[i];
            var (inward, off) = door.Measure(p);
            if (inward + radius > 0.1f && inward < Doorway.Depth + 1f && off < Doorway.HalfWidth + 1.8f) return door.Into;
        }
        return null;
    }

    /// <summary>

    /// <summary>In her Ink Cloud (the active): the Leak's creatures have lost her.</summary>
    public bool Unseen => Player.CloakTimer > 0f || Hidden;





    /// <summary>The depth whose life fills the water: the open reef's places have their region's fish whatever its depth.</summary>
    int LifeDepth => Map.Depth;
}
