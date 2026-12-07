using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public sealed class BiomeLayoutTests
{
    [Fact]
    public void Seeded_regions_have_valid_contacts_and_reachable_sizes()
    {
        var catalog = BiomeCatalog.BuiltIn;
        var selections = new HashSet<string>();
        bool branches = false;
        for (ulong seed = 0; seed < 32; seed++)
        {
            var reef = FiniteReef.For(seed, catalog);
            var layout = Assert.IsType<BiomeLayout>(reef.Layout);
            Assert.Equal(5, layout.OrderedIds.Distinct().Count());
            selections.Add(string.Join(",", layout.OrderedIds.Order()));
            branches |= layout.OrderedIds[0] != catalog.Default.Id;

            var spawn = reef.Start(1);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.Tau / 12;
                var at = spawn + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 10f;
                var habitat = layout.At(at, 1f);
                Assert.Equal(catalog.Default.Id, habitat.First.Id);
                Assert.Equal(0f, habitat.SecondWeight);
            }

            var areas = new Dictionary<string, int>();
            var core = new Dictionary<string, int>();
            int total = 0;
            for (int band = 1; band < Crossover.FinalDepth; band++)
            for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
            for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
            {
                if (reef.Sample(x, z, band * ReefField.Steps) >= 0f) continue;
                var blend = layout.At(new Vector2(x, z) * ReefField.Cell, band);
                string id = blend.Dominant.Id;
                areas[id] = areas.GetValueOrDefault(id) + 1;
                if (blend.First.Id == blend.Second.Id) core[id] = core.GetValueOrDefault(id) + 1;
                total++;
                if (!catalog.CanTouch(blend.First.Id, blend.Second.Id))
                    throw new Exception($"Seed {seed} blends incompatible habitats '{blend.First.Id}' and '{blend.Second.Id}'.");
            }
            foreach (var biome in layout.Definitions)
            {
                Assert.InRange(areas.GetValueOrDefault(biome.Id) / (float)total, biome.MinShare, biome.MaxShare);
                Assert.True(core.GetValueOrDefault(biome.Id) >= 40, $"Seed {seed}, {biome.Id} needs a pure reachable core.");
            }
            CheckContacts(layout, catalog);
        }
        Assert.True(selections.Count > 3);
        Assert.True(branches);
    }

    [Fact]
    public void Pinned_order_recreates_the_same_field_and_leaves_existing_reefs_compatible()
    {
        const ulong Seed = 0xA4115UL;
        var original = FiniteReef.For(Seed, BiomeCatalog.BuiltIn);
        var old = FiniteReef.For(Seed);
        Assert.Null(old.Layout);
        var expected = original.Layout!;
        var catalog = BiomeCatalog.FromJson(BiomeCatalog.BuiltIn.SnapshotFor(expected.OrderedIds));
        var replay = FiniteReef.For(Seed, catalog, expected.OrderedIds);
        Assert.Equal(expected.OrderedIds, replay.Layout!.OrderedIds);

        for (int y = FiniteReef.MinSampleDepth; y <= FiniteReef.MaxSampleDepth; y += 2)
        for (int z = -45; z <= 45; z += 5)
        for (int x = -56; x <= 56; x += 5)
        {
            Assert.Equal(old.Sample(x, z, y), original.Sample(x, z, y));
            Assert.Equal(original.Sample(x, z, y), replay.Sample(x, z, y));
            Vector2 at = new(x * ReefField.Cell, z * ReefField.Cell);
            float band = y / (float)ReefField.Steps;
            var a = expected.At(at, band);
            var b = replay.Layout.At(at, band);
            Assert.Equal((a.First.Id, a.Second.Id, a.SecondWeight), (b.First.Id, b.Second.Id, b.SecondWeight));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Custom_neighbor_graph_can_make_spokes_with_no_possible_path(bool extendedArm)
    {
        var source = BiomeCatalog.BuiltIn;
        var ids = source.Definitions.Where(b => b.Id != source.Default.Id).Take(4).Select(b => b.Id).Prepend(source.Default.Id).ToArray();
        var raw = JsonNode.Parse(source.SnapshotFor(ids))!;
        foreach (var item in raw["definitions"]!.AsArray())
        {
            string id = item!["id"]!.GetValue<string>();
            string[] neighbors = id == ids[0] ? ids.Skip(1).Where(n => !extendedArm || n != ids[2]).ToArray()
                : extendedArm && id == ids[1] ? new[] { ids[0], ids[2] }
                : extendedArm && id == ids[2] ? new[] { ids[1] } : new[] { ids[0] };
            item["neighbors"] = new JsonArray(neighbors.Select(n => (JsonNode?)JsonValue.Create(n)).ToArray());
            item["minShare"] = 0.06f;
            item["maxShare"] = 0.40f;
        }
        var catalog = BiomeCatalog.FromJson(raw.ToJsonString());
        var reef = FiniteReef.For(42, catalog);
        var layout = Assert.IsType<BiomeLayout>(reef.Layout);
        Assert.Equal(catalog.Default.Id, layout.At(reef.Start(1), 1f).Dominant.Id);
        CheckContacts(layout, catalog);
        var saved = BiomeRunPlan.Capture(catalog, layout.Definitions);
        var replay = saved.Rebuild(42).Layout!;
        for (int band = 1; band < Crossover.FinalDepth; band++)
        for (int x = -90; x < 90; x += 3)
        {
            Vector2 at = new(x, -x * 0.48f);
            Assert.Equal(layout.At(at, band).SecondWeight, replay.At(at, band).SecondWeight);
            Assert.Equal(layout.At(at, band).Dominant.Id, replay.At(at, band).Dominant.Id);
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
