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

/// <summary>Pearl classes and their modifiers (docs/PEARLS.md, "Classes"): the odds, what is offered, and what each does.</summary>
public class PearlModifierTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneRun Run(params string[] pearls)
    {
        var run = new PlaneRun(Catalog.Value, new Tuning()) { Unlocked = new HashSet<string> { "spin_cycle" } };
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
        var world = new PlaneWorld(map, new Tuning(), Run(pearls), new PlaneOptions { Corruption = false, Glow = false, Gun = true, FastShots = true });
        world.Player.Hp = 150f;
        return world;
    }

    static readonly PlaneInput Fire = new() { Aim = Vector2.UnitX, Fire = true };

    static PlaneMob Target(PlaneWorld world, float ahead, float hp = 1000f)
    {
        var at = world.Player.Position + Vector2.UnitX * ahead;
        var mob = new PlaneMob { Position = at, Home = at, Hp = hp, Wait = 60f, Rng = new Rng(1) };
        world.Mobs.Add(mob);
        return mob;
    }

    /// <summary>Holds fire this many steps and lets go: the volley, and the lumens it cost.</summary>
    static (List<PlaneShot> Shots, float Cost) Volley(PlaneWorld w, int held = 1)
    {
        float before = w.Player.Hp;
        for (int i = 0; i < held; i++) w.Step(Fire);
        if (w.Shots.Count == 0) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        return (w.Shots.Where(s => s.FromPlayer).ToList(), (before - w.Player.Hp) / LumenTuning.Hp);
    }

    static float Total(PlaneWorld w, int held = 1) => Volley(w, held).Shots.Sum(s => s.Damage);

    /// <summary>What one volley takes off a creature this far ahead.</summary>
    static float Dealt(PlaneWorld w, float ahead, int held = 1, int steps = 60)
    {
        var mob = Target(w, ahead);
        Volley(w, held);
        for (int i = 0; i < steps; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        return 1000f - mob.Hp;
    }

    [Fact]
    public void Every_pearl_in_play_has_three_rare_and_two_legendary_modifiers()
    {
        var names = new HashSet<string>();
        foreach (string id in PlaneRun.InPlay)
        {
            var item = Catalog.Value[id];
            Assert.Equal(3, item.Modifiers.Count(m => m.Class == PearlClass.Rare));
            Assert.Equal(2, item.Modifiers.Count(m => m.Class == PearlClass.Legendary));
            foreach (var m in item.Modifiers)
            {
                Assert.True(names.Add(m.Name), $"{m.Name} twice");
                var found = Catalog.Value[$"{id}:{m.Id}"];
                Assert.Equal((id, m.Class, $"{id}:{m.Id}"), (found.Id, found.Class, found.Key));
                Assert.NotEmpty(ItemCaption.Modifier(m));
            }
        }
        Assert.Equal(105, names.Count);
    }

    [Fact]
    public void The_odds_follow_her_luck_and_more_of_it_never_makes_a_find_worse()
    {
        for (int luck = 0; luck <= 5; luck++)
        {
            var rolls = Enumerable.Range(0, 20000).Select(i => LuckTuning.ClassOf(new Rng((ulong)i).NextFloat(), luck)).ToList();
            Assert.Equal(LuckTuning.Rare[luck], rolls.Count(c => c == PearlClass.Rare) / 20000f, 0.02f);
            Assert.Equal(LuckTuning.Legendary[luck], rolls.Count(c => c == PearlClass.Legendary) / 20000f, 0.02f);
        }
        for (float roll = 0f; roll < 1f; roll += 0.001f)
            for (int luck = 0; luck < 5; luck++)
                Assert.True(LuckTuning.ClassOf(roll, luck + 1) >= LuckTuning.ClassOf(roll, luck));
        Assert.Equal(LuckTuning.ClassOf(0.5f, 5), LuckTuning.ClassOf(0.5f, 40));
    }

    [Fact]
    public void A_class_rolls_apart_from_the_level_s_own_rolls()
    {
        var classes = new HashSet<PearlClass>();
        for (ulong seed = 0; seed < 300; seed++)
        {
            Rng drawn = new(seed), picked = new(seed);
            var run = Run();
            string? found = run.Draw(drawn, c => run.Offer("treasure", Array.Empty<string>(), c));
            Assert.Equal(run.Pick(run.Offer("treasure", Array.Empty<string>()), picked), ItemDef.PearlOf(found!));
            Assert.Equal(picked.NextU64(), drawn.NextU64());
            classes.Add(run.ClassOf(found!));
        }
        Assert.Equal(3, classes.Count);
    }

    [Fact]
    public void A_unique_pearl_comes_back_only_in_a_higher_class_and_takes_the_place_of_hers()
    {
        var run = Run("hammerhead");
        Assert.False(run.CanOffer("hammerhead"));
        Assert.Equal(ItemPools.RepeatWeight, run.OfferWeight("hammerhead", PearlClass.Rare), 4);
        run.Add("hammerhead:tight_choke");
        Assert.Equal(new[] { "hammerhead:tight_choke" }, run.Items);
        Assert.False(run.CanOffer("hammerhead", PearlClass.Rare));
        Assert.True(run.CanOffer("hammerhead", PearlClass.Legendary));
        run.Add("hammerhead:double_load");
        Assert.Equal(new[] { "hammerhead:double_load" }, run.Items);
        Assert.False(run.CanOffer("hammerhead", PearlClass.Legendary));
        // (One laid out before she found the better one does not take it away.)
        run.Add("hammerhead");
        Assert.Equal(new[] { "hammerhead:double_load" }, run.Items);
        // No other lies beside one that lies about.
        Assert.DoesNotContain("longshot_lens", run.Offer("treasure", new[] { "longshot_lens:far_sight" }));
    }

    [Fact]
    public void Modifiers_add_up_to_their_limits()
    {
        var run = Run("hammerhead:double_load", "pearl_diver:sea_splitter", "triple_tentacle:three_suns");
        Assert.Equal(2f, run.Loadout.Boosted(Boost.Damage));
        Assert.Equal(0.9f, Run("hammerhead:feather_load", "sardine_run:endless_belt").Loadout.Boosted(Boost.Cost));
        Assert.Equal(0.6f, Run("hammerhead:quick_pump", "triple_tentacle:rapid_fan").Loadout.Boosted(Boost.Wait), 4);
        Assert.Equal(3f, Run("mirror_scale:gathering_force").Loadout.Growth(Boost.BounceDamage, 9));
    }

    [Fact]
    public void Shot_pearls_leave_her_beam_alone()
    {
        (float Range, float Half, int Rays, float Behind) Lit(params string[] pearls)
        {
            var w = World(pearls);
            Target(w, 4f);
            var behind = Target(w, 7f);
            for (int i = 0; i < 20; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
            return (w.Beam.Range, w.Beam.HalfAngle, w.HerBeams.Count(b => b.Beam.Shining), Vector2.Distance(w.Player.Position, w.BeamStop(w.Beam)));
        }
        var plain = Lit();
        foreach (var item in Catalog.Value.Items.Where(i => i.Family == PearlFamily.Shots))
            Assert.Equal(plain, Lit(item.Id));
    }

    [Fact]
    public void Named_combinations_take_a_pearl_of_any_class()
    {
        Assert.True(Run("pearl_diver:half_a_breath", "pistol_shrimp:great_bang").Loadout.Has("depth_charge"));
        Assert.True(Run("mirror_scale:pinball", "mitosis").Loadout.Has("cathedral"));
    }

    [Fact]
    public void A_modifier_leaves_her_beam_and_her_stats_alone()
    {
        foreach (string id in PlaneRun.InPlay)
        {
            var plain = Run(id).Loadout;
            foreach (var m in Catalog.Value[id].Modifiers)
            {
                var with = Run($"{id}:{m.Id}").Loadout;
                foreach (var stat in Enum.GetValues<Stat>()) Assert.Equal(plain.Stats[stat], with.Stats[stat]);
                foreach (var p in typeof(ShotSpec).GetProperties()) Assert.Equal(p.GetValue(plain.Shot), p.GetValue(with.Shot));
            }
        }
    }

    [Theory]
    [InlineData("hammerhead", "double_load", 2f, 1f)]
    [InlineData("hammerhead", "feather_load", 1.4f, 0.2f)]
    [InlineData("triple_tentacle", "three_suns", 1.75f, 1f)]
    [InlineData("double_helix", "twin_suns", 1.8f, 1f)]
    [InlineData("grenade_launcher", "white_heart", 2f, 1f)]
    [InlineData("swordfish_bill", "sharp_point", 1.2f, 1f)]
    [InlineData("cannonball", "leviathans_weight", 1.9f, 1f)]
    [InlineData("sardine_run", "endless_belt", 1f, 0.15f)]
    public void More_damage_costs_no_more_and_a_cheap_shot_costs_less(string pearl, string modifier, float damage, float cost)
    {
        PlaneWorld a = World(pearl), b = World($"{pearl}:{modifier}");
        var (plain, paid) = Volley(a);
        var (better, less) = Volley(b);
        Assert.Equal(plain.Count, better.Count);
        Assert.Equal(damage, better.Sum(s => s.Damage) / plain.Sum(s => s.Damage), 2);
        Assert.Equal(cost, less / paid, 0.02f);
    }

    [Theory]
    [InlineData("hammerhead", "long_barrel", 1.3f)]
    [InlineData("triple_tentacle", "long_fan", 1.3f)]
    [InlineData("double_helix", "long_coil", 2f)]
    [InlineData("grenade_launcher", "far_throw", 1.3f)]
    public void Longer_range(string pearl, string modifier, float longer) =>
        Assert.Equal(longer, Volley(World($"{pearl}:{modifier}")).Shots[0].Range / Volley(World(pearl)).Shots[0].Range, 2);

    [Fact]
    public void A_wait_is_shorter_by_its_whole_share()
    {
        int Volleys(string pearl)
        {
            var w = World(pearl);
            int n = 0;
            for (int i = 0; i < 20 * PlaneWorld.TickRate; i++)
            {
                w.Player.Hp = 150f;
                w.Step(Fire);
                n += w.Events.Count(e => e.Type == PlaneEventType.Shot);
            }
            return n;
        }
        Assert.Equal(1f / 0.8f, Volleys("hammerhead:quick_pump") / (float)Volleys("hammerhead"), 0.03f);
        Assert.Equal(1f / 0.6f, Volleys("triple_tentacle:rapid_fan") / (float)Volleys("triple_tentacle"), 0.03f);
    }

    [Fact]
    public void Overdrive_fires_half_again_as_fast_for_the_same_lumens_a_second()
    {
        (int Shots, float Cost) Spun(string pearl)
        {
            var w = World(pearl);
            for (int i = 0; i < 2 * PlaneWorld.TickRate; i++) w.Step(Fire);
            w.Player.Hp = 150f;
            int n = 0;
            for (int i = 0; i < 10 * PlaneWorld.TickRate; i++)
            {
                w.Step(Fire);
                n += w.Events.Count(e => e.Type == PlaneEventType.Shot);
            }
            return (n, 150f - w.Player.Hp);
        }
        var plain = Spun("sardine_run");
        var over = Spun("sardine_run:overdrive");
        Assert.Equal(1.5f, over.Shots / (float)plain.Shots, 0.03f);
        Assert.Equal(1f, over.Cost / plain.Cost, 0.03f);
    }

    [Fact]
    public void The_machine_gun_spins_up_sooner_and_strays_less()
    {
        int SpunUp(string pearl)
        {
            var w = World(pearl);
            int i = 0;
            while (w.Player.Spin < 0.999f) { w.Step(Fire); i++; }
            return i;
        }
        Assert.Equal(0.8f / 1.2f, SpunUp("sardine_run:quick_start") / (float)SpunUp("sardine_run"), 0.03f);
        Assert.InRange(Strays("sardine_run"), 4f, 6.01f);
        Assert.InRange(Strays("sardine_run:steady_mount"), 1.5f, 3.01f);
    }

    /// <summary>The farthest off her aim any of many shots leaves (degrees), before the gun's own scatter.</summary>
    static float Strays(string pearl)
    {
        var w = World(pearl);
        float most = 0f;
        for (int i = 0; i < 5 * PlaneWorld.TickRate; i++)
        {
            w.Player.Hp = 150f;
            w.Step(Fire);
            foreach (var s in w.Shots.Where(s => s.Age <= PlaneWorld.Dt))
                most = MathF.Max(most, MathF.Abs(MathF.Atan2(s.Velocity.Y, s.Velocity.X)) * 180f / MathF.PI);
        }
        return most;
    }

    [Fact]
    public void Tighter_spreads()
    {
        Assert.InRange(Strays("hammerhead"), 13f, 14f + GunTuning.Scatter);
        Assert.InRange(Strays("hammerhead:tight_choke"), 8f, 9f + GunTuning.Scatter);
        Assert.InRange(Strays("triple_tentacle"), 9f, 8f + GunTuning.Scatter);
        Assert.InRange(Strays("triple_tentacle:closer_fan"), 6f, 5f + GunTuning.Scatter);
    }

    [Fact]
    public void The_rifle_charges_sooner_and_pierces_from_half_a_charge()
    {
        int Full(string pearl)
        {
            var w = World(pearl);
            for (int i = 1; ; i++)
            {
                w.Step(Fire);
                if (w.Events.Any(e => e.Type == PlaneEventType.ChargeFull)) return i;
            }
        }
        Assert.Equal(60, Full("pearl_diver"), 1f);
        Assert.Equal(48, Full("pearl_diver:quick_draw"), 1f);
        Assert.Equal(24, Full("pearl_diver:half_a_breath"), 1f);
        Assert.Equal(Total(World("pearl_diver"), 70), Total(World("pearl_diver:half_a_breath"), 30), 2);
        Assert.False(Volley(World("pearl_diver"), 35).Shots[0].Pierce);
        Assert.True(Volley(World("pearl_diver:fine_needle"), 35).Shots[0].Pierce);
        Assert.False(Volley(World("pearl_diver:fine_needle"), 20).Shots[0].Pierce);
    }

    [Fact]
    public void The_helix_weaves_wider_and_flies_faster()
    {
        float Widest(string pearl)
        {
            var w = World(pearl);
            Volley(w);
            float most = 0f;
            for (int i = 0; i < 30; i++)
            {
                foreach (var s in w.Shots) most = MathF.Max(most, Vector2.Distance(s.Position, s.Line));
                w.Step(new PlaneInput { Aim = Vector2.UnitX });
            }
            return most;
        }
        Assert.InRange(Widest("double_helix"), 0.3f, 0.351f);
        Assert.InRange(Widest("double_helix:wide_weave"), 0.48f, 0.551f);
        Assert.Equal(1.3f, Volley(World("double_helix:swift_coil")).Shots[0].Speed0 / Volley(World("double_helix")).Shots[0].Speed0, 2);
    }

    [Theory]
    [InlineData("grenade_launcher", 2.6f)]
    [InlineData("grenade_launcher:wide_flash", 3.1f)]
    [InlineData("grenade_launcher:great_bloom", 4.2f)]
    public void A_grenade_s_blast(string pearl, float reach)
    {
        var w = World(pearl);
        Volley(w);
        for (int i = 0; i < 60; i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX });
            if (w.Events.FirstOrDefault(e => e.Type == PlaneEventType.GrenadeBurst) is { Size: > 0f } burst)
            {
                Assert.Equal(reach, burst.Size, 3);
                return;
            }
        }
        Assert.Fail("no burst");
    }

    [Fact]
    public void A_ricochet_loses_force_or_gains_it_at_its_bounces()
    {
        // Straight at the left wall and back: how often it turned, and its damage and range after the first turn.
        (int Bounces, float Damage, float Range) Off(string pearl)
        {
            var w = World(pearl);
            w.Player.Position = w.Player.PrevPosition = new Vector2(6f, 25f);
            w.Step(new PlaneInput { Aim = -Vector2.UnitX, Fire = true });
            var shot = w.Shots[0];
            float damage = shot.Damage, range = shot.Range;
            int left = shot.BouncesLeft;
            for (int i = 0; i < 60 && shot.BouncesLeft == left; i++) w.Step(new PlaneInput { Aim = -Vector2.UnitX });
            Assert.Equal(left - 1, shot.BouncesLeft);
            return (left, shot.Damage / damage, shot.Range / range);
        }
        Assert.Equal((1, 0.75f, 1f), Off("mirror_scale"));
        Assert.Equal(2, Off("mirror_scale:extra_bounce").Bounces);
        Assert.Equal(4, Off("mirror_scale:pinball").Bounces);
        Assert.Equal(1f, Off("mirror_scale:lively_bounce").Damage, 3);
        Assert.Equal(1.5f, Off("mirror_scale:gathering_force").Damage, 3);
        Assert.Equal(1.3f, Off("mirror_scale:second_wind").Range, 3);
    }

    [Fact]
    public void A_piercing_shot_gains_from_each_creature_it_passes()
    {
        float[] Passed(string pearl)
        {
            var w = World(pearl);
            var mobs = new[] { 4f, 6.5f, 9f }.Select(x => Target(w, x)).ToArray();
            Volley(w);
            for (int i = 0; i < 30; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
            return mobs.Select(m => 1000f - m.Hp).ToArray();
        }
        var plain = Passed("swordfish_bill");
        var lance = Passed("swordfish_bill:gathering_lance");
        Assert.True(plain[2] > 1f);
        Assert.Equal(new[] { 1f, 1.5f, 2f }, lance.Zip(plain, (a, b) => MathF.Round(a / b, 2)));
    }

    [Fact]
    public void A_critical_hit_strikes_as_often_as_it_says()
    {
        (float Often, float Most) Crits(string pearl)
        {
            var w = World(pearl);
            var mob = Target(w, 4f, 1e6f);
            var hits = new List<float>();
            for (int i = 0; i < 60 * PlaneWorld.TickRate; i++)
            {
                w.Player.Hp = 150f;
                mob.Position = mob.Home;
                mob.Hp = 1e6f;
                w.Step(Fire);
                hits.AddRange(w.Events.Where(e => e.Type == PlaneEventType.MobHit).Select(e => e.Size));
            }
            float least = hits.Min();
            return (hits.Count(h => h > least * 1.5f) / (float)hits.Count, hits.Max() / least);
        }
        var weak = Crits("swordfish_bill:weak_spot");
        Assert.Equal(0.1f, weak.Often, 0.05f);
        Assert.Equal(2f, weak.Most, 0.05f);
        var heart = Crits("swordfish_bill:heartseeker");
        Assert.Equal(0.25f, heart.Often, 0.08f);
        Assert.Equal(3f, heart.Most, 0.05f);
    }

    [Fact]
    public void Split_rounds_break_into_stronger_farther_narrower_or_more_pieces()
    {
        (int Count, float Share, float Range, float Off) Pieces(string pearl, params string[] more)
        {
            var w = World(more.Prepend(pearl).ToArray());
            Target(w, 4f);
            bool rifle = more.Contains("pearl_diver");
            var shot = Volley(w, rifle ? 70 : 1).Shots[0];
            for (int i = 0; i < 30 && w.Shots.All(s => s == shot); i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
            var pieces = w.Shots.Where(s => s != shot).ToList();
            return (pieces.Count, pieces[0].Damage / shot.Damage, pieces[0].Range,
                pieces.Max(s => MathF.Abs(MathF.Atan2(s.Velocity.Y, s.Velocity.X))) * 180f / MathF.PI);
        }
        var plain = Pieces("mitosis");
        Assert.Equal((2, 0.5f, 4f), (plain.Count, MathF.Round(plain.Share, 3), plain.Range));
        Assert.Equal(40f, plain.Off, 0.5f);
        Assert.Equal(0.65f, Pieces("mitosis:strong_halves").Share, 3);
        Assert.Equal(1f, Pieces("mitosis:whole_halves").Share, 3);
        Assert.Equal(6.5f, Pieces("mitosis:long_splinters").Range, 3);
        Assert.Equal(25f, Pieces("mitosis:narrow_split").Off, 0.5f);
        var shards = Pieces("mitosis:four_shards");
        Assert.Equal((4, 0.5f), (shards.Count, MathF.Round(shards.Share, 3)));
        // Pearl Necklace: a ring of 8, twice as many with Four Shards.
        Assert.Equal(8, Pieces("mitosis", "pearl_diver").Count);
        Assert.Equal(16, Pieces("mitosis:four_shards", "pearl_diver").Count);
    }

    [Fact]
    public void Concussion_rounds_bang_wider_and_harder()
    {
        (float Reach, float Damage) Bang(string pearl)
        {
            var w = World(pearl);
            // (Struck by the shot itself; beside it, by the bang alone.)
            Target(w, 4f);
            var beside = Target(w, 4f);
            beside.Position = beside.Home = beside.Position + new Vector2(0f, 1.6f);
            Volley(w);
            for (int i = 0; i < 20; i++)
            {
                w.Step(new PlaneInput { Aim = Vector2.UnitX });
                if (w.Events.FirstOrDefault(e => e.Type == PlaneEventType.Cavitation) is { Size: > 0f } bang) return (bang.Size, 1000f - beside.Hp);
            }
            throw new InvalidOperationException("no bang");
        }
        var plain = Bang("pistol_shrimp");
        Assert.Equal(0.5f, Bang("pistol_shrimp:wide_bang").Reach - plain.Reach, 3);
        Assert.Equal(1.8f, Bang("pistol_shrimp:great_bang").Reach - plain.Reach, 3);
        Assert.Equal(0.55f / 0.4f, Bang("pistol_shrimp:hard_bang").Damage / plain.Damage, 2);
        Assert.Equal(2.5f, Bang("pistol_shrimp:collapse").Damage / plain.Damage, 2);
    }

    [Theory]
    [InlineData("longshot_lens", 0.7f, 1.6f)]
    [InlineData("longshot_lens:spyglass", 0.7f, 1.9f)]
    [InlineData("longshot_lens:far_sight", 0.7f, 2.6f)]
    [InlineData("longshot_lens:near_lens", 1.2f, 1.6f)]
    [InlineData("longshot_lens:instant_focus", 1.6f, 1.6f)]
    public void The_lens(string pearl, float start, float most)
    {
        var (shots, cost) = Volley(World(pearl));
        Assert.Equal(Volley(World()).Cost, cost, 5);
        var w = World(pearl);
        var shot = Volley(w).Shots[0];
        float gained = shot.Damage / PlaneCombatTuning.ShotDamage;
        Assert.InRange(gained, start - 0.01f, MathF.Min(start + 0.09f * (shot.Traveled + 0.1f), most) + 0.01f);
        for (int i = 0; i < 60 && w.Shots.Contains(shot); i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        Assert.InRange(shot.Traveled, 27f, 60f);
        Assert.Equal(most, shot.Damage / PlaneCombatTuning.ShotDamage, 2);
    }

    [Fact]
    public void A_heavy_round_s_wave_reaches_farther_and_shoves_harder()
    {
        (float Reach, float Shove) Wave(string pearl)
        {
            var w = World(pearl);
            Target(w, 4f);
            var beside = Target(w, 4f);
            beside.Position = beside.Home = beside.Position + new Vector2(0f, 1.2f);
            Volley(w);
            for (int i = 0; i < 20; i++)
            {
                w.Step(new PlaneInput { Aim = Vector2.UnitX });
                if (w.Events.FirstOrDefault(e => e.Type == PlaneEventType.HeavyImpact) is { Size: > 0f } wave) return (wave.Size, beside.Knock.Length());
            }
            throw new InvalidOperationException("no wave");
        }
        var plain = Wave("cannonball");
        Assert.Equal(1.7f, plain.Reach, 3);
        Assert.Equal(2.4f, Wave("cannonball:wide_wave").Reach, 3);
        Assert.Equal(3.4f, Wave("cannonball:tidal_impact").Reach, 3);
        Assert.Equal(1.5f, Wave("cannonball:hard_landing").Shove / plain.Shove, 2);
        Assert.True(Wave("cannonball:tidal_impact").Shove > 2f * plain.Shove);
    }

    [Theory]
    [InlineData("maelstrom", 2f, 0.15f, 6f)]
    [InlineData("maelstrom:long_turn", 3f, 0.15f, 6f)]
    [InlineData("maelstrom:easy_turn", 2f, 0.11f, 6f)]
    [InlineData("maelstrom:weightless_turn", 2f, 0.04f, 6f)]
    [InlineData("maelstrom:wide_water", 2f, 0.15f, 7.5f)]
    [InlineData("maelstrom:great_maelstrom", 2f, 0.15f, 11f)]
    public void Maelstrom(string pearl, float seconds, float cost, float reach)
    {
        var w = World(pearl);
        Assert.Equal(cost, w.ActiveCost, 4);
        float before = w.Lumens;
        int full = 0;
        float farthest = 0f;
        for (int i = 0; i < 8 * PlaneWorld.TickRate; i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = i == 0 });
            if (w.WhirlPower >= 0.999f) full++;
            farthest = MathF.Max(farthest, w.WhirlReach);
        }
        Assert.Equal(cost, before - w.Lumens, 0.002f);
        Assert.Equal(seconds, full / (float)PlaneWorld.TickRate, 0.15f);
        Assert.Equal(reach, farthest, 2);
        // By hand it is the plain whirl.
        float hand = 0f;
        for (int i = 0; i < 3 * PlaneWorld.TickRate; i++)
        {
            hand += 14f * PlaneWorld.Dt;
            w.Step(new PlaneInput { Aim = new Vector2(MathF.Cos(hand), MathF.Sin(hand)) });
        }
        Assert.InRange(w.WhirlPower, 0.9f, 1f);
        Assert.Equal(6f, w.WhirlReach, 0.1f);
    }

    [Theory]
    [InlineData("pistol_shrimp", "pistol_shrimp:collapse")]
    [InlineData("swordfish_bill", "swordfish_bill:heartseeker")]
    [InlineData("longshot_lens", "longshot_lens:instant_focus")]
    [InlineData("hammerhead", "hammerhead:double_load")]
    public void A_grenade_takes_the_modifiers_of_her_other_pearls(string plain, string better)
    {
        float Best(string pearl) => Enumerable.Range(0, 24).Max(k =>
        {
            var w = World("grenade_launcher", pearl);
            for (int i = 0; i < k; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = i == 0 });
            // (One nearer for a piercing grenade to pass.)
            if (pearl.StartsWith("swordfish")) Target(w, 10f);
            // (A scatter of three falls short; the lens is weak nearer by.)
            return Dealt(w, pearl.StartsWith("hammerhead") ? 10f : pearl.StartsWith("longshot") ? 8f : 17f);
        });
        Assert.True(Best(better) > 1.2f * Best(plain), $"{Best(better)} against {Best(plain)}");
    }
}
