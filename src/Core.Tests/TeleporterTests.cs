using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public class TeleporterTests
{
    static PlaneWorld OpenWater(LevelId? id = null)
    {
        var map = new LevelMap(60)
        {
            Id = id ?? LevelId.FirstRun,
            Biome = Biomes.Of(id ?? LevelId.FirstRun),
            Templated = true,
            Shaft = new Shaft(new Vector2(-100f), Vector2.UnitX, 0.01f, 0.01f),
        };
        Array.Fill(map.Heights, -2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f) });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(48f, 30f) });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = id.HasValue, Specks = false, Shots = false,
            BeamOnly = true, RubyMurklings = true, BeamBurn = 0f, LumenGrowth = id.HasValue,
        });
    }

    static Murkling PlaceTeleporter(PlaneWorld world)
    {
        var murk = new Murkling
        {
            Kind = MurkKind.Teleporter,
            Position = world.Player.Position + Vector2.UnitX * 8f,
            Bud = 0f,
            Grade = MurkGrade.Regular,
            Full = 0.9f, Radius = 0.9f, Body = 0.9f,
        };
        world.Murklings.Add(murk);
        return murk;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 0)]
    [InlineData(4, 1)]
    [InlineData(5, 0)]
    [InlineData(6, 0)]
    [InlineData(7, 0)]
    [InlineData(7, 1)]
    [InlineData(8, 0)]
    [InlineData(8, 1)]
    [InlineData(9, 0)]
    public void The_ordinary_roster_includes_teleporters_at_every_depth_and_branch(int depth, int branch)
    {
        var world = OpenWater(Crossover.AtDepth(depth) with { Branch = branch });
        Assert.Contains(world.Murklings, murk => murk.Kind == MurkKind.Teleporter);
    }

    [Fact]
    public void Waking_vanishes_then_telegraphs_the_dash_after_resume()
    {
        var world = OpenWater();
        var anchors = world.SaveAnchors();
        var murk = PlaceTeleporter(world);
        murk.ArmCooldown = 1f;
        for (int tick = 0; tick < PlaneWorld.MurklingWakeTicks; tick++)
            world.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });

        Assert.True(murk.Activated);
        Assert.True(murk.Phasing);
        Assert.True(murk.Alive);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.MurklingVanished);
        Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.MobDefeated);
        float remaining = murk.Corruption.Value;
        world.DebugBurst(murk.Position, 0f, remaining * 2f);
        Assert.Equal(remaining, murk.Corruption.Value);
        Vector2 vanishedAt = murk.Position;

        var resumed = OpenWater();
        resumed.LoadState(resumed.SaveAnchors(), world.SaveState(anchors));
        var copy = Assert.Single(resumed.Murklings);
        Assert.True(copy.Phasing);
        resumed.Player.Position -= Vector2.UnitX * 9f;
        for (int tick = 0; tick < PlaneWorld.TickRate && copy.Phasing; tick++) resumed.Step(default);

        Assert.True(copy.Present);
        Assert.False(copy.Illuminated);
        Assert.Equal(remaining, copy.Corruption.Value);
        Assert.True(Vector2.Distance(vanishedAt, copy.Position) > TeleporterTuning.Far * 2f);
        Vector2 toPlayer = resumed.Player.Position - copy.Position;
        Assert.InRange(toPlayer.Length(), copy.Body + resumed.Radius, TeleporterTuning.Far + 0.01f);
        Assert.True(resumed.Clear(copy.Position, copy.Body));
        Assert.True(resumed.LineOfSight(copy.Position, resumed.Player.Position));
        Assert.True(Vector2.Dot(copy.Aim, Vector2.Normalize(toPlayer)) > 0.99f);
        Assert.Equal(0f, copy.Dash);
        Assert.Equal(0f, copy.Windup);
        Assert.Equal(0f, copy.TeleportAppearance(resumed.Tick));
        Assert.Contains(resumed.Events, e => e.Type == PlaneEventType.MurklingReappeared && !e.Visible);
        Assert.DoesNotContain(resumed.Events, e => e.Type == PlaneEventType.MurklingWindup);
        Assert.DoesNotContain(resumed.Events, e => e.Type == PlaneEventType.MurklingDash);

        var landing = copy.Position;
        var newAim = new Vector2(-copy.Aim.Y, copy.Aim.X);
        resumed.Player.Position = resumed.Player.PrevPosition = landing + newAim * 4f;
        for (int tick = 0; tick < TeleporterTuning.AppearTicks; tick++) Rest();
        Assert.Equal(1f, copy.TeleportAppearance(resumed.Tick));
        for (int tick = 0; tick < TeleporterTuning.RecoveryTicks - 1; tick++) Rest();
        resumed.Step(default);
        Assert.Equal(BlightTuning.WindupSeconds, copy.Windup);
        Assert.Contains(resumed.Events, e => e.Type == PlaneEventType.MurklingWindup);
        var woundAt = copy.Position;
        bool reachedBlink = false;
        for (int tick = 0; tick < PlaneWorld.TickRate && copy.Dash == 0f; tick++)
        {
            resumed.Step(default);
            if (copy.Dash == 0f) Assert.Equal(woundAt, copy.Position);
            if (copy.Windup is > 0f and <= BlightTuning.SnapSeconds) reachedBlink = true;
        }
        Assert.True(reachedBlink);
        Assert.True(copy.Dash > 0f);
        Assert.True(Vector2.Dot(copy.Aim, newAim) > 0.99f);
        Assert.Contains(resumed.Events, e => e.Type == PlaneEventType.MurklingDash);

        void Rest()
        {
            resumed.Step(default);
            Assert.Equal(landing, copy.Position);
            Assert.Equal(0f, copy.Windup);
            Assert.Equal(0f, copy.Dash);
        }
    }

    [Fact]
    public void Hit_teleports_are_blocked_until_appearance_and_recovery_finish()
    {
        var world = OpenWater();
        var murk = PlaceTeleporter(world);
        murk.ArmCooldown = 10f;
        for (int tick = 0; tick < PlaneWorld.MurklingWakeTicks; tick++)
            world.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        for (int teleport = 0; teleport < 2; teleport++)
        {
            Assert.True(murk.Phasing);
            for (int tick = 0; tick < PlaneWorld.TickRate && murk.Phasing; tick++) world.Step(default);
            Assert.True(murk.Present);

            var before = murk.Corruption.Value;
            for (int tick = 0; tick < TeleporterTuning.AppearTicks + TeleporterTuning.RecoveryTicks; tick++)
            {
                world.DebugBurst(murk.Position, 0f, 0.02f);
                Assert.True(murk.Present);
                world.Step(default);
            }
            Assert.True(murk.Corruption.Value < before);

            for (int hit = 0; hit < 32 && murk.Present; hit++)
                world.DebugBurst(murk.Position, 0f, 0.02f);
            Assert.True(murk.Phasing);
        }
    }

    [Fact]
    public void Survived_hits_can_teleport_without_healing_and_the_lethal_hit_defeats_it()
    {
        var world = OpenWater();
        int vanishes = 0;
        for (int trial = 0; trial < 64; trial++)
        {
            world.Murklings.Clear();
            world.Events.Clear();
            var murk = PlaceTeleporter(world);
            float before = murk.Corruption.Value;
            world.DebugBurst(murk.Position, 0f, before / 4f);
            Assert.True(murk.Corruption.Value < before);
            Assert.Contains(world.Events, e => e.Type == PlaneEventType.MobHit);
            Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.MobDefeated);
            if (murk.Phasing) vanishes++;
        }
        Assert.Equal(0.5f, TeleporterTuning.HitChance);
        Assert.InRange(vanishes, 20, 44);

        world.Murklings.Clear();
        world.Events.Clear();
        var defeated = PlaceTeleporter(world);
        world.DebugBurst(defeated.Position, 0f, defeated.Corruption.Max * 2f);
        Assert.False(defeated.Alive);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.MobDefeated);
        Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.MurklingVanished);
    }
}
