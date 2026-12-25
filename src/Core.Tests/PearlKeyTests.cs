using System;
using System.IO;
using System.Linq;
using InkDeep.Core.Items;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>A pearl looks like what it does (PearlKey).</summary>
public class PearlKeyTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    [Fact]
    public void EveryPearlHasAnIconOfItsOwn()
    {
        var icons = Catalog.Value.Items.Where(i => i.Id != "prism_pearl").Select(i => i.Pearl!.Icon).ToList();
        Assert.Equal(icons.Count, icons.Distinct().Count());
    }

    [Fact]
    public void EveryPearlHasTwoOrThreeColoursFromTheKey()
    {
        foreach (var item in Catalog.Value.Items)
        {
            Assert.InRange(item.Pearl!.Colors.Count, 2, 3);
            Assert.True(item.Pearl.Colors.All(c => c.Length == 7 && c[0] == '#'), item.Id);
        }
    }
}
