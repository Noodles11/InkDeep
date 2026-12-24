using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>A level's loose lumens, planned once as she lands (0.256.0): a fixed set she can gather all of.</summary>
public class LevelLumenTests
{
    const ulong Seed = 0xC0FFEEUL;
    static readonly FiniteReef Reef = FiniteReef.For(Seed);

    static (PlaneWorld World, OpenSea Sea, LevelMap Map, Vector2 Origin) Level(int depth)
    {
        var sea = new OpenSea(Seed, Biomes.Of(Crossover.AtDepth(depth)), reef: Seed, slice: depth, finite: Reef);
        var origin = sea.Start(Vector2.Zero) - new Vector2(64f);
        var map = new LevelMap(128) { Seed = Seed, Id = Crossover.AtDepth(depth), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(64f), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = sea.DiveSites.Count > 0 ? sea.DiveSites[0] - origin : new Vector2(90f), Radius = 2f });
        sea.Fill(map, origin);
        return (new PlaneWorld(map, new Tuning(), options: new PlaneOptions { Adventure = true, OpenSea = true, Specks = true }), sea, map, origin);
    }

    /// <summary>Moves the window to centre on the plan's first lumen and lets it in; returns the new origin.</summary>
    static Vector2 GoToFirst(PlaneWorld w, OpenSea sea, LevelMap map, Vector2 origin)
    {
        var by = w.LevelLumens[0].At - origin - new Vector2(64f);
        sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        w.SpawnPlannedLumens();
        return origin + by;
    }

    [Fact]
    public void A_level_plans_a_fixed_set_of_loose_lumens_and_deeper_levels_hold_more()
    {
        var (shallow, _, _, _) = Level(1);
        var (deep, _, _, _) = Level(4);
        Assert.Equal(LevelLumenTuning.Count(1), shallow.PlannedLumens);
        Assert.Equal(LevelLumenTuning.Count(4), deep.PlannedLumens);
        Assert.True(deep.PlannedLumens > shallow.PlannedLumens);
        Assert.Equal(shallow.PlannedLumens, shallow.TrappedLumens);
        Assert.All(shallow.Specks, s => Assert.True(s.Plan >= 0));
    }

    [Fact]
    public void A_whole_runs_loose_lumens_are_worth_a_lumen_and_a_half()
    {
        float run = Enumerable.Range(1, Crossover.ApproachDepth).Sum(d => LevelLumenTuning.Count(d) * LevelLumenTuning.Each);
        Assert.Equal(1.5f, run, 3);
        var (w, sea, map, origin) = Level(1);
        GoToFirst(w, sea, map, origin);
        Assert.NotEmpty(w.Specks);
        Assert.All(w.Specks, s => Assert.Equal(LevelLumenTuning.Each, s.Value, 4));
    }

    [Fact]
    public void Gathered_ones_leave_the_count_and_ones_left_behind_wait_where_they_were()
    {
        var (w, sea, map, origin) = Level(1);
        origin = GoToFirst(w, sea, map, origin);
        int trapped = w.TrappedLumens;
        var speck = w.Specks.First(s => s.Plan == 0);
        w.Player.Position = w.Player.PrevPosition = speck.Position;
        for (int i = 0; i < 3; i++) w.Step(default);
        Assert.True(w.TrappedLumens < trapped);
        trapped = w.TrappedLumens;
        int here = w.Specks.Count;
        // The window moves far off: the ones here leave the sim but stay trapped; back again, they return.
        var by = new Vector2(400f, 0f);
        sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        w.SpawnPlannedLumens();
        Assert.Equal(trapped, w.TrappedLumens);
        sea.Fill(map, origin);
        w.ShiftWindow(-by);
        w.SpawnPlannedLumens();
        Assert.Equal(trapped, w.TrappedLumens);
        Assert.Equal(here, w.Specks.Count);
    }

    [Fact]
    public void A_creatures_lumen_left_far_behind_waits_where_it_was_and_is_no_part_of_the_levels_count()
    {
        var (w, sea, map, origin) = Level(1);
        int trapped = w.TrappedLumens;
        var at = w.Player.Position + new Vector2(20f, 0f);
        var drop = w.AddSpeck(at, 0.09f, Vector2.Zero);
        drop.Hue = LightHue.Red;
        drop.Spread = SpeckTuning.DropSpread;
        w.Step(default);
        var by = new Vector2(500f, 0f);
        sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        Assert.DoesNotContain(w.Specks, s => s.Plan < 0);
        Assert.DoesNotContain(w.Lights.All, l => l == drop.Light);
        // Kept with the moment she leaves the game in.
        w.LoadState(w.SaveAnchors(), w.SaveState(w.SaveAnchors()));
        sea.Fill(map, origin);
        w.ShiftWindow(-by);
        var home = Assert.Single(w.Specks, s => s.Plan < 0);
        Assert.True(Vector2.Distance(at, home.Position) < 0.01f);
        Assert.Equal(0.09f, home.Value, 4);
        Assert.Equal(LightHue.Red, home.Hue);
        Assert.Contains(w.Lights.All, l => l == home.Light);
        Assert.Equal(trapped, w.TrappedLumens);
        w.Step(default);
        Assert.All(home.Motes!, m => Assert.True(Vector2.Distance(m.Position, at) < 3f));
    }

    [Fact]
    public void Lumens_she_passes_while_full_are_marked_until_she_takes_them()
    {
        var (w, sea, map, origin) = Level(1);
        origin = GoToFirst(w, sea, map, origin);
        var planned = w.Specks.First(s => s.Plan == 0);
        w.Step(default);
        Assert.Empty(w.MarkedLumens());
        w.Player.Position = w.Player.PrevPosition = planned.Position;
        w.Player.Hp = w.Run.Carry * LumenTuning.Hp;
        w.Step(default);
        var there = planned.Position + origin;
        Assert.Contains(w.MarkedLumens(), m => Vector2.Distance(m, there) < 1f);
        // Out of the window it is still marked, and once taken no more.
        var by = new Vector2(400f, 0f);
        sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        Assert.Contains(w.MarkedLumens(), m => Vector2.Distance(m, there) < 1f);
        sea.Fill(map, origin);
        w.ShiftWindow(-by);
        w.SpawnPlannedLumens();
        w.Player.Position = w.Player.PrevPosition = there - origin;
        w.Player.Hp = 0.5f * LumenTuning.Hp;
        for (int i = 0; i < 30; i++) w.Step(default);
        Assert.DoesNotContain(w.MarkedLumens(), m => Vector2.Distance(m, there) < 1f);
    }
}
