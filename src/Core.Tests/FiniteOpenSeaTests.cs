using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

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
        // (The funnel is drawn 6 m wide round the shaft: all of it is the way down, 0.246.0.)
        var sea = SeaAt(FiniteReef.For(Seed), 1);
        foreach (var shaft in sea.DiveSites)
        {
            Assert.Equal(shaft, sea.DiveLanding(shaft + new Vector2(5.5f, 0f)));
            Assert.Null(sea.DiveLanding(shaft + new Vector2(6.5f, 0f)));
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
        Assert.True(world.Map.IsOpen(centre));
        Assert.True(world.Map.ChartHeightAt(centre) > LevelMap.BlockHeight);
        Assert.Equal(0f, world.SecretCrackLight());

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
        Assert.True(world.Map.ChartHeightAt(centre) < LevelMap.BlockHeight);
        lamp.Position = centre - 1.5f * inward;
        Assert.True(world.SecretCrackLight() > 0f);
        world.Lights.Remove(lamp);
        Assert.Equal(0f, world.SecretCrackLight());
        Assert.InRange(world.Shells.Count, PlaneWorld.SecretShellMin, PlaneWorld.SecretShellMax);
        Assert.All(world.Shells, s => Assert.True(room.Contains(s.Position + origin)));
        Assert.Empty(world.Pearls);

        var resumed = World();
        resumed.LoadState(resumed.SaveAnchors(), world.SaveState(anchors));
        Assert.True(resumed.Map.SecretFound);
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
