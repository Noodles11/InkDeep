using System;
using System.IO;
using System.Linq;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>
/// The crossover's route (docs/proposals/CROSSOVER.md §8, Run.Biomes): two depths a biome, the dive from Depth 2 forking
/// two ways down (the Kelp Forest and the Shipwreck Graveyard), the branch kept for the biome, both leading on to the
/// Sunken Ruins; each biome's boss, creatures and treasure.
/// </summary>
public class BiomeTests
{
    /// <summary>A level of a depth as the player counts them (1 the Sunlit Reef).</summary>
    static LevelId At(int shownDepth, int level, int branch = 0) =>
        new LevelId(1, shownDepth, level) { Branch = branch };

    [Fact]
    public void Two_depths_a_biome_and_the_dives_from_Depth_2_and_6_fork()
    {
        Assert.Equal(Biome.SunlitReef, Biomes.Of(LevelId.FirstRun));
        Assert.Equal(Biome.SunlitReef, Biomes.Of(At(2, 1)));
        Assert.Equal(Biome.KelpForest, Biomes.Of(At(3, 1)));
        Assert.Equal(Biome.Shipwreck, Biomes.Of(At(4, 1, branch: 1)));
        Assert.Equal(Biome.SunkenRuins, Biomes.Of(At(5, 1)));
        Assert.Equal(Biome.SunkenRuins, Biomes.Of(At(6, 1)));
        Assert.Equal(Biome.AlienWreckage, Biomes.Of(At(7, 1)));
        Assert.Equal(Biome.DrownedTemple, Biomes.Of(At(8, 1, branch: 1)));
        Assert.Equal(Biome.Atlantis, Biomes.Of(At(9, 1)));
        Assert.Equal(Biome.Atlantis, Biomes.Of(At(11, 1)));
        // The Ruins fork again, to the Alien Wreckage and the Drowned Temple; both go on to Atlantis.
        var below = Biomes.Exits(TestLevels.Seed, At(6, 1));
        Assert.Equal(new[] { Biome.AlienWreckage, Biome.DrownedTemple }, below.Select(Biomes.Of));
        Assert.Equal(Biome.Atlantis, Biomes.Of(Assert.Single(Biomes.Exits(TestLevels.Seed, At(8, 1, branch: 1)))));
    }

    [Fact]
    public void Every_dive_goes_a_depth_down_the_fork_s_branch_kept_through_its_biome()
    {
        var seed = TestLevels.Seed;
        var next = Assert.Single(Biomes.Exits(seed, At(1, 1)));
        Assert.Equal((2, 1), (next.Depth, next.Level));
        var below = Biomes.Exits(seed, At(2, 1));
        Assert.Equal(new[] { Biome.KelpForest, Biome.Shipwreck }, below.Select(Biomes.Of));
        Assert.All(below, e => Assert.Equal((3, 1), (e.Depth, e.Level)));
        // Down the Shipwreck its branch is kept, then the Ruins (no branch of their own).
        var wreck = Assert.Single(Biomes.Exits(seed, below[1]));
        Assert.Equal((4, 1), (wreck.Depth, wreck.Branch));
        Assert.Equal(Biome.Shipwreck, Biomes.Of(wreck));
        var ruins = Assert.Single(Biomes.Exits(seed, wreck));
        Assert.Equal(Biome.SunkenRuins, Biomes.Of(ruins));
        Assert.Equal(0, ruins.Branch);
        // The last dive: into the final arena, which leads nowhere.
        var final = Assert.Single(Biomes.Exits(seed, At(10, 1)));
        Assert.Equal(Crossover.FinalReef, final);
        Assert.Empty(Biomes.Exits(seed, final));
    }

    [Fact]
    public void The_two_branches_are_different_levels()
    {
        var streams = new RunStreams(TestLevels.Seed);
        var kelp = TopDownGenerator.Generate(streams, At(3, 1), crossover: true);
        var wreck = TopDownGenerator.Generate(streams, At(3, 1, branch: 1), crossover: true);
        Assert.Equal(Biome.KelpForest, kelp.Biome);
        Assert.Equal(Biome.Shipwreck, wreck.Biome);
        Assert.False(kelp.Heights.SequenceEqual(wreck.Heights));
        // (The Kelp Forest is the kelp's own biome.)
        Assert.True(kelp.Kelp.Count >= TopDownGenerator.KelpDepthMin || kelp.Kelp.Count > wreck.Kelp.Count);
    }

    [Fact]
    public void A_branch_arena_s_Crack_is_two_vortices_each_to_its_biome()
    {
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), At(2, LevelStocking.LevelsPerDepth), crossover: true);
        Assert.True(map.HasBoss);
        Assert.Equal(2, map.Holes.Count);
        Assert.All(map.Holes, h => Assert.True(map.Shaft.Contains(h.Shaft.Center)));
        Assert.Equal(new[] { Biome.KelpForest, Biome.Shipwreck }, map.Holes.Select(h => Biomes.Of(h.To)));
        // (Not a branch: the Kelp Forest's arena has its one Crack.)
        var kelp = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), At(4, LevelStocking.LevelsPerDepth), crossover: true);
        var only = Assert.Single(kelp.Holes);
        Assert.Equal(Biome.SunkenRuins, Biomes.Of(only.To));
    }

    [Theory]
    [InlineData(Biome.SunlitReef, 1, "Queen Clam")]
    [InlineData(Biome.KelpForest, 3, "Tull")]
    [InlineData(Biome.Shipwreck, 3, "Kip")]
    [InlineData(Biome.SunkenRuins, 5, "Ottilie")]
    [InlineData(Biome.AlienWreckage, 7, "Dragonet")]
    [InlineData(Biome.DrownedTemple, 7, "Fennel")]
    public void Each_biome_s_boss_holds_a_corrupted_pearl(Biome biome, int depth, string name)
    {
        var spec = BossRoster.For(TestLevels.Seed.Value, 1, depth, crossover: true, biome: biome);
        Assert.Contains(name, spec.Name);
        Assert.True(spec.PearlRadius > 0f);
        // (Nobody's neighbour in the crossover: freeing her sends no one home.)
        Assert.Null(spec.Folk);
        Assert.Equal(LevelPlan.MenaceOf(At(depth, 1)), spec.Menace, 3);
    }

    [Fact]
    public void A_biome_s_creatures_are_its_roster_s()
    {
        var streams = new RunStreams(TestLevels.Seed);
        foreach (var (id, biome) in new[] { (At(3, 2), Biome.KelpForest), (At(3, 2, 1), Biome.Shipwreck), (At(5, 2), Biome.SunkenRuins) })
        {
            var map = TopDownGenerator.Generate(streams, id, crossover: true);
            var r = Biomes.Roster(biome);
            var allowed = r.Lone.Concat(r.Pack).Concat(r.Thrower).Concat(r.Ambusher).Concat(r.Guard).ToHashSet();
            Assert.NotEmpty(map.Spawns);
            Assert.All(map.Spawns, s => Assert.Contains(s.Kind, allowed));
        }
    }

    [Fact]
    public void Each_biome_hides_its_own_treasure()
    {
        var data = TreasureCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "treasures.json")));
        Assert.Equal(Treasures.PearlAltar, data.InBiome(Biome.SunlitReef)?.Id);
        Assert.Equal(Treasures.SpareBell, data.InBiome(Biome.KelpForest)?.Id);
        Assert.Equal(Treasures.ShellUrn, data.InBiome(Biome.Shipwreck)?.Id);
        Assert.Equal(Treasures.OilLamp, data.InBiome(Biome.SunkenRuins)?.Id);
        // (The Oil Lamp's reach is hers for every run once found.)
        var run = new OctoShoots.Core.Plane.PlaneRun(ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))), new Tuning());
        run.BeginWithTreasures(new[] { Treasures.OilLamp });
        Assert.Equal(Treasures.LampReach, run.BeamReach);
        Assert.Throws<InvalidOperationException>(() => TreasureCatalog.FromJson(
            "{ \"treasures\": [ { \"id\": \"pearl_altar\", \"title\": \"A\", \"biome\": \"The Moon\", \"depth\": 1, \"line\": \"a\", \"does\": \"b\" } ] }"));
    }

    [Theory]
    [InlineData(Biome.KelpForest)]
    [InlineData(Biome.Shipwreck)]
    [InlineData(Biome.SunkenRuins)]
    [InlineData(Biome.AlienWreckage)]
    [InlineData(Biome.DrownedTemple)]
    [InlineData(Biome.Atlantis)]
    public void Each_biome_has_its_own_cell_for_every_way_a_cell_can_open(Biome biome)
    {
        var cells = CaveTemplates.VariantsOf(biome);
        Assert.NotSame(CaveTemplates.SunlitVariants, cells);
        for (int opens = 1; opens < 16; opens++)
            Assert.Contains(cells, v => v.Openings == opens);
        Assert.NotEmpty(CaveTemplates.ChunksOf(biome));
    }

    [Fact]
    public void Each_biome_s_levels_are_made_from_its_cells()
    {
        var streams = new RunStreams(TestLevels.Seed);
        foreach (var (depth, branch) in new[] { (3, 0), (3, 1), (5, 0) })
            for (int level = 1; level <= LevelStocking.LevelsPerDepth; level++)
            {
                var map = TopDownGenerator.Generate(streams, At(depth, level, branch), crossover: true);
                Assert.True(map.Templated);
                Assert.Equal(Biomes.Of(At(depth, level, branch)), map.Biome);
                Assert.Null(LevelValidator.Validate(map));
            }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    [InlineData(5, 0)]
    [InlineData(7, 0)]
    [InlineData(7, 1)]
    [InlineData(9, 0)]
    public void Every_level_of_a_biome_is_built_only_from_that_biome_s_own_cells(int shownDepth, int branch)
    {
        var biome = Biomes.Of(At(shownDepth, 1, branch));
        var own = CaveTemplates.VariantsOf(biome).Select(v => v.Name).ToHashSet();
        var rooms = CaveTemplates.RoomVariants.Select(v => v.Name).ToHashSet();
        foreach (var seed in new[] { TestLevels.Seed, SeedCode.FromValue(0xC0FFEEUL), SeedCode.FromValue(0xBEEF42UL) })
            for (int level = 1; level <= LevelStocking.LevelsPerDepth; level++)
            {
                var map = TopDownGenerator.Generate(new RunStreams(seed), At(shownDepth, level, branch), crossover: true);
                Assert.NotEmpty(map.Cells);
                Assert.All(map.Cells, name => Assert.True(own.Contains(name) || rooms.Contains(name), $"{biome} level {level} uses the cell '{name}'"));
            }
        // (And no two biomes share a cell.)
        foreach (var other in Enum.GetValues<Biome>().Where(b => b != biome))
            Assert.Empty(own.Intersect(CaveTemplates.VariantsOf(other).Select(v => v.Name)));
    }

    [Fact]
    public void A_dive_anywhere_level_shows_no_way_down_but_a_boss_level_shows_its_Crack()
    {
        var streams = new RunStreams(TestLevels.Seed);
        var level = TopDownGenerator.Generate(streams, At(1, 2), crossover: true);
        Assert.True(level.DiveAnywhere);
        Assert.All(level.Pois.Where(p => p.Kind == PoiKind.Exit), p => Assert.False(level.Shown(p)));
        Assert.Contains(level.Pois, p => p.Kind != PoiKind.Exit && level.Shown(p));
        var boss = TopDownGenerator.Generate(streams, At(1, LevelStocking.LevelsPerDepth), crossover: true);
        Assert.False(boss.DiveAnywhere);
        Assert.Contains(boss.Pois, p => p.Kind == PoiKind.Exit && boss.Shown(p));
    }

    [Fact]
    public void A_saved_run_keeps_its_branch()
    {
        var id = At(3, 1, branch: 1);
        var saved = new SuspendedRun { Seed = TestLevels.Seed.ToString(), Cycle = id.Cycle, Depth = id.Depth, Level = id.Level, Lane = id.Lane, Branch = id.Branch };
        Assert.Equal(1, saved.Reef().Branch);
        Assert.Equal(Biome.Shipwreck, Biomes.Of(saved.Reef()));
    }
}
