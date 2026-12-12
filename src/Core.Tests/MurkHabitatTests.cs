using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Murkling habitats (0.251.0, PlaneMurkHabitats.cs): each kind in its own place, a brood, and clear water.</summary>
public class MurkHabitatTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld Level(int depth) => new(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == depth && !p.HasBoss)), new Tuning(),
        new PlaneRun(Catalog.Value, new Tuning()), new PlaneOptions { Adventure = true, Shots = false });

    static PlaneWorld OpenWater()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -2f);
        var start = new Vector2(30f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, Specks = false, Shots = false,
            SwitchableLight = true, Glow = true, BeamOnly = true, RubyMurklings = true, BeamBurn = 0f,
        });
    }

    static Murkling Sized(PlaneWorld w, Vector2 at, MurkGrade grade, float full, MurkHabitat habitat)
    {
        var m = new Murkling { Position = at, Bud = 0f, Full = full, Radius = full, Body = full, Grade = grade, Habitat = habitat, ThrowTimer = 100f };
        w.Murklings.Add(m);
        return m;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_level_has_a_brood_of_regular_ones_and_clear_water_with_none(int depth)
    {
        var w = Level(depth);
        Assert.NotNull(w.BroodAt);
        Assert.NotNull(w.ClearAt);
        var brood = w.Murklings.Where(m => m.Habitat == MurkHabitat.Brood).ToList();
        Assert.True(brood.Count >= MurkHabitatTuning.BroodLeast / 2, $"brood {brood.Count}");
        Assert.All(brood, m =>
        {
            Assert.Equal(MurkGrade.Regular, m.Grade);
            Assert.True(Vector2.Distance(m.Position, w.BroodAt!.Value) <= MurkHabitatTuning.BroodRadius + 0.01f);
        });
        Assert.All(w.Murklings, m => Assert.NotEqual(MurkHabitat.None, m.Habitat));
        Assert.All(w.Murklings.Where(m => m.Habitat == MurkHabitat.Chamber), m => Assert.Equal(MurkGrade.Elite, m.Grade));
        Assert.DoesNotContain(w.Murklings, m => w.InClearWater(m.Position));
        // The rest of the level is far thinner than the brood.
        Assert.True(w.Murklings.Count(m => m.Habitat != MurkHabitat.Brood) < brood.Count);
    }

    [Fact]
    public void New_ones_bud_only_at_the_brood()
    {
        var w = Level(2);
        int before = w.Murklings.Count;
        var start = w.Map.Start.Position;
        for (int i = 0; i < 40 * PlaneWorld.TickRate; i++)
        {
            w.Player.Position = w.Player.PrevPosition = start;
            w.Player.Hp = w.Run.MaxHp;
            w.Step(default);
        }
        Assert.True(w.Murklings.Count > before, "none budded");
        Assert.All(w.Murklings.Skip(before), m => Assert.Equal(MurkHabitat.Brood, m.Habitat));
    }

    [Fact]
    public void A_brood_one_that_wakes_wakes_its_neighbours()
    {
        var w = OpenWater();
        var her = w.Player.Position;
        var lit = Sized(w, her + new Vector2(5f, 0f), MurkGrade.Regular, 0.9f, MurkHabitat.Brood);
        var near = Sized(w, her + new Vector2(5f, 4.5f), MurkGrade.Regular, 0.9f, MurkHabitat.Brood);
        var far = Sized(w, her + new Vector2(5f, -14f), MurkGrade.Regular, 0.9f, MurkHabitat.Brood);
        var lone = Sized(w, her + new Vector2(5f, -4.5f), MurkGrade.Regular, 0.9f, MurkHabitat.None);
        for (int i = 0; i < PlaneWorld.MurklingWakeTicks + 3; i++)
        {
            foreach (var m in w.Murklings) m.Velocity = Vector2.Zero;
            lit.Position = her + new Vector2(5f, 0f);
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        }
        Assert.True(lit.Activated);
        Assert.True(near.Activated);
        Assert.False(far.Activated);
        Assert.False(lone.Activated);
    }

    [Fact]
    public void A_grazing_lesser_one_drinks_a_lumen_and_splits_in_its_sleep()
    {
        var w = OpenWater();
        var at = w.Player.Position + new Vector2(-15f, 0f);
        var speck = w.AddSpeck(at, 0.06f, Vector2.Zero);
        var lesser = Sized(w, at + new Vector2(0.9f, 0f), MurkGrade.Lesser, 0.6f, MurkHabitat.Bed);
        for (int i = 0; i < 15 * PlaneWorld.TickRate; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        Assert.True(speck.Value < 0.06f - MurkDivisionTuning.LumensToDivide * 0.9f, $"speck {speck.Value}");
        Assert.Equal(2, w.Murklings.Count(m => m.Alive));
        Assert.All(w.Murklings, m => Assert.False(m.Activated));
        Assert.All(w.Murklings, m => Assert.Equal(MurkHabitat.Bed, m.Habitat));
    }

    [Fact]
    public void A_big_one_holds_its_chamber_and_draws_the_lumens_round_it_in()
    {
        var w = OpenWater();
        var at = w.Player.Position + new Vector2(-15f, 0f);
        var big = Sized(w, at, MurkGrade.Elite, 1.4f, MurkHabitat.Chamber);
        var speck = w.AddSpeck(at + new Vector2(0f, 7f), 0.03f, Vector2.Zero);
        float was = Vector2.Distance(speck.Home, at);
        for (int i = 0; i < 5 * PlaneWorld.TickRate; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX });
        Assert.Equal(at, big.Position);
        Assert.True(Vector2.Distance(speck.Home, at) < was - 1f, $"home {Vector2.Distance(speck.Home, at)}");
    }
}
