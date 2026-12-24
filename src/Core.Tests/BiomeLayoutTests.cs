using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

public sealed class BiomeLayoutTests
{
    [Fact]
    public void Biomes_follow_each_other_down_with_one_or_two_to_a_depth()
    {
        var catalog = BiomeCatalog.BuiltIn;
        var selections = new HashSet<string>();
        int shared = 0;
        for (ulong seed = 0; seed < 32; seed++)
        {
            var reef = FiniteReef.For(seed, catalog);
            var layout = reef.Layout;
            Assert.Equal(5, layout.OrderedIds.Distinct().Count());
            Assert.Equal(catalog.Default.Id, layout.OrderedIds[0]);
            selections.Add(string.Join(",", layout.OrderedIds));

            var spawn = reef.Start(1);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.Tau / 12;
                var habitat = layout.At(spawn + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 10f, 1f);
                Assert.Equal(catalog.Default.Id, habitat.First.Id);
                Assert.Equal(0f, habitat.SecondWeight);
            }

            // Each depth's share of its footprint (what is planned) and of its finished water (what she swims in), every depth alike.
            var (ground, water) = (new Dictionary<string, float>(), new Dictionary<string, float>());
            var main = new HashSet<string>();
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                var (here, sea) = (new Dictionary<string, int>(), new Dictionary<string, int>());
                int y = band * ReefField.Steps;
                for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
                for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
                {
                    if (!reef.Contains(x, z, y) || reef.IsBoundary(x, z, y)) continue;
                    string id = layout.DominantAt(new Vector2(x, z) * ReefField.Cell, band).Id;
                    here[id] = here.GetValueOrDefault(id) + 1;
                    if (reef.Sample(x, z, y) < 0f) sea[id] = sea.GetValueOrDefault(id) + 1;
                }
                float all = here.Values.Sum(), wet = sea.Values.Sum();
                foreach (var (id, cells) in here) ground[id] = ground.GetValueOrDefault(id) + cells / all / 10f;
                foreach (var (id, cells) in sea) water[id] = water.GetValueOrDefault(id) + cells / wet / 10f;
                // (A corner of a few cells is no second biome.)
                var shares = here.Where(h => h.Value > all * 0.01f).Select(h => (h.Key, Share: h.Value / all)).OrderByDescending(h => h.Share).ToArray();
                string which = $"seed {seed}, depth {band}: {string.Join(", ", shares)}";
                Assert.True(shares.Length <= 2 && shares[0].Share >= 0.59f, which);
                if (shares.Length == 2) { shared++; Assert.True(shares[1].Share >= 0.09f, which); }
                main.Add(shares[0].Key);
            }
            foreach (var biome in layout.Definitions)
            {
                Assert.Contains(biome.Id, main);
                Assert.InRange(ground[biome.Id], biome.MinShare - 0.005f, biome.MaxShare + 0.005f);
                // (Courts and clusters leave more rock than bays do.)
                Assert.InRange(water[biome.Id], biome.MinShare * 0.8f, biome.MaxShare * 1.2f);
            }
            CheckContacts(layout, catalog);
        }
        Assert.True(selections.Count > 12, $"only {selections.Count} different dives in 32");
        Assert.InRange(shared, 32, 32 * 5);
    }

    [Fact]
    public void Pinned_order_recreates_the_same_reef()
    {
        const ulong Seed = 0xA4115UL;
        var original = FiniteReef.For(Seed, BiomeCatalog.BuiltIn);
        var expected = original.Layout;
        var catalog = BiomeCatalog.FromJson(BiomeCatalog.BuiltIn.SnapshotFor(expected.OrderedIds));
        var replay = FiniteReef.For(Seed, catalog, expected.OrderedIds);
        Assert.Equal(expected.OrderedIds, replay.Layout.OrderedIds);

        for (int y = FiniteReef.MinSampleDepth; y <= FiniteReef.MaxSampleDepth; y += 2)
        for (int z = -45; z <= 45; z += 5)
        for (int x = -56; x <= 56; x += 5)
        {
            Assert.Equal(original.Sample(x, z, y), replay.Sample(x, z, y));
            Vector2 at = new(x * ReefField.Cell, z * ReefField.Cell);
            float band = y / (float)ReefField.Steps;
            var a = expected.At(at, band);
            var b = replay.Layout.At(at, band);
            Assert.Equal((a.First.Id, a.Second.Id, a.SecondWeight), (b.First.Id, b.Second.Id, b.SecondWeight));
        }
    }

    static void CheckContacts(BiomeLayout layout, BiomeCatalog catalog)
    {
        // Check real horizontal borders and vertical cell corners, independent of the selected path.
        // The density and shaft tests separately verify that water is enclosed and connected.
        for (int depth = FiniteReef.MinSampleDepth; depth < FiniteReef.MaxSampleDepth; depth += 2)
        for (int z = FiniteReef.MinCellZ; z < FiniteReef.MaxCellZ; z += 4)
        for (int x = FiniteReef.MinCellX; x < FiniteReef.MaxCellX; x += 4)
        {
            float band = depth / (float)ReefField.Steps;
            var at = new Vector2(x, z) * ReefField.Cell;
            string here = layout.DominantAt(at, band).Id;
            string[] neighbors =
            [
                layout.DominantAt(at + Vector2.UnitX * ReefField.Cell, band).Id,
                layout.DominantAt(at + Vector2.UnitY * ReefField.Cell, band).Id,
                layout.DominantAt(at + Vector2.One * ReefField.Cell, band + 1f / ReefField.Steps).Id,
                layout.DominantAt(at - Vector2.One * ReefField.Cell, band + 1f / ReefField.Steps).Id,
            ];
            foreach (var other in neighbors)
                if (!catalog.CanTouch(here, other)) throw new Exception($"'{here}' and '{other}' touch at {at}, band {band}.");
        }
    }
}
