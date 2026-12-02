using System;
using System.Collections.Generic;

namespace OctoShoots.Core.Saves;

/// <summary>The whole save: one profile plus at most one suspended run (2D §13.1).</summary>
public sealed class SaveFile
{
    public int Version { get; set; } = SaveCodec.CurrentVersion;
    public Profile Profile { get; set; } = new();
    public SuspendedRun? Run { get; set; }
    /// <summary>The jellies made on this machine (docs/GAME.md §9: local profiles), each her own save.</summary>
    public List<Jelly> Jellies { get; set; } = new();
    /// <summary>Which of them was played last (an index into Jellies; −1: none yet).</summary>
    public int Chosen { get; set; } = -1;

    [System.Text.Json.Serialization.JsonIgnore]
    public Jelly? Current => Chosen >= 0 && Chosen < Jellies.Count ? Jellies[Chosen] : null;
}

/// <summary>
/// One jelly of the Clementine bloom, as the player made her (docs/archive/RPG-PROPOSAL.md): her name and look, and everything
/// she keeps between trips out of Lantern Bay. What she carries on a trip that death can take (her passive pearls and
/// the shells on her) is kept here too, between trips.
/// </summary>
public sealed class Jelly
{
    public string Name { get; set; } = "";
    public JellyLook Look { get; set; } = new();
    /// <summary>Her level and the experience toward the next; only sealing leaks gives experience.</summary>
    public int Level { get; set; } = 1;
    public int Xp { get; set; }
    /// <summary>Skill points not yet spent, and the points spent (by stat name): the only way her stats change.</summary>
    public int Points { get; set; }
    public Dictionary<string, int> Skills { get; set; } = new();
    /// <summary>Her light's energy not yet laid, and what she has grown with it (by GrowthStat name): PlaneGrowth.cs.</summary>
    public float Energy { get; set; }
    public Dictionary<string, float> Growth { get; set; } = new();
    /// <summary>Silver shells on her, and those she has left with Fennel in the bay (BroodBed: never lost).</summary>
    public int Shells { get; set; }
    public int Banked { get; set; }
    /// <summary>Her banked pearls (docs/DIVE.md §2): every pearl she keeps between dives, her active one among them.</summary>
    public List<string> Passives { get; set; } = new();
    /// <summary>An older save's active pearls: merged into her pearls as she next dives.</summary>
    public List<string> Actives { get; set; } = new();
    public HashSet<string> Freed { get; set; } = new();
    /// <summary>The treasures she has found (docs/proposals/CROSSOVER.md §5.2): kept for good, waiting at the start of every run.</summary>
    public HashSet<string> Treasures { get; set; } = new();
    /// <summary>Her progress through each freed neighbour's key quest chain (Chains): the step she is on, and how far along it.</summary>
    public Dictionary<string, List<int>> Chains { get; set; } = new();
    /// <summary>Her world's seed code: every leak cave is grown from it.</summary>
    public string Seed { get; set; } = "";
    /// <summary>
    /// The Tide Fan's requests (docs/archive/QUESTS-PROPOSAL.md): per region, the ribbons tied on it (a place each, null where
    /// one was taken), the requests she carries, and how many ribbons have ever been tied for each region.
    /// </summary>
    public Dictionary<string, List<Request?>> Fan { get; set; } = new();
    public List<Request> Carried { get; set; } = new();
    public Dictionary<string, int> Tied { get; set; } = new();
    /// <summary>Her dive under way (docs/DIVE.md §1), as it stood at the start of its level; null between dives.</summary>
    public SuspendedRun? Dive { get; set; }
    /// <summary>How many dives she has ended (a new one's seed comes from her own and this, Run.Dives.SeedOf).</summary>
    public int Dives { get; set; }
    /// <summary>When she was made and last played, as ISO 8601 local times.</summary>
    public string Made { get; set; } = "";
    public string Played { get; set; } = "";
    /// <summary>Her time played on the open reef (seconds): the clock the shut mouths reopen by.</summary>
    public double PlaySeconds { get; set; }
}

/// <summary>
/// One request off the Tide Fan (docs/archive/QUESTS-PROPOSAL.md §3): what it asks (Kind: seal, prime, den or ash), in which
/// region and (seal, den) behind which mouth, its level, who tied it (an index into its kind's posters), what it pays
/// (a passive pearl or none, silver shells, experience), and how far along it is.
/// </summary>
public sealed class Request
{
    public string Kind { get; set; } = "";
    public string Region { get; set; } = "";
    public int Mouth { get; set; } = -1;
    public int Level { get; set; } = 1;
    public int Poster { get; set; }
    public string? Pearl { get; set; }
    public int Shells { get; set; }
    public int Xp { get; set; }
    public int Goal { get; set; } = 1;
    public int Progress { get; set; }
    /// <summary>Its number among the ribbons ever tied for its region.</summary>
    public int Number { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Done => Progress >= Goal;
}

/// <summary>How she looks (docs/GAME.md §9): every colour as #RRGGBB, any colour the player likes.</summary>
public sealed class JellyLook
{
    /// <summary>The shape her four gonads take (JellyNames.Symbols).</summary>
    public string Gonads { get; set; } = "horseshoe";
    /// <summary>Her glow: her light, her rim, her shots. Clementine's own gold by default.</summary>
    public string Glow { get; set; } = "#FFC46B";
    /// <summary>Her bell and oral arms.</summary>
    public string Arms { get; set; } = "#FF8C42";
    /// <summary>The tips of her eight tentacles.</summary>
    public string Tips { get; set; } = "#FFD97A";
}

/// <summary>The rules for a jelly's name and the choices for her look.</summary>
public static class JellyNames
{
    public const int MaxLength = 16;
    /// <summary>How many jellies (save slots) a machine keeps: one must go before a fourth is made.</summary>
    public const int MaxJellies = 3;
    public static readonly string[] Symbols = { "horseshoe", "ring", "clover", "crescent", "star" };

    /// <summary>Why a name cannot be taken (empty, too long, odd characters, or another jelly's already), or null.</summary>
    public static string? Problem(string name, IEnumerable<Jelly> others)
    {
        string n = name.Trim();
        if (n.Length == 0) return "She needs a name";
        if (n.Length > MaxLength) return $"At most {MaxLength} letters";
        foreach (char c in n)
            if (!char.IsLetterOrDigit(c) && c is not (' ' or '-' or '\'' or '_')) return "Letters, digits, spaces, - ' and _ only";
        foreach (var o in others)
            if (string.Equals(o.Name.Trim(), n, System.StringComparison.OrdinalIgnoreCase)) return "Another jelly has that name";
        return null;
    }

    /// <summary>Whether a colour is written as the look keeps it (#RRGGBB).</summary>
    public static bool IsColour(string s) =>
        s.Length == 7 && s[0] == '#' && System.Linq.Enumerable.All(s.Substring(1), System.Uri.IsHexDigit);
}

/// <summary>Meta progress: achievements (which unlock pearls), the Sea-pedia's records and the statistics.</summary>
public sealed class Profile
{
    public HashSet<string> Achievements { get; set; } = new();
    /// <summary>Pearls she has seen offered (in a room or a shop) or taken.</summary>
    public HashSet<string> SeenItems { get; set; } = new();
    /// <summary>Creatures and bosses she has met.</summary>
    public HashSet<string> SeenCreatures { get; set; } = new();
    public HashSet<string> SeenBosses { get; set; } = new();
    /// <summary>The Sea-pedia's codex entries she has found (Codex ids: places, creatures, reef life, plants, biomes…).</summary>
    public HashSet<string> Discovered { get; set; } = new();
    /// <summary>The spectral survey's facets she has lit (Survey.Mark: "flora:NightLily/frost").</summary>
    public HashSet<string> Surveyed { get; set; } = new();
    public ProfileStats Stats { get; set; } = new();
    /// <summary>Per pearl id: how it has done.</summary>
    public Dictionary<string, PearlRecord> Pearls { get; set; } = new();
    /// <summary>Per creature or boss id: how it has done against her.</summary>
    public Dictionary<string, CreatureRecord> Creatures { get; set; } = new();
    /// <summary>The last few seeds she played, newest first.</summary>
    public List<string> RecentSeeds { get; set; } = new();

    /// <summary>Grants an achievement unless the run used a custom seed (Isaac rule). Returns true when new.</summary>
    public bool Award(string achievement, bool customSeed) => !customSeed && Achievements.Add(achievement);

    public PearlRecord Pearl(string id) => Pearls.TryGetValue(id, out var r) ? r : Pearls[id] = new PearlRecord();

    public CreatureRecord Creature(string id) => Creatures.TryGetValue(id, out var r) ? r : Creatures[id] = new CreatureRecord();
}

/// <summary>Totals and records over every run (seeded runs included; SeededRuns counts them).</summary>
public sealed class ProfileStats
{
    public int Runs { get; set; }
    public int SeededRuns { get; set; }
    public int Wins { get; set; }
    public int Deaths { get; set; }
    public int Abandoned { get; set; }
    public int Kills { get; set; }
    public int RoomsCleared { get; set; }
    public int BossesFreed { get; set; }
    public long BubblesThrown { get; set; }
    public int FullBubbles { get; set; }
    public int BiggestVolley { get; set; }
    public double DamageDealt { get; set; }
    public double DamageTaken { get; set; }
    public long ShellsCollected { get; set; }
    public long ShellsSpent { get; set; }
    public int PearlsAbsorbed { get; set; }
    public int UntouchableRooms { get; set; }
    public double PlaySeconds { get; set; }
    public double LongestRunSeconds { get; set; }
    /// <summary>0 until a room has been cleared.</summary>
    public double FastestRoomSeconds { get; set; }
    public int MostShellsInRoom { get; set; }
    /// <summary>The furthest she has got: depth, then room within it.</summary>
    public int BestDepth { get; set; }
    public int BestRoom { get; set; }
    /// <summary>What ended each run, by source id (see the sim's damage sources).</summary>
    public Dictionary<string, int> DeathsByCause { get; set; } = new();
}

public sealed class PearlRecord
{
    public int Absorbed { get; set; }
    /// <summary>Runs in which she held it at some point.</summary>
    public int Runs { get; set; }
    /// <summary>Runs that ended in her death while she held it.</summary>
    public int RunsLost { get; set; }
    public int RoomsCleared { get; set; }
}

public sealed class CreatureRecord
{
    /// <summary>Times one noticed her (bosses: times she entered the arena).</summary>
    public int Encounters { get; set; }
    /// <summary>Times she beat one (bosses: times freed).</summary>
    public int Defeated { get; set; }
    /// <summary>Runs one of them ended.</summary>
    public int DefeatedYou { get; set; }
    /// <summary>Bosses: the fastest time from landing to freed (0 until freed once).</summary>
    public double BestSeconds { get; set; }
}

/// <summary>
/// A run saved at the start of a level (2D §13.1): continuing regenerates that level from the seed (a level needs no
/// other level generated first) and puts her back at its start with what she carried in.
/// </summary>
public sealed class SuspendedRun
{
    public string Seed { get; set; } = "";
    public bool CustomSeed { get; set; }
    public int Cycle { get; set; } = 1;
    public int Depth { get; set; } = 1;
    public int Level { get; set; } = 1;
    /// <summary>Its reef across that row of the dive's graph (Run.DiveGraph; an older save's: lane 0).</summary>
    public int Lane { get; set; }
    /// <summary>The crossover's branch she took at the arena above (LevelId.Branch; an older save's: 0).</summary>
    public int Branch { get; set; }
    /// <summary>That reef is a haven (docs/DIVE.md §4).</summary>
    public bool Haven { get; set; }
    /// <summary>The saved moment uses the new layout for the run's last two depths.</summary>
    public bool FinaleLayout { get; set; }
    /// <summary>The reefs of the dive's graph she has been on, each "cycle/depth/row/lane" (the chart's).</summary>
    public List<string> Reefs { get; set; } = new();

    /// <summary>Where the run stands, as the HUD names it.</summary>
    public string Where => OctoShoots.Core.Run.Crossover.Where(new OctoShoots.Core.Gen.TopDown.LevelId(Cycle, Depth, Level) { Haven = Haven });

    /// <summary>The reef she is on, as the dive's graph has it (an older save's level: lane 0 of its row).</summary>
    public OctoShoots.Core.Gen.TopDown.LevelId Reef()
    {
        // (A dive saved in the old tutorial depth takes up in Depth 1.)
        int depth = Math.Clamp(Depth, OctoShoots.Core.Gen.TopDown.LevelPlan.Tutorial + 1, OctoShoots.Core.Gen.TopDown.LevelPlan.Depths);
        var id = new OctoShoots.Core.Gen.TopDown.LevelId(Math.Max(1, Cycle), depth, Math.Clamp(Level, 1, OctoShoots.Core.Run.DiveGraph.RowsOf(depth))) { Lane = Math.Max(0, Lane), Branch = Math.Clamp(Branch, 0, 1) };
        if (OctoShoots.Core.Run.Crossover.On && !Haven && (OctoShoots.Core.Run.Crossover.IsApproach(id) || OctoShoots.Core.Run.Crossover.IsFinale(id)))
            return OctoShoots.Core.Run.Crossover.Normalize(id);
        return OctoShoots.Core.Run.SeedCode.TryParse(Seed, out var seed) ? OctoShoots.Core.Run.DiveGraph.Of(seed).Resolve(id) : id;
    }

    /// <summary>A reef as the save keeps it, and back.</summary>
    public static string ReefKey(OctoShoots.Core.Gen.TopDown.LevelId id) => $"{id.Cycle}/{id.Depth}/{id.Level}/{id.Lane}";

    public static OctoShoots.Core.Gen.TopDown.LevelId? FromReefKey(string key)
    {
        var parts = key.Split('/');
        if (parts.Length != 4 || !int.TryParse(parts[0], out int c) || !int.TryParse(parts[1], out int d) || !int.TryParse(parts[2], out int l) || !int.TryParse(parts[3], out int lane)) return null;
        return new OctoShoots.Core.Gen.TopDown.LevelId(c, d, l) { Lane = lane };
    }
    public List<string> Items { get; set; } = new();
    public float Hp { get; set; }
    /// <summary>The Crab Deals she has struck.</summary>
    public int ArmCuts { get; set; }
    public int Shells { get; set; }
    /// <summary>How charged her active pearl was (0–1).</summary>
    public float ActiveCharge { get; set; } = 1f;
    /// <summary>Her experience: toward the next level, her level, unspent skill points, and the points spent (by stat name).</summary>
    public int Xp { get; set; }
    public int XpLevel { get; set; } = 1;
    public int Points { get; set; }
    public Dictionary<string, int> Skills { get; set; } = new();
    /// <summary>Her light's energy not yet laid, and what she has grown with it (by GrowthStat name): PlaneGrowth.cs.</summary>
    public float Energy { get; set; }
    public Dictionary<string, float> Growth { get; set; } = new();
    /// <summary>Her luck as the level was made: it is made again with it (her luck can bring a light spring).</summary>
    public float Luck { get; set; }
    /// <summary>Play time of the run so far (the HUD clock).</summary>
    public double Elapsed { get; set; }
    /// <summary>The run's totals so far, for the death splash.</summary>
    public int Foes { get; set; }
    public int ShellsCollected { get; set; }
    /// <summary>Leaks she has sealed and freed light (cores) she has taken on the run so far (the dive's summary).</summary>
    public int LeaksSealed { get; set; }
    public int CoresTaken { get; set; }
    /// <summary>When it was saved, as an ISO 8601 local time.</summary>
    public string SavedAt { get; set; } = "";

    /// <summary>
    /// The level as she left it, mid-play (null: she left it at its start): continuing resumes that very moment. The
    /// fields above stay as the level's start, to fall back on if the moment cannot be restored.
    /// </summary>
    public LevelState? State { get; set; }
}

/// <summary>A level in play, exactly (<see cref="Snapshot"/>), with what the game keeps beside it.</summary>
public sealed class LevelState
{
    /// <summary>The level's state (the Snapshot's bytes, base64).</summary>
    public string World { get; set; } = "";
    /// <summary>The map's fog: what she has seen of the level (base64), and the places she has visited.</summary>
    public string Fog { get; set; } = "";
    public List<int> Visited { get; set; } = new();
    /// <summary>Time on the level so far.</summary>
    public double LevelTime { get; set; }
    /// <summary>What she carried, her HP and shells then (for the save card).</summary>
    public List<string> Items { get; set; } = new();
    public float Hp { get; set; }
    public int Shells { get; set; }
}

/// <summary>
/// Achievement ids. The first five are the plane's (data/achievements.json; PlaneAchievements earns them); the rest
/// are still named by the unlocks of pearls not on the plane yet, for bosses still to come.
/// </summary>
public static class Achievements
{
    public const string BigBubbleEnergy = "big_bubble_energy";
    public const string BubbleBath = "bubble_bath";
    public const string ShuckedInFifteen = "shucked_in_fifteen";
    public const string Untouchable = "untouchable";
    public const string HermitHoarder = "hermit_hoarder";

    public const string Jesters = "jesters";
    public const string Siphonophore = "siphonophore";
    public const string HollowMaw = "hollow_maw";
}
