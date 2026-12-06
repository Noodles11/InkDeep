using System;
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
        Assert.Empty(finale.Places.In(new Vector2(-1024f), new Vector2(1024f)));
    }
}
