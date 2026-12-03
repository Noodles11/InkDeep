using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>The adventure's murklings (PlaneMurkRoster.cs, docs/ADVENTURE.md §4): budded from the ink, on every depth.</summary>
public class MurkRosterTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static readonly PlaneOptions Game = new() { Adventure = true, Shots = false };

    static PlaneWorld World(int depth)
    {
        var plan = TestLevels.Find(p => p.Id.Depth == depth && !p.HasBoss);
        return new PlaneWorld(TestLevels.Get(plan), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), Game);
    }

    [Fact]
    public void A_reef_starts_with_murklings_of_the_ink_and_no_other_creature()
    {
        var w = World(2);
        Assert.NotEmpty(w.Murklings);
        Assert.All(w.Murklings, m => Assert.Null(m.Fish));
        Assert.Empty(w.Inkwardens);
        Assert.Empty(w.Blightroots);
        Assert.Empty(w.Blotters);
        Assert.Empty(w.Lashjaws);
        Assert.Empty(w.Thumpsquirts);
        Assert.DoesNotContain(w.Murklings, m => m.Prime);
        // Each kept away from where she comes in.
        Assert.All(w.Murklings, m => Assert.True(Vector2.Distance(m.Position, w.Map.Start.Position) >= MurkRosterTuning.FromStart - 1.5f));
    }

    [Fact]
    public void Basics_and_throwers_bud_and_no_shoal()
    {
        // (Many reefs' worth, so each kind shows.)
        var kinds = new System.Collections.Generic.HashSet<MurkKind>();
        foreach (var id in TestLevels.All(p => !p.HasBoss).Take(10))
        {
            var w = new PlaneWorld(TestLevels.Get(id), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), Game);
            foreach (var m in w.Murklings) kinds.Add(m.Kind);
        }
        Assert.Contains(MurkKind.Basic, kinds);
        Assert.Contains(MurkKind.Thrower, kinds);
        Assert.DoesNotContain(MurkKind.Shoal, kinds);
    }

}
