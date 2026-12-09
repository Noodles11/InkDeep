using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

public sealed class BiomeRunTests
{
    static readonly Lazy<ItemCatalog> Items = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    [Fact]
    public void Save_pins_the_generated_catalog_and_restores_old_finite_runs()
    {
        const ulong Seed = 73;
        var catalog = BiomeCatalog.BuiltIn;
        var reef = FiniteReef.For(Seed, catalog);
        var file = new SaveFile { Run = new SuspendedRun { BiomePlan = BiomeRunPlan.Capture(catalog, reef.Layout!.Definitions) } };
        var saved = SaveCodec.Deserialize(SaveCodec.Serialize(file)).Run!.BiomePlan!;
        var replay = saved.Rebuild(Seed);
        Assert.Equal(catalog.Revision, saved.CatalogRevision);
        Assert.Equal(reef.Layout.OrderedIds, replay.Layout!.OrderedIds);
        Assert.Equal(catalog.Default.Id, replay.Layout.At(replay.Start(1), 1f).Dominant.Id);
        Assert.True(replay.HasSecretChambers);
        for (int band = 1; band <= Crossover.FinalDepth; band++)
        {
            Assert.Equal(reef.BiomeLandmarks(band), replay.BiomeLandmarks(band));
            Assert.Equal(reef.SecretAt(band), replay.SecretAt(band));
        }

        var legacy = SaveCodec.Deserialize(SaveCodec.Serialize(new SaveFile { Run = new SuspendedRun() })).Run!;
        Assert.Null(legacy.BiomePlan);
        Assert.Null(BiomeRunPlan.Legacy.Rebuild(Seed).Layout);
        var earlierPlan = BiomeRunPlan.Capture(catalog, reef.Layout.Definitions, secretChambers: false);
        var earlier = earlierPlan.Rebuild(Seed);
        Assert.All(Enumerable.Range(1, Crossover.FinalDepth), band => Assert.Null(earlier.SecretAt(band)));
    }

    [Theory]
    [InlineData(BiomeLandmarkKind.BeaconWell)]
    [InlineData(BiomeLandmarkKind.SporeNursery)]
    [InlineData(BiomeLandmarkKind.SunkenTreasury)]
    public void Light_reacts_and_streaming_keeps_the_facility_state(BiomeLandmarkKind kind)
    {
        var (reef, band, site) = Find(kind);
        float tile = ReefField.Tile;
        var square = new Vector2(MathF.Floor(site.At.X / tile), MathF.Floor(site.At.Y / tile)) * tile;
        var origin = square - new Vector2(24f);
        var sea = new OpenSea(9, Biome.SunlitReef, slice: band, arena: false, finite: reef);
        var map = new LevelMap(110) { Id = Crossover.AtDepth(band), Seed = 9, Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = site.At - origin, Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = sea.Finite!.Start(band) - origin, Radius = 2f });
        sea.Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), new PlaneRun(Items.Value, new Tuning()),
            new PlaneOptions { OpenSea = true });
        var min = square - origin;
        AddTile();
        var landmark = Assert.Single(world.BiomeLandmarks, m => m.Kind == kind);
        Assert.Equal(0f, landmark.Progress);
        world.Step(default);
        Assert.Equal(0f, landmark.Progress);
        Assert.True(landmark.Found);
        for (int t = 0; t < 8 * PlaneWorld.TickRate && !landmark.Opened && !landmark.Active; t++)
        {
            world.Player.Position = landmark.Focus - Vector2.UnitX * 0.6f;
            world.Player.Velocity = Vector2.Zero;
            world.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        }
        bool spores = kind == BiomeLandmarkKind.SporeNursery;
        Assert.Equal(!spores, landmark.Opened);
        Assert.Equal(spores, landmark.Active);
        Assert.Contains(world.Events, e => e.Type == (spores ? PlaneEventType.SporeBloomReleased : PlaneEventType.BiomeLandmarkOpened));
        if (spores)
        {
            world.Step(default);
            Assert.True(world.Player.SlowTimer > 0);
        }

        var shift = new Vector2(144f, 0f);
        world.ShiftWindow(shift);
        Assert.Empty(world.BiomeLandmarks);
        world.ShiftWindow(-shift);
        AddTile();
        Assert.Contains(landmark, world.BiomeLandmarks);
        Assert.Equal(site.At - origin, landmark.Position);
        Assert.Equal(!spores, landmark.Opened);
        Assert.Equal(spores, landmark.Active);
        var anchors = world.SaveAnchors();
        var state = world.SaveState(anchors);
        world.Step(default);
        world.LoadState(anchors, state);
        Assert.Equal(!spores, world.BiomeLandmarks.Single(m => m.Kind == kind).Opened);

        void AddTile() => world.AddSeaLife(min, min + new Vector2(tile), square, null);
    }

    static (FiniteReef Reef, int Band, BiomeLandmarkSite Site) Find(BiomeLandmarkKind kind)
    {
        for (ulong seed = 0; seed < 32; seed++)
        {
            var reef = FiniteReef.For(seed, BiomeCatalog.BuiltIn);
            for (int band = 1; band < Crossover.ApproachDepth; band++)
            foreach (var site in reef.BiomeLandmarks(band))
                if (site.Definition.Kind == kind) return (reef, band, site);
        }
        throw new InvalidOperationException($"No generated site of kind {kind}.");
    }
}
