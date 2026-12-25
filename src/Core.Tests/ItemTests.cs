using System;
using System.Collections.Generic;
using System.Linq;
using InkDeep.Core.Items;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

public class ItemTests
{
    static readonly Lazy<ItemCatalog> Shared = new(() =>
        ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static ItemCatalog Catalog => Shared.Value;

    [Fact]
    public void CatalogLoadsTheFullSet()
    {
        Assert.Equal(12, Catalog.Items.Count(i => i.Family == PearlFamily.Shots));
        Assert.Equal(4, Catalog.Synergies.Count);
    }

    [Fact]
    public void EveryItemDescribesItsEffects()
    {
        foreach (var item in Catalog.Items)
            Assert.NotEqual(item.Tagline, ItemCaption.Describe(item));
    }

    [Theory]
    [InlineData("""{ "items": [ { "id": "a", "name": "A", "pools": ["treasure"] }, { "id": "a", "name": "A2", "pools": ["treasure"] } ] }""", "defined twice")]
    [InlineData("""{ "items": [ { "id": "a", "name": "A", "pools": ["moon"] } ] }""", "unknown pool")]
    [InlineData("""{ "items": [ { "id": "a", "name": "A", "pools": ["treasure"] } ], "synergies": [ { "id": "s", "requires": ["a", "ghost"] } ] }""", "unknown item 'ghost'")]
    [InlineData("""{ "items": [ { "id": "a", "name": "A", "pools": ["treasure"] } ] }""", "has no look")]
    public void ValidationReportsBrokenData(string json, string expected)
    {
        var e = Assert.Throws<InvalidOperationException>(() => ItemCatalog.FromJson(json));
        Assert.Contains(expected, e.Message);
    }

    [Fact]
    public void ShotModifiersCompose()
    {
        var loadout = Loadout.Build(Catalog, new[] { "triple_tentacle", "double_helix", "swordfish_bill" }, new Tuning());
        Assert.Equal(4, loadout.Shot.Multishot);
        Assert.True(loadout.Shot.Wave && loadout.Shot.Pierce);
    }

    [Fact]
    public void SynergyNeedsBothItems()
    {
        var tuning = new Tuning();
        Assert.DoesNotContain("cathedral", Loadout.Build(Catalog, new[] { "mitosis" }, tuning).Synergies);
        Assert.Contains("cathedral", Loadout.Build(Catalog, new[] { "mitosis", "mirror_scale" }, tuning).Synergies);
    }

    [Fact]
    public void LastActivePickedIsHeld()
    {
        var loadout = Loadout.Build(Catalog, new[] { "bubble_shield", "mitosis", "prism_pearl" }, new Tuning());
        Assert.Equal("prism_pearl", loadout.Active?.Id);
    }

}
