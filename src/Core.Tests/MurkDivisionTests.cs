using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class MurkDivisionTests
{
    static PlaneWorld OpenWater()
    {
        var map = new LevelMap(60) { Templated = true };
        Array.Fill(map.Heights, -2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f) });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(48f, 30f) });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, Specks = false, Shots = false,
            BeamOnly = true, RubyMurklings = true, LumenGrowth = true, BeamBurn = 0f, Glow = false,
        });
    }

    static Murkling AttachSucker(PlaneWorld world)
    {
        const float full = 0.6f, radius = full * MurkSizeTuning.BodyShare;
        var murk = new Murkling
        {
            Kind = MurkKind.Basic, Grade = MurkGrade.Lesser, Bud = 0f,
            Full = full, Radius = radius, Body = radius,
            Position = world.Player.Position + Vector2.UnitX * (world.Radius + radius - 0.05f),
        };
        world.Murklings.Add(murk);
        world.DebugBurst(murk.Position, 0f, 0.02f);
        world.Step(default);
        Assert.True(murk.Clinging);
        return murk;
    }

    static void ReachDivision(PlaneWorld world, Murkling murk)
    {
        for (int tick = 0; tick < 8 * PlaneWorld.TickRate && !murk.Dividing; tick++) world.Step(default);
        Assert.True(murk.Dividing);
        Assert.False(murk.Clinging);
        Assert.Equal(2f * murk.Full * MurkSizeTuning.BodyShare, murk.Radius, 4);
    }

    [Fact]
    public void Actual_drain_doubles_the_shell_then_two_hittable_daughters_share_its_remaining_health()
    {
        var world = OpenWater();
        var anchors = world.SaveAnchors();
        var murk = AttachSucker(world);
        float initialHp = world.Player.Hp;
        world.Player.ShieldTimer = 1f;
        for (int i = 0; i < PlaneWorld.TickRate / 2; i++) world.Step(default);
        Assert.Equal(initialHp, world.Player.Hp);
        Assert.Equal(murk.Full * MurkSizeTuning.BodyShare, murk.Radius, 4);
        world.Player.ShieldTimer = 0f;
        for (int i = 0; i < PlaneWorld.TickRate / 2; i++) world.Step(default);
        Assert.InRange(murk.Radius, murk.Full * MurkSizeTuning.BodyShare + 0.001f, 2f * murk.Full * MurkSizeTuning.BodyShare - 0.001f);
        ReachDivision(world, murk);
        Assert.Equal(MurkDivisionTuning.LumensToDivide, LumenTuning.Of(initialHp - world.Player.Hp), 3);

        world.DebugBurst(murk.Position, 0f, murk.Corruption.Max * 0.25f);
        float health = murk.Corruption.Value;
        float playerHp = world.Player.Hp;
        const int beforeSave = 40;
        for (int i = 0; i < beforeSave; i++) world.Step(default);
        Assert.True(murk.Dividing);

        var resumed = OpenWater();
        resumed.LoadState(resumed.SaveAnchors(), world.SaveState(anchors));
        var parent = Assert.Single(resumed.Murklings);
        Assert.Equal(murk.DivisionProgress, parent.DivisionProgress);
        Assert.Equal(murk.Radius, parent.Radius);
        for (int i = beforeSave; i < MurkDivisionTuning.DivisionTicks - 1; i++) resumed.Step(default);
        Assert.Single(resumed.Murklings);
        Assert.True(parent.Dividing);
        Assert.Equal(playerHp, resumed.Player.Hp);

        resumed.Step(default);
        Assert.Equal(2, resumed.Murklings.Count);
        var daughter = resumed.Murklings[1];
        Assert.Equal(health, parent.Corruption.Value + daughter.Corruption.Value, 3);
        Assert.True(Vector2.Distance(parent.Position, daughter.Position) >= parent.Radius + daughter.Radius);
        Assert.All(resumed.Murklings, m =>
        {
            Assert.True(m.Alive && m.Activated);
            Assert.False(m.Dividing);
            Assert.Equal(murk.Full * MurkSizeTuning.BodyShare, m.Radius, 4);
            Assert.True(resumed.Clear(m.Position, m.Body));
        });

        resumed.Step(default);
        Assert.All(resumed.Murklings, m => Assert.True(m.Clinging || m.Windup > 0f));
    }

    [Fact]
    public void Defeating_the_parent_during_division_prevents_replication()
    {
        var world = OpenWater();
        var murk = AttachSucker(world);
        ReachDivision(world, murk);
        world.DebugBurst(murk.Position, 0f, murk.Corruption.Max * 2f);
        Assert.False(murk.Alive);
        for (int i = 0; i <= MurkDivisionTuning.DivisionTicks; i++) world.Step(default);
        Assert.Empty(world.Murklings);
    }
}
