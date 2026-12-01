using System;
using OctoShoots.Core.Gen.TopDown;
using Xunit;

namespace OctoShoots.Core.Tests;

public class ReefFieldTests
{
    const long Seed = 714203;

    [Fact]
    public void Patches_equal_direct_density()
    {
        const int halo = 1;
        foreach (var (x0, z0, y0) in new[] { (0L, 0L, 0L), (-4L, -2L, 12L), (13000000001L, -18000000001L, 69000000000L) })
        {
            var patches = ReefField.Patches(x0, z0, y0, Seed, halo);
            for (long z = z0 - halo; z <= z0 + ReefField.TileCells + halo; z += 3)
                for (long x = x0 - halo; x <= x0 + ReefField.TileCells + halo; x += 3)
                    for (long y = y0 - 1; y <= y0 + 4; y++)
                        Assert.True(Math.Abs(ReefField.Density(x, z, y, Seed) - patches.Density(x, z, y)) < 1e-12, $"{x},{z},{y}");
        }
    }

    [Fact]
    public void Calibration_holds_on_independent_points()
    {
        // (As the prototype's verify.gd: its cutoff, against 2048 points it never sampled.)
        var values = ReefField.Calibration(Seed);
        foreach (double target in new[] { 0.2, 0.43, 0.75 })
        {
            double cut = ReefField.Cutoff(values, target);
            int hits = 0;
            for (int i = 0; i < 2048; i++)
            {
                long x = ReefField.Hash(i, 81, 19, 4142) % 65536 - 32768, z = ReefField.Hash(i, 92, 83, 7913) % 65536 - 32768;
                long y = (ReefField.Hash(i, 30, 50, 3197) % 256 - 128) * ReefField.Steps;
                if (ReefField.Density(x, z, y, Seed) >= cut) hits++;
            }
            Assert.True(Math.Abs(hits / 2048.0 - target) < 0.055, $"{target}: {hits / 2048.0:0.000}");
        }
    }

    [Fact]
    public void Nudged_point_is_its_habitat()
    {
        double cut = ReefField.Cutoff(ReefField.Calibration(Seed), 0.43);
        long x = 0;
        while (ReefField.Sample(x, 5, 0, Seed, cut, Array.Empty<ReefField.Nudge>()) <= 0) x++;
        var water = new[] { new ReefField.Nudge(x, 5, 0, 3f, -1f) };
        Assert.True(ReefField.Sample(x, 5, 0, Seed, cut, water) <= -0.139f);
        var rock = new[] { new ReefField.Nudge(x, 5, 0, 3f, 1f) };
        Assert.True(ReefField.Sample(x, 5, 0, Seed, cut, rock) > 0f);
    }
}
