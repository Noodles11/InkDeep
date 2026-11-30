using System;
using System.IO;
using System.Numerics;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class RubyMurklingTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static (PlaneWorld World, Murkling Murk, Vector2 Aim) Scenario()
    {
        var plan = TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss);
        var tuning = new Tuning();
        var w = new PlaneWorld(TestLevels.Get(plan), tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = false, Glow = false, Shots = false, BeamBurn = 0f, RubyMurklings = true });
        var start = w.Player.Position;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathF.Tau / 48f;
            var aim = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var at = start + aim * 6f;
            if (!w.Clear(at, 1f) || !w.LineOfSight(start, at)) continue;
            var m = new Murkling { Position = at, Bud = 0f };
            w.Murklings.Add(m);
            return (w, m, aim);
        }
        throw new InvalidOperationException("No open test lane.");
    }

    static void Step(PlaneWorld w, int ticks, PlaneInput input = default)
    {
        for (int i = 0; i < ticks; i++) w.Step(input);
    }

    [Fact]
    public void Interrupted_light_resets_charge_and_the_creature_remains_dormant_for_a_full_second()
    {
        var (w, m, aim) = Scenario();
        var start = m.Position;
        var lamp = w.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = start - aim * 3f, Range = 5f });
        Step(w, 30);
        Assert.Equal(30, m.IlluminationTicks);
        Assert.False(m.Activated);
        Assert.Equal(start, m.Position);

        lamp.Active = false;
        w.Step(default);
        Assert.Equal(0, m.IlluminationTicks);

        lamp.Active = true;
        Step(w, PlaneWorld.MurklingWakeTicks - 1);
        Assert.False(m.Activated);
        Assert.Equal(start, m.Position);
        w.Step(default);
        Assert.True(m.Activated);
        Assert.Same(lamp, m.LockedLight);
    }

    [Fact]
    public void An_attachment_restored_without_a_lock_cannot_drain_a_source()
    {
        var (w, m, _) = Scenario();
        m.Clinging = true;
        m.Light = w.Aura;
        float health = w.Player.Hp;

        w.Step(default);

        Assert.Equal(health, w.Player.Hp);
        Assert.False(m.Clinging);
        Assert.Null(m.Light);
        Assert.False(m.Activated);
    }

    [Fact]
    public void The_first_activating_source_keeps_its_lock_until_consumed()
    {
        var (w, m, aim) = Scenario();
        var source = new LightPool(40f);
        var first = w.Lights.Add(new LightEmitter { Owner = source, Position = m.Position - aim * 4f, Range = 6f });
        Step(w, PlaneWorld.MurklingWakeTicks);
        Assert.Same(first, m.LockedLight);
        var second = w.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = m.Position, Intensity = 30f, Range = 10f });
        first.Active = false;
        Step(w, 8);
        Assert.Same(first, m.LockedLight);
        Assert.Equal(first.Position, m.Target);

        source.Absorb(40f);
        w.Step(default);
        Assert.True(m.Activated);
        Assert.Null(m.LockedLight);
        Step(w, PlaneWorld.MurklingWakeTicks - 1);
        Assert.Same(second, m.LockedLight);
    }

    [Fact]
    public void The_beam_must_touch_the_sphere_and_the_lock_follows_Clementine_in_the_dark()
    {
        var (w, m, aim) = Scenario();
        Step(w, 12, new PlaneInput { Aim = -aim, Beam = true });
        Assert.Equal(0, m.IlluminationTicks);
        Step(w, PlaneWorld.MurklingWakeTicks, new PlaneInput { Aim = aim, Beam = true });
        Assert.True(m.Activated);
        Assert.Same(w.Her, m.LockedLight!.Owner);

        w.Player.Position -= aim * 0.5f;
        w.Step(default);
        Assert.False(w.Beam.Shining);
        Assert.True(m.Activated);
        Assert.Same(w.Her, m.LockedLight!.Owner);
        Assert.Equal(w.Player.Position, m.Target);
    }
}
