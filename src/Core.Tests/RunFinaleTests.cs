using System;
using System.IO;
using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

public class RunFinaleTests
{
    static readonly SeedCode Seed = SeedCode.FromValue(2026);

    [Fact]
    public void Depth_nine_leads_to_one_silent_reef_and_one_final_arena()
    {
        var lastOrdinary = Crossover.AtDepth(9) with { Level = LevelStocking.LevelsPerDepth };
        var approach = Assert.Single(Biomes.Exits(Seed, lastOrdinary));
        Assert.Equal(Crossover.AtDepth(10), approach);
        Assert.Equal(Crossover.FinalReef, Assert.Single(Biomes.Exits(Seed, approach)));
        Assert.Empty(Biomes.Exits(Seed, Crossover.FinalReef));
        Assert.Equal(3f * ReefField.Band, RunFinale.Drop);

        var oldSave = new SuspendedRun { Seed = Seed.ToString(), Cycle = approach.Cycle, Depth = approach.Depth, Level = 4, Lane = 1 };
        Assert.Equal(approach, oldSave.Reef());
        Assert.Equal(Crossover.FinalReef, new SuspendedRun { Seed = Seed.ToString(), Cycle = 3, Depth = 2 }.Reef());
    }

    [Fact]
    public void The_approach_is_empty_even_with_ordinary_stocking_enabled()
    {
        var map = new LevelMap { Id = Crossover.AtDepth(10), SilentApproach = true, Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(32f) });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = map.Start.Position });
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { Adventure = true, Specks = true, Flora = true, Fauna = true });
        world.OpenBelow = true;
        world.Step(new PlaneInput { Dive = true });
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.Dived);
        Assert.Empty(world.Fish);
        Assert.Empty(world.ReefFish);
        Assert.Empty(world.Murklings);
        Assert.Empty(world.Mobs);
        Assert.Empty(world.Pearls);
        Assert.Empty(world.Springs);
        Assert.Null(world.Boss);
    }

    static PlaneWorld Arena(ItemCatalog? catalog = null)
    {
        var map = TopDownGenerator.Generate(new RunStreams(Seed), Crossover.FinalReef);
        var tuning = new Tuning();
        return new PlaneWorld(map, tuning, new PlaneRun(catalog, tuning) { Pips = true },
            new PlaneOptions { Gun = true, Adventure = true, Optics = true, BeamOnly = true, BeamBurn = 0f, RubyMurklings = true });
    }

    static PlaneBoss Wake(PlaneWorld world)
    {
        var boss = world.Boss!;
        world.Player.Position = boss.Position + Vector2.UnitY * boss.Radius;
        world.Step(default);
        Assert.Equal(BossStage.Drop, boss.Stage);
        StepUntil(world, () => boss.Stage == BossStage.Fight);
        return boss;
    }

    [Fact]
    public void The_final_arena_stays_dormant_until_the_bell_is_illuminated_or_touched()
    {
        var world = Arena();
        var boss = world.Boss!;
        Assert.Equal(BodyForm.HollowMoon, boss.Spec.Form);
        for (int i = 0; i < 2 * PlaneWorld.TickRate; i++) world.Step(default);
        Assert.Equal(BossStage.Waiting, boss.Stage);
        Assert.Equal(world.ArenaCenter, boss.Position);
        Assert.Empty(world.Shots);
        Assert.Empty(world.MurkShots);
        Assert.Empty(world.Murklings);
        Assert.Empty(world.ReefFish);
        Assert.Empty(world.Map.Holes);
        Assert.False(world.CanDive);
        Assert.False(world.Map.IsOpen(Vector2.Zero));

        var ambient = world.Lights.Add(new LightEmitter
        {
            Position = boss.Position + Vector2.UnitY * 4f, Range = 8f, Owner = new LightPool(40f),
        });
        world.Step(default);
        Assert.True(boss.HollowMoon!.Illuminated);
        Assert.Equal(BossStage.Waiting, boss.Stage);
        ambient.Active = false;

        world.Player.Position = boss.Position + Vector2.UnitY * 5f;
        world.Step(new PlaneInput { Beam = true, Aim = -Vector2.UnitY });
        Assert.Equal(BossStage.Drop, boss.Stage);
        Assert.True(boss.HollowMoon!.Illuminated);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.BattleBegan);
        StepUntil(world, () => boss.Stage == BossStage.Fight);
        float hp = boss.Hp;
        for (int i = 0; i < PlaneWorld.TickRate; i++)
        {
            world.Player.Position = boss.Position + Vector2.UnitY * 5f;
            world.Step(new PlaneInput { Beam = true, Aim = -Vector2.UnitY });
        }
        Assert.True(boss.HollowMoon.Illuminated);
        Assert.Equal(hp, boss.Hp);
        Wake(Arena());
    }

    [Fact]
    public void The_summoning_stops_for_three_seconds_and_waits_for_the_whole_brood()
    {
        var world = Arena();
        var boss = Wake(world);
        var moon = boss.HollowMoon!;
        world.DebugHurtBoss(boss.MaxHp / 4f);
        Assert.Equal(2, boss.Phase);
        StepUntil(world, () => boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Summon);
        var origin = boss.Position;
        float hp = boss.Hp;
        world.DebugHurtBoss(30f);
        Assert.Equal(hp - 30f, boss.Hp);
        for (int i = 0; i < HollowMoonBoss.SummonSeconds * PlaneWorld.TickRate - 2; i++) world.Step(default);
        Assert.Equal(origin, boss.Position);
        Assert.Empty(world.MurkShots);
        Assert.Empty(world.Murklings);
        StepUntil(world, () => world.Murklings.Count > 0);
        Assert.Equal(HollowMoonBoss.SummonCount, world.Murklings.Count);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.HollowMoonWave);
        Assert.All(world.Murklings, m => Assert.True(m.Activated));
        world.Murklings.RemoveRange(1, HollowMoonBoss.SummonCount - 1);
        for (int i = 0; i < 2 * PlaneWorld.TickRate; i++) world.Step(default);
        Assert.Single(world.Murklings);
        Assert.False(boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Summon);
        world.Murklings.Clear();
        StepUntil(world, () => boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Summon);
    }

    [Fact]
    public void The_last_phases_recall_projectiles_and_copy_a_snap_before_the_fight_can_end()
    {
        var world = Arena();
        var boss = Wake(world);
        var moon = boss.HollowMoon!;
        world.DebugHurtBoss(boss.MaxHp);
        world.Step(default);
        world.DebugHurtBoss(boss.MaxHp);
        Assert.Equal(3, boss.Phase);
        StepUntil(world, () => boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Recall);
        Assert.Contains(moon.Paths, p => p.Count > 2);
        StepUntil(world, () => boss.Act == BossAct.Window && world.MurkShots.Exists(s => s.HollowMoon is not null));
        world.DebugHurtBoss(boss.MaxHp);
        Assert.Equal(4, boss.Phase);
        world.Step(new PlaneInput { SnapArm = true, Aim = Vector2.UnitX, SnapArmAim = Vector2.UnitX });
        StepUntil(world, () => boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.MirrorSnap);
        StepUntil(world, () => world.Events.Exists(e => e.Type == PlaneEventType.HollowMoonSnap));
        world.DebugHurtBoss(boss.MaxHp);
        Assert.True(world.RunWon);
        Assert.False(world.Defeated);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.BossFreed);
        Assert.Empty(world.Pearls);

        var recorder = new PlaneProfileRecorder(new Profile());
        recorder.RunWon(world, levelSeconds: 30, runSeconds: 120);
        Assert.Equal(1, recorder.Profile.Stats.Wins);
        Assert.Equal(1, recorder.Profile.Stats.RoomsCleared);
        Assert.Equal(0, recorder.Profile.Stats.Deaths);
        long finished = world.Tick;
        world.Step(new PlaneInput { Dive = true });
        Assert.Equal(finished, world.Tick);
        Assert.Empty(world.Events);
    }

    [Fact]
    public void Repeat_encounters_add_one_unique_pearl_and_resuming_keeps_the_same_encounter()
    {
        var catalog = ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var profile = new Profile();
        var first = Arena(catalog);
        first.BeginHollowMoonEncounter(profile, previousEncounter: 0);
        Assert.Empty(first.Boss!.HollowMoon!.Pearls);
        var second = Arena(catalog);
        second.BeginHollowMoonEncounter(profile, previousEncounter: 0);
        string retained = Assert.Single(second.Boss!.HollowMoon!.Pearls);
        var restored = Arena(catalog);
        restored.LoadState(restored.SaveAnchors(), second.SaveState(second.SaveAnchors()));
        restored.BeginHollowMoonEncounter(profile, previousEncounter: 2);
        Assert.Equal(retained, Assert.Single(restored.Boss!.HollowMoon!.Pearls));
        Assert.Equal(2, profile.HollowMoonEncounters);

        var third = Arena(catalog);
        third.BeginHollowMoonEncounter(profile, previousEncounter: 0);
        Assert.Equal(2, third.Boss!.HollowMoon!.Pearls.Count);
        Assert.Equal(retained, third.Boss.HollowMoon.Pearls[0]);
        Assert.NotEqual(retained, third.Boss.HollowMoon.Pearls[1]);
    }

    static void StepUntil(PlaneWorld world, Func<bool> reached)
    {
        for (int i = 0; i < 8 * PlaneWorld.TickRate && !reached(); i++) world.Step(default);
        Assert.True(reached());
    }
}
