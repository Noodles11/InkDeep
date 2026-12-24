using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;
using ReefPlaces = InkDeep.Core.Gen.TopDown.ReefPlaces;

namespace InkDeep.Core.Tests;

public class OpenSeaTests
{
    static readonly OpenSea Sea = new(0xC0FFEEUL, Biome.SunlitReef);

    [Fact]
    public void No_chunk_api_left()
    {
        var gone = new[] { "Build", "ChunkAt", "Neighbours", "Linked", "SocketsOf", "UnsealAround" };
        var left = typeof(OpenSea).GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static).Select(m => m.Name).Intersect(gone).ToList();
        Assert.Empty(left);
    }

    /// <summary>The tiles (their corners in the sea) lying whole in the 110 m window with its corner at origin.</summary>
    static List<(Vector2 Min, Vector2 Max)> TilesIn(Vector2 origin)
    {
        var tiles = new List<(Vector2, Vector2)>();
        for (float z = MathF.Ceiling(origin.Y / ReefField.Tile) * ReefField.Tile; z + ReefField.Tile <= origin.Y + 110f; z += ReefField.Tile)
        for (float x = MathF.Ceiling(origin.X / ReefField.Tile) * ReefField.Tile; x + ReefField.Tile <= origin.X + 110f; x += ReefField.Tile)
            tiles.Add((new Vector2(x, z), new Vector2(x + ReefField.Tile, z + ReefField.Tile)));
        return tiles;
    }

    [Fact]
    public void Fill_HasNoLairHole()
    {
        var sea = new OpenSea(3, Biome.SunlitReef);
        var a = sea.Arena!;
        var map = new LevelMap();
        sea.Fill(map, new Vector2(MathF.Floor(a.At.X), MathF.Floor(a.At.Y)) - new Vector2(55f));
        Assert.Empty(map.Holes);
        Assert.True(map.Shaft.Center.X < -50f);
    }

    [Fact]
    public void Start_And_Landing_NeverInArena()
    {
        var sea = new OpenSea(0xC0FFEEUL, Biome.SunlitReef, 77UL, 2);
        long reef = (long)sea.ReefSeed;
        var here = ReefPlaces.ArenaOf(reef, sea.Slice, sea.Cutoff);
        var below = ReefPlaces.ArenaOf(reef, sea.Slice + 1, sea.Cutoff);
        float keep = here.Radius + ReefPlaces.RingWidth;
        foreach (var c in new[] { here.At, below.At })
            for (float dz = -40f; dz <= 40f; dz += 10f)
            for (float dx = -40f; dx <= 40f; dx += 10f)
            {
                if (dx * dx + dz * dz > 40f * 40f) continue;
                var p = c + new Vector2(dx, dz);
                Assert.True(Vector2.Distance(sea.Start(p), here.At) > keep, $"{p} starts at {sea.Start(p)}, in the arena");
                Assert.True(Vector2.Distance(sea.Landing(p), below.At) > keep, $"{p} lands at {sea.Landing(p)}, in the arena below");
            }
    }

    [Fact]
    public void She_keeps_her_place_in_the_sea_as_its_window_moves_on()
    {
        var map = new LevelMap { Templated = true };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false });
        w.Player.Position = w.Player.PrevPosition = new Vector2(70f, 60f);
        var inSea = w.Player.Position + origin;
        float under = map.HeightAt(w.Player.Position);
        var by = new Vector2(OpenSea.Cell, 0f);
        origin += by;
        Sea.Fill(map, origin);
        w.ShiftWindow(by);
        Assert.Equal(inSea, w.Player.Position + origin);
        Assert.Equal(under, map.HeightAt(w.Player.Position), 3);
        for (int i = 0; i < 30; i++) w.Step(default);
        Assert.False(w.Defeated);
    }

    [Fact]
    public void Only_the_arrival_clam_holds_a_pearl_even_when_traps_stream_in_first()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Templated = true, Seed = 7 };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()), new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false });
        for (int i = 0; i < 6; i++)
        {
            var at = new Vector2(40f + 6f * i, 50f);
            w.AddSeaPlace(PoiKind.TreasureCave, at, at + origin);
        }
        var route = new SeaRoute(SeaRouteKind.GuardedPearl, new Vector2(63f, 60f) + origin, -1f);
        w.AddSeaRoute(route, origin);
        w.AddSeaRoute(route, origin);
        Assert.Equal(2, w.Clams.Count);
        var clam = Assert.Single(w.Clams, c => c.Guarded);
        var trap = Assert.Single(w.Clams, c => !c.Guarded);
        Assert.True(Vector2.Distance(clam.Position, trap.Position) >= PlaceRules.SameKindApart);
        Assert.Same(clam.Pearl, Assert.Single(w.Pearls));
        Assert.All(w.Clams.Where(c => !c.Guarded), c =>
        {
            Assert.True(c.Murk);
            Assert.Null(c.Pearl);
        });
    }

    [Fact]
    public void A_place_comes_into_the_sim_whole_and_keeps_its_place_in_the_sea_as_the_window_moves()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Templated = true, Seed = 7 };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()), new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false });
        var at = new Vector2(60f, 50f);
        foreach (var kind in new[] { PoiKind.TreasureCave, PoiKind.ShellCache, PoiKind.Shop, PoiKind.CrabDeal, PoiKind.Relic })
            w.AddSeaPlace(kind, at, at + origin);
        Assert.Equal(-1, w.AddSeaPlace(PoiKind.Shop, at + Vector2.UnitX, at + origin + Vector2.UnitX));
        Assert.Equal(-1, w.AddSeaPlace(PoiKind.Shrine, at, at + origin));
        Assert.Equal(-1, w.AddSeaPlace(PoiKind.CrabDeal, at, at + origin));
        Assert.Equal(7, map.Pois.Count);
        Assert.Equal(7, w.Visited.Length);
        Assert.Single(w.Clams);
        Assert.NotEmpty(w.Shells);
        Assert.Contains(w.Stands, s => s.Kind == StandKind.LightBombs);
        Assert.Contains(w.Stands, s => s.Kind == StandKind.Deal);
        Assert.NotNull(w.CrabAt);
        Assert.True(w.Relics.Count + w.Pearls.Count >= 1);
        // Moved on a cell: every one of them where it was in the sea.
        var before = map.Pois.Select(p => p.Position + origin).Concat(w.Clams.Select(c => c.Position + origin)).Concat(w.Stands.Select(s => s.Position + origin)).Concat(w.Shells.Select(s => s.Position + origin)).ToList();
        var by = new Vector2(OpenSea.Cell, -OpenSea.Cell);
        origin += by;
        Sea.Fill(map, origin);
        w.ShiftWindow(by);
        var after = map.Pois.Select(p => p.Position + origin).Concat(w.Clams.Select(c => c.Position + origin)).Concat(w.Stands.Select(s => s.Position + origin)).Concat(w.Shells.Select(s => s.Position + origin)).ToList();
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Zip(after), pair => Assert.True(Vector2.Distance(pair.First, pair.Second) < 1e-3f, $"{pair.First} moved to {pair.Second}"));
    }

    [Fact]
    public void A_tiles_fish_come_with_it_and_go_once_the_window_leaves_them()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Templated = true, Seed = 7 };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()), new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false });
        foreach (var c in TilesIn(origin))
            w.AddSeaLife(c.Min - origin, c.Max - origin, c.Min, null);
        Assert.NotEmpty(w.ReefFish);
        // Far on: every fish still in the window keeps its host, and none lies beyond it.
        var by = new Vector2(3 * OpenSea.Cell, 0f);
        origin += by;
        Sea.Fill(map, origin);
        w.ShiftWindow(by);
        Assert.All(w.ReefFish, f =>
        {
            // (0.402.0) The sea grows no anemones: its clownfish swim free.
            if (f.Kind == ReefFishKind.Clownfish) Assert.Equal(-1, f.Host);
            if (f.Kind == ReefFishKind.Chromis) Assert.Contains(f, w.Schools[f.Host].Fish);
        });
        Assert.Empty(w.Anemones);
        Assert.Contains(w.ReefFish, f => f.Kind == ReefFishKind.Clownfish);
        Assert.All(w.Fish, f => Assert.InRange(f.Position.X, 0f, map.Size));
    }

    [Fact]
    // (0.288.0) A level's one spring is its arrival route's: the tiles bring none, and a second never comes near it.
    public void A_level_has_one_spring_from_its_route_and_the_tiles_bring_none()
    {
        var map = new LevelMap { Seed = 11UL, Templated = true, Shaft = new Shaft(new Vector2(-100f), Vector2.UnitX, 1f, 1f) };
        Array.Fill(map.Heights, -2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(85f) });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(90f) });
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { OpenSea = true });
        var tile = new Vector2(ReefField.Tile);
        world.AddSeaLife(Vector2.Zero, tile, Vector2.Zero, null);
        Assert.Empty(world.Springs);
        var route = new SeaRoute(SeaRouteKind.Spring, new Vector2(40f), -2f);
        world.AddSeaRoute(route, Vector2.Zero);
        var spring = Assert.Single(world.Springs);
        world.AddSeaRoute(route with { At = route.At + Vector2.UnitX * 14f }, Vector2.Zero);
        Assert.Same(spring, Assert.Single(world.Springs));

        var by = Vector2.UnitX * ReefField.Tile;
        world.ShiftWindow(by);
        world.AddSeaLife(Vector2.Zero, tile, by, null);
        Assert.Same(spring, Assert.Single(world.Springs));
    }

    [Fact]
    public void Its_murklings_and_specks_keep_to_the_window_and_gathered_specks_never_come_back()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Templated = true, Seed = 7, Menace = 0.5f };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()), new PlaneOptions { OpenSea = true, Corruption = false, Adventure = true, Specks = true, Tidy = true });
        var inWindow = TilesIn(origin);
        foreach (var c in inWindow) w.AddSeaLife(c.Min - origin, c.Max - origin, c.Min, null);
        Assert.NotEmpty(w.Murklings);
        Assert.NotEmpty(w.Specks);
        // One gathered.
        var gathered = w.Specks.MaxBy(s => -s.Position.X)!;
        w.Lights.Remove(gathered.Light);
        w.Specks.Remove(gathered);
        var homes = w.Specks.ToDictionary(s => s, s => s.Home);
        int lights = w.Lights.All.Count;
        // Far on and back: what lay beyond the window is gone (its specks' lights with them); the specks wait there and come
        // back (0.427.0), and their tile brings no others.
        var by = new Vector2(3 * OpenSea.Cell, 0f);
        Sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        Assert.All(w.Murklings, m => Assert.InRange(m.Position.X, 0f, map.Size));
        Assert.All(w.Specks, s => Assert.InRange(s.Position.X, 0f, map.Size));
        Assert.All(w.Specks, s => Assert.Equal(homes[s] - by, s.Home));
        Assert.True(w.Lights.All.Count < lights);
        Assert.True(w.Specks.Count < homes.Count);
        Sea.Fill(map, origin);
        w.ShiftWindow(-by);
        foreach (var c in inWindow) w.AddSeaLife(c.Min - origin, c.Max - origin, c.Min, null);
        Assert.Equal(homes.Count, w.Specks.Count);
        Assert.All(w.Specks, s => Assert.True(Vector2.Distance(homes[s], s.Home) < 0.01f));
        Assert.Equal(lights, w.Lights.All.Count);
    }

    [Fact]
    public void Its_light_features_leave_with_their_tile_and_come_back_as_she_left_them()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var map = new LevelMap { Templated = true, Seed = 7 };
        var origin = new Vector2(-54f, -54f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(55f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()),
            new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false, Tidy = true, Optics = true, Flora = true, Pockets = true, Fauna = true });
        var inWindow = TilesIn(origin);
        foreach (var c in inWindow) w.AddSeaLife(c.Min - origin, c.Max - origin, c.Min, null);
        Assert.NotEmpty(w.Flora);
        Assert.NotEmpty(w.ChargeStones);
        var stone = w.ChargeStones.MinBy(c => c.Position.X)!;
        var stoneInSea = stone.Position + origin;
        int stones = w.ChargeStones.Count, lights = w.Lights.All.Count;
        // Far on: the tiles out of the window altogether take theirs with them, lights and all.
        var by = new Vector2(3 * OpenSea.Cell, 0f);
        Sea.Fill(map, origin + by);
        w.ShiftWindow(by);
        Assert.DoesNotContain(stone, w.ChargeStones);
        Assert.DoesNotContain(stone.Light, w.Lights.All);
        Assert.True(w.Lights.All.Count < lights);
        // And back: the same ones, where they were in the sea, no more of them.
        Sea.Fill(map, origin);
        w.ShiftWindow(-by);
        foreach (var c in inWindow) w.AddSeaLife(c.Min - origin, c.Max - origin, c.Min, null);
        Assert.Contains(stone, w.ChargeStones);
        Assert.Contains(stone.Light, w.Lights.All);
        Assert.Equal(stoneInSea, stone.Position + origin);
        Assert.Equal(stones, w.ChargeStones.Count);
    }

    [Fact]
    public void Fill_matches_tile_density()
    {
        var sea = new OpenSea(0xC0FFEEUL, Biome.SunlitReef, 77UL, 2);
        const int tx = 1, tz = 1, Cells = ReefField.TileCells;
        var tile = ReefMesher.Build(tx, tz, sea.Slice, (long)sea.ReefSeed, sea.Cutoff, sea.Places.Nudges(tx * Cells, tz * Cells, 1));
        var origin = new Vector2(40f, 40f);
        var map = new LevelMap();
        var whole = new LevelMap();
        sea.Fill(map, origin, tile);
        sea.Fill(whole, origin);
        int n = map.Samples, rock = 0, water = 0;
        for (int y = 48; y < 96; y++)
        for (int x = 48; x < 96; x++)
        {
            int k = (y - 40) * n + x - 40;
            float d = ReefMesher.Interpolate(tile.Density, new Vector3((x - 48) / 2f, 0f, (y - 48) / 2f));
            Assert.True(map.Heights[k] > 0f == d >= 0f, $"({x}, {y}): height {map.Heights[k]}, density {d}");
            Assert.Equal(map.Heights[k], whole.Heights[k]);
            if (d >= 0f) rock++; else water++;
        }
        Assert.True(rock > 0 && water > 0, $"{rock} rock, {water} water");
    }

    /// <summary>The dive's precondition (CanDive): where it is allowed, its landing lies within DiveReach of her, so the sweep's drift is short.</summary>
    [Fact]
    public void Landing_within_12m_when_below_is_open()
    {
        var sea = new OpenSea(0xC0FFEEUL, Biome.SunlitReef, 77UL, 2);
        var rng = new Rng(7);
        int open = 0;
        for (int i = 0; i < 400; i++)
        {
            var p = new Vector2(rng.Range(-300f, 300f), rng.Range(-300f, 300f));
            if (!sea.CanDive(p)) continue;
            open++;
            Assert.True(Vector2.Distance(sea.Landing(p), p) <= OpenSea.DiveReach, $"{p} lands at {sea.Landing(p)}");
            Assert.Equal(sea.DiveLanding(p), sea.Landing(p));
        }
        Assert.True(open > 40, $"only {open} of 400 diveable");
    }

    [Fact]
    public void Landing_is_reachable_water() => Settles_in_reachable_water(sea => sea.Landing, 3);

    [Fact]
    public void Start_is_reachable_water() => Settles_in_reachable_water(sea => sea.Start, 2);

    /// <summary>For 50 hashed points, the spot lies in water the window's map (at its slice) shows as water, and in ReefReach of itself.</summary>
    static void Settles_in_reachable_water(Func<OpenSea, Func<Vector2, Vector2>> settle, int slice)
    {
        var sea = new OpenSea(0xC0FFEEUL, Biome.SunlitReef, 77UL, 2);
        var there = new OpenSea(0xBE10UL, Biome.SunlitReef, 77UL, slice);
        double cutoff = sea.Cutoff;
        long reef = (long)sea.ReefSeed;
        float Raw(long i, long k, int s) => (float)(ReefField.Density(i, k, s * ReefField.Steps, reef) - cutoff);
        bool Water(long i, long k) => Raw(i, k, slice) < 0f;
        bool Diveable(long i, long k) => Water(i, k) && Raw(i, k, slice + 1) < -0.05f && Water(i + 1, k) && Water(i - 1, k)
            && Water(i, k + 1) && Water(i, k - 1) && Water(i + 1, k + 1);
        var rng = new Rng(99);
        for (int i = 0; i < 50; i++)
        {
            var from = new Vector2(rng.Range(-300f, 300f), rng.Range(-300f, 300f));
            var at = settle(sea)(from);
            long x = (long)Math.Floor(at.X / ReefField.Cell), z = (long)Math.Floor(at.Y / ReefField.Cell);
            Assert.True(Water(x, z), $"{from} settles at {at}, not water");
            Assert.Equal(at, ReefReach.Nearest(at, Water, Diveable));
            var map = new LevelMap(8);
            var origin = new Vector2(MathF.Floor(at.X) - 4f, MathF.Floor(at.Y) - 4f);
            there.Fill(map, origin);
            float height = map.Heights[(int)(at.Y - origin.Y) * map.Samples + (int)(at.X - origin.X)];
            Assert.True(height < 0f, $"{from} settles at {at}, height {height}");
        }
    }
}
