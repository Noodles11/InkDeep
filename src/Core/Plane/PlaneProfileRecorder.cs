using System;
using System.Collections.Generic;
using System.Linq;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Saves;

namespace InkDeep.Core.Plane;

/// <summary>
/// Writes a run into the profile: the statistics, each pearl's and creature's record, and what ended the run. It reads
/// the world's events after every step and is told when rooms and runs begin and end. Deterministic: the same events
/// give the same profile.
/// </summary>
public sealed class PlaneProfileRecorder
{
    /// <summary>Sea-pedia ids of the creatures on the plane today.</summary>
    public const string MobId = "pufferling", QueenClamId = "queen_clam";

    public PlaneProfileRecorder(Profile profile) => Profile = profile;

    public Profile Profile { get; }

    readonly HashSet<string> _runPearls = new();
    readonly List<string> _newEntries = new();
    readonly List<string> _newSurveys = new();

    /// <summary>Whether a codex entry is found.</summary>
    public static bool Knows(Profile p, string id) => p.Discovered.Contains(id);

    /// <summary>The codex entries found for the first time since this was last asked (for the "new in the Sea-pedia" line).</summary>
    public List<string> TakeNewEntries()
    {
        var taken = new List<string>(_newEntries);
        _newEntries.Clear();
        return taken;
    }
    /// <summary>The survey's facets lit for the first time since this was last asked (Survey.Mark ids).</summary>
    public List<string> TakeNewSurveys()
    {
        var taken = new List<string>(_newSurveys);
        _newSurveys.Clear();
        return taken;
    }
    long _landedTick = -1;

    /// <summary>What a damage source is called in the statistics' "how runs ended".</summary>
    public static string SourceId(DamageSource source) => source switch
    {
        DamageSource.PufferNeedle => "puffer_needle",
        DamageSource.PufferSpines => "puffer_spines",
        DamageSource.BossPearl => "boss_pearl",
        DamageSource.RoyalPearl => "royal_pearl",
        DamageSource.BossSnap => "boss_snap",
        DamageSource.BossContact => "boss_contact",
        DamageSource.BossTentacle => "boss_tentacle",
        DamageSource.HollowMoon => "hollow_moon",
        DamageSource.Leak => "leak_arm",
        DamageSource.LightBomb => "light_bomb",
        _ => "unknown",
    };

    /// <summary>The creature behind a damage source.</summary>
    public static string? CreatureOf(DamageSource source) => source switch
    {
        DamageSource.PufferNeedle or DamageSource.PufferSpines => MobId,
        DamageSource.BossPearl or DamageSource.RoyalPearl or DamageSource.BossSnap or DamageSource.BossContact => QueenClamId,
        DamageSource.BossTentacle => InkDeep.Core.Bosses.BedrockBoss.Id,
        DamageSource.HollowMoon => InkDeep.Core.Bosses.HollowMoonBoss.Id,
        _ => null,
    };

    /// <summary>A run begins (or a saved one continues, which is not a new run).</summary>
    public void StartRun(string seed, bool customSeed, IEnumerable<string> carried, bool continuing)
    {
        _runPearls.Clear();
        foreach (string id in carried) _runPearls.Add(ItemDef.PearlOf(id));
        if (continuing) return;
        foreach (string id in _runPearls) Profile.Pearl(id).Runs++;
        Profile.Stats.Runs++;
        if (customSeed) Profile.Stats.SeededRuns++;
        Profile.RecentSeeds.Remove(seed);
        Profile.RecentSeeds.Insert(0, seed);
        if (Profile.RecentSeeds.Count > 5) Profile.RecentSeeds.RemoveRange(5, Profile.RecentSeeds.Count - 5);
    }

    /// <summary>
    /// She is on a new depth: the furthest reach (depths count on through the loops: the second pass's first depth is 12),
    /// and the pearls the level offers are now seen.
    /// </summary>
    public void EnterLevel(PlaneWorld world, LevelId level)
    {
        var s = Profile.Stats;
        int depth = (level.Cycle - 1) * LevelPlan.Depths + level.Depth;
        if (depth > s.BestDepth) s.BestDepth = depth;
        foreach (var pearl in world.Pearls) Profile.SeenItems.Add(ItemDef.PearlOf(pearl.ItemId));
        foreach (var stand in world.Stands)
            if (stand.Kind == StandKind.Pearl) Profile.SeenItems.Add(ItemDef.PearlOf(stand.ItemId));
        _landedTick = -1;
    }

    /// <summary>Reads one step's events.</summary>
    public void Observe(PlaneWorld world)
    {
        var s = Profile.Stats;
        string bossId = world.Boss?.HollowMoon is not null ? InkDeep.Core.Bosses.HollowMoonBoss.Id
            : world.Map.FinalArena ? InkDeep.Core.Bosses.BedrockBoss.Id : QueenClamId;
        if (!world.Defeated) s.PlaySeconds += PlaneWorld.Dt;
        foreach (string id in world.Discoveries)
            if (!Knows(Profile, id) && Profile.Discovered.Add(id)) _newEntries.Add(id);
        bool surveyed = false;
        foreach (string mark in world.SurveyFinds)
            if (Profile.Surveyed.Add(mark))
            {
                _newSurveys.Add(mark);
                surveyed = true;
            }
        // A biome surveyed whole raises its depth's keystone piece (a codex entry).
        if (surveyed)
            foreach (string key in Survey.KeystonesRaised(Profile.Surveyed))
                if (Profile.Discovered.Add(key)) _newEntries.Add(key);
        foreach (var e in world.Events)
        {
            switch (e.Type)
            {
                case PlaneEventType.Shot:
                    s.BubblesThrown += (long)e.Size;
                    s.BiggestVolley = Math.Max(s.BiggestVolley, (int)e.Size);
                    break;
                case PlaneEventType.BubbleFull:
                    s.FullBubbles++;
                    break;
                case PlaneEventType.MobNoticed:
                    Profile.SeenCreatures.Add(MobId);
                    Profile.Creature(MobId).Encounters++;
                    break;
                case PlaneEventType.MobHit:
                    s.DamageDealt += e.Size;
                    break;
                case PlaneEventType.MobDefeated:
                    s.DamageDealt += e.Size;
                    s.Kills++;
                    Profile.SeenCreatures.Add(MobId);
                    Profile.Creature(MobId).Defeated++;
                    break;
                case PlaneEventType.BossHit:
                    s.DamageDealt += e.Size;
                    break;
                case PlaneEventType.BattleBegan:
                    Profile.SeenBosses.Add(bossId);
                    Profile.Creature(bossId).Encounters++;
                    break;
                case PlaneEventType.BossLanded:
                    _landedTick = world.Tick;
                    break;
                case PlaneEventType.BossDefeated when _landedTick >= 0:
                {
                    double seconds = (world.Tick - _landedTick) * PlaneWorld.Dt;
                    var record = Profile.Creature(bossId);
                    record.BestSeconds = record.BestSeconds <= 0 ? seconds : Math.Min(record.BestSeconds, seconds);
                    break;
                }
                case PlaneEventType.BossFreed:
                    s.BossesFreed++;
                    Profile.Creature(bossId).Defeated++;
                    break;
                case PlaneEventType.PlayerHit:
                    s.DamageTaken += e.Size;
                    break;
                case PlaneEventType.PearlCollected when world.LastPearl is { } last:
                    string id = ItemDef.PearlOf(last);
                    s.PearlsAbsorbed++;
                    Profile.SeenItems.Add(id);
                    var pearl = Profile.Pearl(id);
                    pearl.Absorbed++;
                    if (_runPearls.Add(id)) pearl.Runs++;
                    break;
            }
        }
    }

    /// <summary>She dived on: the level is cleared (the stats keep their old "room" names in the save).</summary>
    public void LevelCleared(PlaneWorld world, double seconds)
    {
        var s = Profile.Stats;
        s.RoomsCleared++;
        s.FastestRoomSeconds = s.FastestRoomSeconds <= 0 ? seconds : Math.Min(s.FastestRoomSeconds, seconds);
        s.MostShellsInRoom = Math.Max(s.MostShellsInRoom, world.Stats.ShellsCollected);
        if (world.Stats.DamageTaken <= 0f) s.UntouchableRooms++;
        foreach (string id in world.Run.Items.Select(ItemDef.PearlOf).Distinct()) Profile.Pearl(id).RoomsCleared++;
        CloseRoom(world);
    }

    /// <summary>The run is over: she died (the world says what dealt the killing blow).</summary>
    public void RunDied(PlaneWorld world, double runSeconds)
    {
        var s = Profile.Stats;
        s.Deaths++;
        string cause = SourceId(world.LastHitSource);
        s.DeathsByCause[cause] = s.DeathsByCause.GetValueOrDefault(cause) + 1;
        if (CreatureOf(world.LastHitSource) is { } killer) Profile.Creature(killer).DefeatedYou++;
        foreach (string id in world.Run.Items.Select(ItemDef.PearlOf).Distinct()) Profile.Pearl(id).RunsLost++;
        s.LongestRunSeconds = Math.Max(s.LongestRunSeconds, runSeconds);
        CloseRoom(world);
    }

    public void RunWon(PlaneWorld world, double levelSeconds, double runSeconds)
    {
        Profile.Stats.Wins++;
        Profile.Stats.LongestRunSeconds = Math.Max(Profile.Stats.LongestRunSeconds, runSeconds);
        LevelCleared(world, levelSeconds);
    }

    /// <summary>The run was abandoned from the title (its saved room is never played on).</summary>
    public void RunAbandoned(double runSeconds)
    {
        Profile.Stats.Abandoned++;
        Profile.Stats.LongestRunSeconds = Math.Max(Profile.Stats.LongestRunSeconds, runSeconds);
    }

    void CloseRoom(PlaneWorld world)
    {
        Profile.Stats.ShellsCollected += world.Stats.ShellsCollected;
        Profile.Stats.ShellsSpent += world.Stats.ShellsSpent;
    }
}
