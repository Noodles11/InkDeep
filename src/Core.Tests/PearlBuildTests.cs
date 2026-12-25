using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;
using static InkDeep.Core.Tests.PearlOpticsTests;

namespace InkDeep.Core.Tests;

/// <summary>The closed list of pearls and the four builds three of them make (docs/PEARLS.md): what each pays, and how she comes by them.</summary>
public class PearlBuildTests
{
    static PlaneRun Run(params string[] pearls) => PearlOpticsTests.Run(pearls);

    static void Go(PlaneWorld w, float seconds, bool use = false, bool fire = false, Action? each = null)
    {
        for (int i = 0; i < (int)MathF.Round(seconds * PlaneWorld.TickRate); i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = use && i == 0, Fire = fire });
            each?.Invoke();
        }
    }

    /// <summary>One as the dives have them, awake: of a size, striking with a dash (it does not cling).</summary>
    static Murkling Regular(PlaneWorld w, Vector2 off)
    {
        var m = Sleeper(w, off);
        (m.Kind, m.Grade, m.Full, m.Radius, m.Body) = (MurkKind.Basic, MurkGrade.Regular, 0.9f, 0.9f, 0.9f * MurkSizeTuning.BodyShare);
        w.DebugHitMurkling(m, 0.001f);
        return m;
    }

    [Fact]
    public void The_list_is_closed_at_thirty_two_each_with_its_price()
    {
        var catalog = Run().Catalog!;
        Assert.Equal(new[] { 12, 8, 6, 6 }, new[] { PearlFamily.Shots, PearlFamily.Optics, PearlFamily.Biology, PearlFamily.Active }
            .Select(f => catalog.Items.Count(i => i.Family == f)));
        Assert.Equal(32, catalog.Items.Count);
        Assert.All(catalog.Items, i => Assert.NotEmpty(ItemCaption.Price(i)));
        // Every one is to be had: found on a dive, or hers from the start.
        Assert.Equal(catalog.Items.Select(i => i.Id).OrderBy(i => i), PlaneRun.InPlay.Append(PlaneRun.StartingPearl).Distinct().OrderBy(i => i));
        // Four builds of three, four pairs.
        Assert.Equal(new[] { "light_storm", "lighthouse", "pacifist", "sniper" }, catalog.Synergies.Where(s => s.Requires.Count == 3).Select(s => s.Id).OrderBy(i => i));
        Assert.Equal(8, catalog.Synergies.Count);
        Assert.All(catalog.Synergies, s => Assert.False(string.IsNullOrWhiteSpace(s.Description)));
    }

    /// <summary>What her one shot, held so long before it is let go, takes off each creature in its way.</summary>
    static List<float> Struck(float held, bool asleep, params string[] pearls)
    {
        var w = World(null, pearls);
        foreach (float metres in new[] { 6f, 9f })
            if (asleep) Sleeper(w, new Vector2(metres, 0f));
            else Regular(w, new Vector2(metres, 0f));
        var dealt = new List<float>();
        void Note() => dealt.AddRange(w.Events.Where(e => e.Type is PlaneEventType.MobHit or PlaneEventType.MobDefeated).Select(e => e.Size));
        Go(w, held, fire: true, each: Note);
        Go(w, 1f, each: Note);
        return dealt;
    }

    [Fact]
    public void Sniper_doubles_a_full_charge_on_sleepers_alone()
    {
        string[] sniper = { "pearl_diver", "deep_lens", "swordfish_bill" }, two = { "pearl_diver", "swordfish_bill" };
        float plain = Struck(1.2f, true, two)[0];
        Assert.Equal(new[] { plain, plain }, Struck(1.2f, true, two));
        Assert.Equal(new[] { 2f * plain, 2f * plain }, Struck(1.2f, true, sniper));
        Assert.Equal(plain, Struck(1.2f, false, sniper)[0], 0.01f);
        Assert.Equal(Struck(0.1f, true, two)[0], Struck(0.1f, true, sniper)[0], 0.01f);
    }

    /// <summary>The most any of the pieces her shots split into has turned off rock, in a passage 3 m wide.</summary>
    static int Turns(params string[] pearls)
    {
        var w = World((_, y) => y is < 24 or > 26, pearls);
        w.Options.FastShots = true;
        Sleeper(w, new Vector2(5f, 0f));
        var pieces = new Dictionary<PlaneShot, (int Way, int Turns)>();
        void Follow()
        {
            foreach (var s in w.Shots.Where(s => s.FromPlayer && !s.Split))
            {
                int way = MathF.Sign(s.Velocity.Y);
                var was = pieces.TryGetValue(s, out var p) ? p : (Way: way, Turns: 0);
                pieces[s] = (way, was.Turns + (way != was.Way ? 1 : 0));
            }
        }
        Go(w, 0.1f, fire: true, each: Follow);
        Go(w, 1.5f, each: Follow);
        return pieces.Values.Max(p => p.Turns);
    }

    [Fact]
    public void Light_Storms_halves_bounce_too_and_a_volley_costs_three_shots()
    {
        Assert.Equal(1, Turns("triple_tentacle", "mirror_scale", "mitosis"));
        Assert.Equal(0, Turns("mirror_scale", "mitosis"));
        Assert.Equal(0, Turns("triple_tentacle", "mitosis"));
        Assert.Equal(3f * LumenTuning.Shot, GunSheet.Of(Run("triple_tentacle", "mirror_scale", "mitosis").Loadout, new Tuning()).Lumens, 5);
    }

    [Fact]
    public void Pacifists_wave_shakes_light_out_of_each_Murkling_once()
    {
        float Shaken(PlaneWorld w, bool use)
        {
            var seen = new Dictionary<LightSpeck, float>();
            foreach (var s in w.Specks) seen[s] = 0f;
            Go(w, 2f, use, each: () =>
            {
                foreach (var s in w.Specks) seen.TryAdd(s, s.Value);
            });
            return seen.Values.Sum();
        }
        var w = World(null, "tide_pulse", "slipstream", "lumen_magnet");
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        for (int i = 0; i < 3; i++) Regular(w, At(120f * i, 4f));
        Regular(w, new Vector2(30f, 0f));
        Assert.Equal(0.09f, Shaken(w, use: true), 0.001f);
        Assert.Equal(0f, Shaken(w, use: true), 0.001f);
        w = World(null, "tide_pulse", "slipstream");
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        Regular(w, new Vector2(4f, 0f));
        Assert.Equal(0f, Shaken(w, use: true), 0.001f);
    }

    [Fact]
    public void Lighthouses_beams_turn_on_after_the_whirl_and_hold_what_they_light()
    {
        var w = World(null, "split_beam", "mirror_light", "maelstrom");
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        var asleep = Sleeper(w, new Vector2(0f, 9f));
        Go(w, 2f + 2f * WhirlTuning.SpinUp + 0.5f, use: true);
        // (Her whirl is over: she aims where she likes, and her beams go round without her lamp held.)
        Assert.Equal(WhirlPhase.None, w.Player.WhirlPhase);
        Assert.Equal(1f, w.Player.Aim.X, 3);
        Assert.True(w.BeamOn);
        Assert.Equal(3, w.HerBeams.Count(b => b.Beam.Shining && w.BornOf(b.Beam) is null));
        var awake = Regular(w, new Vector2(-8f, 0f));
        Go(w, WhirlTuning.LighthouseHold);
        var stood = awake.Position;
        var ways = new HashSet<int>();
        Go(w, 2f, each: () => ways.Add((int)MathF.Floor(MathF.Atan2(w.BeamAim.Y, w.BeamAim.X) / (MathF.PI / 2f))));
        Assert.Equal(4, ways.Count);
        Assert.InRange(Vector2.Distance(stood, awake.Position), 0f, 0.05f);
        Assert.True(asleep.Activated);
        Go(w, WhirlTuning.Lighthouse);
        Assert.False(w.BeamOn);
        Assert.Equal(1f, w.BeamAim.X, 3);
        Assert.True(Vector2.Distance(stood, awake.Position) > 0.5f);

        w = World(null, "split_beam", "maelstrom");
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        Go(w, 2f + 2f * WhirlTuning.SpinUp + 0.5f, use: true);
        Assert.False(w.BeamOn);
    }

    [Fact]
    public void A_dive_saved_while_her_beams_turn_goes_on_the_same()
    {
        PlaneWorld New()
        {
            var world = World(null, "split_beam", "mirror_light", "maelstrom");
            world.Player.Hp = 1.5f * LumenTuning.Hp;
            Regular(world, new Vector2(-8f, 0f));
            return world;
        }
        var played = New();
        var anchors = played.SaveAnchors();
        Go(played, 5.5f, use: true);
        Assert.True(played.Player.Lighthouse > 0f);
        byte[] saved = played.SaveState(anchors);
        var resumed = New();
        var mine = resumed.SaveAnchors();
        resumed.LoadState(mine, saved);
        Go(played, 6f);
        Go(resumed, 6f);
        Assert.Equal(played.SaveState(anchors), resumed.SaveState(mine));
    }

    [Fact]
    public void A_pearl_that_goes_on_a_begun_build_is_offered_twice_as_often()
    {
        float Odds(string pearl, PearlClass cls, params string[] held)
        {
            var run = Run(held);
            return run.OfferWeight(pearl, cls) / run.Catalog![pearl].Weight;
        }
        Assert.Equal(1f, Odds("mitosis", PearlClass.Common));
        Assert.Equal(2f, Odds("mitosis", PearlClass.Common, "triple_tentacle"));
        Assert.Equal(2f, Odds("mitosis", PearlClass.Common, "triple_tentacle:closer_fan", "mirror_scale"));
        Assert.Equal(2f, Odds("slipstream", PearlClass.Common, "tide_pulse"));
        // (Tide Pulse is never offered: once she has given it up, nothing goes on Pacifist.)
        Assert.Equal(1f, Odds("slipstream", PearlClass.Common, "lumen_magnet"));
        Assert.Equal(2f, Odds("slipstream", PearlClass.Common, "lumen_magnet", "tide_pulse"));
        // The pairs do not count, nor a better copy of one she has.
        Assert.Equal(1f, Odds("pearl_diver", PearlClass.Common, "mitosis"));
        Assert.Equal(ItemPools.RepeatWeight, Odds("mitosis", PearlClass.Rare, "mitosis", "triple_tentacle"), 4);
    }

    [Fact]
    public void Half_the_relic_places_hold_a_pearl_and_the_others_shells()
    {
        int pearls = 0, shells = 0;
        const int Places = 160;
        for (int i = 0; i < Places; i++)
        {
            var w = World(null);
            (int before, int lay) = (w.Pearls.Count, w.Shells.Count);
            Assert.True(w.AddSeaPlace(PoiKind.Relic, new Vector2(30f, 30f), new Vector2(17f * i, 40f - 9f * i)) >= 0);
            int found = w.Shells.Count - lay;
            if (w.Pearls.Count > before) pearls++;
            else shells++;
            Assert.Equal(w.Pearls.Count > before, found == 0);
            if (found > 0) Assert.InRange(found, PlaneEconomyTuning.CacheMin, PlaneEconomyTuning.CacheMax);
        }
        Assert.InRange(pearls, Places * 0.4f, Places * 0.6f);
        Assert.Equal(Places, pearls + shells);
    }

    [Fact]
    public void A_dive_that_visits_every_place_meets_about_twenty_five_pearls()
    {
        const int Dives = 6;
        var free = new int[Dives];
        var paid = new int[Dives];
        System.Threading.Tasks.Parallel.For(0, Dives, k =>
        {
            ulong seed = (ulong)k * 7919UL + 101UL;
            var reef = FiniteReef.For(seed);
            var run = Run("tide_pulse");
            for (int depth = 1; depth <= InkDeep.Core.Run.Crossover.ApproachDepth; depth++)
            {
                var w = BiomeRuleTests.On(reef, depth, seed, run);
                foreach (var place in reef.Places(depth))
                {
                    w.AddSeaPlace(place.Kind, place.At - w.Map.SeaOrigin, place.At, facing: place.Facing);
                    // (She takes what lies free as she comes by it.)
                    free[k] += w.Pearls.Count;
                    foreach (var pearl in w.Pearls) run.Add(pearl.ItemId);
                    w.Pearls.Clear();
                }
                paid[k] += w.Stands.Count(s => s.Kind is StandKind.Pearl or StandKind.Deal);
            }
        });
        Assert.InRange(free.Average(), 13, 18);
        Assert.InRange(free.Average() + paid.Average(), 22, 29);
    }
}
