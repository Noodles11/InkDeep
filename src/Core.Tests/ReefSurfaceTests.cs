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

    [Fact]
    public void A_wall_top_is_its_highest_rock_under_the_cap()
    {
        const float Cap = 16f;
        int topped = 0, capped = 0;
        foreach (var (tx, tz) in new[] { (0, 0), (-1, 3), (2, -2) })
        {
            var tile = ReefMesher.Build(tx, tz, 0, Seed, Cutoff, Array.Empty<ReefField.Nudge>());
            var above = ReefMesher.Build(tx, tz, -1, Seed, Cutoff, Array.Empty<ReefField.Nudge>(), below: tile.Density);
            // (Metres over her plane, in the band above's lattice.)
            float Over(float x, float z, float metres) => At(above.Density, x, z, metres - ReefField.Band);
            for (int i = 0; i < 300; i++)
            {
                float x = ReefField.Hash(i, tx, 3, Seed) % 4800 / 100f, z = ReefField.Hash(i, tz, 4, Seed) % 4800 / 100f;
                if (ReefSurface.Height(tile.Density, x, z) != ReefSurface.Top) continue;
                var top = ReefSurface.WallTop(above.Density, x, z, Cap);
                Assert.Equal(top, ReefSurface.WallTop(above.Density, x, z, Cap));
                if (top is not { } h)
                {
                    Assert.True(Over(x, z, Cap) >= 0f);
                    capped++;
                    continue;
                }
                Assert.True(h >= 0f && h < Cap);
                Assert.True(Over(x, z, h - MathF.Min(0.3f, h * 0.5f)) >= 0f, $"rock below {x},{z} at {h}");
                for (float up = h + 0.3f; up <= Cap; up += 0.5f) Assert.True(Over(x, z, up) < 0f, $"water above {x},{z} at {h} ({up})");
                topped++;
            }
        }
        Assert.True(topped > 10 && capped > 10, $"{topped} topped, {capped} capped");
    }

    [Fact]
    public void Seen_lies_on_the_rock_the_camera_sees()
    {
        const float Cap = 16f;
        int walls = 0, floors = 0;
        foreach (var (tx, tz) in new[] { (0, 0), (2, -2) })
        {
            var tile = ReefMesher.Build(tx, tz, 0, Seed, Cutoff, Array.Empty<ReefField.Nudge>());
            var above = ReefMesher.Build(tx, tz, -1, Seed, Cutoff, Array.Empty<ReefField.Nudge>(), below: tile.Density);
            // (Metres over her plane: from her band's lattice below it, the band above's over it.)
            bool Rock(float x, float z, float metres) =>
                (metres > 0f ? At(above.Density, x, z, metres - ReefField.Band) : At(tile.Density, x, z, metres)) >= 0f;
            // (Points off the half-metre lattice: between its samples, where a wall's foot meets its top.)
            for (int i = 0; i < 400; i++)
            {
                float x = ReefField.Hash(i, tx, 5, Seed) % 4800 / 100f + 0.13f, z = ReefField.Hash(i, tz, 6, Seed) % 4800 / 100f + 0.37f;
                float h = ReefSurface.Seen(tile.Density, above.Density, x, z, Cap);
                Assert.Equal(h, ReefSurface.Seen(tile.Density, above.Density, x, z, Cap));
                if (h >= Cap || h <= -ReefField.Band) continue;
                Assert.True(Rock(x, z, h - Math.Min(0.3f, Math.Abs(h) * 0.5f + 0.01f)), $"rock under {x},{z} at {h}");
                Assert.False(Rock(x, z, h + 0.3f), $"water over {x},{z} at {h}");
                if (h > 0f) walls++; else floors++;
            }
        }
        Assert.True(walls > 10 && floors > 10, $"{walls} walls, {floors} floors");
    }
}
