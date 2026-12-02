using System;
using System.Collections.Generic;
using System.Linq;
using OctoShoots.Core.Creatures;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Run;

/// <summary>The crossover's biomes (docs/proposals/CROSSOVER.md §8): one a depth, two at a branch.</summary>
public enum Biome { SunlitReef, KelpForest, Shipwreck, SunkenRuins, AlienWreckage, DrownedTemple, Atlantis }

/// <summary>A biome's creatures, by the mob mark's tag they fill (MobTag).</summary>
public sealed record Roster(EnemyKind[] Lone, EnemyKind[] Pack, EnemyKind[] Thrower, EnemyKind[] Ambusher, EnemyKind[] Guard);

/// <summary>
/// The crossover's route (docs/proposals/CROSSOVER.md §8): which biome a depth is, where each depth leads, and which
/// boss waits in a biome's arena. Every dive goes a depth down, Depth 1 to 11, two depths a biome: Depths 1–2 the Sunlit
/// Reef; the dive from Depth 2 forks (by where she dives, OpenSea.WayDown) to the Kelp Forest (branch 0) or the
/// Shipwreck Graveyard (branch 1) for Depths 3–4, the branch kept (<see cref="LevelId.Branch"/>); Depths 5–6 the Sunken
/// Ruins, whose dive from Depth 6 forks again, to the Alien Wreckage or the Drowned Temple (7–8); Depths 9–11 Atlantis
/// (10 its empty approach, 11 the final arena).
/// </summary>
public static class Biomes
{
    /// <summary>A biome's name as she reads it.</summary>
    public static string Name(Biome biome) => biome switch
    {
        Biome.KelpForest => "Kelp Forest",
        Biome.Shipwreck => "Shipwreck Graveyard",
        Biome.SunkenRuins => "Sunken Ruins",
        Biome.AlienWreckage => "Alien Wreckage",
        Biome.DrownedTemple => "Drowned Temple",
        Biome.Atlantis => "Atlantis",
        _ => "Sunlit Reef",
    };

    /// <summary>A depth's biome: by its depth, and at a branch the way she chose.</summary>
    public static Biome Of(LevelId id) => Crossover.DepthOf(id) switch
    {
        <= 2 => Biome.SunlitReef,
        <= 4 => id.Branch == 1 ? Biome.Shipwreck : Biome.KelpForest,
        <= 6 => Biome.SunkenRuins,
        <= 8 => id.Branch == 1 ? Biome.DrownedTemple : Biome.AlienWreckage,
        _ => Biome.Atlantis,
    };

    /// <summary>How many ways the dive from a depth forks (2 into a new biome with two: from Depth 2, and from Depth 6).</summary>
    public static int WaysBelow(int depth) => depth is 2 or 6 ? 2 : 1;

    /// <summary>
    /// Where a crossover depth leads: the next depth, her branch kept, or where the dive forks one way for each biome
    /// below (branch 0, then 1); the final arena leads nowhere.
    /// </summary>
    public static IReadOnlyList<LevelId> Exits(SeedCode seed, LevelId id)
    {
        if (Crossover.IsFinale(id)) return Array.Empty<LevelId>();
        int depth = Crossover.DepthOf(id);
        var next = Crossover.Normalize(Crossover.AtDepth(depth + 1));
        // (Her branch kept only while its biome has two.)
        if (WaysBelow(depth) < 2) return new[] { Of(next with { Branch = 1 }) != Of(next) ? next with { Branch = id.Branch } : next };
        return Enumerable.Range(0, WaysBelow(depth)).Select(b => next with { Branch = b }).ToArray();
    }

    /// <summary>The neighbour the Leak made a biome's boss (FolkBosses), or null for the depth's own (Queen Clam, Drippus Prime).</summary>
    public static string? BossFolk(Biome biome) => biome switch
    {
        Biome.KelpForest => "tull",
        Biome.Shipwreck => "kip",
        Biome.SunkenRuins => "ottilie",
        Biome.AlienWreckage => "bubbles",
        Biome.DrownedTemple => "fennel",
        // (Atlantis: its machine-fused beast is still to come; Drippus Prime stands in.)
        _ => null,
    };

    /// <summary>
    /// A biome's roster (CROSSOVER.md §9): the reef's creatures each mob mark's tag (MobTag) takes there, the real
    /// animals of the place. The Sunlit Reef's are the common reef's; the Kelp Forest's barracuda hunt the kelp and its
    /// urchin beds lie in wait; the Shipwreck's morays and crabs keep its holds; the Ruins' morays hide in its walls.
    /// </summary>
    public static Roster Roster(Biome biome) => biome switch
    {
        Biome.KelpForest => new Roster(
            Lone: new[] { EnemyKind.Barracuda },
            Pack: new[] { EnemyKind.MoonJelly, EnemyKind.SpanishDancer },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.SeaUrchin },
            Guard: new[] { EnemyKind.Barracuda, EnemyKind.Crabby }),
        Biome.Shipwreck => new Roster(
            Lone: new[] { EnemyKind.Barracuda },
            Pack: new[] { EnemyKind.Pufferling, EnemyKind.MoonJelly },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.Moray, EnemyKind.Crabby },
            Guard: new[] { EnemyKind.Crabby, EnemyKind.Barracuda }),
        // The Alien Wreckage's moon jellies drift in its cold light, morays lie in its conduits; the Drowned Temple's
        // nudibranchs creep its carved stone; Atlantis has all the deep's hunters.
        Biome.AlienWreckage => new Roster(
            Lone: new[] { EnemyKind.Barracuda },
            Pack: new[] { EnemyKind.MoonJelly },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.Moray },
            Guard: new[] { EnemyKind.MoonJelly, EnemyKind.Crabby }),
        Biome.DrownedTemple => new Roster(
            Lone: new[] { EnemyKind.SpanishDancer },
            Pack: new[] { EnemyKind.SpanishDancer, EnemyKind.MoonJelly },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.SeaUrchin, EnemyKind.Moray },
            Guard: new[] { EnemyKind.Crabby, EnemyKind.Barracuda }),
        Biome.Atlantis => new Roster(
            Lone: new[] { EnemyKind.Barracuda, EnemyKind.SpanishDancer },
            Pack: new[] { EnemyKind.Pufferling, EnemyKind.MoonJelly },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.Moray, EnemyKind.SeaUrchin },
            Guard: new[] { EnemyKind.Barracuda, EnemyKind.Crabby }),
        Biome.SunkenRuins => new Roster(
            Lone: new[] { EnemyKind.Barracuda, EnemyKind.SpanishDancer },
            Pack: new[] { EnemyKind.MoonJelly },
            Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.Moray },
            Guard: new[] { EnemyKind.Barracuda, EnemyKind.Crabby }),
        _ => new Roster(
            Lone: Reef, Pack: Reef, Thrower: new[] { EnemyKind.Pufferling },
            Ambusher: new[] { EnemyKind.SeaUrchin, EnemyKind.Moray }, Guard: Reef),
    };

    static readonly EnemyKind[] Reef = { EnemyKind.SpanishDancer, EnemyKind.Pufferling, EnemyKind.Barracuda, EnemyKind.MoonJelly };

    /// <summary>Which treasure's biome a treasure's record names (data/treasures.json's "biome").</summary>
    public static Biome? Parse(string name) =>
        Enum.GetValues<Biome>().Cast<Biome?>().FirstOrDefault(b => string.Equals(Name(b!.Value), name, StringComparison.OrdinalIgnoreCase));
}
