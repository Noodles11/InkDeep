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
}
