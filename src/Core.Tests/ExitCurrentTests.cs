using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public class ExitCurrentTests
{
    const ulong Seed = 0xC0FFEEUL;

    static PlaneWorld World(out Vector2 exit)
    {
        var sea = new OpenSea(Seed, Biomes.Of(Crossover.AtDepth(2)), reef: Seed, slice: 2, finite: FiniteReef.For(Seed));
        var shaft = sea.DiveSites[0];
        // A window round the shaft, with her a few metres off it in open water.
        var origin = shaft - new Vector2(24f);
        var map = new LevelMap(48) { Id = Crossover.AtDepth(sea.Slice), SilentApproach = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(24f), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(30f), Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { Adventure = true });
        exit = shaft - origin;
        return world;
    }

    static float Run(PlaneWorld world, Vector2 move, int ticks)
    {
        for (int i = 0; i < ticks; i++) world.Step(new PlaneInput { Move = move });
        return world.Player.Position.X;
    }

    [Fact]
    public void Still_she_drifts_toward_the_nearest_funnel()
    {
        var world = World(out var exit);
        Assert.True(world.NearestExit(world.Player.Position, out var found));
        Assert.Equal(exit, found);
        world.Player.Position = exit + new Vector2(4f, 0f);
        world.Player.Velocity = Vector2.Zero;
        float before = Vector2.Distance(world.Player.Position, exit);
        Run(world, Vector2.Zero, 120);
        float after = Vector2.Distance(world.Player.Position, exit);
        Assert.True(after < before - 0.3f, $"{before} -> {after}");
        // Slightly: well under her own swim.
        Assert.True(before - after < 2f * ExitCurrentTuning.Near);
    }

    [Fact]
    public void Swimming_she_is_not_carried()
    {
        var swim = World(out var exit);
        swim.Player.Position = exit + new Vector2(0f, 6f);
        swim.Player.Velocity = Vector2.Zero;
        // Swimming across the draw (along x), nothing pulls her along y toward the funnel.
        for (int i = 0; i < 20; i++) swim.Step(new PlaneInput { Move = Vector2.UnitX });
        Assert.Equal(exit.Y + 6f, swim.Player.Position.Y, 3);
    }
}
