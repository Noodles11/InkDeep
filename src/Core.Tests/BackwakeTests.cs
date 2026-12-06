using System;
using System.IO;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public class BackwakeTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World(bool roster = false, int depth = 2, float beamBurn = 0f, bool glow = false)
    {
        var tuning = new Tuning();
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, depth, 2));
        return new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = roster, Glow = glow, SwitchableLight = glow, Shots = false, BeamBurn = beamBurn, RubyMurklings = true });
    }

    static Murkling PlaceAndWake(PlaneWorld world)
    {
        world.Murklings.Clear();
        var her = world.Player.Position;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathF.Tau / 48f;
            var aim = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var at = her + aim * 3.5f;
            if (!world.Clear(at, 1f) || !world.Clear(at + aim * 4f, 1.6f)
                || !world.LineOfSight(her, at) || !world.NavLine(at, at + aim * 4f)) continue;
            var m = new Murkling { Kind = MurkKind.Backwake, Position = at, Bud = 0f };
            world.Murklings.Add(m);
            for (int tick = 0; tick < PlaneWorld.MurklingWakeTicks; tick++)
                world.Step(new PlaneInput { Beam = true, Aim = Vector2.Normalize(m.Position - world.Player.Position) });
            Assert.True(m.Activated);
            return m;
        }
        throw new InvalidOperationException("No open test lane for the Backwake.");
    }

    static BackwakeMotion AdvanceTo(PlaneWorld world, Murkling m, BackwakePhase phase)
    {
        for (int tick = 0; tick < PlaneWorld.TickRate * 4 && m.Backwake?.Phase != phase; tick++) world.Step(default);
        Assert.NotNull(m.Backwake);
        Assert.Equal(phase, m.Backwake.Phase);
        return m.Backwake;
    }

    [Fact]
    public void The_dark_roster_adds_backwakes_after_the_first_reef()
    {
        Assert.DoesNotContain(World(roster: true, depth: 1).Murklings, m => m.Kind == MurkKind.Backwake);
        var reef = World(roster: true, depth: 3);
        Assert.Contains(reef.Murklings, m => m.Kind == MurkKind.Backwake && m.Grade == MurkGrade.Regular && !m.Prime);
    }

    [Fact]
    public void It_retreats_on_the_wake_tick_and_keeps_moving_under_the_same_beam()
    {
        var world = World(beamBurn: 0.2f);
        var m = PlaceAndWake(world);
        var motion = Assert.IsType<BackwakeMotion>(m.Backwake);
        Assert.Equal(BackwakePhase.Retreat, motion.Phase);
        float progress = motion.Progress;
        Assert.True(progress > 0f);
        world.Step(new PlaneInput { Beam = true, Aim = Vector2.Normalize(m.Position - world.Player.Position) });
        Assert.False(world.Dazzled(m));
        Assert.True(motion.Progress > progress);
    }

    [Fact]
    public void The_retreat_builds_speed_and_eases_to_a_stop()
    {
        var world = World();
        var m = PlaceAndWake(world);
        var motion = Assert.IsType<BackwakeMotion>(m.Backwake);
        float launch = m.Velocity.Length(), peak = launch, last = launch;
        while (motion.Phase == BackwakePhase.Retreat)
        {
            last = m.Velocity.Length();
            peak = MathF.Max(peak, last);
            world.Step(default);
        }
        Assert.Equal(BackwakePhase.Tighten, motion.Phase);
        Assert.True(peak > 10f);
        Assert.True(launch < peak / 2f && last < peak / 2f);
        Assert.Equal(Vector2.Zero, m.Velocity);
    }

    [Fact]
    public void A_saved_wake_retraces_its_curve_even_if_the_light_moves()
    {
        var world = World(beamBurn: 0.2f, glow: true);
        var anchors = world.SaveAnchors();
        var m = PlaceAndWake(world);
        var motion = AdvanceTo(world, m, BackwakePhase.Tighten);
        var origin = motion.PointAt(0f);
        var end = motion.PointAt(1f);
        Assert.True(Vector2.Distance(Vector2.Lerp(origin, end, 0.5f), motion.PointAt(0.5f)) > 0.5f);

        var restored = World(beamBurn: 0.2f, glow: true);
        restored.LoadState(restored.SaveAnchors(), world.SaveState(anchors));
        var copy = Assert.Single(restored.Murklings);
        var wake = Assert.IsType<BackwakeMotion>(copy.Backwake);
        Assert.Equal(BackwakePhase.Tighten, wake.Phase);
        Assert.Equal(motion.PointAt(0.5f), wake.PointAt(0.5f));
        restored.Player.Position -= Vector2.Normalize(end - origin);

        AdvanceTo(restored, copy, BackwakePhase.Return);
        while (wake.Phase == BackwakePhase.Return)
        {
            restored.Step(default);
            Assert.Equal(wake.PointAt(wake.Progress), copy.Position);
        }
        Assert.Equal(origin, copy.Position);
        Assert.Equal(BackwakePhase.Recover, wake.Phase);
    }

    [Fact]
    public void Its_wake_is_harmless_until_the_backwake_itself_returns()
    {
        var world = World();
        var m = PlaceAndWake(world);
        var motion = AdvanceTo(world, m, BackwakePhase.Tighten);
        world.Player.Position = world.Player.PrevPosition = motion.PointAt(0.5f);
        world.Player.Velocity = Vector2.Zero;
        for (int tick = 0; tick < 10; tick++)
        {
            world.Step(default);
            Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.PlayerHit);
        }
        AdvanceTo(world, m, BackwakePhase.Return);
        bool struck = false;
        for (int tick = 0; tick < PlaneWorld.TickRate && motion.Phase == BackwakePhase.Return; tick++)
        {
            world.Step(default);
            foreach (var e in world.Events)
                if (e.Type == PlaneEventType.PlayerHit && e.Source == DamageSource.Murkling) struck = true;
        }
        Assert.True(struck);
        Assert.Equal(BackwakePhase.Recover, motion.Phase);
    }
}
