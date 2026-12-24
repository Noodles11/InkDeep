using System;
using System.IO;
using System.Numerics;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>(0.359.0) Her light fades, and woken Murklings hunt her (docs/superpowers/specs/2026-12-18-hunters-design.md).</summary>
public class HunterTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World(int depth, bool fades = false, bool hunters = false)
    {
        var plan = TestLevels.Find(p => p.Id.Depth == depth && !p.HasBoss);
        var tuning = new Tuning();
        return new PlaneWorld(TestLevels.Get(plan), tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = false, RubyMurklings = true, BeamOnly = true, Glow = false, Shots = false, BeamBurn = 0f, LightFades = fades, Hunters = hunters });
    }

    [Fact]
    public void About_half_of_budded_murklings_hunt_and_with_leeches_off_none_is_lesser()
    {
        var plan = TestLevels.Find(p => p.Id.Depth == 3 && !p.HasBoss);
        var tuning = new Tuning();
        var w = new PlaneWorld(TestLevels.Get(plan), tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, RubyMurklings = true, Hunters = true, Leeches = false });
        int hunters = 0;
        const int n = 200;
        for (int i = 0; i < n; i++)
        {
            var m = w.DebugBud(w.Player.Position, prime: false);
            Assert.NotEqual(MurkGrade.Lesser, m.Grade);
            Assert.NotEqual(MurkKind.Shoal, m.Kind);
            if (m.Hunter) hunters++;
        }
        Assert.InRange(hunters, n * 0.35f, n * 0.65f);
    }

    static (Murkling M, Vector2 Aim) Near(PlaneWorld w, float distance)
    {
        var start = w.Player.Position;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathF.Tau / 48f;
            var aim = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var at = start + aim * distance;
            if (!w.Clear(at, 1f) || !w.LineOfSight(start, at)) continue;
            var m = new Murkling { Position = at, Bud = 0f };
            w.Murklings.Add(m);
            return (m, aim);
        }
        throw new InvalidOperationException("No open test lane.");
    }

    /// <summary>She is put in open water this far from it (out of its reach, as if she had swum off).</summary>
    static void MoveHerAway(PlaneWorld w, Murkling m, float distance)
    {
        for (int i = 0; i < 64; i++)
        {
            float a = i * MathF.Tau / 64f;
            var at = m.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * distance;
            if (!w.Clear(at, 1.2f)) continue;
            w.Player.Position = w.Player.PrevPosition = at;
            w.Player.Velocity = Vector2.Zero;
            return;
        }
        throw new InvalidOperationException("No open water.");
    }

    static void Step(PlaneWorld w, int ticks, PlaneInput input = default)
    {
        for (int i = 0; i < ticks; i++) w.Step(input);
    }

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(3, 1.2f)]
    public void Her_light_fades_out_in_five_minutes_on_depth_one_and_faster_deeper(int depth, float faster)
    {
        var w = World(depth, fades: true);
        float hp = w.Player.Hp;
        Step(w, PlaneWorld.TickRate, new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        float perSecond = LumenTuning.Start * LumenTuning.Hp / 300f * faster;
        Assert.Equal(perSecond, hp - w.Player.Hp, 2);
    }

    [Fact]
    public void With_her_beam_off_her_light_does_not_fade()
    {
        var w = World(3, fades: true);
        float hp = w.Player.Hp;
        Step(w, PlaneWorld.TickRate);
        Assert.Equal(hp, w.Player.Hp);
    }

    [Fact]
    public void Without_the_fade_her_light_holds()
    {
        var w = World(1);
        float hp = w.Player.Hp;
        Step(w, PlaneWorld.TickRate);
        Assert.True(hp - w.Player.Hp < 0.05f);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_woken_hunter_stays_awake_after_her_light_leaves(bool hunters, bool awake)
    {
        var w = World(2, hunters: hunters);
        var (m, aim) = Near(w, 4f);
        m.Full = 0.8f;
        Step(w, PlaneWorld.MurklingWakeTicks + 2, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Activated);
        // (She is off out of its light, and it is held where it is, unlit: a plain one sleeps again within three seconds;
        // she is well within a hunter's 2 × Sense.)
        MoveHerAway(w, m, 11f);
        for (int s = 0; s < 4 * PlaneWorld.TickRate; s++)
        {
            m.Shaken = 1f;
            w.Step(default);
        }
        Assert.Equal(awake, m.Activated);
    }

    [Fact]
    public void Only_her_light_reveals_a_murkling()
    {
        var w = World(2);
        var (m, aim) = Near(w, 5f);
        // (0.361.0: a lumen's light beside it does not show it; her beam does.)
        w.AddSpeck(m.Position + new Vector2(0.6f, 0f), 0.1f, Vector2.Zero);
        Step(w, 2);
        Assert.False(m.Illuminated);
        Step(w, 2, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Illuminated);
    }

    [Fact]
    public void A_hunter_she_has_left_far_behind_sleeps_again()
    {
        var w = World(2, hunters: true);
        var (m, aim) = Near(w, 4f);
        m.Full = 0.8f;
        Step(w, PlaneWorld.MurklingWakeTicks + 2, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Activated);
        MoveHerAway(w, m, m.Sense * HunterTuning.LoseAt + 4f);
        // (Held where it is: she has outswum it.)
        for (int s = 0; s < (int)((HunterTuning.LoseSeconds - 0.5f) * PlaneWorld.TickRate); s++)
        {
            m.Shaken = 1f;
            w.Step(default);
        }
        Assert.True(m.Activated);
        for (int s = 0; s < PlaneWorld.TickRate; s++)
        {
            m.Shaken = 1f;
            w.Step(default);
        }
        Assert.False(m.Activated);
    }

    [Fact]
    public void A_hunter_in_front_of_her_beam_circles_round_to_her_back()
    {
        var w = World(2, hunters: true);
        var (m, aim) = Near(w, 5f);
        m.Full = 0.8f;
        Step(w, PlaneWorld.MurklingWakeTicks + 2, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Activated);
        // (Her beam a little to one side of it: it is in her front half, not in the cone.)
        var beam = Vector2.Transform(aim, Matrix3x2.CreateRotation(0.9f));
        float Behind() => -Vector2.Dot(beam, Vector2.Normalize(m.Position - w.Player.Position));
        float before = Behind();
        Step(w, PlaneWorld.TickRate, new PlaneInput { Beam = true, Aim = beam });
        Assert.True(Behind() > before + 0.3f, $"behind {before} → {Behind()}");
    }
}
