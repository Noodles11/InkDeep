using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>Each shot pearl's price (docs/PEARLS.md, "Shots"), the card that tells it before she takes one, and the taking.</summary>
public class PearlPriceTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static readonly string[] Shots = Catalog.Value.Items.Where(i => i.Family == PearlFamily.Shots).Select(i => i.Id).ToArray();

    static PlaneRun Run(params string[] pearls)
    {
        var run = new PlaneRun(Catalog.Value, new Tuning());
        foreach (string pearl in pearls) run.Add(pearl);
        return run;
    }

    /// <summary>An open square of water, 60 m a side, with nothing in it but her.</summary>
    static PlaneWorld World(params string[] pearls)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(14f, 25f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(51f, 25f), Radius = 4f });
        var world = new PlaneWorld(map, new Tuning(), Run(pearls), new PlaneOptions { Corruption = false, Glow = false, Gun = true, FastShots = true, RubyMurklings = true, BeamOnly = true, Hunters = true });
        world.Player.Hp = 150f;
        return world;
    }

    /// <summary>One volley, charged for <paramref name="held"/> steps with a rifle: its shots, and the lumens it cost.</summary>
    static (List<PlaneShot> Shots, float Cost) Volley(PlaneWorld w, int held = 1)
    {
        float before = w.Player.Hp;
        for (int i = 0; i < held; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
        if (w.Shots.Count == 0) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        return (w.Shots.Where(s => s.FromPlayer).ToList(), (before - w.Player.Hp) / LumenTuning.Hp);
    }

    static void Wait(PlaneWorld w, int steps)
    {
        for (int i = 0; i < steps; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
    }

    [Fact]
    public void A_fan_of_three_costs_twice_a_shot_and_flies_half_as_far()
    {
        var (shots, cost) = Volley(World("triple_tentacle"));
        Assert.Equal(3, shots.Count);
        Assert.All(shots, s => Assert.Equal(4.63f, s.Damage, 2));
        Assert.All(shots, s => Assert.Equal(18.3f, s.Range, 1));
        Assert.Equal(2f, cost / Volley(World()).Cost, 3);
    }

    [Fact]
    public void Split_rounds_cost_half_as_much_again()
    {
        float plain = Volley(World()).Cost;
        Assert.Equal(1.5f, Volley(World("mitosis")).Cost / plain, 3);
        Assert.Equal(3f, Volley(World("mitosis", "triple_tentacle")).Cost / plain, 3);
    }

    [Fact]
    public void Piercing_rounds_push_nothing_away()
    {
        (float Took, float Pushed) Hit(string? pearl)
        {
            var w = pearl is null ? World() : World(pearl);
            var at = w.Player.Position + Vector2.UnitX * 5f;
            var mob = new PlaneMob { Position = at, Home = at, Hp = 1000f, Wait = 60f, Rng = new Rng(1) };
            w.Mobs.Add(mob);
            var murk = new Murkling { Position = at + Vector2.UnitX * 4f, Bud = 0f };
            murk.Corruption.Max = murk.Corruption.Value = 1000f;
            w.Murklings.Add(murk);
            Volley(w);
            float pushed = 0f;
            for (int i = 0; i < 20; i++)
            {
                Wait(w, 1);
                pushed = MathF.Max(pushed, mob.Knock.Length());
            }
            return (1000f - mob.Hp, pushed);
        }
        var plain = Hit(null);
        var piercing = Hit("swordfish_bill");
        Assert.Equal(plain.Took, piercing.Took, 3);
        Assert.True(plain.Pushed > 1f, $"plain {plain.Pushed}");
        Assert.Equal(0f, piercing.Pushed);
        // (A charged round goes through what it hits too, and still shoves: only the pearl has the price.)
        Assert.All(Volley(World("swordfish_bill")).Shots, s => Assert.Equal(0f, s.Knock));
        var rifle = Assert.Single(Volley(World("pearl_diver"), 70).Shots);
        Assert.True(rifle.Pierce && rifle.Knock > 1f);
    }

    [Theory]
    [InlineData("pistol_shrimp", 5f, true)]
    [InlineData("pistol_shrimp", 7.5f, false)]
    [InlineData("mitosis", 5f, false)]
    public void Only_a_bang_wakes_sleepers_and_only_within_six_metres(string pearl, float aside, bool wakes)
    {
        var w = World(pearl);
        // Its bang is at the end of its range: 33 m ahead.
        var end = w.Player.Position + new Vector2(5f, 0f);
        var target = new PlaneMob { Position = end, Home = end, Hp = 1000f, Wait = 60f, Rng = new Rng(1) };
        w.Mobs.Add(target);
        var sleeper = new Murkling { Position = end + Vector2.UnitY * aside, Bud = 0f };
        w.Murklings.Add(sleeper);
        Volley(w);
        Wait(w, 12);
        Assert.True(target.Hp < 1000f);
        Assert.Equal(wakes, sleeper.Activated);
    }

    /// <summary>Every shot pearl alone and with each other one: what the card says is what the gun does.</summary>
    [Fact]
    public void The_card_says_what_the_gun_does()
    {
        var loadouts = new List<string[]> { Array.Empty<string>() };
        foreach (string a in Shots)
        {
            loadouts.Add([a]);
            loadouts.AddRange(Shots.Where(b => string.CompareOrdinal(a, b) < 0).Select(b => new[] { a, b }));
            loadouts.AddRange(Catalog.Value[a].Modifiers.Select(m => new[] { ItemDef.KeyOf(a, m) }));
        }
        foreach (var pearls in loadouts)
        {
            string of = string.Join(" + ", pearls);
            var gun = GunSheet.Of(Run(pearls).Loadout, new Tuning());
            var w = World(pearls);
            var (shots, cost) = Volley(w);
            void Same(float says, float does, string what, float off = 0.02f) =>
                Assert.True(MathF.Abs(says - does) <= off * MathF.Max(MathF.Abs(does), 1e-3f), $"{of}, {what}: the card says {says}, the gun does {does}");
            Assert.InRange(shots.Count, gun.Least, gun.Most);
            // (A cloud of pellets varies: the card tells the middle of it.)
            // (String of Pearls charges its very first round a little too.)
            float vary = gun.Most > gun.Least ? 0.12f : w.Run.Loadout.Has("string_of_pearls") ? 0.03f : 0.02f;
            // (The least press of a rifle already charges it a little.)
            float charge = 1f + (PlaneCombatTuning.ChargeDamage - 1f) * (gun.ChargeTime > 0f ? PlaneWorld.Dt / gun.ChargeTime : 0f);
            if (gun.ChargeTime <= 0f || !gun.Grenades)
            {
                Same(gun.Damage, w.LastVolleyDamage / charge, "damage", vary);
                Same(gun.Lumens, cost / charge, "lumens", vary);
                Same(gun.Wait, w.Player.ShotWait, "wait", vary + 0.05f);
            }
            Same(gun.Range, shots[0].Range, "range", 0.04f);
            if (!gun.Grenades) Assert.Equal(gun.Pierces, shots[0].Pierce);
            Assert.Equal(gun.Bounces, shots[0].BouncesLeft);
            Assert.Equal(gun.Pushes, shots[0].Knock > 0f || gun.Grenades);
            if (gun.ChargeTime <= 0f) continue;
            // Held to the full.
            w = World(pearls);
            (shots, _) = Volley(w, (int)(gun.ChargeTime * PlaneWorld.TickRate) + 5);
            Same(gun.FullDamage, w.LastVolleyDamage, "full damage", vary);
            Same(gun.FullRange, shots[0].Range, "full range", 0.04f);
        }
    }

    [Fact]
    public void The_card_tells_what_changes_and_which_way()
    {
        var card = PearlCard.Of(Run(), Catalog.Value["triple_tentacle"]);
        Assert.Equal(new[]
        {
            ("Lumens per 100 volleys", "0.05", "0.10", false),
            ("Range", "33 m", "18 m", false),
            ("Damage a volley", "10", "14", true),
            ("Wait between volleys", "0.22 s", "0.26 s", false),
        }, card.Lines.Select(l => (l.Name, l.Before, l.After, l.Better)));
        Assert.Contains("light", card.Price);
        // Never more than five, and always both what is better and what it costs.
        foreach (string id in Shots)
            foreach (string held in Shots)
            {
                var lines = PearlCard.Of(Run(held), Catalog.Value[id]).Lines;
                Assert.True(lines.Count <= PearlCard.Most, $"{id} with {held}: {lines.Count}");
                if (id == held) Assert.Empty(lines);
            }
        foreach (string id in Shots)
        {
            var one = PearlCard.Of(Run(), Catalog.Value[id]);
            Assert.True(one.Lines.Any(l => l.Better) && one.Lines.Any(l => !l.Better), id);
            Assert.False(string.IsNullOrWhiteSpace(one.Price), id);
        }
    }

    [Fact]
    public void A_better_copy_is_told_against_the_one_she_holds()
    {
        var card = PearlCard.Of(Run("triple_tentacle"), Catalog.Value["triple_tentacle:three_suns"]);
        var line = Assert.Single(card.Lines);
        Assert.Equal(("Damage a volley", "14", "24", true), (line.Name, line.Before, line.After, line.Better));
        // One she would not take (hers is the better) changes nothing.
        Assert.Empty(PearlCard.Of(Run("triple_tentacle:three_suns"), Catalog.Value["triple_tentacle:long_fan"]).Lines);
    }

    [Fact]
    public void The_card_names_the_synergies_it_leads_to()
    {
        Assert.Contains("Cathedral: 1 of 2 (needs Split Rounds)", PearlCard.Of(Run(), Catalog.Value["mirror_scale"]).Builds);
        // One it makes says what it does.
        Assert.Contains("Cathedral: complete. A shot's first guaranteed ricochet forks into two weaker rounds.", PearlCard.Of(Run("mitosis"), Catalog.Value["mirror_scale"]).Builds);
        Assert.Contains("Light Storm: 2 of 3 (needs Split Rounds)", PearlCard.Of(Run("mirror_scale"), Catalog.Value["triple_tentacle"]).Builds);
    }

    [Fact]
    public void She_takes_a_pearl_by_staying_at_it()
    {
        var w = World();
        var pearl = new PlanePearl { ItemId = "mitosis", Position = w.Player.Position + Vector2.UnitX * 5f };
        w.Pearls.Add(pearl);
        void At(Vector2 at, float seconds)
        {
            for (int i = 0; i < (int)MathF.Round(seconds * PlaneWorld.TickRate); i++)
            {
                w.Player.Position = w.Player.PrevPosition = at;
                w.Player.Velocity = Vector2.Zero;
                w.Step(default);
            }
        }
        var away = w.Player.Position;
        // Brushed past, it stays; the ring empties again, slowly.
        At(pearl.Position, 0.5f);
        Assert.False(pearl.Absorbing);
        float held = pearl.Hold;
        Assert.Equal(0.5f, held, 0.03f);
        At(away, 0.1f);
        Assert.InRange(pearl.Hold, held - 0.12f, held - 0.05f);
        At(away, 1f);
        Assert.Equal(0f, pearl.Hold);
        At(pearl.Position, 0.55f);
        Assert.False(pearl.Absorbing);
        At(pearl.Position, 0.1f);
        Assert.True(pearl.Absorbing);
    }

    [Fact]
    public void Of_two_pearls_in_reach_only_the_nearer_fills()
    {
        var w = World();
        var near = new PlanePearl { ItemId = "mitosis", Position = w.Player.Position + Vector2.UnitX * 0.3f };
        var far = new PlanePearl { ItemId = "mirror_scale", Position = w.Player.Position - Vector2.UnitX * 0.7f };
        w.Pearls.Add(far);
        w.Pearls.Add(near);
        for (int i = 0; i < PlaneWorld.TickRate / 2; i++) w.Step(default);
        Assert.Equal(0f, far.Hold);
        Assert.True(near.Hold > 0.4f);
    }
}
