using System;
using System.IO;
using System.Numerics;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

public class AimAssistTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static (PlaneWorld World, Vector2 Direction) OpenLane()
    {
        var tuning = new Tuning();
        var map = TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss));
        var world = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Corruption = false, Adventure = false, Pufferlings = false, Vases = false, RubyMurklings = true });
        var from = world.Player.Position;
        for (int i = 0; i < 32; i++)
        {
            var dir = Turn(Vector2.UnitX, i * 360f / 32f);
            var at = from + dir * 6f;
            if (world.Clear(at, 0.6f) && world.LineOfSight(from, at)) return (world, dir);
        }
        throw new InvalidOperationException("No open lane for the aim assist test.");
    }

    static Vector2 Turn(Vector2 dir, float degrees)
    {
        float angle = degrees * MathUtil.Deg2Rad;
        return new Vector2(dir.X * MathF.Cos(angle) - dir.Y * MathF.Sin(angle), dir.X * MathF.Sin(angle) + dir.Y * MathF.Cos(angle));
    }

    static float Offset(Vector2 from, Vector2 to) => MathF.Atan2(from.X * to.Y - from.Y * to.X, Vector2.Dot(from, to)) * MathUtil.Rad2Deg;

    [Fact]
    public void The_nudge_is_small_and_only_when_already_aimed_close()
    {
        var (world, dir) = OpenLane();
        world.Mobs.Add(new PlaneMob { Position = world.Player.Position + dir * 6f });
        var aim = Turn(dir, -4f);
        float stick = Offset(aim, world.AssistAim(aim, 1f));
        Assert.InRange(stick, 1f, 2.501f);
        Assert.Equal(stick * 0.5f, Offset(aim, world.AssistAim(aim, 0.5f)), 3);
        Assert.Equal(aim, world.AssistAim(aim, 0f));
        var wide = Turn(dir, -10f);
        Assert.Equal(wide, world.AssistAim(wide, 1f));
    }

    [Fact]
    public void Cover_and_dormant_murklings_do_not_pull_the_aim()
    {
        var (world, dir) = OpenLane();
        var aim = Turn(dir, -4f);
        var at = world.Player.Position + dir * 6f;
        world.Murklings.Add(new Murkling { Position = at, Bud = 0f });
        Assert.Equal(aim, world.AssistAim(aim, 1f));

        world.Mobs.Add(new PlaneMob { Position = at });
        Assert.NotEqual(aim, world.AssistAim(aim, 1f));
        world.Vases.Add(new PlaneVase { Position = world.Player.Position + dir * 3f, Radius = 0.5f });
        Assert.Equal(aim, world.AssistAim(aim, 1f));
    }

    [Fact]
    public void A_clinging_murkling_can_draw_the_nudge_at_point_blank_range()
    {
        var (world, dir) = OpenLane();
        var aim = Turn(dir, -4f);
        world.Murklings.Add(new Murkling { Position = world.Player.Position + dir * 0.75f, Bud = 0f, Clinging = true });
        Assert.Equal(aim, world.AssistAim(aim, 1f));
        Assert.InRange(Offset(aim, world.AssistAim(aim, 1f, includeClinging: true)), 1f, 2.501f);
    }
}
