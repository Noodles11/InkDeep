using System;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using InkDeep.Core.Saves;
using Xunit;

namespace InkDeep.Core.Tests;

public class FiniteOpenSeaTests
{
    const ulong Seed = 0xC0FFEEUL;

    static OpenSea SeaAt(FiniteReef finite, int depth) =>
        new(Seed, Biomes.Of(Crossover.AtDepth(depth)), reef: Seed, slice: depth, finite: finite);

    [Fact]
    public void Save_round_trip_keeps_the_layout_and_legacy_saves_keep_their_coordinates()
    {
        var legacy = SaveCodec.Deserialize("""{"version":4,"run":{"seed":"LANTERN","seaArrival":{"x":14,"z":-12}}}""");
        Assert.False(legacy.Run!.FiniteReef);
        Assert.Equal(new SeaPoint(14f, -12f), legacy.Run.SeaArrival);

        var source = new SaveFile { Run = new SuspendedRun { Seed = "LANTERN", FiniteReef = true, SeaArrival = new SeaPoint(24f, -16f) } };
        var replay = SaveCodec.Deserialize(SaveCodec.Serialize(source));
        Assert.True(replay.Run!.FiniteReef);
        Assert.Equal(source.Run.SeaArrival, replay.Run.SeaArrival);
    }

    [Theory]
    [InlineData(18f, 0f)]
    [InlineData(-18f, 18f)]
    [InlineData(0f, -18f)]
    [InlineData(200f, 0f)]
    public void A_shifted_window_matches_one_filled_afresh(float bx, float bz)
    {
        var sea = SeaAt(FiniteReef.For(Seed), 3);
        var origin = sea.Start(Vector2.Zero) - new Vector2(55f);
        var by = new Vector2(bx, bz);
        var shifted = new LevelMap(LevelMap.Seeded);
        sea.Fill(shifted, origin);
        sea.Shift(shifted, origin + by, by);
        var fresh = new LevelMap(LevelMap.Seeded);
        sea.Fill(fresh, origin + by);
        Assert.Equal(fresh.Heights, shifted.Heights);
        Assert.Equal(origin + by, shifted.SeaOrigin);
    }

    [Fact]
    public void Shots_darts_debris_and_ink_move_with_the_window_instead_of_vanishing()
    {
        var sea = SeaAt(FiniteReef.For(Seed), 3);
        var origin = sea.Start(Vector2.Zero) - new Vector2(55f);
        var map = new LevelMap(LevelMap.Seeded) { Id = Crossover.AtDepth(sea.Slice), SilentApproach = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(60f), Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { Adventure = true, OpenSea = true });
        var shot = new PlaneShot { Position = new Vector2(60f, 55f), Line = new Vector2(59f, 55f), From = new Vector2(58f, 55f), FromPlayer = true, Life = 1f };
        var dart = new PlaneDart { Position = new Vector2(50f, 50f) };
        var debris = new PlaneDebris { Position = new Vector2(52f, 50f) };
        var ink = new PlaneInk { Position = new Vector2(54f, 50f), Radius = 1f, Life = 1f, MaxLife = 1f };
        world.Shots.Add(shot);
        world.Darts.Add(dart);
        world.Debris.Add(debris);
        world.Clouds.Add(ink);
        var murk = new Murkling { Position = new Vector2(56f, 50f), Haunt = new Vector2(57f, 50f) };
        world.Murklings.Add(murk);

        var by = new Vector2(18f, 0f);
        world.ShiftWindow(by);

        Assert.Contains(shot, world.Shots);
        Assert.Equal(new Vector2(42f, 55f), shot.Position);
        Assert.Equal(new Vector2(41f, 55f), shot.Line);
        Assert.Equal(new Vector2(40f, 55f), shot.From);
        Assert.Equal(new Vector2(32f, 50f), Assert.Single(world.Darts).Position);
        Assert.Equal(new Vector2(34f, 50f), Assert.Single(world.Debris).Position);
        Assert.Equal(new Vector2(36f, 50f), Assert.Single(world.Clouds).Position);
        // (A dormant one wanders round its haunt: left where it was, it swam off 18 m after each move of the window.)
        Assert.Equal(new Vector2(39f, 50f), murk.Haunt);
    }

    [Fact]
    public void The_way_to_her_follows_the_rock_of_the_moved_window()
    {
        var sea = SeaAt(FiniteReef.For(Seed), 3);
        var origin = sea.Start(Vector2.Zero) - new Vector2(55f);
        LevelMap Map()
        {
            var map = new LevelMap(LevelMap.Seeded) { Id = Crossover.AtDepth(sea.Slice), SilentApproach = true };
            map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(55f), Radius = 2f });
            map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(60f), Radius = 2f });
            return map;
        }
        var shifted = Map();
        sea.Fill(shifted, origin);
        var world = new PlaneWorld(shifted, new Tuning());
        world.NavLine(new Vector2(55f), new Vector2(56f));

        var by = new Vector2(18f, -18f);
        sea.Shift(shifted, origin + by, by);
        world.ShiftWindow(by);
        var fresh = Map();
        sea.Fill(fresh, origin + by);
        var truth = new PlaneWorld(fresh, new Tuning());

        int differ = 0, checkedLines = 0;
        for (float y = 5f; y < 105f; y += 2f)
        for (float x = 5f; x < 105f; x += 2f)
        {
            var a = new Vector2(x, y);
            checkedLines++;
            if (world.NavLine(a, a + Vector2.UnitX) != truth.NavLine(a, a + Vector2.UnitX)) differ++;
        }
        Assert.True(differ == 0, $"{differ} of {checkedLines} lines judged by the old window's rock");
    }

    [Fact]
    public void Mid_run_snapshot_uses_the_regenerated_reef()
    {
        var sea = SeaAt(FiniteReef.For(Seed), 4);
        var origin = sea.Start(Vector2.Zero) - new Vector2(24f);
        PlaneWorld World()
        {
            var map = new LevelMap(48) { Id = Crossover.AtDepth(sea.Slice), SilentApproach = true };
            map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(24f), Radius = 2f });
            map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(30f), Radius = 2f });
            sea.Fill(map, origin);
            return new PlaneWorld(map, new Tuning());
        }

        var played = World();
        var anchors = played.SaveAnchors();
        played.Player.Position += Vector2.UnitX;
        byte[] saved = played.SaveState(anchors);
        var resumed = World();
        resumed.LoadState(resumed.SaveAnchors(), saved);
        Assert.True(resumed.Map.FiniteReef);
        Assert.Equal(played.Player.Position, resumed.Player.Position);
        Assert.Equal(sea.BiomeAt(played.Player.Position + origin), resumed.Map.BiomeAt(resumed.Player.Position));
    }

    [Fact]
    public void Hostiles_can_spawn_only_in_unlit_water_beneath_a_roof()
    {
        var sea = SeaAt(FiniteReef.For(Seed), 1);
        var origin = sea.Start(Vector2.Zero) - new Vector2(64f);
        var map = new LevelMap(128) { Seed = Seed, Id = Crossover.AtDepth(sea.Slice), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(64f), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = sea.DiveSites[0] - origin, Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { Adventure = true, OpenSea = true });

        var water = from x in Enumerable.Range(1, 127)
                    from z in Enumerable.Range(1, 127)
                    let at = new Vector2(x, z)
                    where world.Clear(at, 0.65f)
                    select at;
        var sky = water.First(at => map.SkyAt(at) > 0.9f);
        Assert.False(world.DarkSpawnAt(sky));

        var covered = water.First(world.DarkSpawnAt);
        world.Lights.Add(new LightEmitter { Owner = new LightPool(1f), Position = covered, Range = 6f, Intensity = 1f });
        Assert.False(world.DarkSpawnAt(covered));
        world.PlaceStartingMurklings();
        Assert.NotEmpty(world.Murklings);
        Assert.All(world.Murklings, murk => Assert.True(world.DarkSpawnAt(murk.Position)));
    }

    [Fact]
    public void Finite_window_collision_and_streamed_tiles_use_the_same_density()
    {
        var finite = FiniteReef.For(Seed);
        var sea = SeaAt(finite, 4);
        var player = sea.Start(Vector2.Zero);
        int x = (int)MathF.Floor(player.X / ReefField.Tile), z = (int)MathF.Floor(player.Y / ReefField.Tile);
        const int Cells = ReefField.TileCells;
        var origin = new Vector2(x, z) * ReefField.Tile;
        var upper = sea.BuildTile(x, z, sea.Slice);
        var lower = sea.BuildTile(x, z, sea.Slice + 1, above: upper.Density);
        var lowerIndependent = sea.BuildTile(x, z, sea.Slice + 1);

        Assert.Equal(lowerIndependent.Density, lower.Density);
        for (int j = 0; j <= Cells; j++)
        for (int i = 0; i <= Cells; i++)
            Assert.Equal(upper.Density[ReefMesher.Index(i, j, ReefField.Steps)], lower.Density[ReefMesher.Index(i, j, 0)]);

        var fromField = new LevelMap((int)ReefField.Tile);
        var streamed = new LevelMap((int)ReefField.Tile);
        sea.Fill(fromField, origin);
        sea.Fill(streamed, origin, tiles: (tx, tz) => (tx, tz) == (x, z) ? upper : null);
        Assert.Equal(fromField.Heights, streamed.Heights);
        Assert.Equal(origin, streamed.SeaOrigin);
        Assert.Equal(finite.BiomeAt(player, sea.Slice), streamed.BiomeAt(player - origin));

        sea.Fill(streamed, new Vector2(1024f));
        Assert.All(streamed.Heights, height => Assert.Equal(OpenSea.Top, height));
    }

    [Fact]
    public void A_planned_shaft_takes_her_down_anywhere_in_its_whole_funnel()
    {
        // (All of the funnel as drawn is the way down, 0.246.0.)
        var sea = SeaAt(FiniteReef.For(Seed), 1);
        foreach (var shaft in sea.DiveSites)
        {
            Assert.Equal(shaft, sea.DiveLanding(shaft + new Vector2(OpenSea.ShaftUseRadius - 0.5f, 0f)));
            Assert.Null(sea.DiveLanding(shaft + new Vector2(OpenSea.ShaftUseRadius + 0.5f, 0f)));
        }
    }

    [Fact]
    public void Only_planned_shafts_are_diveable_and_land_at_their_world_coordinates()
    {
        var finite = FiniteReef.For(Seed);
        for (int depth = 1; depth < Crossover.FinalDepth; depth++)
        {
            var sea = SeaAt(finite, depth);
            var next = SeaAt(finite, depth + 1);
            // (0.358.0) No depth above the finale has a boss arena: elites instead.
            Assert.Null(sea.Arena);
            Assert.True(sea.DiveSites.Count >= 2);
            foreach (var shaft in sea.DiveSites)
            {
                Vector2 near = shaft + Vector2.UnitX * (OpenSea.ShaftUseRadius * 0.9f);
                Assert.Equal(shaft, sea.DiveLanding(near));
                Assert.Equal(shaft, sea.Landing(near));
                Assert.Equal(shaft, next.Start(shaft));
            }
            Assert.False(sea.CanDive(new Vector2(1024f)));
        }

        var finale = SeaAt(finite, Crossover.FinalDepth);
        Assert.Equal(finite.Boss, finale.BossCenter);
        Assert.Empty(finale.DiveSites);
        Assert.False(finale.CanDive(finite.Boss));
        Assert.All(finale.Places.In(new Vector2(-1024f), new Vector2(1024f)), place => Assert.Equal(PoiKind.Secret, place.Kind));
    }

    [Fact]
    public void A_light_bomb_at_its_crack_breaks_a_secret_chambers_seal()
    {
        var finite = FiniteReef.For(Seed);
        int depth = Enumerable.Range(1, Crossover.FinalDepth).First(band => finite.SecretAt(band) is not null);
        var room = finite.SecretAt(depth)!;
        var sea = SeaAt(finite, depth);
        var origin = room.Outside - new Vector2(36f);
        var outside = room.Outside - origin;
        var map = new LevelMap(72) { Seed = Seed, Id = Crossover.AtDepth(depth), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = outside - 6f * room.Inward, Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = sea.Start(Vector2.Zero) - origin, Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { OpenSea = true, Adventure = true, InkMurklings = false, BeamOnly = true, Glow = false });
        world.Player.Hp = 10_000f;
        world.LightBombs.Add(new LightBomb { Position = outside - 0.5f * room.Inward, Armed = true });
        for (int i = 0; i < 4 * PlaneWorld.TickRate && !map.SecretFound; i++) world.Step(default);
        Assert.True(map.SecretFound);
        Assert.True(map.IsOpen(outside + 1.6f * room.Inward));
        Assert.All(world.ChargeStones.Where(c => c.Vault), c => Assert.Equal(1f, c.Glow));
    }

    [Fact]
    public void A_reef_level_lays_dormant_bombs_through_its_water_away_from_her_landing()
    {
        var finite = FiniteReef.For(Seed);
        var sea = SeaAt(finite, 6);
        var start = sea.Start(Vector2.Zero);
        var origin = start - new Vector2(36f);
        var map = new LevelMap(72) { Seed = Seed, Id = Crossover.AtDepth(6), Templated = true, Menace = 0.5f };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(36f), Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(4f), Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions { OpenSea = true, Specks = true });
        var dormant = world.LightBombs.Where(b => b.Dormant).ToList();
        Assert.Equal(LightBombTuning.DormantCount(0.5f), dormant.Count);
        Assert.All(dormant, b =>
        {
            var at = b.Position + map.SeaOrigin;
            Assert.True(Vector2.Distance(at, start) >= LightBombTuning.DormantFromStart);
            Assert.True(finite.Sample((int)MathF.Floor(at.X / ReefField.Cell), (int)MathF.Floor(at.Y / ReefField.Cell), 6 * ReefField.Steps) < 0f);
        });
    }

    [Fact]
    public void The_reefs_clam_holds_a_pearl_and_luck_makes_a_second_likelier()
    {
        var catalog = InkDeep.Core.Items.ItemCatalog.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")));
        var finite = FiniteReef.For(Seed);
        var sea = SeaAt(finite, 2);
        var place = finite.Places(2).First(p => p.Kind == PoiKind.TreasureCave);
        var origin = place.At - new Vector2(36f);
        var map = new LevelMap(72) { Seed = Seed, Id = Crossover.AtDepth(2), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(36f), Radius = 2f });
        // (The way down far off: its current would carry her.)
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(4f), Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), new PlaneRun(catalog, new Tuning()), new PlaneOptions { OpenSea = true, Adventure = true });
        world.AddSeaPlace(place.Kind, place.At - origin, place.At, facing: place.Facing);
        var clam = Assert.Single(world.Clams);
        Assert.False(clam.Murk);
        Assert.NotNull(clam.Pearl);
        // She can swim to it, light it open and take its pearl (no Murkling drawing her off).
        world.Player.Position = world.Player.PrevPosition = clam.Position + new Vector2(0f, 6f);
        for (int i = 0; i < 4 * PlaneWorld.TickRate && !clam.Pearl!.Taken; i++, world.Murklings.Clear())
            world.Step(new PlaneInput { Move = Vector2.Normalize(clam.Position - world.Player.Position), Aim = -Vector2.UnitY, Beam = true });
        Assert.True(clam.Open, $"shut; her light on it {world.LightAt(clam.Position):0.000}");
        Assert.True(clam.Pearl!.Taken, $"she is at {Vector2.Distance(world.Player.Position, clam.Position):0.0} m");

        // A second (by luck) is a plain pearl clam too, with no guard to free first: it opens in her light.
        var second = new Vector2(place.At.X - origin.X, place.At.Y - origin.Y + PlaceRules.SameKindApart + 2f);
        world.AddSeaRoute(new SeaRoute(SeaRouteKind.GuardedPearl, second + origin, -1f), origin);
        var other = Assert.Single(world.Clams, c => c != clam);
        Assert.False(other.Guarded);
        Assert.False(other.Murk);
        Assert.NotNull(other.Pearl);

        static float Share(float luck) => Enumerable.Range(0, 2000).Count(i => InkDeep.Core.Items.LuckTuning.SecondClam((ulong)i, 3, luck)) / 2000f;
        Assert.InRange(Share(0f), 0.04f, 0.12f);
        Assert.True(Share(5f) > Share(0f) + 0.15f);
        Assert.InRange(Share(50f), 0f, InkDeep.Core.Items.LuckTuning.SecondClamMax + 0.04f);
    }

    [Fact]
    public void Every_level_of_the_reef_has_a_secret_chamber()
    {
        foreach (ulong seed in new[] { Seed, 7919UL * 33, 7919UL * 39, 7919UL * 12 })
        {
            var finite = FiniteReef.For(seed);
            Assert.All(Enumerable.Range(1, Crossover.FinalDepth), band => Assert.NotNull(finite.SecretAt(band)));
        }
    }

    [Fact]
    public void A_secret_chamber_reveals_its_chart_and_shells_only_on_entry_and_can_be_left_by_dashing()
    {
        var finite = FiniteReef.For(Seed);
        int depth = Enumerable.Range(1, Crossover.FinalDepth).First(band => finite.SecretAt(band) is not null);
        var room = finite.SecretAt(depth)!;
        var sea = SeaAt(finite, depth);
        var origin = room.Outside - new Vector2(36f);
        var outside = room.Outside - origin;
        var centre = room.Centre - origin;
        var inward = room.Inward;
        PlaneWorld World()
        {
            var map = new LevelMap(72) { Seed = Seed, Id = Crossover.AtDepth(depth), Templated = true };
            map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = outside - inward, Radius = 2f });
            map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = sea.Start(Vector2.Zero) - origin, Radius = 2f });
            sea.Fill(map, origin);
            return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
            {
                OpenSea = true, Adventure = true, InkMurklings = false, BeamOnly = true, Glow = false,
            });
        }

        var world = World();
        var anchors = world.SaveAnchors();
        int poi = world.Map.Pois.FindIndex(p => p.Kind == PoiKind.Secret);
        // A school points at its crack until she is inside (0.262.0).
        Assert.Equal(poi, world.GuideTarget(world.Map.Start.Position));
        Assert.Equal(outside, world.GuideAt(poi));
        Assert.True(world.Map.IsOpen(centre));
        Assert.True(world.Map.ChartHeightAt(centre) > LevelMap.BlockHeight);
        Assert.Equal(0f, world.SecretCrackLight());
        // (0.263.0) Its walls hold five or more crystals, dark till it opens; its seal is shut.
        var vault = world.ChargeStones.Where(c => c.Vault).ToList();
        Assert.True(vault.Count >= 5, $"{vault.Count} crystals");
        Assert.All(vault, c => Assert.True(room.Contains(c.Position + origin) && world.Map.IsOpen(c.Position)));
        Assert.All(vault, c => Assert.Equal(0f, c.Glow));
        var seal = outside + 1.6f * inward;
        Assert.False(world.Map.IsOpen(seal));

        var lamp = world.Lights.Add(new LightEmitter { Owner = new LightPool(1f), Position = outside - inward, Range = 4f, Intensity = 1f });
        Assert.True(world.SecretCrackLight() > 0f);
        for (int i = 0; i < PlaneWorld.TickRate; i++)
            world.Step(new PlaneInput { Aim = inward, Beam = true, Move = inward });
        Assert.True(world.SecretCrackLight() > 0f);
        Assert.False(world.Map.SecretFound);
        Assert.False(world.Visited[poi]);
        Assert.False(world.Revealed[poi]);
        Assert.Empty(world.Shells);
        Assert.Empty(world.Pearls);

        world.Step(new PlaneInput { Aim = inward, Move = inward, Dash = true });
        for (int i = 0; i < PlaneWorld.TickRate && !world.Map.SecretFound; i++) world.Step(default);
        Assert.True(world.Map.SecretFound);
        Assert.True(world.Visited[poi]);
        Assert.True(world.Revealed[poi]);
        Assert.Equal(-1, world.GuideTarget(world.Map.Start.Position));
        Assert.True(world.Map.ChartHeightAt(centre) < LevelMap.BlockHeight);
        // Through it, the seal is broken open for good and the crystals shine.
        Assert.All(vault, c => Assert.Equal(1f, c.Glow));
        for (float a = 0f; a <= ReefSecret.InnerLanding; a += 0.25f) Assert.True(world.Map.IsOpen(outside + a * inward), $"shut {a:0.00} m in");
        lamp.Position = centre - 1.5f * inward;
        Assert.True(world.SecretCrackLight() > 0f);
        world.Lights.Remove(lamp);
        // (Its crystals, lit now, light it from inside: 0.263.0.)
        Assert.True(world.SecretCrackLight() > 0f);
        // (Her dash in may already have swept some up, each a Cowrie.)
        int shells = world.Shells.Count + world.Stats.ShellsCollected;
        Assert.True(shells >= PlaneWorld.SecretShellMin && shells <= PlaneWorld.SecretShellMax, $"{shells} shells ({world.Stats.ShellsCollected} taken): {string.Join(",", world.Shells.Select(s => s.Kind))}");
        Assert.True(PlaneWorld.SecretShellMax <= 8);
        Assert.All(world.Shells, s => Assert.True(room.Contains(s.Position + origin)));
        Assert.Empty(world.Pearls);

        var resumed = World();
        resumed.LoadState(resumed.SaveAnchors(), world.SaveState(anchors));
        Assert.True(resumed.Map.SecretFound);
        Assert.All(resumed.ChargeStones.Where(c => c.Vault), c => Assert.Equal(1f, c.Glow));
        Assert.True(resumed.Visited[poi]);
        Assert.Equal(world.Shells.Select(s => (s.Position, s.Kind)), resumed.Shells.Select(s => (s.Position, s.Kind)));
        for (int i = 0; i < 2 * PlaneWorld.TickRate; i++)
            resumed.Step(new PlaneInput { Aim = -inward, Move = -inward });
        var beforeExit = resumed.Player.Position + origin;
        resumed.Step(new PlaneInput { Aim = -inward, Move = -inward, Dash = true });
        for (int i = 0; i < PlaneWorld.TickRate; i++) resumed.Step(default);
        Assert.True(room.Along(resumed.Player.Position + origin) <= 0f,
            $"Dash out started {room.Along(beforeExit):0.00} m in and {room.Across(beforeExit):0.00} m off axis. " +
            $"It ended {room.Along(resumed.Player.Position + origin):0.00} m in.");
        Assert.Equal(world.Stats.ShellsCollected + world.Shells.Sum(s => s.Value),
            resumed.Stats.ShellsCollected + resumed.Shells.Sum(s => s.Value));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(17L)]
    [InlineData(4321L, true)]
    public void Large_Clementine_can_dash_both_ways_through_generated_chambers(long seed, bool crossoverRock = false)
    {
        var finite = FiniteReef.For((ulong)seed, crossoverRock: crossoverRock);
        for (int depth = 1; depth <= Crossover.FinalDepth; depth++)
        {
            if (finite.SecretAt(depth) is not { } room) continue;
            var origin = room.Outside - new Vector2(18f);
            var map = new LevelMap(36) { Seed = (ulong)seed, Id = Crossover.AtDepth(depth), Templated = true };
            map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = room.Outside - room.Inward - origin, Radius = 2f });
            map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(1f), Radius = 2f });
            SeaAt(finite, depth).Fill(map, origin);
            var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions
            {
                OpenSea = true, Adventure = true, InkMurklings = false, LumenGrowth = true, BeamOnly = true,
            });
            world.Player.Hp = 10_000f;
            Approach(room.Inward);
            Assert.False(map.SecretFound);
            float entry = Along();
            Dash(room.Inward);
            Assert.True(map.SecretFound, $"Seed {seed}, depth {depth}, dash in at {entry:0.00} m, finished at {Along():0.00} m.");
            Approach(-room.Inward);
            float exit = Along();
            Dash(-room.Inward);
            Assert.True(Along() <= 0f, $"Seed {seed}, depth {depth}, dash out at {exit:0.00} m, finished at {Along():0.00} m.");

            float Along() => room.Along(world.Player.Position + origin);

            void Approach(Vector2 dir)
            {
                for (int i = 0; i < PlaneWorld.TickRate; i++) world.Step(new PlaneInput { Aim = dir, Move = dir });
            }

            void Dash(Vector2 dir)
            {
                world.Step(new PlaneInput { Aim = dir, Move = dir, Dash = true });
                for (int i = 0; i < PlaneWorld.TickRate; i++) world.Step(default);
            }
        }
    }
}
