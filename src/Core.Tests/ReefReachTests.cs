using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using Xunit;

namespace OctoShoots.Core.Tests;

public class ReefReachTests
{
    [Fact]
    public void Open_water_returns_itself()
    {
        var r = ReefReach.Nearest(new Vector2(11.3f, -6.2f), (x, z) => true, (x, z) => true);
        Assert.Equal(new Vector2(11f, -7f), r);
    }

    [Fact]
    public void Pocket_start_moves_out()
    {
        // Rock ring of radius 5 cells round the origin; nothing inside is diveable.
        static bool Ring(long x, long z) => Math.Abs(Math.Sqrt(x * x + z * z) - 5) < 0.8;
        var r = ReefReach.Nearest(new Vector2(1f, 1f), (x, z) => !Ring(x, z), (x, z) => !Ring(x, z) && x * x + z * z > 36);
        Assert.NotNull(r);
        Assert.True(r.Value.Length() / ReefField.Cell > 5.5f);
    }

    [Fact]
    public void Sealed_world_returns_null()
    {
        Assert.Null(ReefReach.Nearest(Vector2.Zero, (x, z) => true, (x, z) => false, 10));
    }

    [Fact]
    public void Outside_start_is_not_taken_into_a_nearer_sealed_pocket()
    {
        static bool Ring(long x, long z) => Math.Abs(Math.Sqrt(x * x + z * z) - 5) < 0.8;
        // Start in the open at cell (8, 0): diveable water inside the ring is nearer (about 5 cells) than outside (6 cells).
        var r = ReefReach.Nearest(new Vector2(17f, 1f), (x, z) => !Ring(x, z), (x, z) => !Ring(x, z) && (x * x + z * z < 16 || x >= 14));
        Assert.NotNull(r);
        Assert.True(r.Value.X >= 28f);
    }

    [Fact]
    public void Rock_start_finds_water_nearby()
    {
        // Cell (0, 0) is rock, everything else open water.
        var from = new Vector2(1f, 1f);
        var r = ReefReach.Nearest(from, (x, z) => x != 0 || z != 0, (x, z) => x != 0 || z != 0);
        Assert.NotNull(r);
        Assert.NotEqual(from, r.Value);
        Assert.True(Vector2.Distance(from, r.Value) <= 2.01f);
    }
}
