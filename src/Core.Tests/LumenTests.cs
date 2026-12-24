using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>Her lumens, her one resource (PlaneLumens.cs, 0.159.0).</summary>
public class LumenTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World()
    {
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        run.BeginWithTreasures(Array.Empty<string>());
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), tuning, run,
            new PlaneOptions { Adventure = true, LumenGrowth = true, LumenSize = true, Specks = true });
        w.Murklings.Clear();
        w.Fish.Clear();
        w.ReefFish.Clear();
        w.Mobs.Clear();
        w.Specks.Clear();
        return w;
    }

    static void Quiet(PlaneWorld w)
    {
        w.ChargeStones.Clear();
        w.Flora.Clear();
        w.Fauna.Clear();
        w.Springs.Clear();
    }

    [Fact]
    public void She_starts_a_dive_with_half_a_lumen_and_one_lumen_of_refill_capacity()
    {
        var w = World();
        Assert.Equal(0.5f, w.Lumens, 4);
        Assert.Equal(1f, w.MaxLumens, 4);
        Assert.Equal(150f, LumenTuning.Hp);
    }

    [Theory]
    [InlineData(0.50f, 0.40f)]
    [InlineData(1.25f, 1.20f)]
    [InlineData(1.40f, 1.40f)]
    [InlineData(1.41f, 1.40f)]
    [InlineData(1.3999f, 1.20f)]
    public void Only_whole_lumen_increments_are_incorporated(float lumens, float expected) =>
        Assert.Equal(expected, LumenTuning.Incorporated(lumens * LumenTuning.Hp), 4);

    [Fact]
    public void A_speck_grows_her_across_a_threshold_and_spending_can_shrink_her_again()
    {
        var w = World();
        Quiet(w);
        w.Run.Add(PlaneRun.StartingPearl);
        w.Player.Hp = 0.58f * LumenTuning.Hp;
        float initialRadius = w.Radius;
        Assert.Equal(w.Tuning.PlayerRadius, initialRadius);
        w.AddSpeck(w.Player.Position, 0.05f, Vector2.Zero);
        w.Step(default);
        Assert.Equal(0.6f, w.IncorporatedLumens, 3);
        Assert.True(w.Radius > initialRadius);
        w.Step(new PlaneInput { UseActive = true });
        Assert.Equal(0.4f, w.IncorporatedLumens, 3);
        Assert.Equal(initialRadius, w.Radius);
    }

    static PlaneWorld OpenWater(float menace = 0f)
    {
        var map = new LevelMap(60) { Menace = menace };
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f, 30f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(50f, 30f), Radius = 4f });
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning) { Pips = true };
        run.BeginWithTreasures(Array.Empty<string>());
        return new PlaneWorld(map, tuning, run, new PlaneOptions { Adventure = true, LumenGrowth = true, LumenSize = true, Glow = false });
    }

    [Fact]
    // (0.291.0) A freed murkling's lumen, lying 2 m off, is drawn in and gathered as a loose lumen is, with its shine.
    public void A_freed_murklings_lumen_is_drawn_to_her_and_gathered_like_a_loose_one()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f, 30f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(50f, 30f), Radius = 4f });
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        run.BeginWithTreasures(Array.Empty<string>());
        var w = new PlaneWorld(map, tuning, run, new PlaneOptions { Adventure = true, LumenGrowth = true, RubyMurklings = true, Glow = false });
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 2f, Radius = 0.7f };
        w.Murklings.Add(m);
        w.DebugFreeMurkling(m);
        var core = Assert.Single(w.Cores);
        Assert.True(core.Settled);
        float before = w.Lumens;
        bool shone = false;
        for (int i = 0; i < PlaneWorld.TickRate && w.Cores.Count > 0; i++)
        {
            w.Step(default);
            shone |= w.Events.Any(e => e.Type == PlaneEventType.SpeckGathered);
        }
        Assert.Empty(w.Cores);
        Assert.True(shone);
        Assert.True(w.Lumens > before);
    }

    [Fact]
    public void A_live_murkling_rescales_its_meter_without_undoing_its_existing_core_growth()
    {
        var w = OpenWater();
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 8f, Full = 0.9f, Bud = 8f };
        w.Murklings.Add(m);
        w.Step(default);
        float initial = m.Corruption.Max;
        m.Corruption.Hit(initial * 0.25f);
        w.Player.Hp = 1.25f * LumenTuning.Hp;
        w.Step(default);
        Assert.True(m.Corruption.Max < initial);
        Assert.Equal(0.25f, m.CoreFill, 4);
        w.Player.Hp = 0.39f * LumenTuning.Hp;
        w.Step(default);
        Assert.True(m.Corruption.Max > initial);
        Assert.Equal(0.25f, m.CoreFill, 4);
        Assert.Equal(0.9f * MurkSizeTuning.BodyShare, m.Radius, 4);
    }

    [Fact]
    public void The_same_murkling_dash_deals_less_damage_when_she_has_grown()
    {
        float Hit(float lumens)
        {
            var w = OpenWater();
            w.Player.Hp = lumens * LumenTuning.Hp;
            w.Murklings.Add(new Murkling
            {
                Position = w.Player.Position + Vector2.UnitX, Full = 0.9f, Bud = 0f,
                Aim = -Vector2.UnitX, Dash = MurkStrikeTuning.RamDashSeconds,
            });
            w.Step(default);
            return Assert.Single(w.Events, e => e.Type == PlaneEventType.PlayerHit).Size;
        }

        Assert.True(Hit(0.39f) > Hit(0.5f));
        Assert.True(Hit(1.41f) < Hit(0.5f));
    }

    [Fact]
    public void Menace_grows_the_shell_while_the_native_size_still_sets_the_grade()
    {
        var w = OpenWater(menace: 1f);
        var m = w.DebugBud(w.Player.Position + Vector2.UnitX * 8f, prime: false);
        float native = MurkSizeTuning.FullOf(m.Seed);
        Assert.Equal(native * (1f + MurkRosterTuning.SizePerMenace), m.Full, 4);
        Assert.Equal(MurkSizeTuning.GradeOf(native), m.Grade);
        // (0.259.0) Its meter takes its native size and the Menace's golden-ratio factor, not the drawn growth.
        Assert.Equal(BlightTuning.MurkCorruption * native / MurkSizeTuning.StandardShell * PlaneWorld.MenaceScaleOf(1f), m.Corruption.Max, 3);
    }

    [Fact]
    public void A_shot_costs_its_share_of_a_lumen_by_its_damage()
    {
        var w = World();
        Quiet(w);
        float before = w.Player.Hp;
        w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
        var shots = w.Shots.Where(s => s.FromPlayer).ToList();
        Assert.NotEmpty(shots);
        float cost = shots.Sum(s => LumenTuning.Shot * s.Damage / PlaneCombatTuning.ShotDamage) + LumenTuning.Glow / PlaneWorld.TickRate;
        Assert.Equal(cost * LumenTuning.Hp, before - w.Player.Hp, 0.001f);
    }

    [Fact]
    public void A_light_source_no_longer_charges_her()
    {
        var w = World();
        Quiet(w);
        var at = w.Player.Position;
        var stone = new ChargeStone { Position = at, Kept = true, Charge = ChargeStoneTuning.MaxGlow };
        stone.Light = w.Lights.Add(new LightEmitter { Owner = stone, Position = at, Range = 3f, Intensity = ChargeStoneTuning.Bright });
        w.ChargeStones.Add(stone);
        Assert.True(w.InLightSource());
        w.Player.Hp = 60f;
        for (int i = 0; i < PlaneWorld.TickRate; i++)
        {
            w.Player.Position = w.Player.PrevPosition = at;
            w.Step(default);
        }
        // (0.263.0: only loose lumens and the creatures' drops give her light.)
        Assert.Equal(60f - LumenTuning.Glow * LumenTuning.Hp, w.Player.Hp, 0.01f);
    }

    [Fact]
    public void Her_lumen_carry_is_two_and_half_a_lumen_more_a_level()
    {
        var run = new PlaneRun(null, new Tuning());
        Assert.Equal(2f, run.Carry);
        run.Levels["carry"] = 2;
        run.Refresh();
        Assert.Equal(3f, run.Carry);
    }

    [Fact]
    public void At_her_carry_she_takes_only_what_fits_and_leaves_the_rest()
    {
        var w = World();
        Quiet(w);
        w.Player.Hp = (w.Run.Carry - 0.02f) * LumenTuning.Hp;
        var s = new LightSpeck { Position = w.Player.Position, Home = w.Player.Position, Value = 0.05f };
        s.Light = w.Lights.Add(new LightEmitter { Owner = s, Position = s.Position, Range = 1f });
        w.Specks.Add(s);
        w.Step(default);
        Assert.Equal(w.Run.Carry, w.Lumens, 0.002f);
        Assert.False(s.Gone);
        Assert.Equal(0.03f, s.Value, 0.002f);
        w.Step(default);
        Assert.Equal(0.03f, s.Value, 0.002f);
    }

    [Fact]
    public void A_speck_takes_her_past_her_max()
    {
        var w = World();
        Quiet(w);
        w.Player.Hp = w.Run.MaxHp;
        var s = new LightSpeck { Position = w.Player.Position, Home = w.Player.Position, Value = 0.05f };
        s.Light = w.Lights.Add(new LightEmitter { Owner = s, Position = s.Position, Range = 1f });
        w.Specks.Add(s);
        w.Step(default);
        Assert.True(s.Gone);
        Assert.Equal(1.05f, w.Lumens, 0.001f);
    }

    [Fact]
    public void A_core_adds_light_above_the_refill_limit_and_carries_forward_with_the_run()
    {
        var w = OpenWater();
        w.Player.Hp = 1.25f * LumenTuning.Hp;
        w.Cores.Add(new PlaneCore { Position = w.Player.Position, Light = 0.16f * LumenTuning.Hp });
        w.Step(default);
        Assert.Equal(1.41f, w.Lumens, 3);
        Assert.Equal(1.4f, w.IncorporatedLumens, 3);
        Assert.Equal(w.Player.Hp, w.Run.Hp);
    }

    [Fact]
    public void Spending_never_puts_her_out()
    {
        var w = World();
        Quiet(w);
        w.Player.Hp = 0.01f;
        w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
        Assert.Equal(0.01f, w.Player.Hp);
        Assert.False(w.Defeated);
    }
}
