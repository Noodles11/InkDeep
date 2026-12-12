using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>the charge stones in the walls (docs/LIGHT-AND-GRAPH.md §2.5; PlaneChargeStones.cs).</summary>
public class ChargeStoneTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World()
    {
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()),
            new PlaneOptions { Adventure = true });
        w.Murklings.Clear();
        w.Fish.Clear();
        w.ReefFish.Clear();
        return w;
    }

    /// <summary>A charge stone with a spot in open water a few metres before it, in sight of it, for her to shine from.</summary>
    static (ChargeStone Crystal, Vector2 From) Target(PlaneWorld w)
    {
        foreach (var c in w.ChargeStones)
            for (float d = 3f; d <= 5f; d += 1f)
            {
                var at = c.Position + c.Out * d;
                if (w.Clear(at, 0.8f) && w.LineOfSight(at, c.Position)) return (c, at);
            }
        throw new InvalidOperationException("no charge stone to shine on");
    }

    static void Hold(PlaneWorld w, Vector2 at, PlaneInput input)
    {
        w.Player.Position = w.Player.PrevPosition = at;
        w.Player.Velocity = Vector2.Zero;
        w.Player.Hp = w.Run.MaxHp;
        w.Step(input);
    }

    [Fact]
    public void Each_point_of_luck_shifts_a_crystals_shells_up_by_one()
    {
        Assert.Equal((0, 5), ChargeStoneTuning.ShellRange(0f));
        Assert.Equal((1, 6), ChargeStoneTuning.ShellRange(1f));
        Assert.Equal((2, 7), ChargeStoneTuning.ShellRange(2.4f));
        var run = new PlaneRun(Catalog.Value, new Tuning());
        run.Levels["luck"] = 2;
        run.Refresh();
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), new Tuning(), run,
            new PlaneOptions { Adventure = true, Glow = false, Gun = true, FastShots = true });
        w.Murklings.Clear();
        for (int round = 0; round < 4; round++)
        {
            var (crystal, from) = Target(w);
            int before = w.Shells.Count;
            for (int i = 0; i < 40 && w.ChargeStones.Contains(crystal); i++) Hold(w, from, new PlaneInput { Fire = true, Aim = Vector2.Normalize(crystal.Position - from) });
            Assert.InRange(w.Shells.Count - before, 2, 7);
            w.Shells.Clear();
        }
    }

    [Fact]
    public void Her_shot_shatters_a_crystal_and_it_leaves_up_to_five_shells()
    {
        var counts = new System.Collections.Generic.HashSet<int>();
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()),
            new PlaneOptions { Adventure = true, Glow = false, Gun = true, FastShots = true });
        w.Murklings.Clear();
        for (int round = 0; round < 6; round++)
        {
            var (crystal, from) = Target(w);
            int before = w.Shells.Count, crystals = w.ChargeStones.Count;
            for (int i = 0; i < 40 && w.ChargeStones.Contains(crystal); i++) Hold(w, from, new PlaneInput { Fire = true, Aim = Vector2.Normalize(crystal.Position - from) });
            Assert.DoesNotContain(crystal, w.ChargeStones);
            Assert.Equal(crystals - 1, w.ChargeStones.Count);
            Assert.DoesNotContain(crystal.Light, w.Lights.All);
            int shells = w.Shells.Count - before;
            Assert.InRange(shells, 0, ChargeStoneTuning.MostShells);
            counts.Add(shells);
            w.Shells.Clear();
        }
        Assert.True(counts.Count > 1, "the shells never varied");
    }

    [Fact]
    public void A_blast_shatters_the_crystals_it_reaches()
    {
        var w = World();
        var (crystal, from) = Target(w);
        w.Player.Position = w.Player.PrevPosition = crystal.Position + crystal.Out * 1.5f;
        w.Step(new PlaneInput { DropBomb = true });
        w.Player.Position = w.Player.PrevPosition = from + crystal.Out * 8f;
        for (int i = 0; i < (int)(LightBombTuning.Fuse * PlaneWorld.TickRate) + 4; i++) w.Step(default);
        Assert.DoesNotContain(crystal, w.ChargeStones);
    }

    [Fact]
    public void Charge_stones_are_set_in_the_walls_apart_each_its_own_colour_glowing_on_their_own()
    {
        var w = World();
        Assert.InRange(w.ChargeStones.Count, 6, ChargeStoneTuning.Count);
        foreach (var c in w.ChargeStones)
        {
            Assert.True(w.Map.IsOpen(c.Position));
            Assert.True(w.Map.HeightAt(c.Position - c.Out * 1.1f) > LevelMap.SwimBand + 0.4f, "a wall behind it");
            Assert.True(c.Kept);
            Assert.True(c.Light.Shining);
            Assert.Contains(c.Light, w.Lights.All);
        }
        Assert.All(w.ChargeStones, c => Assert.DoesNotContain(w.ChargeStones, o => o != c && Vector2.Distance(o.Position, c.Position) < ChargeStoneTuning.Apart));
        Assert.True(w.ChargeStones.Select(c => c.Colour).Distinct().Count() > 2);
    }

    [Fact]
    public void Her_beam_lends_one_its_hue_and_it_stays_lit()
    {
        var w = World();
        var (c, from) = Target(w);
        var way = Vector2.Normalize(c.Position - from);
        for (int i = 0; i < PlaneWorld.TickRate; i++) Hold(w, from, new PlaneInput { Beam = true, Aim = way });
        Assert.Equal(1f, c.Glow);
        Assert.True(c.Light.Shining);
        Assert.Equal(ChargeStoneTuning.Bright, c.Light.Intensity, 3);
    }

    [Fact]
    public void A_stone_saved_dark_restores_at_full_strength()
    {
        var world = World();
        var anchors = world.SaveAnchors();
        var stone = world.ChargeStones[0];
        stone.Kept = false;
        stone.Charge = 0f;
        stone.Light.Active = false;
        stone.Light.Intensity = 0f;

        var restored = World();
        restored.LoadState(restored.SaveAnchors(), world.SaveState(anchors));
        var full = restored.ChargeStones[0];
        Assert.Equal(ChargeStoneTuning.MaxGlow, full.Charge);
        Assert.Equal(ChargeStoneTuning.Bright, full.Light.Intensity);
        Assert.Equal(1f, full.Glow);
        Assert.True(full.Light.Shining);
        Assert.False(full.Light.Drinkable);
    }

    [Fact]
    public void Her_glow_is_brighter_the_more_energy_she_holds_and_faint_with_her_beam_on()
    {
        var w = World();
        var (_, from) = Target(w);
        Hold(w, from, default);
        float none = w.AuraPower;
        w.Run.Energy = 20f;
        float rich = w.AuraPower;
        Assert.Equal(none * 1.2f, rich, 3);
        Hold(w, from, new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        Assert.True(w.AuraPower < rich * 0.5f);
    }

    [Fact]
    public void A_lit_charge_stone_harms_nothing_and_nothing_drinks_it()
    {
        var w = World();
        var (c, from) = Target(w);
        c.Charge = ChargeStoneTuning.MaxGlow;
        // Her glow out: the charge stone is the only light about.
        Hold(w, from, new PlaneInput { ToggleGlow = true });
        Assert.True(c.Kept);
        var m = new Murkling { Position = c.Position + c.Out * 1.6f, Bud = 0f };
        float full = m.Corruption.Value;
        w.Murklings.Add(m);
        for (int i = 0; i < 5 * PlaneWorld.TickRate; i++) Hold(w, from, default);
        Assert.Equal(full, m.Corruption.Value);
        Assert.Equal(1f, c.Glow);
    }

    [Fact]
    public void A_lit_charge_stone_shows_the_murklings_in_its_light_as_her_glow_does()
    {
        var w = World();
        var (c, _) = Target(w);
        var near = c.Position + c.Out * 1.5f;
        var far = c.Position + c.Out * (ChargeStoneTuning.ShownReach + 2f);
        Assert.Equal(1f, w.ChargeStoneSees(near, 0.4f));
        Assert.Equal(0f, w.ChargeStoneSees(far, 0.4f));
    }
}
