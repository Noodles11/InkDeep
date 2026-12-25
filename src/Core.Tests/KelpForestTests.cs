using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

public sealed class KelpForestTests
{
    /// <summary>A dive with a Kelp Forest on Depths 2 and 3.</summary>
    const ulong Seed = 1;
    static readonly FiniteReef Reef = FiniteReef.For(Seed);

    static List<KelpStrand> All()
    {
        var all = new List<KelpStrand>();
        for (int tz = -2; tz <= 1; tz++)
        for (int tx = -3; tx <= 2; tx++)
            all.AddRange(KelpForest.Grow(Reef, tx, tz, Seed));
        return all;
    }

    static readonly Lazy<List<KelpStrand>> Strands = new(All);

    [Fact]
    public void Strands_stand_only_in_the_kelp_forest_from_rock_up_through_open_water()
    {
        var strands = Strands.Value;
        Assert.NotEmpty(strands);
        foreach (var s in strands.Take(400))
        {
            int level = Enumerable.Range(1, Crossover.FinalDepth).First(l => Reef.BiomeAt(s.Root, l) == Biome.KelpForest
                && !KelpForest.Rock(Reef, s.Root, l * ReefField.Band));
            float plane = level * ReefField.Band;
            // It rises past the forest's plane (to the canopy or the rock over it) and is rooted under it.
            Assert.InRange(s.Top, plane - KelpForest.Canopy, plane);
            Assert.True(s.Bottom > plane, $"{s} is rooted under its plane.");
            Assert.True(s.Bottom - s.Top <= KelpForest.Longest + 0.01f);
            // It never reaches the plane of the first level under the forest.
            int last = level;
            while (last < Crossover.FinalDepth && Reef.BiomeAt(s.Root, last + 1) == Biome.KelpForest) last++;
            Assert.True(s.Bottom < (last + 1) * ReefField.Band, $"{s} stays out of the level under the forest.");
            Assert.False(KelpForest.Rock(Reef, s.Root, s.Top + 0.05f), $"{s}: its tip is in open water.");
            Assert.False(KelpForest.Rock(Reef, s.Root, (s.Top + s.Bottom) / 2f), $"{s}: its middle is in open water.");
            // (A ledge there may be a thin one.)
            bool rooted = new[] { 0.1f, 0.2f, 0.3f }.Any(under => KelpForest.Rock(Reef, s.Root, s.Bottom + under));
            Assert.True(rooted || s.Bottom - s.Top >= KelpForest.Longest - 0.01f || s.Bottom > (last + 1) * ReefField.Band - 0.1f,
                $"{s} reaches rock, its longest or the level under the forest.");
        }
    }

    [Fact]
    public void The_forest_grows_in_groves_with_clearings_between_them()
    {
        int forest = 0, grove = 0;
        uint seed = (uint)(Seed ^ 0x6B31F00Du);
        for (float x = -140f; x < 140f; x += 3f)
        for (float z = -110f; z < 110f; z += 3f)
        {
            var at = new Vector2(x, z);
            if (KelpForest.Column(Reef, at) is null) continue;
            forest++;
            if (KelpForest.InGrove(at, seed, 0.5f)) grove++;
        }
        Assert.True(forest > 50, $"The forest has open water ({forest}).");
        Assert.InRange(grove / (float)forest, 0.2f, 0.8f);
    }

    [Fact]
    public void A_tile_grows_the_same_strands_every_time()
    {
        var a = KelpForest.Grow(Reef, 0, 0, Seed);
        var b = KelpForest.Grow(Reef, 0, 0, Seed);
        Assert.Equal(a, b);
        Assert.Equal(a.Count, a.Select(s => s.Id).Distinct().Count());
    }
}
