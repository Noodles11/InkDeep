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

/// <summary>The optics pearls (docs/PEARLS.md, "Optics"): what each makes of her beam, and what it costs her.</summary>
public class PearlOpticsTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    internal static readonly Vector2 Start = new(14f, 25f);

    internal static PlaneRun Run(params string[] pearls)
    {
        var run = new PlaneRun(Catalog.Value, new Tuning());
        foreach (string pearl in pearls)
        {
            Assert.True(Catalog.Value.Contains(pearl), pearl);
            run.Add(pearl);
        }
        return run;
    }

    /// <summary>Open water 60 m a side; rock where <paramref name="rock"/> says so.</summary>
    internal static PlaneWorld World(Func<int, int, bool>? rock, params string[] pearls)
    {
        var map = new LevelMap(60);
        for (int y = 0; y < map.Samples; y++)
            for (int x = 0; x < map.Samples; x++) map[x, y] = rock?.Invoke(x, y) == true ? 4f : -4f;
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = Start, Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(51f, 55f), Radius = 4f });
        var world = new PlaneWorld(map, new Tuning(), Run(pearls),
            new PlaneOptions { Corruption = true, Glow = false, Gun = true, RubyMurklings = true, BeamOnly = true, Hunters = true, BeamBurn = 0f, LightFades = true, Specks = true, LumenGrowth = true, Leeches = false });
        world.Murklings.Clear();
        world.Player.Hp = 150f;
        return world;
    }

    internal static Murkling Sleeper(PlaneWorld w, Vector2 off, bool hunter = true)
    {
        var m = new Murkling { Position = Start + off, Bud = 0f, Hunter = hunter };
        w.Murklings.Add(m);
        return m;
    }

    static void Step(PlaneWorld w, float seconds, bool lamp = true, Vector2? aim = null, Action? each = null)
    {
        for (int i = 0; i < (int)MathF.Round(seconds * PlaneWorld.TickRate); i++)
        {
            w.Step(new PlaneInput { Aim = aim ?? Vector2.UnitX, Beam = lamp });
            each?.Invoke();
        }
    }

    internal static Vector2 At(float degrees, float metres) =>
        new Vector2(MathF.Cos(degrees * MathF.PI / 180f), MathF.Sin(degrees * MathF.PI / 180f)) * metres;

    /// <summary>Her own rays (none born on rock): each one's angle off her aim, reach, width and brightness against her plain beam's.</summary>
    static List<(float Degrees, float Reach, float Width, float Bright)> Rays(params string[] pearls)
    {
        var plain = World(null);
        Step(plain, 0.1f);
        float worth = plain.HerBeams.First().Shots;
        var w = World(null, pearls);
        Step(w, 0.1f);
        return w.HerBeams.Where(b => b.Beam.Shining && w.BornOf(b.Beam) is null).Select(b => (
            MathF.Round(MathF.Atan2(b.Beam.Direction.Y, b.Beam.Direction.X) * 180f / MathF.PI), MathF.Round(b.Beam.Range / plain.Beam.Range, 2),
            MathF.Round(b.Beam.HalfAngle / plain.Beam.HalfAngle, 2), MathF.Round(b.Shots / worth, 2))).OrderBy(r => MathF.Abs(r.Item1)).ThenBy(r => r.Item1).ToList();
    }

    [Theory]
    [InlineData("deep_lens", 1.6f, 0.5f)]
    [InlineData("deep_lens:long_throw", 1.9f, 0.5f)]
    [InlineData("deep_lens:soft_edge", 1.6f, 0.65f)]
    [InlineData("deep_lens:lighthouse_lens", 2.4f, 0.5f)]
    [InlineData("deep_lens:open_lens", 1.6f, 1f)]
    [InlineData("ember_glass", 0.7f, 1f)]
    [InlineData("ember_glass:long_ember", 0.85f, 1f)]
    [InlineData("ember_glass:true_red", 1f, 1f)]
    public void A_lens_makes_her_one_beam_longer_or_shorter(string pearl, float reach, float width) =>
        Assert.Equal(new[] { (0f, reach, width, 1f) }, Rays(pearl));

    [Theory]
    [InlineData("split_beam", 50f, 0.75f, 0.6f)]
    [InlineData("split_beam:bright_thirds", 50f, 0.75f, 0.75f)]
    [InlineData("split_beam:long_thirds", 50f, 1f, 0.6f)]
    [InlineData("split_beam:wide_fan", 80f, 0.75f, 0.6f)]
    [InlineData("split_beam:whole_light", 50f, 0.75f, 1f)]
    public void Split_Beam_shines_three_ways(string pearl, float side, float reach, float bright) =>
        Assert.Equal(new[] { (0f, reach, 1f, bright), (-side, reach, 1f, bright), (side, reach, 1f, bright) }, Rays(pearl));

    [Fact]
    public void Five_Ways_shines_five()
    {
        Assert.Equal(new[] { 0f, -50f, 50f, -100f, 100f }, Rays("split_beam:five_ways").Select(r => r.Degrees));
        Assert.All(Rays("split_beam:five_ways"), r => Assert.Equal(0.6f, r.Bright));
    }

    [Theory]
    [InlineData("stern_light", 0.75f, 0.75f, 0.6f)]
    [InlineData("stern_light:bright_stern", 0.75f, 0.75f, 0.8f)]
    [InlineData("stern_light:long_stern", 0.75f, 1f, 0.6f)]
    [InlineData("stern_light:even_keel", 0.9f, 0.75f, 0.6f)]
    [InlineData("stern_light:two_bows", 0.75f, 0.75f, 1f)]
    public void Stern_Light_shines_behind_her_and_shortens_her_beam(string pearl, float front, float reach, float bright) =>
        Assert.Equal(new[] { (0f, front, 1f, 1f), (180f, reach, 1f, bright) }, Rays(pearl).Select(r => (MathF.Abs(r.Degrees), r.Reach, r.Width, r.Bright)));

    [Fact]
    public void Broadside_shines_to_her_sides_too() =>
        Assert.Equal(new[] { 0f, 90f, 90f, 180f }, Rays("stern_light:broadside").Select(r => MathF.Abs(r.Degrees)));

    [Fact]
    public void Optics_pearls_work_together()
    {
        var rays = Rays("split_beam", "stern_light", "deep_lens");
        Assert.Equal(4, rays.Count);
        Assert.Equal((0f, 0.9f, 0.5f, 0.6f), rays[0]);
        Assert.Equal((1.2f, 0.5f, 0.6f), (rays[1].Reach, rays[1].Width, rays[1].Bright));
        Assert.Equal((1.2f, 0.5f, 0.6f), (rays[3].Reach, rays[3].Width, rays[3].Bright));
    }

    [Theory]
    [InlineData(null, 1f)]
    [InlineData("deep_lens", 1f)]
    [InlineData("deep_lens:clear_water", 0.8f)]
    [InlineData("split_beam", 1f)]
    [InlineData("mirror_light", 1.25f)]
    [InlineData("mirror_light:cool_glass", 1.1f)]
    [InlineData("mirror_light:perfect_mirror", 1f)]
    [InlineData("ghost_light", 1.25f)]
    [InlineData("ghost_light:thrifty_ghost", 1.1f)]
    [InlineData("afterglow", 1.2f)]
    [InlineData("afterglow:thrifty_glow", 1.08f)]
    [InlineData("ember_glass:low_fire", 0.8f)]
    public void Her_lamp_uses_her_light_as_fast_as_the_pearl_says(string? pearl, float fade)
    {
        var w = World(null, pearl is null ? Array.Empty<string>() : new[] { pearl });
        float before = w.Player.Hp;
        Step(w, 1f);
        Assert.Equal(LumenTuning.FadeAt(1) * LumenTuning.Hp * fade, before - w.Player.Hp, 3);
    }

    [Fact]
    public void Faster_fades_add_up_and_never_put_her_out()
    {
        var w = World(null, "mirror_light", "ghost_light", "afterglow");
        float before = w.Player.Hp;
        Step(w, 1f);
        Assert.Equal(LumenTuning.FadeAt(1) * LumenTuning.Hp * 1.7f, before - w.Player.Hp, 3);
        w.Player.Hp = LumenTuning.ReserveHp + 0.01f;
        Step(w, 5f);
        Assert.Equal(LumenTuning.ReserveHp, w.Player.Hp, 3);
    }

    /// <summary>How long her light must rest on a sleeper here to wake it (s; none within ten: NaN).</summary>
    static float WakesAfter(Vector2 off, Func<int, int, bool>? rock, Vector2 aim, params string[] pearls)
    {
        var w = World(rock, pearls);
        var m = Sleeper(w, off);
        for (int i = 1; i <= 10 * PlaneWorld.TickRate; i++)
        {
            m.Position = Start + off;
            w.Step(new PlaneInput { Aim = aim, Beam = true });
            if (m.Activated) return i / (float)PlaneWorld.TickRate;
        }
        return float.NaN;
    }

    [Fact]
    public void A_weaker_beam_wakes_a_sleeper_slower()
    {
        float plain = WakesAfter(At(0f, 7f), null, Vector2.UnitX);
        Assert.InRange(plain, 0.4f, 2.1f);
        Assert.Equal(plain / 0.6f, WakesAfter(At(0f, 7f), null, Vector2.UnitX, "split_beam"), 0.06f);
        Assert.Equal(plain / 0.6f, WakesAfter(At(50f, 7f), null, Vector2.UnitX, "split_beam"), 0.06f);
        Assert.Equal(plain, WakesAfter(At(50f, 7f), null, Vector2.UnitX, "split_beam:whole_light"), 0.06f);
        Assert.Equal(plain / 0.8f, WakesAfter(At(180f, 7f), null, Vector2.UnitX, "stern_light:bright_stern"), 0.06f);
        Assert.Equal(float.NaN, WakesAfter(At(180f, 7f), null, Vector2.UnitX));
    }

    // Rock from x = 20 on: her beam at 45° to it comes back off it, up and to the left.
    static bool Wall(int x, int y) => x >= 20;

    [Fact]
    public void Mirror_Light_shows_and_wakes_what_is_round_the_corner()
    {
        var aim = Vector2.Normalize(new Vector2(1f, 1f));
        var round = new Vector2(2f, 9f);
        Assert.Equal(float.NaN, WakesAfter(round, Wall, aim));
        float plain = WakesAfter(At(0f, 4f), null, Vector2.UnitX);
        Assert.Equal(plain / 0.6f, WakesAfter(round, Wall, aim, "mirror_light"), 0.06f);
        Assert.Equal(plain / 0.8f, WakesAfter(round, Wall, aim, "mirror_light:clean_mirror"), 0.06f);
        Assert.Equal(plain, WakesAfter(round, Wall, aim, "mirror_light:perfect_mirror"), 0.06f);
    }

    [Theory]
    [InlineData("mirror_light", 1)]
    [InlineData("mirror_light:second_mirror", 2)]
    [InlineData("mirror_light:hall_of_mirrors", 4)]
    public void A_mirror_reflects_so_many_times(string pearl, int times)
    {
        // (A narrow passage, its walls 3 m either side of her.)
        var w = World((x, y) => y is <= 21 or >= 28, pearl);
        Step(w, 0.1f, aim: Vector2.Normalize(new Vector2(1f, 2f)));
        Assert.Equal(times, w.Born.Count(b => b.Word == PathWord.Bounce));
    }

    [Theory]
    [InlineData("ghost_light", 2, 0.5f)]
    [InlineData("ghost_light:bright_ghost", 2, 0.75f)]
    [InlineData("ghost_light:solid_ghost", 2, 1f)]
    [InlineData("ghost_light", 4, 0f)]
    [InlineData("ghost_light:thick_walls", 4, 0.5f)]
    [InlineData("ghost_light:thick_walls", 7, 0f)]
    [InlineData("ghost_light:through_the_reef", 7, 0.5f)]
    public void Ghost_Light_passes_through_a_wall_that_thin(string pearl, int thick, float share)
    {
        bool Rock(int x, int y) => x >= 17 && x < 17 + thick;
        var beyond = new Vector2(4f + thick + 2f, 0f);
        Assert.Equal(float.NaN, WakesAfter(beyond, Rock, Vector2.UnitX));
        float plain = WakesAfter(beyond, null, Vector2.UnitX);
        Assert.Equal(share > 0f ? plain / share : float.NaN, WakesAfter(beyond, Rock, Vector2.UnitX, pearl), 0.08f);
    }

    [Theory]
    [InlineData("afterglow", 2.5f)]
    [InlineData("afterglow:long_glow", 4f)]
    [InlineData("afterglow:lasting_light", 8f)]
    public void Afterglow_stays_where_her_beam_ended_and_shows_without_waking(string pearl, float life)
    {
        var w = World(Wall, pearl);
        Step(w, 0.2f);
        var sleeper = Sleeper(w, new Vector2(5f, 0f));
        Assert.NotEmpty(w.Pools);
        Step(w, life - 0.5f, lamp: false, each: () => sleeper.Position = Start + new Vector2(5f, 0f));
        Assert.True(sleeper.Illuminated);
        Assert.False(sleeper.Activated);
        Step(w, 0.6f, lamp: false);
        Assert.Empty(w.Pools);
        Assert.False(sleeper.Illuminated);
    }

    [Fact]
    public void Wide_Pools_are_half_again_as_wide_and_Warm_Pools_slow_a_hunter()
    {
        float Reach(string pearl)
        {
            var w = World(Wall, pearl);
            Step(w, 0.2f);
            return w.Pools[0].Reach;
        }
        Assert.Equal(Reach("afterglow") * 1.5f, Reach("afterglow:wide_pools"), 3);
        float Speed(string pearl)
        {
            var w = World(Wall, pearl);
            Step(w, 0.2f);
            return w.MurkSwimSpeed(Sleeper(w, new Vector2(5f, 0f)));
        }
        Assert.Equal(Speed("afterglow") * 0.6f, Speed("afterglow:warm_pools"), 3);
    }

    /// <summary>Her lamp held on one creature: when it begins to burn, how much of its corruption it takes in the end, and the lumens a point of it costs.</summary>
    static (float From, float Share, float Seconds, float Cost, bool Awake) Burn(string pearl)
    {
        var w = World(null, pearl);
        var m = Sleeper(w, new Vector2(5f, 0f), hunter: false);
        float from = 0f, last = 0f, before = 0f, value = m.Corruption.Max;
        bool awake = false;
        Step(w, 12f, each: () =>
        {
            m.Position = Start + new Vector2(5f, 0f);
            m.Shaken = 1f;
            float t = w.Tick / (float)PlaneWorld.TickRate;
            if (m.Corruption.Value < value)
            {
                if (from == 0f) (from, awake) = (t, m.Activated);
                last = t;
            }
            value = m.Corruption.Value;
            w.Player.Position = Start;
            before += (150f - w.Player.Hp) / LumenTuning.Hp;
            w.Player.Hp = 150f;
        });
        float taken = m.Corruption.Max - value;
        float fade = LumenTuning.FadeAt(1) * 12f + LumenTuning.Beam * 12f;
        return (from, taken / m.Corruption.Max, last - from, taken > 0f ? (before - fade) / taken : 0f, awake);
    }

    [Theory]
    [InlineData("burning_glass", 1.5f, 0.3f, 3f)]
    [InlineData("burning_glass:quick_focus", 1f, 0.3f, 3f)]
    [InlineData("burning_glass:hot_point", 1.5f, 0.3f, 2.14f)]
    [InlineData("burning_glass:noon_sun", 1.5f, 0.3f, 1.5f)]
    [InlineData("burning_glass:full_burn", 1.5f, 0.6f, 6f)]
    public void Burning_Glass_burns_what_she_holds_her_beam_on(string pearl, float focus, float share, float seconds)
    {
        var burn = Burn(pearl);
        Assert.Equal(focus, burn.From, 0.05f);
        Assert.Equal(share, burn.Share, 0.005f);
        Assert.Equal(seconds, burn.Seconds, 0.1f);
        Assert.True(burn.Awake);
        Assert.Equal(LumenTuning.Shot / PlaneCombatTuning.ShotDamage, burn.Cost, LumenTuning.Shot / PlaneCombatTuning.ShotDamage * 0.15f);
    }

    [Theory]
    [InlineData("burning_glass", false)]
    [InlineData("burning_glass:steady_hand", true)]
    public void A_steady_hand_keeps_its_focus_a_moment_off_the_creature(string pearl, bool keeps)
    {
        var w = World(null, pearl);
        var m = Sleeper(w, new Vector2(5f, 0f), hunter: false);
        void Hold() => (m.Position, m.Shaken) = (Start + new Vector2(5f, 0f), 1f);
        Step(w, 1.4f, each: Hold);
        Step(w, 0.4f, aim: -Vector2.UnitX, each: Hold);
        Step(w, 0.3f, each: Hold);
        Assert.Equal(keeps, m.Corruption.Value < m.Corruption.Max);
    }

    [Fact]
    public void A_burn_that_finishes_a_creature_frees_it()
    {
        var w = World(null, "burning_glass");
        var m = Sleeper(w, new Vector2(5f, 0f), hunter: false);
        w.Step(default);
        m.Corruption.Value = m.Corruption.Max * 0.05f;
        Step(w, 3f, each: () => (m.Position, m.Shaken) = (Start + new Vector2(5f, 0f), 1f));
        Assert.DoesNotContain(m, w.Murklings.Where(x => x.Present));
    }

    [Fact]
    public void Ember_Glass_wakes_nobody_but_her_touch_does()
    {
        Assert.Equal(float.NaN, WakesAfter(At(0f, 5f), null, Vector2.UnitX, "ember_glass"));
        var near = new Vector2(1f, 0f);
        Assert.True(WakesAfter(near, null, Vector2.UnitX, "ember_glass") < 0.2f);
        Assert.Equal(float.NaN, WakesAfter(near, null, Vector2.UnitX, "ember_glass:deep_sleep"));
        // (It still shows them.)
        var w = World(null, "ember_glass");
        var m = Sleeper(w, At(0f, 5f));
        Step(w, 0.2f);
        Assert.True(m.Illuminated);
    }

    /// <summary>Whether a woken hunter this far off her aim is kept circling out of her light (else it comes at her).</summary>
    static bool Held(float degrees, params string[] pearls)
    {
        var w = World(null, pearls);
        var m = Sleeper(w, At(degrees, 0.9f));
        // (Her touch wakes it; then it is put at the edge of her glow, and which way it sets out tells.)
        Step(w, 0.05f);
        Assert.True(m.Activated);
        m.Position = Start + At(degrees, 6.3f);
        m.Velocity = m.Knock = Vector2.Zero;
        (w.Player.Position, w.Player.Velocity, w.Player.Hp) = (Start, Vector2.Zero, 150f);
        Step(w, 0.3f, each: () => w.Player.Position = Start);
        return Vector2.Dot(m.Velocity, Vector2.Normalize(Start - m.Position)) < 0.5f * m.Velocity.Length();
    }

    [Fact]
    public void Her_beams_hold_hunters_as_far_round_as_they_are_bright()
    {
        Assert.True(Held(90f));
        Assert.False(Held(150f));
        Assert.True(Held(180f, "stern_light"));
        Assert.True(Held(150f, "stern_light"));
        // (A slit is left at her side, which a brighter stern closes.)
        Assert.False(Held(104f, "stern_light"));
        Assert.True(Held(104f, "stern_light:bright_stern"));
        Assert.True(Held(110f, "split_beam"));
        Assert.False(Held(30f, "ember_glass"));
        Assert.True(Held(30f, "ember_glass:firm_ember"));
        Assert.False(Held(90f, "ember_glass:firm_ember"));
    }

    [Fact]
    public void Every_optics_pearl_s_card_tells_a_gain_and_its_price()
    {
        foreach (var item in Catalog.Value.Items.Where(i => i.Family == PearlFamily.Optics))
        {
            var card = PearlCard.Of(Run(), item);
            Assert.Contains(card.Lines, l => l.Better);
            Assert.Contains(card.Lines, l => !l.Better);
            Assert.NotEmpty(card.Price);
        }
        var deep = PearlCard.Of(Run(), Catalog.Value["deep_lens"]).Lines;
        Assert.Contains(deep, l => l is { Name: "Beam length", Before: "16 m", After: "26 m", Better: true });
        Assert.Contains(deep, l => l is { Name: "Beam width", Before: "44°", After: "22°", Better: false });
        Assert.Contains(PearlCard.Of(Run("mirror_light"), Catalog.Value["ghost_light"]).Lines, l => l is { Name: "Her lamp uses her light", Before: "125%", After: "150%", Better: false });
    }

    [Fact]
    public void Optics_pearls_leave_her_shots_alone()
    {
        var plain = GunSheet.Of(Run().Loadout, new Tuning());
        foreach (var item in Catalog.Value.Items.Where(i => i.Family == PearlFamily.Optics))
            foreach (string key in item.Modifiers.Select(m => $"{item.Id}:{m.Id}").Append(item.Id))
                Assert.Equal(plain, GunSheet.Of(Run(key).Loadout, new Tuning()));
    }

    [Theory]
    [InlineData("mirror_light", 0.6f)]
    [InlineData("mirror_light:clean_mirror", 0.8f)]
    [InlineData("mirror_light:perfect_mirror", 1f)]
    [InlineData("ghost_light", 0.5f)]
    [InlineData("ghost_light:solid_ghost", 1f)]
    public void Light_born_on_rock_is_as_bright_as_its_card_says(string pearl, float share)
    {
        // (A wall two metres thick, seven metres ahead of her.)
        var w = World((x, _) => x is >= 21 and < 23, pearl);
        Step(w, 0.2f, aim: Vector2.UnitX);
        var born = w.HerBeams.Where(b => b.Beam.Shining && w.BornOf(b.Beam) is not null).Select(b => b.Beam).First();
        Assert.Equal(share, born.Intensity / w.Beam.Intensity, 2);
        Assert.Equal(share, born.Wakes / w.Beam.Wakes, 2);
    }

    [Theory]
    [InlineData("mirror_light:perfect_mirror", "")]
    [InlineData("mirror_light:cool_glass", "Her lamp uses her light 10% faster.")]
    [InlineData("deep_lens:open_lens", "")]
    [InlineData("stern_light:even_keel", "Her main beam is 10% shorter.")]
    [InlineData("ember_glass:true_red", "Her beam does not hold hunters back.")]
    public void A_modifier_that_takes_off_some_of_the_price_is_counted_in_it(string pearl, string price)
    {
        string[] ids = pearl.Split(':');
        var item = Catalog.Value[ids[0]];
        Assert.Equal(price, ItemCaption.Price(item.With(item.Modifiers.First(m => m.Id == ids[1]))));
    }

    [Fact]
    public void Burning_Glass_s_card_says_that_it_wakes_and_not_that_its_wait_is_worse()
    {
        var lines = PearlCard.Of(Run(), Catalog.Value["burning_glass"]).Lines;
        Assert.Contains(lines, l => l is { Name: "Wakes the creature it burns", Before: "no", After: "yes", Better: false });
        Assert.DoesNotContain(lines, l => l.Name == "Held on it before it burns");
    }
}
