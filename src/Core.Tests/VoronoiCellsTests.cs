using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen;
using Xunit;

namespace OctoShoots.Core.Tests;

public sealed class VoronoiCellsTests
{
    static float Area(Vector2[] p)
    {
        float a = 0f;
        for (int i = 0; i < p.Length; i++) a += p[i].X * p[(i + 1) % p.Length].Y - p[(i + 1) % p.Length].X * p[i].Y;
        return MathF.Abs(a) * 0.5f;
    }

    [Fact]
    public void The_cells_tile_the_outline_and_each_holds_its_seed()
    {
        var outline = Enumerable.Range(0, 14).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 14f), MathF.Sin(i * MathF.Tau / 14f))).ToArray();
        var rng = new Random(3);
        var seeds = Enumerable.Range(0, 9).Select(_ => new Vector2(rng.NextSingle() - 0.5f, rng.NextSingle() - 0.5f) * 1.2f).ToArray();
        var cells = VoronoiCells.Of(seeds, outline);
        Assert.Equal(seeds.Length, cells.Count);
        Assert.Equal(Area(outline), cells.Sum(Area), 3);
        for (int i = 0; i < seeds.Length; i++)
        {
            // Every corner of a cell is no nearer another seed than its own.
            foreach (var corner in cells[i])
                Assert.All(seeds, s => Assert.True(Vector2.Distance(corner, seeds[i]) <= Vector2.Distance(corner, s) + 1e-4f));
        }
    }
}
