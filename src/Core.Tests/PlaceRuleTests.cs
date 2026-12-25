using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;
using Xunit.Abstractions;

namespace InkDeep.Core.Tests;

/// <summary>
/// Every place of a dive where its rule wants it (stage 4 of docs/superpowers/specs/2026-12-24-ink-deep-v2-plan.md). 32
/// dives a run; INKDEEP_SEEDS=5000 for the full check. It says how often a looser rule was needed.
/// </summary>
public sealed class PlaceRuleTests
{
    readonly ITestOutputHelper _output;
    public PlaceRuleTests(ITestOutputHelper output) => _output = output;

    readonly record struct Site(string Kind, Vector2 At, float Radius, int Loose, Vector2 Way);

    static IEnumerable<Site> SitesOf(FiniteReef reef, int band)
    {
        foreach (var p in reef.Places(band))
            yield return new($"{p.Kind}", p.At, p.Kind is PoiKind.Nest or PoiKind.CrabDeal or PoiKind.Relic or PoiKind.ShellCache ? 3f : p.Radius, p.Loose,
                p.Kind == PoiKind.Secret ? reef.SecretAt(band)!.Outside : p.At);
        if (reef.Well(band) is { } well) yield return new("Spring", well.At, well.Chamber, well.Loose, well.At);
        foreach (var site in reef.BiomeLandmarks(band)) yield return new("Landmark", site.At, 3f, site.Loose, site.At);
    }

    /// <summary>(0.435.0) One of a depth's tries may leave no room for the spring: that try loses, the dive is built all the
    /// same (the two of 5000 dives that were not).</summary>
    [Theory]
    [InlineData(90_542)]
    [InlineData(94_521)]
    public void A_try_without_room_for_the_spring_only_loses(ulong seed)
    {
        var reef = FiniteReef.For(seed);
        Assert.All(Enumerable.Range(1, Crossover.FinalDepth - 1), band => Assert.NotNull(reef.Well(band)));
    }

    [Fact]
    public void Every_place_stands_by_its_rule_apart_from_the_others_and_within_her_reach()
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("INKDEEP_SEEDS"), out int asked) ? asked : 32;
        ulong from = ulong.TryParse(Environment.GetEnvironmentVariable("INKDEEP_SEEDS_FROM"), out ulong first) ? first : 90_000;
        var wrong = new ConcurrentBag<string>();
        var loose = new ConcurrentDictionary<(string Kind, int Loose), int>();
        var where = new ConcurrentDictionary<string, int>();
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 3 / 4) }, i =>
        {
            ulong seed = from + (ulong)i;
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                var sites = SitesOf(reef, band).ToList();
                void Wrong(string what) => wrong.Add($"seed {seed} depth {band}: {what}");
                foreach (string kind in new[] { "Shop", "TreasureCave", "ShellCache", "Relic", "Secret", "Spring" }
                    .Concat(band >= FiniteReef.NestFrom ? new[] { "Nest" } : []).Concat(PlaceRules.HasCrabDeal(seed, band) ? new[] { "CrabDeal" } : []))
                    if (sites.Count(s => s.Kind == kind) != 1) Wrong($"{sites.Count(s => s.Kind == kind)} of {kind}");
                for (int a = 0; a < sites.Count; a++)
                for (int b = a + 1; b < sites.Count; b++)
                    if (Vector2.Distance(sites[a].At, sites[b].At) is var gap && gap < sites[a].Radius + sites[b].Radius)
                        Wrong($"{sites[a].Kind} {gap:0.0} m from {sites[b].Kind}");
                foreach (var landing in band == 1 ? new[] { reef.Start(1) } : reef.DiveSites(band - 1))
                {
                    var reached = Reached(reef, band, landing);
                    foreach (var site in sites)
                        if (!Near(site.Way).Any(reached.Contains)) Wrong($"{site.Kind} at {site.At} not reached from {landing}");
                    foreach (var shaft in reef.DiveSites(band))
                        if (!Near(shaft).Any(reached.Contains)) Wrong($"the way down at {shaft} not reached from {landing}");
                }
                foreach (var site in sites)
                {
                    loose.AddOrUpdate((site.Kind, site.Loose), 1, (_, n) => n + 1);
                    if (site.Loose > 0) where.AddOrUpdate($"{site.Kind} {site.Loose} {reef.BiomeBlendAt(site.At, band).Dominant.Id}", 1, (_, n) => n + 1);
                }
            }
            if (reef.Layout.Definitions.Count(d => d.Landmarks.Count > 0) is var want
                && Enumerable.Range(1, 10).Sum(b => reef.BiomeLandmarks(b).Count) is var got && got != want) wrong.Add($"seed {seed}: {got} landmarks of {want}");
        });
        foreach (var kind in loose.Keys.Select(k => k.Kind).Distinct().Order())
        {
            float all = Enumerable.Range(0, 3).Sum(l => loose.GetValueOrDefault((kind, l)));
            _output.WriteLine($" = {kind}: {all} by its rule {loose.GetValueOrDefault((kind, 0)) / all:P1}, looser {loose.GetValueOrDefault((kind, 1)) / all:P1}, anywhere {loose.GetValueOrDefault((kind, 2)) / all:P1}");
        }
        foreach (var (what, n) in where.OrderByDescending(w => w.Value).Take(24)) _output.WriteLine($" - {what}: {n}");
        Assert.True(wrong.IsEmpty, $"{wrong.Count} wrong:\n" + string.Join("\n", wrong.Order().Take(20)));
        foreach (var kind in loose.Keys.Select(k => k.Kind).Distinct())
        {
            float all = Enumerable.Range(0, 3).Sum(l => loose.GetValueOrDefault((kind, l)));
            Assert.True(loose.GetValueOrDefault((kind, 0)) >= all * 0.95f, $"{kind} by its rule {loose.GetValueOrDefault((kind, 0))} times of {all}");
        }
    }

    /// <summary>(0.434.0) The whole mouth of a funnel is open water, and nothing else stands in it.</summary>
    [Fact]
    public void Every_way_down_has_a_wide_mouth_to_itself()
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("INKDEEP_SEEDS"), out int asked) ? asked : 24;
        var wrong = new ConcurrentBag<string>();
        var gaps = new ConcurrentBag<(float Gap, string What)>();
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 3 / 4) }, i =>
        {
            ulong seed = 90_000 + (ulong)i;
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.FinalDepth; band++)
            foreach (var shaft in reef.DiveSites(band))
            {
                var rock = reef.Contour(band);
                int water = 0;
                const int points = 200;
                for (int k = 0; k < points; k++)
                    if (rock.At(shaft + (OpenSea.ShaftUseRadius - 0.5f) * MathF.Sqrt((k + 0.5f) / points) * new Vector2(MathF.Cos(k * 2.39996f), MathF.Sin(k * 2.39996f)), opened: false) < 0f) water++;
                if (water < points * 0.93f) wrong.Add($"seed {seed} depth {band}: {water * 100 / points}% water in the mouth at {shaft}");
                foreach (var site in SitesOf(reef, band)) gaps.Add((Vector2.Distance(site.At, shaft) - OpenSea.ShaftUseRadius, $"{site.Kind} {seed} {band}"));
            }
        });
        foreach (var kind in gaps.GroupBy(g => g.What.Split(' ')[0]).OrderBy(g => g.Key)) _output.WriteLine($" = {kind.Key}: {kind.Min().Gap:0.0} m from a mouth, {kind.Min().What}");
        foreach (var (gap, what) in gaps) if (gap < 6f) wrong.Add($"{what}: {gap:0.0} m from a mouth");
        Assert.True(wrong.IsEmpty, $"{wrong.Count} wrong:\n" + string.Join("\n", wrong.Order().Take(20)));
    }

    /// <summary>(0.435.0) Where few rocks can take a secret chamber, the light spring's tunnel does not go through the last of them.</summary>
    [Theory]
    [InlineData(90_951)]
    [InlineData(91_491)]
    [InlineData(92_217)]
    public void The_spring_leaves_a_rock_for_the_secret_chamber(ulong seed)
    {
        var reef = FiniteReef.For(seed);
        Assert.All(Enumerable.Range(1, Crossover.FinalDepth - 1), band => Assert.Single(reef.Places(band), p => p.Kind == PoiKind.Secret));
    }

    /// <summary>(0.435.0) A place set as a last resort keeps off the funnels too (a crab's bay and a shop's alcove did not).</summary>
    [Theory]
    [InlineData(93_173)]
    [InlineData(90_813)]
    public void A_place_of_last_resort_keeps_off_the_mouths(ulong seed)
    {
        var reef = FiniteReef.For(seed);
        for (int band = 1; band < Crossover.FinalDepth; band++)
        foreach (var shaft in reef.DiveSites(band))
        foreach (var site in SitesOf(reef, band))
            Assert.True(Vector2.Distance(site.At, shaft) - OpenSea.ShaftUseRadius >= 6f, $"{site.Kind} {seed} {band}: {Vector2.Distance(site.At, shaft) - OpenSea.ShaftUseRadius:0.0} m from a mouth");
    }

    static IEnumerable<(int, int)> Near(Vector2 at)
    {
        int x = (int)MathF.Round(at.X / ReefField.Cell), z = (int)MathF.Round(at.Y / ReefField.Cell);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++) yield return (x + dx, z + dz);
    }

    static HashSet<(int, int)> Reached(FiniteReef reef, int band, Vector2 from)
    {
        var start = ((int)MathF.Round(from.X / ReefField.Cell), (int)MathF.Round(from.Y / ReefField.Cell));
        var reached = new HashSet<(int, int)> { start };
        var queue = new Queue<(int X, int Z)>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var c))
            foreach (var n in new[] { (c.X + 1, c.Z), (c.X - 1, c.Z), (c.X, c.Z + 1), (c.X, c.Z - 1) })
                if (reef.Sample(n.Item1, n.Item2, band * ReefField.Steps) < 0f && reached.Add(n)) queue.Enqueue(n);
        return reached;
    }
}
