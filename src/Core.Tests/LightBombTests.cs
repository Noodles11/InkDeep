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
    public void Its_blast_shoves_hard_close_in_and_only_nudges_at_its_edge()
    {
        var w = World();
        var at = w.Player.Position;
        w.Step(Drop);
        w.Player.Position = w.Player.PrevPosition = at + new Vector2(0f, 12f);
        Murkling Put(float x)
        {
            var m = new Murkling { Position = at + new Vector2(x, 0f), Bud = 0f, ThrowTimer = 100f };
            w.Murklings.Add(m);
            return m;
        }
        var near = Put(0.8f);
        var far = Put(-3.8f);
        for (int i = 0; i < (int)(LightBombTuning.Fuse * PlaneWorld.TickRate) + 4 && !w.Events.Exists(e => e.Type == PlaneEventType.GrenadeBurst); i++)
        {
            near.Position = at + new Vector2(0.8f, 0f);
            far.Position = at + new Vector2(-3.8f, 0f);
            near.Knock = far.Knock = Vector2.Zero;
            w.Step(default);
        }
        Assert.True(near.Knock.Length() > far.Knock.Length() * 4f, $"near {near.Knock.Length()} far {far.Knock.Length()}");
        Assert.True(near.Knock.X > 0f && far.Knock.X < 0f);
    }

    [Fact]
    public void A_blast_sets_off_another_bomb_at_once()
    {
        var w = World();
        w.Step(Drop);
        for (int i = 0; i < PlaneWorld.TickRate; i++) w.Step(default);
        w.Player.Position = w.Player.PrevPosition = w.Player.Position + new Vector2(2f, 0f);
        w.Step(Drop);
        int bursts = 0;
        // The first bursts 2 s on; the second, a second younger, goes with it rather than a second later.
        for (int i = 0; i < (int)((LightBombTuning.Fuse - 1f + 0.2f) * PlaneWorld.TickRate); i++)
        {
            w.Step(default);
            bursts += w.Events.Count(e => e.Type == PlaneEventType.GrenadeBurst);
        }
        Assert.Equal(2, bursts);
        Assert.Empty(w.LightBombs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_shot_sets_one_off_at_once(bool hers)
    {
        var w = World();
        w.Step(Drop);
        var bomb = Assert.Single(w.LightBombs);
        w.Player.Position = w.Player.PrevPosition = bomb.Position + new Vector2(0f, 6f);
        w.Step(default);
        var from = bomb.Position - new Vector2(1f, 0f);
        w.Shots.Add(new PlaneShot { FromPlayer = hers, Position = from, Line = from, Velocity = Vector2.UnitX * 10f, Speed0 = 10f, Range = 10f, Life = 2f, Damage = 1f });
        int bursts = 0;
        for (int i = 0; i < 20; i++)
        {
            w.Step(default);
            bursts += w.Events.Count(e => e.Type == PlaneEventType.GrenadeBurst);
        }
        Assert.Equal(1, bursts);
        Assert.Empty(w.LightBombs);
    }

    [Fact]
    public void Her_shots_pass_a_bomb_still_under_her()
    {
        var w = World();
        w.Step(Drop);
        var at = w.Player.Position;
        w.Shots.Add(new PlaneShot { FromPlayer = true, Position = at, Line = at, Velocity = Vector2.UnitX * 10f, Speed0 = 10f, Range = 10f, Life = 2f, Damage = 1f });
        for (int i = 0; i < 10; i++) w.Step(default);
        Assert.Single(w.LightBombs);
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

    [Fact]
    public void A_dormant_bomb_waits_unlit_then_light_sets_its_fuse_going_as_if_just_dropped()
    {
        var w = World();
        var bomb = new LightBomb { Position = w.Player.Position + new Vector2(12f, 0f), Dormant = true, Armed = true };
        w.LightBombs.Add(bomb);
        for (int i = 0; i < 2 * LightBombTuning.Fuse * PlaneWorld.TickRate; i++) w.Step(default);
        Assert.True(bomb.Dormant);
        Assert.Equal(0f, bomb.Age);
        Assert.Contains(bomb, w.LightBombs);
        // Her shots pass over it unlit without setting it off; a light on it wakes it.
        var lamp = w.Lights.Add(new LightEmitter { Owner = new LightPool(1f), Position = bomb.Position + new Vector2(0f, 1f), Range = 4f, Intensity = 1f });
        w.Step(default);
        Assert.False(bomb.Dormant);
        w.Lights.Remove(lamp);
        int ticks = 0;
        while (w.LightBombs.Contains(bomb) && ticks < 10 * PlaneWorld.TickRate) { w.Step(default); ticks++; }
        Assert.InRange(ticks / (float)PlaneWorld.TickRate, LightBombTuning.Fuse - 0.1f, LightBombTuning.Fuse + 0.1f);
    }

    [Fact]
    public void A_blast_sets_off_a_dormant_bomb_at_once()
    {
        var w = World();
        var bomb = new LightBomb { Position = w.Player.Position + new Vector2(12f, 0f), Dormant = true, Armed = true };
        w.LightBombs.Add(bomb);
        w.LightBombs.Add(new LightBomb { Position = bomb.Position + new Vector2(2f, 0f), Armed = true, Age = LightBombTuning.Fuse });
        w.Step(default);
        w.Step(default);
        Assert.DoesNotContain(bomb, w.LightBombs);
    }

    [Theory]
    [InlineData(0f, 2)]
    [InlineData(0.5f, 4)]
    [InlineData(1f, 7)]
    public void More_dormant_bombs_lie_on_a_level_the_higher_its_menace(float menace, int count)
    {
        Assert.Equal(count, LightBombTuning.DormantCount(menace));
    }
}
