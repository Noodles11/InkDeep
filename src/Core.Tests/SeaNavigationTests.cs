using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

public class SeaNavigationTests
{
    [Fact]
    public void A_pin_uses_charted_water_around_a_thin_wall()
    {
        var chart = new SeaChart();
        var from = new Vector2(1f, 1f);
        var target = new Vector2(9f, 1f);
        static bool Clear(Vector2 at) => MathF.Abs(at.X - 4f) > 0.3f || MathF.Abs(at.Y) >= 5f;
        chart.Observe(from, Clear, radius: 15f);
        var route = chart.Route(from, target);
        Assert.True(route.ReachesDestination);
        Assert.True(route.Distance > Vector2.Distance(from, target));
        Assert.Contains(route.Points, at => MathF.Abs(at.Y) >= 5f);
        for (int i = 1; i < route.Points.Count; i++) Assert.True(Clear(Vector2.Lerp(route.Points[i - 1], route.Points[i], 0.5f)));
        var uncharted = chart.Route(from, new Vector2(50f, 1f));
        Assert.False(uncharted.ReachesDestination);
        Assert.All(uncharted.Points, at => Assert.True(chart.Soundings.ContainsKey(ChartCell.Of(at))));
    }

    [Fact]
    public void Chart_knowledge_and_pins_round_trip_after_a_window_shift()
    {
        var chart = new SeaChart();
        var firstWindow = new Vector2(-72f, -54f);
        var player = new Vector2(55f, 55f) + firstWindow;
        var spring = player + new Vector2(8f, 2f);
        chart.Observe(player, _ => true);
        chart.Follow(player);
        chart.Mark(spring, ChartPlace.Spring);
        chart.PinTo(Assert.Single(chart.Marks));
        var shifted = firstWindow + new Vector2(18f, -36f);
        var saved = JsonSerializer.Deserialize<SeaChartState>(JsonSerializer.Serialize(chart.Save(shifted)))!;
        var restored = new SeaChart();
        restored.Load(saved);
        Assert.Equal(shifted, saved.Window.Position);
        Assert.Equal(chart.Pin, restored.Pin);
        Assert.Equal(new SeaPoint(player), Assert.Single(restored.Trail));
        Assert.True(restored.Route(player, spring).ReachesDestination);
        restored.Mark(spring, ChartPlace.Spring, complete: true);
        Assert.Null(restored.Pin);
    }

    [Fact]
    public void Starter_landmarks_have_separate_reachable_routes_on_seeded_reefs()
    {
        foreach (ulong seed in new ulong[] { 3, 42, 117, 2026, 0xC0FFEE })
        foreach (int slice in new[] { 1, 2, 6, 9 })
        {
            var sea = new OpenSea(seed + 13, Biome.SunlitReef, seed, slice);
            var map = new LevelMap();
            var arrival = sea.Start(new Vector2(9f, 9f));
            var origin = new Vector2(MathF.Floor(arrival.X) - 55f, MathF.Floor(arrival.Y) - 55f);
            sea.Fill(map, origin);
            var places = sea.Places.In(origin, origin + new Vector2(map.Size));
            bool deal = PlaceRules.HasCrabDeal(seed, slice);
            var routes = SeaRoutes.Choose(map, origin, arrival - origin, sea.Seed, places, sea.Arena, deal);
            Assert.True(routes.Length == (deal ? 3 : 2), $"Seed {seed}, slice {slice} supplied {routes.Length} routes.");
            Assert.Equal(SeaRouteKind.Spring, routes[0].Kind);
            Assert.Equal(SeaRouteKind.GuardedPearl, routes[1].Kind);
            Assert.True(Vector2.Distance(routes[0].At, routes[1].At) >= 12f);
            Assert.DoesNotContain(places, p => p.Kind is PoiKind.CrabDeal or PoiKind.Shrine);
            var water = LevelValidator.Distances(map, arrival - origin, clearance: 0.65f);
            Assert.All(routes, route => Assert.InRange(LevelValidator.DistanceAt(water, route.At - origin), 9f, 92f));
        }
    }

    [Fact]
    public void Crab_deals_roll_at_half_chance_from_depth_four_with_a_depth_between_deals()
    {
        var eligible = new int[10];
        var deals = new int[10];
        for (ulong seed = 0; seed < 1000; seed++)
        {
            bool previous = false;
            for (int depth = 1; depth <= 9; depth++)
            {
                bool deal = PlaceRules.HasCrabDeal(seed, depth);
                if (depth < 4 || previous) Assert.False(deal);
                else eligible[depth]++;
                if (deal) deals[depth]++;
                previous = deal;
            }
        }
        for (int depth = 4; depth <= 9; depth++)
            Assert.InRange(deals[depth] / (float)eligible[depth], 0.43f, 0.57f);
    }

    [Fact]
    public void Guarded_clam_has_a_pearl_and_its_guard_and_spring_follow_the_window()
    {
        var catalog = ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Id = Crossover.AtDepth(2), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(40f) });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = map.Start.Position });
        var tuning = new Tuning();
        var world = new PlaneWorld(map, tuning, new PlaneRun(catalog, tuning), new PlaneOptions { OpenSea = true, Corruption = false });
        world.AddSeaRoute(new SeaRoute(SeaRouteKind.GuardedPearl, new Vector2(50f, 40f), -1f), Vector2.Zero);
        world.AddSeaRoute(new SeaRoute(SeaRouteKind.Spring, new Vector2(40f, 65f), -1f), Vector2.Zero);
        world.Step(default);
        var clam = Assert.Single(world.Clams);
        Assert.NotNull(clam.Pearl);
        Assert.False(clam.Open);
        var guard = Assert.Single(world.Murklings);
        Assert.Same(guard, clam.Guard);
        world.ShiftWindow(new Vector2(18f, 0f));
        Assert.Equal(new Vector2(32f, 40f), guard.Home);
        Assert.Equal(new Vector2(22f, 65f), Assert.Single(world.Springs).Position);
        Assert.False(clam.Open);
    }

    [Fact]
    public void Forecast_uses_the_current_forks_and_names_the_silent_reef_and_final_arena()
    {
        var seed = SeedCode.FromValue(2026);
        var branch = Biomes.Exits(seed, Crossover.AtDepth(2));
        Assert.Equal("Kelp Forest", DiveForecast.Destination(branch[0]));
        Assert.Contains("cannon", DiveForecast.Threat(branch[1]));
        Assert.Contains("no enemies", DiveForecast.Threat(Crossover.AtDepth(10)));
        Assert.Contains("tentacles", DiveForecast.Threat(Crossover.FinalReef));
        Assert.Equal("½ light pips left", DiveForecast.LightLeft(LightPips.Half));
        Assert.True(DiveForecast.LowLight(100f / 2f, 100f));
    }
}
