using System;
using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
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

    static PlaneWorld Arena()
    {
        var map = TopDownGenerator.Generate(new RunStreams(Seed), Crossover.FinalReef, crossover: true);
        var tuning = new Tuning();
        return new PlaneWorld(map, tuning, new PlaneRun(null, tuning) { Pips = true }, new PlaneOptions { Gun = true, Adventure = true, Optics = true });
    }

    static void WaitForRise(PlaneWorld world)
    {
        for (int tick = 0; tick <= MathF.Ceiling(BedrockBoss.RiseSeconds / PlaneWorld.Dt) + 2; tick++) world.Step(default);
        Assert.Equal(BossStage.Fight, world.Boss!.Stage);
    }

    [Fact]
    public void Tentacles_take_one_full_pip_and_can_end_the_run()
    {
        var world = Arena();
        WaitForRise(world);
        Assert.Equal(world.ArenaCenter, world.Boss!.Position);
        Assert.Empty(world.Shots);
        Assert.Empty(world.Murklings);
        Assert.Empty(world.ReefFish);
        Assert.Empty(world.Map.Holes);
        Assert.False(world.CanDive);
        Assert.False(world.Map.IsOpen(Vector2.Zero));
        Assert.Equal(LightPips.MaxHalves(world.Run.MaxHp), LightPips.Halves(world.Player.Hp));

        const float reach = 0.6f;
        void StandOnArm() => world.Player.Position = world.ArenaCenter + BedrockBoss.Point(0, reach, world.Boss.StageTime + PlaneWorld.Dt);
        StandOnArm();
        int before = LightPips.Halves(world.Player.Hp);
        world.Step(default);
        Assert.Equal(before - 2, LightPips.Halves(world.Player.Hp));
        Assert.Equal(DamageSource.BossTentacle, world.LastHitSource);
        StandOnArm();
        world.Step(default);
        Assert.Equal(before - 2, LightPips.Halves(world.Player.Hp));

        world.Player.Hp = 2f * LightPips.Half;
        world.Player.HurtTimer = 0f;
        StandOnArm();
        world.Step(default);
        Assert.True(world.Defeated);
        Assert.False(world.RunWon);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.PlayerDefeated);
    }

    [Fact]
    public void A_shot_to_the_exposed_pearl_wins_and_freezes_the_run()
    {
        var world = Arena();
        WaitForRise(world);
        var boss = world.Boss!;
        Assert.Equal(BedrockBoss.Health, boss.Hp);
        Assert.True(boss.Open);
        world.DebugHurtBoss(BedrockBoss.Health - 1f);
        world.Player.Position = boss.PearlAt + Vector2.UnitY * 4f;
        for (int i = 0; i < 80 && !world.RunWon; i++) world.Step(new PlaneInput { Fire = true, Aim = -Vector2.UnitY });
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
}
