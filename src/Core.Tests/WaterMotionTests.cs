using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class WaterMotionTests
{
    static PlaneWorld OpenWater()
    {
        var map = new LevelMap(48) { Abyss = true, Id = new LevelId(1, 1, 1), Seed = 19 };
        Array.Fill(map.Heights, -18f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(24, 24), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(40, 40), Radius = 2f });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            LocalWater = true,
            RubyMurklings = true,
            Corruption = false,
            Vaults = false,
            InkMurklings = false,
        });
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(-2f)]
    public void A_pressure_front_carries_water_in_its_direction(float snap)
    {
        var water = new WaterMotion();
        water.AddRipple(Vector2.Zero, 1.2f, 3f, 1f, snap, startRadius: 0.75f);
        var front = water.Ripples[0] with { Age = 0.25f };
        var flow = front.FlowAt(new Vector2(1.7f, 0f));
        Assert.True(MathF.Sign(snap) * flow.X > 0.15f);
        Assert.Equal(0f, flow.Y);
        Assert.Equal(Vector2.Zero, front.FlowAt(new Vector2(15f, 0f)));
    }

    [Fact]
    public void A_defeat_pushes_nearby_bodies_and_leaves_the_ruby_core_at_rest()
    {
        var w = OpenWater();
        var initial = w.Player.Position;
        var at = initial - Vector2.UnitX * 2f;
        var m = new Murkling { Position = at, Radius = 0.7f };
        w.Murklings.Add(m);
        w.DebugFreeMurkling(m);
        var core = Assert.Single(w.Cores);
        Assert.True(core.Settled);
        Assert.Single(w.LocalWater.Ripples);
        for (int i = 0; i < PlaneWorld.TickRate * 2; i++) w.Step(default);
        Assert.True(w.Player.Position.X > initial.X + 0.02f);
        Assert.Same(core, Assert.Single(w.Cores));
        Assert.Equal(at, core.Position);
        w.Player.Position = at;
        w.Step(default);
        Assert.Empty(w.Cores);
        Assert.Equal(1, w.Stats.CoresTaken);
    }

    [Fact]
    public void A_swimmer_leaves_flow_at_the_sides_of_its_path_and_does_not_carry_itself()
    {
        var w = OpenWater();
        var start = w.Player.Position;
        for (int i = 0; i < 30; i++) w.Step(new PlaneInput { Move = Vector2.UnitX });
        var probe = w.Player.Position - Vector2.UnitX * 0.6f + Vector2.UnitY * (w.Radius * 0.65f + 0.22f);
        Assert.True(w.Player.Position.X > start.X + 0.5f);
        Assert.NotEmpty(w.LocalWater.Strokes);
        var water = w.LocalWater.FlowAt(probe);
        Assert.True(water.Y > 0.015f);
        var others = w.LocalWater.FlowAt(probe, w.Player);
        Assert.True(water.Y - others.Y > 0.015f);
    }

    [Fact]
    public void A_released_core_keeps_its_pose_across_a_save()
    {
        var w = OpenWater();
        var anchors = w.SaveAnchors();
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 5f };
        w.Murklings.Add(m);
        w.DebugFreeMurkling(m);
        var core = Assert.Single(w.Cores);
        var pose = new CoreMotePose(new Vector2(0.65f, -0.15f), 0.85f, 1f, 0.22f, 0.9f, 0.46f, 0f);
        core.MainPose = pose;
        w.Step(default);
        var state = w.SaveState(anchors);
        var restored = OpenWater();
        restored.LoadState(restored.SaveAnchors(), state);
        var loaded = Assert.Single(restored.Cores);
        Assert.Equal(core.Position, loaded.Position);
        Assert.Equal(pose, loaded.MainPose);
        Assert.Empty(restored.LocalWater.Ripples);
    }
}
