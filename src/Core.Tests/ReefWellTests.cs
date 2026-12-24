using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;
using Xunit.Abstractions;

namespace InkDeep.Core.Tests;

/// <summary>(0.420.0) The light spring's cave: under a round hole in the overhang, most often at a tunnel's dead end.</summary>
public sealed class ReefWellTests(ITestOutputHelper output)
{
    static readonly ulong[] Seeds = [0, 3, 17, 42, 117, 2026, 4321, 59862, 21555082, 0xC0FFEE];

    /// <summary>The sheets over her plane as drawn (ReefStreamer.OverStep apart): rock at a point on the k-th of them.</summary>
    static bool Overhung(FiniteReef reef, Vector2 at, int band)
    {
        for (int k = 1; k <= 3; k++)
        {
            float up = k * 5f / 12f;
            int low = (int)up;
            float a = Lattice(reef, at, band * ReefField.Steps - low), b = Lattice(reef, at, band * ReefField.Steps - low - 1);
            if (a + (b - a) * (up - low) >= 0f) return true;
        }
        return false;
    }

    static float Lattice(FiniteReef reef, Vector2 at, int y)
    {
        var p = at / ReefField.Cell;
        int x = (int)System.MathF.Floor(p.X), z = (int)System.MathF.Floor(p.Y);
        float u = p.X - x, v = p.Y - z;
        return (reef.Sample(x, z, y) * (1f - u) + reef.Sample(x + 1, z, y) * u) * (1f - v)
            + (reef.Sample(x, z + 1, y) * (1f - u) + reef.Sample(x + 1, z + 1, y) * u) * v;
    }

    [Fact]
    public void Every_depth_but_the_last_has_its_spring_under_a_round_hole_in_the_overhang()
    {
        int wells = 0, deadEnds = 0;
        foreach (ulong seed in Seeds)
        {
            var reef = FiniteReef.For(seed);
            Assert.Null(reef.Well(Crossover.FinalDepth));
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                var well = reef.Well(band);
                Assert.True(well is not null, $"Seed {seed}, depth {band} has no spring.");
                wells++;
                if (well!.DeadEnd) deadEnds++;
                int water = 0, roofed = 0;
                for (int i = 0; i < 16; i++)
                {
                    var way = new Vector2(System.MathF.Cos(i * System.MathF.Tau / 16f), System.MathF.Sin(i * System.MathF.Tau / 16f));
                    Assert.True(Lattice(reef, well.At + way * 2.2f, band * ReefField.Steps) < 0f, $"Seed {seed}, depth {band}: rock in the spring.");
                    Assert.False(Overhung(reef, well.At + way * 2f, band), $"Seed {seed}, depth {band}: the hole is shut.");
                    var beside = well.At + way * (SpringTuning.Radius + 1.2f);
                    if (Lattice(reef, beside, band * ReefField.Steps) >= 0f) continue;
                    water++;
                    if (Overhung(reef, beside, band)) roofed++;
                }
                Assert.True(roofed == water, $"Seed {seed}, depth {band}: {roofed} of {water} roofed round the hole.");
                // The hole does not reach the open sea: nothing but the hole lights the cave.
                Assert.True(reef.SkyAt(well.At, band) < 0.5f, $"Seed {seed}, depth {band}: the sky is open over the spring.");
            }
        }
        output.WriteLine($"{deadEnds} of {wells} at a dead end");
        Assert.True(deadEnds >= wells * 0.9f, $"{deadEnds} of {wells} at a dead end");
    }

    [Fact]
    public void The_arrival_spring_is_the_reefs_own_and_can_be_swum_to()
    {
        foreach (ulong seed in Seeds.Take(4))
        foreach (int band in new[] { 1, 4, 7, 10 })
        {
            var reef = FiniteReef.For(seed);
            var sea = new OpenSea(seed + 13, Biome.SunlitReef, seed, band, finite: reef);
            var map = new LevelMap();
            var well = reef.Well(band)!;
            var origin = new Vector2(System.MathF.Floor(well.At.X) - 55f, System.MathF.Floor(well.At.Y) - 55f);
            sea.Fill(map, origin);
            var routes = SeaRoutes.Choose(map, origin, reef.Start(band) - origin, sea.Seed, sea.Places.In(origin, origin + new Vector2(map.Size)), null, spring: well.At);
            Assert.Equal(well.At, Assert.Single(routes, r => r.Kind == SeaRouteKind.Spring).At);
            var water = LevelValidator.Distances(map, well.At - origin, clearance: 0.65f);
            Assert.True(float.IsFinite(LevelValidator.DistanceAt(water, well.Mouth - origin)), $"Seed {seed}, depth {band}: no way into the spring's cave.");
        }
    }
}
