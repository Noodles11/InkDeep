using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Her light bombs (0.247.0): she starts with some, drops one, and it bursts after its fuse; shops sell more.</summary>
public class LightBombTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));
    static readonly PlaneInput Drop = new() { DropBomb = true };

    static PlaneWorld World()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(14f, 25f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(51f, 25f), Radius = 4f });
        var tuning = new Tuning();
        return new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning), new PlaneOptions { Corruption = false, Glow = false, Gun = true });
    }

    [Fact]
    public void She_starts_a_dive_with_three()
    {
        Assert.Equal(3, new PlaneRun(Catalog.Value, new Tuning()).LightBombs);
    }

    [Fact]
    public void Dropping_one_leaves_it_where_she_is_and_spends_it()
    {
        var w = World();
        var at = w.Player.Position;
        w.Step(Drop);
        var bomb = Assert.Single(w.LightBombs);
        Assert.Equal(at, bomb.Position);
        Assert.Equal(2, w.Run.LightBombs);
        w.Run.LightBombs = 0;
        w.Step(default);
        w.Step(Drop);
        Assert.Single(w.LightBombs);
    }

    [Fact]
    public void It_bursts_once_after_its_fuse_and_hurts_what_is_near()
    {
        var w = World();
        var mob = new PlaneMob { Position = w.Player.Position + new Vector2(2.5f, 0f), Hp = 1000f, Wait = 99f, Rng = new Rng(1) };
        mob.Home = mob.Position;
        w.Mobs.Add(mob);
        w.Step(Drop);
        int bursts = 0;
        int before = (int)(LightBombTuning.Fuse * PlaneWorld.TickRate) - 2;
        for (int i = 0; i < before; i++)
        {
            w.Step(default);
            bursts += w.Events.Count(e => e.Type == PlaneEventType.GrenadeBurst);
        }
        Assert.Equal(0, bursts);
        Assert.Equal(1000f, mob.Hp);
        for (int i = 0; i < 6; i++)
        {
            w.Step(default);
            bursts += w.Events.Count(e => e.Type == PlaneEventType.GrenadeBurst);
        }
        Assert.Equal(1, bursts);
        Assert.Empty(w.LightBombs);
        Assert.True(mob.Hp < 1000f - PlaneCombatTuning.ShotDamage * 2f, $"hp {mob.Hp}");
    }

    [Fact]
    public void Its_burst_hurts_her_too_and_throws_her_back()
    {
        var w = World();
        float hp = w.Player.Hp;
        var at = w.Player.Position;
        w.Step(Drop);
        var hits = new System.Collections.Generic.List<PlaneEvent>();
        for (int i = 0; i < (int)(LightBombTuning.Fuse * PlaneWorld.TickRate) + 4; i++)
        {
            w.Step(default);
            hits.AddRange(w.Events.Where(e => e.Type == PlaneEventType.PlayerHit));
        }
        Assert.Equal(DamageSource.LightBomb, Assert.Single(hits).Source);
        Assert.True(w.Player.Hp < hp, $"hp {w.Player.Hp}");
        Assert.True(Vector2.Distance(w.Player.Position, at) > 0.3f, "not thrown back");
    }

    [Fact]
    public void A_shop_sells_a_pack_of_them()
    {
        var w = new PlaneWorld(TestLevels.WithShop(), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()));
        var stand = w.Stands.Single(s => s.Kind == StandKind.LightBombs);
        w.Run.Shells = LightBombTuning.Price + 1;
        w.Player.Position = w.Player.PrevPosition = stand.Position;
        w.Step(default);
        Assert.True(stand.Sold);
        Assert.Equal(1, w.Run.Shells);
        Assert.Equal(LightBombTuning.Start + LightBombTuning.Pack, w.Run.LightBombs);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.LightBombsTaken && (int)e.Size == LightBombTuning.Pack);
    }
}
