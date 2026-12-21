using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class WaterMotionTests
{
    static PlaneWorld OpenWater(bool combat = false)
    {
        var map = new LevelMap(48) { Abyss = true, Id = new LevelId(1, 1, 1), Seed = 19 };
        Array.Fill(map.Heights, -18f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(24, 24), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(40, 40), Radius = 2f });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            LocalWater = true,
            RubyMurklings = true,
            Corruption = combat,
            LumenGrowth = combat,
            Specks = combat,
            Vaults = false,
            InkMurklings = false,
        });
    }

    [Fact]
    public void A_shot_defeat_leaves_only_a_lumen_cloud_and_respects_carry()
    {
        var w = OpenWater(combat: true);
        w.Specks.Clear();
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 4f, Corruption = new CorruptionMeter(0.1f) };
        w.Murklings.Add(m);
        for (int i = 0; i < 30 && m.Alive; i++)
            w.Step(new PlaneInput { Fire = i == 0, Aim = Vector2.UnitX });
        Assert.False(m.Alive);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.MobDefeated && e.ReleasedCore);
        // (0.312.0) Its loot is one lumen cloud, bursting wide; no core is left.
        Assert.Empty(w.Cores);
        var cloud = Assert.Single(w.Specks);
        Assert.Equal(SpeckTuning.DropSpread, cloud.Spread);

        w.Player.Position = cloud.Position;
        w.Player.Hp = w.Run.Carry * LumenTuning.Hp;
        for (int i = 0; i < PlaneWorld.TickRate; i++) w.Step(default);
        Assert.Same(cloud, Assert.Single(w.Specks));
        float worth = cloud.Value;
        w.Player.Position = cloud.Position;
        w.Player.Hp -= worth * LumenTuning.Hp * 0.5f;
        w.Step(default);
        Assert.Equal(w.Run.Carry, w.Lumens, 4);
        Assert.Equal(worth * 0.5f, cloud.Value, 4);
    }

    [Fact]
    public void A_defeat_cloud_is_half_a_dot_where_the_core_was_and_half_a_splash_round_it()
    {
        var w = OpenWater(combat: true);
        w.Specks.Clear();
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 4f, Corruption = new CorruptionMeter(0.1f) };
        w.Murklings.Add(m);
        for (int i = 0; i < 30 && m.Alive; i++)
            w.Step(new PlaneInput { Fire = i == 0, Aim = Vector2.UnitX });
        var cloud = w.Specks.Single(s => s.Spread >= SpeckTuning.DropSpread);
        w.Player.Position = cloud.Position + Vector2.UnitY * 20f;
        w.Step(default);
        var motes = cloud.Motes!;
        int dot = motes.Count(k => k.Offset.Length() <= SpeckTuning.DropDot);
        int splash = motes.Count(k => k.Offset.Length() >= SpeckTuning.DropDot * 2f);
        Assert.Equal(motes.Length / 2, dot);
        Assert.Equal(motes.Length - motes.Length / 2, splash);
    }

    [Fact]
    public void A_blast_ring_loses_its_push_as_it_runs_out()
    {
        // (A blast's ring: 18 m, quick off the mark. Its strongest push near the start of its run, and near its end.)
        var ring = new WaterRipple(Vector2.Zero, Vector2.Zero, 1.6f, 18f, 0.8f, 5f, 0.25f, null, 1);
        static float Strongest(WaterRipple r)
        {
            float most = 0f;
            for (float x = 0.3f; x < 21f; x += 0.05f) most = MathF.Max(most, r.FlowAt(new Vector2(x, 0f)).Length());
            return most;
        }
        // Its front at a quarter of its reach, then at nine tenths (1 − (1 − t)^5).
        float early = Strongest(ring with { Age = 0.8f * (1f - MathF.Pow(0.75f, 0.2f)) });
        float late = Strongest(ring with { Age = 0.8f * (1f - MathF.Pow(0.1f, 0.2f)) });
        Assert.True(late < early * 0.15f, $"early {early} late {late}");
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
    public void A_wake_cut_off_from_a_point_gives_way_to_the_strongest_that_reaches_it()
    {
        var w = OpenWater();
        for (int i = 0; i < 30; i++) w.Step(new PlaneInput { Move = Vector2.UnitX });
        var probe = w.Player.Position - Vector2.UnitX * 0.6f + Vector2.UnitY * (w.Radius * 0.65f + 0.22f);
        var strokes = w.LocalWater.Strokes;
        var strongest = strokes.MaxBy(s => s.FlowAt(probe).LengthSquared());
        Assert.True(strongest.FlowAt(probe).LengthSquared() > 0f);
        // Rock between the strongest stroke and the point: the next strongest that reaches it carries it.
        bool Reaches(Vector2 from, Vector2 to) => from != strongest.Head;
        var ripples = Vector2.Zero;
        foreach (var r in w.LocalWater.Ripples) ripples += r.FlowAt(probe);
        var next = strokes.Where(s => s.Head != strongest.Head).Select(s => s.FlowAt(probe)).MaxBy(f => f.LengthSquared());
        var cut = w.LocalWater.FlowAt(probe, connected: Reaches);
        Assert.True(Vector2.Distance(ripples + next * 0.82f, cut) < 1e-5f);
        Assert.True(Vector2.Distance(w.LocalWater.FlowAt(probe), cut) > 1e-4f);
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
