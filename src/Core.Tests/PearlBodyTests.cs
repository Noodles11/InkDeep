using System;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;
using static InkDeep.Core.Tests.PearlOpticsTests;

namespace InkDeep.Core.Tests;

/// <summary>The six biology pearls (docs/PEARLS.md, "Biology"): what each does to her body, what it costs, and that its card says so.</summary>
public class PearlBodyTests
{
    const float Dt = 1f / PlaneWorld.TickRate;

    // (Named here: the namespace InkDeep.Core.Run would hide the imported one.)
    static PlaneRun Run(params string[] pearls) => PearlOpticsTests.Run(pearls);

    static void Go(PlaneWorld w, float seconds, Vector2 move = default, bool dash = false, bool lamp = false)
    {
        for (int i = 0; i < (int)MathF.Round(seconds * PlaneWorld.TickRate); i++)
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = move, Dash = dash && i == 0, Beam = lamp });
    }

    /// <summary>How far one dash carries her while it lasts.</summary>
    static float DashOf(params string[] pearls)
    {
        var w = World(null, pearls);
        var from = w.Player.Position;
        w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = Vector2.UnitX, Dash = true });
        while (w.Player.IsDashing) w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = Vector2.UnitX });
        return Vector2.Distance(from, w.Player.Position);
    }

    /// <summary>How long till she can dash again.</summary>
    static float WaitOf(params string[] pearls)
    {
        var w = World(null, pearls);
        Go(w, Dt, dash: true);
        return w.Player.DashCooldownTimer;
    }

    static float SwimOf(params string[] pearls)
    {
        var w = World(null, pearls);
        Go(w, 2f, Vector2.UnitX);
        return w.Player.Velocity.X;
    }

    [Theory]
    [InlineData("slipstream", 1.5f, 0.7f)]
    [InlineData("slipstream:long_slip", 1.8f, 0.7f)]
    [InlineData("slipstream:quick_fins", 1.5f, 0.55f)]
    [InlineData("thick_mesoglea", 0.75f, 1f)]
    [InlineData("thick_mesoglea:full_dash", 1f, 1f)]
    [InlineData("thick_mesoglea:nimble", 1f, 1f)]
    [InlineData("slow_pulse", 1f, 1f)]
    public void A_dash_goes_so_far_and_is_back_so_soon(string pearl, float length, float wait)
    {
        Assert.Equal(length, DashOf(pearl) / DashOf(), 0.08f);
        Assert.Equal(wait, WaitOf(pearl) / WaitOf(), 0.02f);
    }

    [Fact]
    public void Slipstream_and_Mesoglea_add_up() => Assert.Equal(1.25f, DashOf("slipstream", "thick_mesoglea") / DashOf(), 0.08f);

    [Theory]
    [InlineData("slipstream", 0.01f)]
    [InlineData("slipstream:thrifty_slip", 0.005f)]
    [InlineData("slipstream:free_current", 0f)]
    public void A_slipstream_dash_costs_lumens(string pearl, float cost)
    {
        var w = World(null, pearl);
        float before = w.Lumens;
        Go(w, 0.2f, Vector2.UnitX, dash: true);
        Assert.Equal(cost, before - w.Lumens, 4);
    }

    [Fact]
    public void Her_last_spark_still_dashes_and_the_dash_never_ends_her()
    {
        var w = World(null, "slipstream");
        w.Player.Hp = LumenTuning.ReserveHp;
        Go(w, 0.1f, Vector2.UnitX, dash: true);
        Assert.True(w.Player.IsDashing);
        Assert.Equal(LumenTuning.ReserveHp, w.Player.Hp);
    }

    [Fact]
    public void Two_strokes_come_before_the_wait()
    {
        var w = World(null, "slipstream:two_strokes");
        int dashes = 0;
        for (int i = 0; i < (int)(0.9f * PlaneWorld.TickRate); i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Dash = true });
            dashes += w.Events.Count(e => e.Type == PlaneEventType.DashStarted);
        }
        Assert.Equal(2, dashes);
        // (Rested, she has both again.)
        Go(w, 2f);
        dashes = 0;
        for (int i = 0; i < (int)(0.55f * PlaneWorld.TickRate); i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Dash = true });
            dashes += w.Events.Count(e => e.Type == PlaneEventType.DashStarted);
        }
        Assert.Equal(2, dashes);
    }

    [Fact]
    public void Slipstream_dashes_through_a_creature_and_a_plain_dash_does_not()
    {
        float Past(params string[] pearls)
        {
            var w = World(null, pearls);
            var m = Sleeper(w, new Vector2(2.5f, 0f));
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = Vector2.UnitX, Dash = true });
            while (w.Player.IsDashing) w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = Vector2.UnitX });
            return w.Player.Position.X - m.Position.X;
        }
        Assert.True(Past() < 0f);
        Assert.True(Past("slipstream") > 1f);
    }

    [Theory]
    [InlineData("slow_pulse", 0.88f)]
    [InlineData("slow_pulse:light_swim", 0.94f)]
    [InlineData("slow_pulse:easy_pulse", 1f)]
    [InlineData("thick_mesoglea", 0.85f)]
    [InlineData("thick_mesoglea:supple", 0.93f)]
    [InlineData("thick_mesoglea:nimble", 1f)]
    [InlineData("slipstream", 1f)]
    public void She_swims_so_fast(string pearl, float share) => Assert.Equal(share, SwimOf(pearl) / SwimOf(), 0.01f);

    [Fact]
    public void Slow_Pulse_and_Mesoglea_slow_her_together() => Assert.Equal(0.73f, SwimOf("slow_pulse", "thick_mesoglea") / SwimOf(), 0.01f);

    [Theory]
    [InlineData("slow_pulse", 0.5f)]
    [InlineData("slow_pulse:slower_still", 0.35f)]
    [InlineData("slow_pulse:still_water", 0.2f)]
    public void Slow_Pulse_slows_her_lamp_s_fade(string pearl, float share)
    {
        float Fade(params string[] pearls)
        {
            var w = World(null, pearls);
            float before = w.Lumens;
            Go(w, 5f, lamp: true);
            return before - w.Lumens;
        }
        Assert.Equal(share, Fade(pearl) / Fade(), 0.02f);
        // (It takes off what the optics put on: they add up.)
        Assert.Equal(0.75f, Fade("slow_pulse", "mirror_light") / Fade(), 0.02f);
    }

    [Fact]
    public void Bright_Spark_lifts_her_last_spark()
    {
        float Beam(params string[] pearls)
        {
            var w = World(null, pearls);
            w.Player.Hp = LumenTuning.ReserveHp;
            Go(w, 0.1f, lamp: true);
            return w.Beam.Intensity / LightTuning.BeamIntensity;
        }
        Assert.Equal(0.12f, Beam("slow_pulse"), 3);
        Assert.Equal(0.3f, Beam("slow_pulse:bright_spark"), 3);
    }

    [Theory]
    [InlineData("thick_mesoglea", 0.65f)]
    [InlineData("thick_mesoglea:thicker", 0.55f)]
    [InlineData("thick_mesoglea:armour", 0.4f)]
    [InlineData("regrowth", 1.25f)]
    [InlineData("regrowth:tough_skin", 1.1f)]
    public void A_hit_takes_so_much(string pearl, float share)
    {
        float Lost(params string[] pearls)
        {
            var w = World(null, pearls);
            float before = w.Player.Hp;
            Assert.True(w.DebugHurt(12f));
            return before - w.Player.Hp;
        }
        Assert.Equal(share, Lost(pearl) / Lost(), 0.01f);
        Assert.Equal(0.9f, Lost("thick_mesoglea", "regrowth") / Lost(), 0.01f);
    }

    [Theory]
    [InlineData("regrowth", 0.5f, 4f)]
    [InlineData("regrowth:slow_drift", 0.5f, 7f)]
    [InlineData("regrowth:good_catch", 0.65f, 4f)]
    [InlineData("regrowth:whole_again", 0.9f, 4f)]
    public void Regrowth_leaves_part_of_a_hit_to_gather_back(string pearl, float share, float seconds)
    {
        var w = World(null, pearl);
        w.Specks.Clear();
        float before = w.Lumens, gathered = w.Run.Gathered;
        w.DebugHurt(20f);
        float lost = before - w.Lumens;
        Go(w, 0.5f);
        var cloud = Assert.Single(w.Specks);
        Assert.Equal(share * lost, cloud.Value, 3);
        // (Out of her plain magnet's reach: she has to go for it.)
        Assert.True(Vector2.Distance(cloud.Position, w.Player.Position) > w.Radius + w.Run.Magnet);
        // She goes for it and has it back; it is no light gathered, only hers returned.
        for (int i = 0; i < 2 * PlaneWorld.TickRate && w.Specks.Count > 0; i++)
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Move = Vector2.Normalize(cloud.Position - w.Player.Position) });
        Assert.Equal(before - lost * (1f - share), w.Lumens, 2);
        Assert.Equal(gathered, w.Run.Gathered, 4);
        // Left alone, it is gone after its time.
        w = World(null, pearl);
        w.Specks.Clear();
        w.DebugHurt(20f);
        Go(w, seconds - 0.2f);
        Assert.Single(w.Specks);
        Go(w, 0.4f);
        Assert.Empty(w.Specks);
    }

    [Fact]
    public void Burst_Back_pushes_what_is_near_as_she_gathers_it()
    {
        float Away(string pearl)
        {
            var w = World(null, pearl);
            w.Specks.Clear();
            w.DebugHurt(20f);
            Go(w, 0.5f);
            var cloud = w.Specks[0];
            var m = Sleeper(w, cloud.Position - Start + new Vector2(0f, 3f));
            var was = m.Position;
            Go(w, 1.2f, Vector2.UnitX);
            return Vector2.Distance(was, m.Position);
        }
        Assert.True(Away("regrowth:burst_back") > Away("regrowth") + 0.3f);
    }

    [Theory]
    [InlineData("lumen_magnet", 8f, 1.5f)]
    [InlineData("lumen_magnet:wide_pull", 10f, 1.5f)]
    [InlineData("lumen_magnet:whole_reef", 16f, 1.5f)]
    [InlineData("lumen_magnet:light_purse", 8f, 1.75f)]
    [InlineData("lumen_magnet:open_purse", 8f, 2f)]
    public void Lumen_Magnet_draws_from_far_and_she_carries_less(string pearl, float reach, float carry)
    {
        Assert.Equal(reach, Run(pearl).Magnet, 3);
        Assert.Equal(carry, Run(pearl).Carry, 3);
        // A lumen just inside its reach comes to her; one just outside stays.
        foreach (var (off, comes) in new[] { (-0.8f, true), (1.2f, false) })
        {
            var w = World(null, pearl);
            w.Player.Hp = 100f;
            w.Specks.Clear();
            var s = w.AddSpeck(Start + new Vector2(reach + w.Radius + off, 0f), 0.05f, Vector2.Zero);
            Go(w, 4f);
            Assert.Equal(comes, !w.Specks.Contains(s));
        }
    }

    [Fact]
    public void Quick_Pull_brings_them_half_again_as_fast()
    {
        float Time(string pearl)
        {
            var w = World(null, pearl);
            w.Player.Hp = 100f;
            w.Specks.Clear();
            w.AddSpeck(Start + new Vector2(6f, 0f), 0.05f, Vector2.Zero);
            for (int i = 1; i < 6 * PlaneWorld.TickRate; i++)
            {
                w.Step(new PlaneInput { Aim = Vector2.UnitX });
                if (w.Specks.Count == 0) return i * Dt;
            }
            return float.NaN;
        }
        Assert.InRange(Time("lumen_magnet") / Time("lumen_magnet:quick_pull"), 1.3f, 1.6f);
    }

    [Theory]
    [InlineData("cast_off_light", 3f, 3f)]
    [InlineData("cast_off_light:long_double", 5f, 3f)]
    [InlineData("cast_off_light:quick_return", 3f, 1.5f)]
    [InlineData("cast_off_light:never_dark", 3f, 0f)]
    public void A_dash_leaves_a_double_and_puts_her_lamp_out(string pearl, float stays, float dark)
    {
        var w = World(null, pearl);
        Go(w, 0.2f, lamp: true);
        Assert.True(w.BeamOn);
        Assert.Null(w.Double);
        Go(w, 0.3f, Vector2.UnitX, dash: true, lamp: true);
        Assert.NotNull(w.Double);
        Assert.InRange(Vector2.Distance(w.Double!.Position, Start), 0f, 1f);
        Assert.Equal(dark <= 0f, w.BeamOn);
        float lit = 0f, gone = 0f;
        for (float t = 0.3f; t < 7f; t += Dt)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
            if (lit == 0f && w.BeamOn) lit = t;
            if (gone == 0f && w.Double is null) gone = t;
        }
        if (dark > 0f) Assert.Equal(dark, lit, 0.06f);
        Assert.Equal(stays, gone, 0.06f);
    }

    /// <summary>Whether a woken hunter this far from her goes for her double.</summary>
    static bool Lured(string pearl, float far)
    {
        var w = World(null, pearl);
        var m = Sleeper(w, new Vector2(-1f, 0f));
        Go(w, 0.05f);
        Assert.True(m.Activated);
        w.Player.Hp = 150f;
        m.Position = Start + new Vector2(0f, far);
        m.Velocity = m.Knock = Vector2.Zero;
        Go(w, 2.5f, Vector2.UnitX, dash: true);
        return Vector2.Distance(m.Position, w.Double!.Position) < m.ShellRadius + 1f;
    }

    [Fact]
    public void Hunters_go_for_the_double()
    {
        Assert.True(Lured("cast_off_light", 5f));
        Assert.True(Lured("cast_off_light:bright_double", 5f));
    }

    [Fact]
    public void Last_Flash_stills_what_is_round_the_double_as_it_ends()
    {
        float Moved(string pearl)
        {
            var w = World(null, pearl);
            var m = Sleeper(w, new Vector2(-1f, 0f));
            Go(w, 0.05f);
            m.Position = Start + new Vector2(0f, 3f);
            Go(w, 3.1f, Vector2.UnitX, dash: true);
            Assert.Null(w.Double);
            var was = m.Position;
            w.Player.Hp = 150f;
            Go(w, 1.7f);
            return Vector2.Distance(was, m.Position);
        }
        Assert.True(Moved("cast_off_light:last_flash") < 0.3f);
        Assert.True(Moved("cast_off_light") > 1f);
    }

    [Fact]
    public void Every_biology_pearl_s_card_tells_a_gain_and_its_price()
    {
        foreach (var item in Run().Catalog!.Items.Where(i => i.Family == PearlFamily.Biology))
        {
            var card = PearlCard.Of(Run(), item);
            Assert.Contains(card.Lines, l => l.Better);
            Assert.Contains(card.Lines, l => !l.Better);
            Assert.NotEmpty(card.Price);
        }
        CardLine Line(string pearl, string name) => PearlCard.Of(Run(), Run().Catalog![pearl]).Lines.Single(l => l.Name == name);
        Assert.Equal(("4.9 m", "7.3 m", true), Told(Line("slipstream", "Dash length")));
        Assert.Equal(("0", "0.01", false), Told(Line("slipstream", "Lumens a dash")));
        Assert.Equal(("3 m", "8 m", true), Told(Line("lumen_magnet", "Lumens come to her from")));
        Assert.Equal(("2", "1.5", false), Told(Line("lumen_magnet", "Lumens she can carry")));
        Assert.Equal(("100%", "65%", true), Told(Line("thick_mesoglea", "A hit takes")));
        Assert.Equal(("6.0 m/s", "5.3 m/s", false), Told(Line("slow_pulse", "Swim speed")));
        Assert.Equal(("0.0 s", "3.0 s", false), Told(Line("cast_off_light", "Her lamp out after a dash")));

        static (string, string, bool) Told(CardLine l) => (l.Before, l.After, l.Better);
    }

    [Fact]
    public void Biology_pearls_leave_her_shots_and_her_beam_s_shape_alone()
    {
        var gun = GunSheet.Of(Run().Loadout, new Tuning());
        foreach (var item in Run().Catalog!.Items.Where(i => i.Family == PearlFamily.Biology))
        {
            Assert.Equal(gun, GunSheet.Of(Run(item.Id).Loadout, new Tuning()));
            Assert.Equal(BeamSheet.Of(Run().Loadout).Rays, BeamSheet.Of(Run(item.Id).Loadout).Rays);
        }
    }
}
