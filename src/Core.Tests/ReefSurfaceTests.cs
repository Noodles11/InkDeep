using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using Xunit;

namespace OctoShoots.Core.Tests;

public class ReefSurfaceTests
{
    const long Seed = 714203;
    static readonly double Cutoff = ReefField.Cutoff(ReefField.Calibration(Seed), 0.43);

    /// <summary>The density at a column's point <paramref name="metres"/> relative to her plane (up positive).</summary>
    static float At(float[] density, float x, float z, float metres) =>
        ReefMesher.Interpolate(density, new Vector3(x / ReefField.Cell, -metres / ReefField.VerticalCell, z / ReefField.Cell));

    [Fact]
    public void Height_is_the_first_rock_below_her_plane()
    {
        int tops = 0, floors = 0;
        foreach (var (tx, tz) in new[] { (0, 0), (-1, 3) })
        {
            var tile = ReefMesher.Build(tx, tz, 0, Seed, Cutoff, Array.Empty<ReefField.Nudge>());
            for (int i = 0; i < 200; i++)
            {
                float x = ReefField.Hash(i, tx, 1, Seed) % 4800 / 100f, z = ReefField.Hash(i, tz, 2, Seed) % 4800 / 100f;
                float h = ReefSurface.Height(tile.Density, x, z);
                Assert.Equal(h, ReefSurface.Height(tile.Density, x, z));
                if (At(tile.Density, x, z, 0f) >= 0f)
                {
                    Assert.Equal(ReefSurface.Top, h);
                    tops++;
                }
                else if (h > -ReefField.Band)
                {
                    Assert.True(h < 0f);
                    Assert.True(At(tile.Density, x, z, h + 0.3f) < 0f, $"water above {x},{z} at {h}");
                    Assert.True(At(tile.Density, x, z, h - 0.3f) >= 0f, $"rock below {x},{z} at {h}");
                    floors++;
                }
                else Assert.Equal(-ReefField.Band, h);
            }
        }
        Assert.True(tops > 20 && floors > 20, $"{tops} tops, {floors} floors");
    }
}
