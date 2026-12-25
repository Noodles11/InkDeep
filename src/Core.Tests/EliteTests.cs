using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>(0.358.0) Elite Murklings instead of the bosses of depths 1–10 (docs/superpowers/specs/2026-12-18-elites-design.md).</summary>
public class EliteTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World(int depth, bool elites = true)
    {
        var plan = TestLevels.Find(p => p.Id.Depth == depth && !p.HasBoss);
        var tuning = new Tuning();
        return new PlaneWorld(TestLevels.Get(plan), tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = false, LumenGrowth = true, RubyMurklings = true, Elites = elites, Glow = false, Shots = false, BeamBurn = 0f });
    }

    /// <summary>A plain, sized murkling in open water away from her.</summary>
    static Murkling Plain(PlaneWorld w, float distance = 8f, float angle = 0f)
    {
        var start = w.Player.Position;
        for (int i = 0; i < 64; i++)
        {
            float a = angle + i * MathF.Tau / 64f;
            var at = start + new Vector2(MathF.Cos(a), MathF.Sin(a)) * distance;
            if (!w.Clear(at, 1.2f)) continue;
            bool was = w.Options.Elites;
            w.Options.Elites = false;
            var m = w.DebugBud(at, prime: false);
            w.Options.Elites = was;
            m.Bud = 0f;
            return m;
        }
        throw new InvalidOperationException("No open water.");
    }

    [Theory]
    [InlineData(1, 0, 0.015f)]
    [InlineData(2, 0, 0.06f)]
    [InlineData(10, 0, 0.20f)]
    [InlineData(10, 4, 0.4f)]
    [InlineData(11, 0, 0f)]
    public void The_chance_of_an_elite_grows_with_depth_and_danger(int depth, int danger, float chance) =>
        Assert.Equal(chance, EliteTuning.Chance(depth, danger), 3);

    [Fact]
    public void A_second_modifier_is_likelier_deeper()
    {
        Assert.Equal(0.25f, EliteTuning.NextTier(1, 0), 3);
        Assert.Equal(0.45f, EliteTuning.NextTier(10, 0), 3);
    }

    [Fact]
    public void At_depth_ten_about_one_in_five_comes_out_elite_with_at_most_four_modifiers()
    {
        var w = World(10);
        var at = Plain(w).Position;
        var buds = Enumerable.Range(0, 600).Select(_ => w.DebugBud(at, prime: false)).ToList();
        float share = buds.Count(m => m.Elite != EliteMod.None) / (float)buds.Count;
        Assert.InRange(share, 0.14f, 0.26f);
        Assert.All(buds, m => Assert.InRange(m.EliteTier, 0, EliteTuning.MaxTiers));
        Assert.Contains(buds, m => m.EliteTier >= 2);
    }

    [Fact]
    public void A_nest_holds_an_elite_that_waits_there_until_she_breaks_it()
    {
        var w = World(3);
        // (The test levels are shared: its place goes again.)
        int places = w.Map.Pois.Count;
        var at = Plain(w).Position;
        w.Murklings.Clear();
        Assert.True(w.AddSeaPlace(PoiKind.Nest, at, at) >= 0);
        try
        {
            var guard = Assert.Single(w.Murklings);
            Assert.NotEqual(EliteMod.None, guard.Elite);
            Assert.False(guard.Lesser);
            Assert.True(Vector2.Distance(guard.Position, at) < 1f);
            // She swims so far that it leaves the sim: it is there again when she is back.
            var away = new Vector2(200f, 0f);
            w.ShiftWindow(away);
            Assert.DoesNotContain(guard, w.Murklings);
            w.ShiftWindow(-away);
            w.Step(default);
            guard = Assert.Single(w.Murklings, m => m.Elite != EliteMod.None);
            Assert.False(w.PoiDone(places));
            // Broken, it is gone for good.
            guard.Alive = false;
            w.Step(default);
            w.ShiftWindow(away);
            w.ShiftWindow(-away);
            w.Step(default);
            Assert.DoesNotContain(w.Murklings, m => m.Elite != EliteMod.None);
            Assert.True(w.PoiDone(places));
        }
        finally { w.Map.Pois.RemoveRange(places, w.Map.Pois.Count - places); }
    }

    [Fact]
    public void Elites_are_off_unless_the_game_turns_them_on()
    {
        var w = World(10, elites: false);
        var at = Plain(w).Position;
        Assert.All(Enumerable.Range(0, 100).Select(_ => w.DebugBud(at, prime: false)), m => Assert.Equal(EliteMod.None, m.Elite));
    }

    [Fact]
    public void An_armoured_one_has_three_times_the_meter()
    {
        var w = World(2);
        var m = Plain(w);
        float max = m.Corruption.Max;
        w.MakeElite(m, EliteMod.Armoured);
        Assert.Equal(max * 3f, m.Corruption.Max, 3);
    }

    [Fact]
    public void A_tiny_one_keeps_its_small_body_and_its_meter()
    {
        var w = World(2);
        var m = Plain(w);
        w.Step(default);
        float radius = m.Radius, max = m.Corruption.Max;
        w.MakeElite(m, EliteMod.Tiny);
        w.Step(default);
        Assert.Equal(radius * EliteTuning.Tiny, m.Radius, 3);
        Assert.Equal(max, m.Corruption.Max, 3);
    }

    [Fact]
    public void A_cruel_one_hits_three_times_as_hard()
    {
        var w = World(2);
        var m = Plain(w);
        float hit = w.MurklingDamageScale(m);
        w.MakeElite(m, EliteMod.Cruel);
        Assert.Equal(hit * 3f, w.MurklingDamageScale(m), 3);
    }

    [Fact]
    public void A_vengeful_one_throws_its_ring_back_at_most_once_in_a_while()
    {
        var w = World(2);
        var m = Plain(w);
        w.MakeElite(m, EliteMod.Vengeful);
        int before = w.MurkShots.Count;
        w.DebugHitMurkling(m, m.Corruption.Max * 0.05f);
        Assert.Equal(before + EliteTuning.VengefulDrops, w.MurkShots.Count);
        for (int i = 0; i < 6; i++) w.Step(default);
        int after = w.MurkShots.Count;
        w.DebugHitMurkling(m, m.Corruption.Max * 0.05f);
        Assert.Equal(after, w.MurkShots.Count);
    }

    [Fact]
    public void A_regrowing_one_heals_faster_than_a_plain_one()
    {
        // (The same murkling in two worlds alike but for the modifier.)
        float After(bool regrowing)
        {
            var w = World(2);
            var m = Plain(w);
            if (regrowing) w.MakeElite(m, EliteMod.Regrowing);
            m.Corruption.Value = m.Corruption.Max * 0.5f;
            m.Corruption.Since = 0f;
            for (int i = 0; i < 180; i++) w.Step(default);
            return m.Corruption.Fraction;
        }
        float plain = After(false), regrows = After(true);
        Assert.True(regrows > plain + 0.05f, $"regrowing {regrows} against plain {plain}");
    }

    [Fact]
    public void A_splitting_one_breaks_into_two_lesser_plain_ones()
    {
        var w = World(2);
        var m = Plain(w);
        w.MakeElite(m, EliteMod.Splitting);
        int before = w.Murklings.Count(x => x.Alive);
        w.DebugFreeMurkling(m);
        w.Step(default);
        var pieces = w.Murklings.Where(x => x.Alive).ToList();
        Assert.Equal(before - 1 + EliteTuning.SplitInto, pieces.Count);
        Assert.All(pieces, x => Assert.Equal(EliteMod.None, x.Elite));
        Assert.Equal(EliteTuning.SplitInto, pieces.Count(x => x.Grade == MurkGrade.Lesser));
    }

    [Fact]
    public void A_spiteful_one_throws_a_ring_as_it_breaks()
    {
        var w = World(2);
        var m = Plain(w);
        w.MakeElite(m, EliteMod.Spiteful);
        int before = w.MurkShots.Count;
        w.DebugFreeMurkling(m);
        Assert.Equal(before + EliteTuning.SpitefulDrops, w.MurkShots.Count);
    }

    [Fact]
    public void An_elites_lumens_grow_with_its_tier_and_it_leaves_shells()
    {
        var w = World(2);
        var m = Plain(w);
        w.MakeElite(m, EliteMod.Armoured | EliteMod.Cruel);
        w.Step(default);
        int shells = w.Shells.Count;
        w.DebugHitMurkling(m, m.Corruption.Max * 2f);
        var freed = Assert.Single(w.Events, e => e.Type == PlaneEventType.MobDefeated);
        Assert.Equal(MurkThreatTuning.Reward[(int)m.Threat] * 3f, freed.Worth, 3);
        Assert.InRange(w.Shells.Count - shells, 2 * EliteTuning.ShellsMin, 2 * EliteTuning.ShellsMax);
    }
}
