using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;
using static InkDeep.Core.Tests.PearlOpticsTests;

namespace InkDeep.Core.Tests;

/// <summary>The six active pearls (docs/PEARLS.md, "Active"): what each does, what a use costs, and that its card says so.</summary>
public class PearlActiveTests
{
    static PlaneRun Run(params string[] pearls) => PearlOpticsTests.Run(pearls);

    static void Go(PlaneWorld w, float seconds, bool use = false, bool fire = false, Vector2 move = default)
    {
        for (int i = 0; i < (int)MathF.Round(seconds * PlaneWorld.TickRate); i++)
            w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = use && i == 0, Fire = fire, Move = move });
    }

    /// <summary>One as the dives have them, awake: of a size, striking with a dash (it does not cling).</summary>
    static Murkling Regular(PlaneWorld w, Vector2 off)
    {
        var m = Sleeper(w, off);
        (m.Kind, m.Grade, m.Full, m.Radius, m.Body) = (MurkKind.Basic, MurkGrade.Regular, 0.9f, 0.9f, 0.9f * MurkSizeTuning.BodyShare);
        w.DebugHitMurkling(m, 0.001f);
        return m;
    }

    [Theory]
    [InlineData("tide_pulse", 0.08f)]
    [InlineData("maelstrom", 0.2f)]
    [InlineData("maelstrom:easy_turn", 0.15f)]
    [InlineData("maelstrom:weightless_turn", 0.06f)]
    [InlineData("bubble_shield", 0.15f)]
    [InlineData("bubble_shield:thrifty_film", 0.1f)]
    [InlineData("daybreak", 0.25f)]
    [InlineData("daybreak:thrifty_dawn", 0.17f)]
    [InlineData("prism_pearl", 0.25f)]
    [InlineData("prism_pearl:thrifty_prism", 0.17f)]
    [InlineData("prism_pearl:pocket_prism", 0.08f)]
    [InlineData("sounding", 0.1f)]
    [InlineData("sounding:thrifty_ping", 0.07f)]
    public void Each_use_costs_its_own_lumens(string pearl, float cost)
    {
        var w = World(null, pearl);
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        float before = w.Lumens;
        Go(w, 0.1f, use: true);
        Assert.Contains(pearl.Split(':')[0], w.Run.Active!.Id);
        Assert.Equal(cost, w.ActiveCost, 4);
        Assert.Equal(cost, before - w.Lumens, 3);
        // Refused where it would take her last spark.
        w = World(null, pearl);
        w.Player.Hp = (cost + LumenTuning.BeamReserve) * LumenTuning.Hp - 0.3f;
        before = w.Player.Hp;
        w.Step(new PlaneInput { UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ActiveNotReady);
        Assert.Equal(before, w.Player.Hp);
    }

    [Theory]
    [InlineData("bubble_shield", 3f)]
    [InlineData("bubble_shield:thick_film", 4f)]
    [InlineData("bubble_shield:long_bubble", 7f)]
    public void The_bubble_keeps_hits_off_so_long(string pearl, float seconds)
    {
        var w = World(null, pearl);
        Go(w, seconds - 0.1f, use: true);
        Assert.False(w.DebugHurt(10f));
        Go(w, 0.2f);
        Assert.True(w.DebugHurt(10f));
    }

    [Fact]
    public void She_cannot_shoot_inside_the_bubble_unless_it_is_open()
    {
        int Shots(string pearl, float after, params string[] others)
        {
            var w = World(null, others.Append(pearl).ToArray());
            Go(w, 0.1f, use: true);
            int shots = 0;
            for (int i = 0; i < (int)(after * PlaneWorld.TickRate); i++)
            {
                w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
                shots += w.Events.Count(e => e.Type == PlaneEventType.Shot);
            }
            return shots;
        }
        Assert.Equal(0, Shots("bubble_shield", 2.7f));
        Assert.True(Shots("bubble_shield", 3.5f) > 0);
        Assert.True(Shots("bubble_shield:open_bubble", 2.7f) > 5);
        // A charge begun before it does not go off as it closes round her.
        var w = World(null, "pearl_diver", "bubble_shield");
        Go(w, 0.6f, fire: true);
        Go(w, 1f, use: true, fire: true);
        Assert.DoesNotContain(w.Shots, s => s.FromPlayer);
    }

    [Fact]
    public void Springy_Film_throws_off_what_touches_it()
    {
        float Away(string pearl)
        {
            var w = World(null, pearl);
            var m = Regular(w, new Vector2(-1.6f, 0f));
            float most = 0f;
            for (int i = 0; i < 60; i++)
            {
                w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = i == 0 });
                most = MathF.Max(most, Vector2.Distance(m.Position, w.Player.Position));
            }
            return most;
        }
        Assert.True(Away("bubble_shield:springy_film") > Away("bubble_shield") + 1f);
    }

    [Theory]
    [InlineData("daybreak", 12f, 3f)]
    [InlineData("daybreak:wide_dawn", 16f, 3f)]
    [InlineData("daybreak:long_dawn", 12f, 4.5f)]
    [InlineData("daybreak:high_noon", 25f, 3f)]
    [InlineData("daybreak:gentle_dawn", 12f, 3f)]
    public void Daybreak_stills_all_in_its_reach_and_wakes_the_sleepers_after(string pearl, float reach, float seconds)
    {
        var w = World(null, pearl);
        var near = Sleeper(w, new Vector2(0f, reach - 1f));
        var far = Sleeper(w, new Vector2(0f, reach + 4f));
        var awake = Regular(w, new Vector2(7f, 0f));
        Go(w, 0.05f, use: true);
        var stood = awake.Position;
        Go(w, seconds - 0.2f);
        Assert.InRange(Vector2.Distance(stood, awake.Position), 0f, 0.3f);
        Assert.False(near.Activated);
        Go(w, 0.4f);
        Assert.Equal(!pearl.EndsWith("gentle_dawn"), near.Activated);
        Assert.False(far.Activated);
        Go(w, 1f);
        Assert.True(Vector2.Distance(stood, awake.Position) > 0.5f);
    }

    [Theory]
    [InlineData("prism_pearl", 6f, 0.45f)]
    [InlineData("prism_pearl:long_prism", 9f, 0.45f)]
    [InlineData("prism_pearl:strong_prism", 6f, 0.6f)]
    [InlineData("prism_pearl:long_day", 15f, 0.45f)]
    public void Three_of_her_each_shoot_a_share_and_each_pays_for_it(string pearl, float seconds, float share)
    {
        var w = World(null, pearl);
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        Go(w, seconds - 0.1f, use: true);
        Assert.True(w.Prism);
        Go(w, 0.2f);
        Assert.False(w.Prism);

        w = World(null, pearl);
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        Go(w, 1f, use: true);
        w.Shots.Clear();
        float before = w.Lumens;
        var hers = new HashSet<PlaneShot>();
        for (int i = 0; i < 40; i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
            hers.UnionWith(w.Shots.Where(s => s.FromPlayer));
        }
        Assert.Equal(new[] { PrismHue.Deep, PrismHue.Gold, PrismHue.Pale }, hers.Select(s => s.Hue).Distinct().OrderBy(h => h));
        Assert.All(hers, s => Assert.Equal(PlaneCombatTuning.ShotDamage * share, s.Damage, 0.01f));
        Assert.Equal(hers.Count * LumenTuning.Shot * share, before - w.Lumens, 5);
    }

    [Fact]
    public void Any_of_the_three_can_be_touched()
    {
        bool Hurt(bool split)
        {
            var w = World(null, "prism_pearl");
            Go(w, 1f, use: split);
            // At the deep one's side: clear of where she herself is when she is not split.
            var m = Regular(w, w.PrismParts[0].Position - Start);
            m.Position = split ? w.PrismParts[0].Position + new Vector2(0f, -m.ShellRadius - 0.3f) : Start + new Vector2(-0.5f, -m.ShellRadius - 1.2f);
            (m.Aim, m.Dash, m.Velocity) = (Vector2.UnitY, 0.05f, Vector2.Zero);
            w.Step(new PlaneInput { Aim = Vector2.UnitX });
            return w.Events.Any(e => e.Type == PlaneEventType.PlayerHit);
        }
        Assert.True(Hurt(true));
        Assert.False(Hurt(false));
    }

    [Theory]
    [InlineData("sounding", 50f, true, 0f)]
    [InlineData("sounding:far_ping", 75f, true, 0f)]
    [InlineData("sounding:whole_chart", 10000f, true, 0f)]
    [InlineData("sounding:soft_ping", 50f, false, 0f)]
    [InlineData("sounding:marked", 50f, true, 10f)]
    public void Sounding_charts_round_her_and_turns_the_hunters_that_hear_it(string pearl, float reach, bool heard, float marks)
    {
        var w = World(null, pearl);
        var near = Sleeper(w, new Vector2(18f, 0f));
        var calm = Sleeper(w, new Vector2(0f, 18f), hunter: false);
        var far = Sleeper(w, new Vector2(25f, 0f));
        w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = true });
        var ping = Assert.Single(w.Events, e => e.Type == PlaneEventType.Sounded);
        Assert.Equal(reach, ping.Size);
        Assert.True(w.Map.SecretCharted);
        Assert.Equal(heard, near.Activated);
        Assert.False(calm.Activated);
        Assert.False(far.Activated);
        Assert.Equal(marks, far.Marked, 0.05f);
        Go(w, 9.8f);
        Assert.Equal(marks > 0f, far.Marked > 0f);
        Go(w, 0.4f);
        Assert.False(far.Marked > 0f);
    }

    [Theory]
    [InlineData("maelstrom")]
    [InlineData("tide_pulse")]
    [InlineData("bubble_shield:springy_film")]
    [InlineData("daybreak")]
    [InlineData("prism_pearl:strong_prism")]
    [InlineData("sounding:marked")]
    [InlineData("cast_off_light", true)]
    [InlineData("burning_glass", false, true)]
    [InlineData("afterglow", false, true)]
    [InlineData("regrowth", false, false, true)]
    public void A_dive_saved_in_the_middle_of_it_goes_on_the_same(string pearl, bool dash = false, bool lamp = false, bool hurt = false)
    {
        PlaneWorld New()
        {
            var world = World(null, pearl);
            // (A creature of the ink ahead, one beside her; the fauna's own dice start alike.)
            Regular(world, new Vector2(5f, 0f));
            Sleeper(world, new Vector2(0f, 6f));
            return world;
        }
        void Play(PlaneWorld w, int ticks, bool first)
        {
            for (int i = 0; i < ticks; i++)
                w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = dash ? -Vector2.UnitX : default, Beam = lamp, Fire = !lamp, UseActive = first && i == 5, Dash = dash && first && i == 5 });
        }
        var played = New();
        var anchors = played.SaveAnchors();
        Play(played, 8, true);
        if (hurt) played.DebugHurt(20f);
        Play(played, 40, false);
        byte[] saved = played.SaveState(anchors);
        var resumed = New();
        var mine = resumed.SaveAnchors();
        resumed.LoadState(mine, saved);
        Assert.Equal((played.Double?.Age, played.Dawn?.Age, played.Prism, played.Player.WhirlPhase), (resumed.Double?.Age, resumed.Dawn?.Age, resumed.Prism, resumed.Player.WhirlPhase));
        Assert.Equal((dash, pearl == "daybreak", pearl.StartsWith("prism")), (resumed.Double is not null, resumed.Dawn is not null, resumed.Prism));
        Play(played, 240, false);
        Play(resumed, 240, false);
        Assert.Equal((played.Player.Position, played.Player.Hp, played.Player.ShieldTimer), (resumed.Player.Position, resumed.Player.Hp, resumed.Player.ShieldTimer));
        Assert.Equal(played.Murklings.Select(m => (m.Position, m.Activated, m.Corruption.Value)), resumed.Murklings.Select(m => (m.Position, m.Activated, m.Corruption.Value)));
        Assert.Equal(played.Shots.Select(s => (s.Position, s.Hue)), resumed.Shots.Select(s => (s.Position, s.Hue)));
        Assert.Equal(played.SaveState(anchors), resumed.SaveState(mine));
    }

    [Fact]
    public void The_card_names_the_pearl_it_replaces_and_tells_both_prices()
    {
        var run = Run("tide_pulse");
        var card = PearlCard.Of(run, run.Catalog!["daybreak"]);
        var line = Assert.Single(card.Lines);
        Assert.Equal(("Lumens a use", "0.08", "0.25", false), (line.Name, line.Before, line.After, line.Better));
        Assert.Equal("Takes the place of Tide Pulse. 0.25 lumens a use; every sleeper it reaches wakes after.", card.Price);
        // A better copy of the one she has: what gets better.
        run = Run("bubble_shield");
        card = PearlCard.Of(run, run.Catalog!["bubble_shield:long_bubble"]);
        Assert.Contains(card.Lines, l => l is { Name: "It lasts", Before: "3 s", After: "7 s", Better: true });
        Assert.DoesNotContain("place", card.Price);
        // Every active pearl's price is in words, and other pearls' cards leave the button alone.
        foreach (var item in run.Catalog.Items.Where(i => i.Family == PearlFamily.Active)) Assert.Contains("lumens a use", ItemCaption.Price(item));
        Assert.DoesNotContain(PearlCard.Of(run, run.Catalog["triple_tentacle"]).Lines, l => l.Name == "Lumens a use");
    }
}
