using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;
using ReefPlaces = OctoShoots.Core.Gen.TopDown.ReefPlaces;

namespace OctoShoots.Core.Tests;

/// <summary>An open level's boss arena in the sim (PlaneWorld.AddSeaArena): placed with its tile, moved with the window.</summary>
public class SeaArenaTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static readonly OpenSea Sea = new(3, Biome.SunlitReef);

    /// <summary>An open-style world whose window is centred on the slice's arena (its corner in the sea returned), the arena not yet in.</summary>
    static (PlaneWorld W, Vector2 Origin, ReefArena A) World()
    {
        var a = Sea.Arena!;
        var origin = new Vector2(MathF.Floor(a.At.X), MathF.Floor(a.At.Y)) - new Vector2(55f);
        var map = new LevelMap { Templated = true, Seed = 7 };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(5f), Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(5f), Radius = 6f });
        Sea.Fill(map, origin);
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), new PlaneOptions { OpenSea = true, Corruption = false, Adventure = false });
        return (w, origin, a);
    }

    static void Add(PlaneWorld w, Vector2 origin, ReefArena a, BossSpec spec)
    {
        var seal = ReefPlaces.SealOf(a);
        w.AddSeaArena(a.At - origin, a.Radius, seal with { Center = seal.Center - origin }, a.At, spec);
    }

    static BossSpec Clam => BossGenerator.QueenClam(1UL, 1, 1);

    [Fact]
    public void SeaArena_PlacesBossAndSeal()
    {
        var (w, origin, a) = World();
        Assert.False(w.HasArena);
        Add(w, origin, a, Clam);
        Assert.True(w.HasArena);
        Assert.Equal(a.At - origin, w.ArenaCenter);
        Assert.Equal(a.Radius, w.ArenaRadius);
        Assert.NotNull(w.Boss);
        Assert.Equal(w.ArenaCenter, w.Boss!.Position);
        var seal = Assert.Single(w.Seals);
        Assert.Equal(SealKind.Boss, seal.Kind);
        Assert.False(seal.Open);
        Assert.True(w.ExitOpen);
    }

    [Fact]
    public void SeaArena_SealOpensWithBossHits()
    {
        var (w, origin, a) = World();
        Add(w, origin, a, Clam);
        var seal = w.Seals.Single();
        Assert.False(w.Clear(seal.Rock.Center, 0.3f));
        for (int i = 0; i < SealTuning.BossHits - 1; i++) w.DebugStrikeSeal(seal);
        Assert.False(seal.Open);
        w.DebugStrikeSeal(seal);
        Assert.True(seal.Open);
    }

    [Fact]
    public void SeaArena_ShiftMovesEverything()
    {
        var (w, origin, a) = World();
        var fennel = FolkBosses.For("fennel", Folk.Get("fennel")!.Level, 0.3f)!;
        Add(w, origin, a, fennel);
        var boss = w.Boss!;
        Assert.NotEmpty(boss.Stands);
        var seal = w.Seals.Single();
        var by = new Vector2(18f, 0f);
        var centre = w.ArenaCenter;
        var at = boss.Position;
        var stands = boss.Stands.ToList();
        var rock = seal.Rock.Center;
        var emblem = seal.Emblem;
        w.ShiftWindow(by);
        Assert.Equal(centre - by, w.ArenaCenter);
        Assert.Equal(at - by, boss.Position);
        Assert.Equal(stands.Select(s => s - by), boss.Stands);
        Assert.Equal(rock - by, seal.Rock.Center);
        Assert.Equal(emblem - by, seal.Emblem);
        // The sim's rock moved with it.
        Assert.False(w.Clear(seal.Rock.Center, 0.3f));
    }

    [Fact]
    public void SeaArena_FreedStaysFreed()
    {
        var (w, origin, a) = World();
        Add(w, origin, a, Clam);
        var boss = w.Boss!;
        var her = w.ArenaCenter + new Vector2(0f, 7f);
        for (int i = 0; i < 3 * PlaneWorld.TickRate && boss.Stage != BossStage.Fight; i++)
        {
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(default);
        }
        Assert.Equal(BossStage.Fight, boss.Stage);
        w.DebugHurtBoss(boss.Hp + 1f);
        Assert.True(boss.Freed);
        for (int i = 0; i < PlaneWorld.TickRate; i++)
        {
            w.Player.Hp = w.Run.MaxHp;
            w.Step(default);
            Assert.DoesNotContain(w.Events, e => e.Type is PlaneEventType.CrackOpened or PlaneEventType.ExitOpened);
        }
        Assert.True(w.ExitOpen);
        int pearls = w.Pearls.Count;
        Assert.Contains(w.Pearls, q => q.Placed);
        w.RemoveSeaArena();
        Assert.Null(w.Boss);
        Assert.Empty(w.Seals);
        Add(w, origin, a, Clam);
        Assert.Null(w.Boss);
        Assert.Equal(pearls, w.Pearls.Count);
    }

    [Fact]
    public void SeaArena_UnfreedIsForgotten()
    {
        var (w, origin, a) = World();
        Add(w, origin, a, Clam);
        w.RemoveSeaArena();
        Assert.False(w.HasArena);
        Assert.Null(w.Boss);
        Add(w, origin, a, Clam);
        Assert.NotNull(w.Boss);
        Assert.Single(w.Seals);
    }

    [Fact]
    public void SeaArena_NoLifeInside()
    {
        var (w, origin, a) = World();
        Add(w, origin, a, Clam);
        for (float z = MathF.Ceiling(origin.Y / ReefField.Tile) * ReefField.Tile; z + ReefField.Tile <= origin.Y + 110f; z += ReefField.Tile)
        for (float x = MathF.Ceiling(origin.X / ReefField.Tile) * ReefField.Tile; x + ReefField.Tile <= origin.X + 110f; x += ReefField.Tile)
            w.AddSeaLife(new Vector2(x, z) - origin, new Vector2(x + ReefField.Tile, z + ReefField.Tile) - origin, new Vector2(x, z), null);
        Assert.DoesNotContain(w.ReefFish, f => Vector2.Distance(f.Position, w.ArenaCenter) < w.ArenaRadius);
        Assert.DoesNotContain(w.Anemones, f => Vector2.Distance(f.Position, w.ArenaCenter) < w.ArenaRadius);
        Assert.Equal(-1, w.AddSeaPlace(PoiKind.ShellCache, w.ArenaCenter, a.At));
    }
}
