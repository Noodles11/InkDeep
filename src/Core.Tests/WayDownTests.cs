using System;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>The way down (WayDown): from her to the nearest dive funnel, round the rock and in the middle of the water.</summary>
public class WayDownTests
{
    static float Length(System.Collections.Generic.List<Vector2> way) => way.Zip(way.Skip(1), Vector2.Distance).Sum();

    [Fact]
    public void It_keeps_to_the_middle_of_a_passage_and_rounds_its_corner()
    {
        // An L of water 8 m wide: along the foot, then up at the right.
        static bool Rock(Vector2 p) => !(p.Y is > 4f and < 12f && p.X is > 4f and < 52f || p.X is > 44f and < 52f && p.Y is > 4f and < 52f);
        var ways = new WayDown(Rock, Vector2.Zero, 120, 120, new[] { new Vector2(48f, 48f) });
        var way = ways.From(new Vector2(8f, 6f));
        Assert.True(Vector2.Distance(way[0], new Vector2(8f, 6f)) < 1f);
        Assert.True(Vector2.Distance(way[^1], new Vector2(48f, 48f)) < 1f);
        foreach (var p in way.Where(p => p.X is > 14f and < 40f)) Assert.InRange(p.Y, 6.9f, 9.1f);
        foreach (var p in way.Where(p => p.Y is > 16f and < 44f)) Assert.InRange(p.X, 46.9f, 49.1f);
        Assert.InRange(Length(way), 60f, 84f);
        Assert.Empty(ways.From(new Vector2(20f, 40f)));
    }

    [Fact]
    public void Of_two_funnels_it_takes_the_one_nearer_through_the_water()
    {
        // A wall between her and the funnel nearer as the crow flies, open only at the far end.
        static bool Rock(Vector2 p) => p.X is < 2f or > 58f || p.Y is < 2f or > 38f || p.Y is > 18f and < 22f && p.X < 54f;
        var ways = new WayDown(Rock, Vector2.Zero, 120, 80, new[] { new Vector2(8f, 28f), new Vector2(28f, 10f) });
        Assert.True(Vector2.Distance(ways.From(new Vector2(8f, 10f))[^1], new Vector2(28f, 10f)) < 1f);
    }

    [Fact]
    public void Crumbs_lie_evenly_and_do_not_move_as_she_swims_along()
    {
        static bool Rock(Vector2 p) => p.X is < 2f or > 98f || p.Y is < 2f or > 12f;
        var ways = new WayDown(Rock, Vector2.Zero, 200, 28, new[] { new Vector2(90f, 7f) });
        var all = WayDown.Crumbs(ways.From(new Vector2(10f, 7f)), 3f);
        Assert.Equal(26, all.Count, 1f);
        Assert.All(all.Zip(all.Skip(1)), p => Assert.Equal(3f, Vector2.Distance(p.First, p.Second), 0.05f));
        var later = WayDown.Crumbs(ways.From(new Vector2(50f, 7f)), 3f);
        Assert.InRange(later.Count, 11, 14);
        Assert.All(later.Zip(all), p => Assert.True(Vector2.Distance(p.First, p.Second) < 0.1f));
    }

    [Theory]
    [InlineData(0x5EED_0001UL)]
    [InlineData(0xAB3C_D4EFUL)]
    public void Every_reef_depth_has_a_way_from_her_arrival_clear_of_its_rock(ulong seed)
    {
        var reef = FiniteReef.For(seed);
        for (int depth = 1; depth < Crossover.FinalDepth; depth++)
        {
            var ways = WayDown.For(reef, depth);
            var contour = reef.Contour(depth);
            // (Out of a shop's narrow tunnel too; a secret room's walls are rock till it is found.)
            foreach (var place in reef.Places(depth)) Assert.Equal(place.Kind != PoiKind.Secret, ways.From(place.At).Count > 0);
            foreach (var from in depth == 1 ? new[] { reef.Start(1) } : reef.DiveSites(depth - 1).ToArray())
            {
                var way = ways.From(from);
                Assert.True(way.Count > 0, $"depth {depth}: no way from {from}");
                Assert.True(Vector2.Distance(way[0], from) <= 4f, $"depth {depth}: it begins {Vector2.Distance(way[0], from)} m off her");
                Assert.True(reef.DiveSites(depth).Min(s => Vector2.Distance(s, way[^1])) < 2f);
                Assert.All(way, p => Assert.True(contour.At(p, false) < 0f, $"depth {depth}: {p} is rock"));
                Assert.All(way.Zip(way.Skip(1)), p => Assert.True(Vector2.Distance(p.First, p.Second) < 2.3f));
            }
        }
    }
}
