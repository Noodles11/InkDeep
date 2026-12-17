using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public class NoExitDriftTests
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
    public void Still_she_is_not_carried_toward_a_funnel()
    {
        // The water's draw toward the exits is gone (0.281.0): held still beside a funnel she stays where she is.
        var world = World(out var exit);
        world.Player.Position = exit + new Vector2(4f, 0f);
        world.Player.Velocity = Vector2.Zero;
        var before = world.Player.Position;
        Run(world, Vector2.Zero, 180);
        Assert.True(Vector2.Distance(before, world.Player.Position) < 0.05f, $"{before} -> {world.Player.Position}");
    }
}
