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

    [Theory]
    [InlineData("fennel")]
    [InlineData("ottilie")]
    public void SeaArena_ShiftMovesEverything(string folk)
    {
        var (w, origin, a) = World();
        Add(w, origin, a, FolkBosses.For(folk, Folk.Get(folk)!.Level, 0.3f)!);
        var boss = w.Boss!;
        Assert.True(boss.Stands.Count > 0 || boss.Lamps.Count > 0);
        boss.RestAt = boss.Position + new Vector2(3f, 1f);
        boss.RiseTo = boss.Position + new Vector2(-2f, 4f);
        var seal = w.Seals.Single();
        var by = new Vector2(18f, 0f);
        var centre = w.ArenaCenter;
        var at = boss.Position;
        var rest = boss.RestAt;
        var rise = boss.RiseTo.Value;
        var stands = boss.Stands.ToList();
        var lamps = boss.Lamps.Select(l => l.Position).ToList();
        var rock = seal.Rock.Center;
        var emblem = seal.Emblem;
        int rocks = w.WeakRocks.Count;
        w.ShiftWindow(by);
        Assert.Equal(centre - by, w.ArenaCenter);
        Assert.Equal(at - by, boss.Position);
        Assert.Equal(rest - by, boss.RestAt);
        Assert.Equal(rise - by, boss.RiseTo);
        Assert.Equal(stands.Select(s => s - by), boss.Stands);
        Assert.Equal(lamps.Select(s => s - by), boss.Lamps.Select(l => l.Position));
        Assert.All(boss.Lamps, l => Assert.Equal(l.Position, l.Light.Position));
        Assert.Equal(rock - by, seal.Rock.Center);
        Assert.Equal(emblem - by, seal.Emblem);
        // The sim's rock moved with it, once.
        Assert.Equal(rocks, w.WeakRocks.Count);
        Assert.Contains(seal.Rock, w.WeakRocks);
    }

    [Fact]
    public void SeaArena_OpenedSealShiftsAndGoes()
    {
        var (w, origin, a) = World();
        Add(w, origin, a, Clam);
        var seal = w.Seals.Single();
        w.DebugOpenSeal(seal);
        int rocks = w.WeakRocks.Count;
        w.ShiftWindow(new Vector2(18f, -6f));
        Assert.Equal(rocks, w.WeakRocks.Count);
        Assert.All(seal.Rock.Remains(), part => Assert.Contains(part, w.WeakRocks));
        Assert.DoesNotContain(seal.Rock, w.WeakRocks);
        w.RemoveSeaArena();
        Assert.Equal(rocks - 2, w.WeakRocks.Count);
        Assert.All(seal.Rock.Remains(), part => Assert.DoesNotContain(part, w.WeakRocks));
    }

    [Fact]
    public void SeaArena_LifeBeforeItIsLetGo()
    {
        var (w, origin, a) = World();
        for (float z = MathF.Ceiling(origin.Y / ReefField.Tile) * ReefField.Tile; z + ReefField.Tile <= origin.Y + 110f; z += ReefField.Tile)
        for (float x = MathF.Ceiling(origin.X / ReefField.Tile) * ReefField.Tile; x + ReefField.Tile <= origin.X + 110f; x += ReefField.Tile)
            w.AddSeaLife(new Vector2(x, z) - origin, new Vector2(x + ReefField.Tile, z + ReefField.Tile) - origin, new Vector2(x, z), null);
        var centre = a.At - origin;
        bool Inside(Vector2 p) => Vector2.Distance(p, centre) < a.Radius;
        Assert.True(w.ReefFish.Any(f => Inside(f.Position)) || w.Anemones.Any(f => Inside(f.Position)), "nothing inside to let go");
        Add(w, origin, a, Clam);
        Assert.DoesNotContain(w.ReefFish, f => Inside(f.Position));
        Assert.DoesNotContain(w.Anemones, f => Inside(f.Position));
        Assert.DoesNotContain(w.Schools, s => Inside(s.Home));
        Assert.DoesNotContain(w.Specks, s => Inside(s.Position));
        Assert.DoesNotContain(w.DartTraps, t => Inside(t.Position));
        // The rest keep their hosts.
        Assert.All(w.ReefFish, f => Assert.True(f.Kind switch
        {
            ReefFishKind.Clownfish => f.Host >= 0 && f.Host < w.Anemones.Count,
            ReefFishKind.Chromis => f.Host >= 0 && f.Host < w.Schools.Count,
            _ => true,
        }));
    }

    [Fact]
    public void SeaArena_LeftWhileShudderingKeepsItsPearl()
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
        var pearlAt = boss.PearlAt;
        int pearls = w.Pearls.Count;
        w.DebugHurtBoss(boss.Hp + 1f);
        Assert.True(boss.Freed && w.BossBattle);
        w.RemoveSeaArena();
        Assert.Equal(pearls + 1, w.Pearls.Count);
        Assert.True(w.Pearls[^1].Placed);
        Assert.Equal(pearlAt, w.Pearls[^1].Position);
        Assert.True(w.ExitOpen);
        Add(w, origin, a, Clam);
        Assert.Null(w.Boss);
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
    public void SeaArena_BlockadeNeverBarsTheDoor()
    {
        var (w, origin, a) = World();
        Assert.True(Clam.Blockade);
        Add(w, origin, a, Clam);
        var seal = w.Seals.Single();
        w.DebugOpenSeal(seal);
        var her = w.ArenaCenter + new Vector2(0f, 7f);
        for (int i = 0; i < PlaneWorld.TickRate && !w.BossBattle; i++)
        {
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(default);
        }
        Assert.True(w.BossBattle);
        Assert.True(seal.Open);
        Assert.False(seal.Barred);
    }

    [Fact]
    // (0.288.0) A finite reef's arena has no seal: its boss waits for her to come in, and she may swim out again.
    public void SeaArena_WithoutASealOpensAsSheComesIn()
    {
        var (w, origin, a) = World();
        w.AddSeaArena(a.At - origin, a.Radius, null, a.At, Clam);
        Assert.Empty(w.Seals);
        Assert.Equal(BossStage.Waiting, w.Boss!.Stage);
        var her = w.ArenaCenter + new Vector2(0f, 7f);
        for (int i = 0; i < PlaneWorld.TickRate && !w.BossBattle; i++)
        {
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(default);
        }
        Assert.True(w.BossBattle);
        Assert.True(w.ExitOpen);
        w.ShiftWindow(Vector2.UnitX * 4f);
        Assert.Equal(her - Vector2.UnitX * 4f, w.Player.Position);
        w.RemoveSeaArena();
        Assert.False(w.HasArena);
        Assert.Empty(w.Seals);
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

    [Fact]
    public void ShiftWindow_KeepsFishLeavingWithNoSchool()
    {
        // (Drippus Prime freed lets out the chromis it swallowed: leaving, hosted by no school.)
        var (w, _, _) = World();
        w.Schools.Clear();
        w.ReefFish.Clear();
        w.ReefFish.Add(new PlaneReefFish { Kind = ReefFishKind.Chromis, Position = new Vector2(50f), Home = new Vector2(50f), Leaving = Vector2.UnitX, Freed = true });
        w.ReefFish.Add(new PlaneReefFish { Kind = ReefFishKind.Chromis, Position = new Vector2(5f), Home = new Vector2(5f), Leaving = Vector2.UnitX, Freed = true });
        w.ShiftWindow(new Vector2(18f, 0f));
        var kept = Assert.Single(w.ReefFish);
        Assert.Equal(new Vector2(32f, 50f), kept.Position);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void WayDown_CutsTheSeaIntoEqualTurnedSectors(int ways)
    {
        var sea = new OpenSea(3, Biome.SunlitReef, slice: 5);
        Assert.Equal(0, sea.WayDown(new Vector2(40f, -7f), 1));
        const int n = 720;
        var at = Enumerable.Range(0, n).Select(i => sea.WayDown(new Vector2(MathF.Cos(i * MathF.Tau / n), MathF.Sin(i * MathF.Tau / n)) * 100f, ways)).ToArray();
        // Each way one sector, of equal size, the same every time and by direction alone (not distance).
        for (int w = 0; w < ways; w++) Assert.InRange(at.Count(x => x == w), n / ways - 2, n / ways + 2);
        Assert.Equal(ways, Enumerable.Range(0, n).Count(i => at[i] != at[(i + 1) % n]));
        Assert.Equal(at[17], sea.WayDown(new Vector2(MathF.Cos(17 * MathF.Tau / n), MathF.Sin(17 * MathF.Tau / n)) * 3f, ways));
        Assert.Equal(at, Enumerable.Range(0, n).Select(i => new OpenSea(3, Biome.SunlitReef, slice: 5).WayDown(new Vector2(MathF.Cos(i * MathF.Tau / n), MathF.Sin(i * MathF.Tau / n)) * 100f, ways)).ToArray());
    }
}
