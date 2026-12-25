using System;
using System.Linq;
using System.Collections.Concurrent;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;

namespace InkDeep.Core.Tests;

/// <summary>Levels for the sim tests, picked by what their plan holds (plans are cheap; levels are generated once).</summary>
static class TestLevels
{
    public static readonly SeedCode Seed = SeedCode.Parse("KELP7Q2Z");
    static readonly ConcurrentDictionary<LevelId, LevelMap> Maps = new();

    public static LevelMap Get(LevelId id) => Maps.GetOrAdd(id, i => TopDownGenerator.Generate(new RunStreams(Seed), i));

    /// <summary>The same level, a test's own: for one that changes the map (Get's is shared by classes that run at once).</summary>
    public static LevelMap Own(LevelId id) => TopDownGenerator.Generate(new RunStreams(Seed), id);

    /// <summary>A level on the general rules alone (the tutorial's, or the default template's): what the mechanics tests assume.</summary>
    public static bool General(LevelPlan p) => p.Template is null || p.Template.Id == "default";

    /// <summary>The seed's seeded reefs, from the first depth on, row by row and lane by lane (Run.DiveGraph; no havens).</summary>
    public static System.Collections.Generic.IEnumerable<LevelId> Reefs()
    {
        var graph = DiveGraph.Of(Seed);
        for (int cycle = 1; cycle <= 2; cycle++)
        for (int depth = 1; depth <= LevelPlan.Depths; depth++)
        for (int row = 1; row <= DiveGraph.RowsOf(depth); row++)
            foreach (var node in graph.Row(cycle, depth, row))
                if (node.Kind != ReefKind.Haven) yield return node.Id;
    }

    /// <summary>The first reef of the seed's whose plan matches (from the tutorial on).</summary>
    public static LevelId Find(Func<LevelPlan, bool> match)
    {
        foreach (var id in Reefs().Take(120))
            if (match(LevelPlan.For(Seed, id))) return id;
        throw new InvalidOperationException("no such reef in the seed's first 120");
    }

    /// <summary>Every reef of the seed's first 120 whose plan matches, in order.</summary>
    public static System.Collections.Generic.IEnumerable<LevelId> All(Func<LevelPlan, bool> match)
    {
        foreach (var id in Reefs().Take(120))
            if (match(LevelPlan.For(Seed, id))) yield return id;
    }

    /// <summary>A level with a shop (a template level's room cell, LevelPlan.CrossoverShop): the k-th of the seed's.</summary>
    public static LevelMap Shop(int k = 0) => Shops.GetOrAdd(k, i =>
        TopDownGenerator.Generate(new RunStreams(Seed), All(p => p.Shops > 0).Skip(i).First()));

    static readonly ConcurrentDictionary<int, LevelMap> Shops = new();

    public static LevelMap WithShop() => Shop();

    /// <summary>A level with exactly one treasure room, and the level after it.</summary>
    public static LevelMap OneTreasure() => Get(Find(p => p.Treasures == 1 && p.Relics == 0 && !p.HasBoss));

    public static LevelMap After(LevelMap map) => Get(DiveGraph.Of(Seed).ExitsOf(map.Id)[0]);
}
