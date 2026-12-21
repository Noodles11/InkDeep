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

    static (PlaneWorld World, Murkling Murk, Vector2 Aim) Scenario(float distance = 6f)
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
            var at = start + aim * distance;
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
    public void A_murkling_freed_before_the_first_tick_can_be_visible_in_a_point_light()
    {
        var (w, m, aim) = Scenario();
        w.Options.SwitchableLight = true;
        w.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = m.Position - aim, Range = 3f });

        w.DebugFreeMurkling(m);

        Assert.False(m.Alive);
        Assert.True(Assert.Single(w.MurklingDefeats).Visible);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_in_range_murkling_starts_its_attack_on_the_wake_tick(bool prime)
    {
        var (w, m, aim) = Scenario(4f);
        m.Prime = prime;
        m.Full = prime ? 0f : 0.8f;
        // (A prime's own radius, as PlaneWorld gives one: not the sized one it was budded with.)
        if (prime) m.Radius = m.Body = BlightTuning.MurkRadius * BlightTuning.PrimeScale;
        m.ThrowTimer = 2f;
        Step(w, PlaneWorld.MurklingWakeTicks, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Activated);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.MurklingWindup);
    }

    [Fact]
    public void A_woken_elite_rushes_into_range_before_it_can_pull()
    {
        // It wakes beyond its size-adjusted pull.
        var (w, m, aim) = Scenario(MurkStrikeTuning.PullReach(1.3f) + 1.2f);
        m.Full = 1.3f;
        m.Grade = MurkGrade.Big;
        Step(w, PlaneWorld.MurklingWakeTicks, new PlaneInput { Beam = true, Aim = aim });
        Assert.True(m.Activated);
        Assert.False(m.Sucking);
        // The first paddle stroke builds force from rest.
        Step(w, 10);
        Assert.True(Vector2.Dot(m.Velocity, -aim) > 0.3f);
        for (int tick = 0; tick < 2 * PlaneWorld.TickRate && !m.Sucking; tick++) w.Step(default);
        Assert.True(m.Sucking, $"at {Vector2.Distance(w.Player.Position, m.Position):0.00} m with {m.Velocity.Length():0.00} m/s");
    }

    [Fact]
    public void Interrupted_light_resets_charge_and_requires_two_full_seconds_again()
    {
        var (w, m, aim) = Scenario();
        var start = m.Position;
        var lamp = w.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = start - aim * 3f, Range = 5f });
        Step(w, 30);
        Assert.Equal(30, m.IlluminationTicks);
        Assert.False(m.Activated);
        // (Dormant, it only wanders as a lumen does, 0.153.0.)
        Assert.True(Vector2.Distance(start, m.Position) < 1f);

        lamp.Active = false;
        w.Step(default);
        Assert.Equal(0, m.IlluminationTicks);

        lamp.Active = true;
        Step(w, PlaneWorld.MurklingWakeTicks - 1);
        Assert.False(m.Activated);
        // (Dormant, it only wanders as a lumen does, 0.153.0.)
        Assert.True(Vector2.Distance(start, m.Position) < 1f);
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

    [Fact]
    // (0.289.0; before, it stayed passive) In the dark it sleeps on till she touches it: then it wakes at once.
    public void Swum_into_blind_a_dormant_one_wakes()
    {
        var (w, m, aim) = Scenario();
        Step(w, 30);
        Assert.False(m.Activated);
        float hp = w.Player.Hp;
        w.Player.Position = w.Player.PrevPosition = m.Position - aim * (w.Radius + w.HullOf(m));
        w.Player.Velocity = Vector2.Zero;
        w.Step(default);
        Assert.True(m.Activated);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.MurklingWoke);
        Assert.Equal(hp, w.Player.Hp);
    }

    [Fact]
    public void A_lumen_cloud_lies_still_till_she_touches_it()
    {
        var plan = TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss);
        var tuning = new Tuning();
        var w = new PlaneWorld(TestLevels.Get(plan), tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = false, Glow = false, Shots = false, RubyMurklings = true, Specks = true });
        w.Specks.Clear();
        var her = w.Player.Position;
        var at = Vector2.Zero;
        for (int i = 0; i < 48 && at == Vector2.Zero; i++)
        {
            var q = her + new Vector2(MathF.Cos(i * 0.13f), MathF.Sin(i * 0.13f)) * 12f;
            if (w.Clear(q, 3f)) at = q;
        }
        Assert.NotEqual(Vector2.Zero, at);
        var s = w.AddSpeck(at, 1f, Vector2.Zero);
        float most = 0f;
        for (int i = 0; i < 20 * PlaneWorld.TickRate; i++)
        {
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(default);
            most = MathF.Max(most, Vector2.Distance(s.Position, at));
        }
        // (0.311.0) It does not wander, and is not drawn to her from afar.
        Assert.False(s.Gone);
        Assert.True(most < 0.05f, $"it moved {most} m");
        // (0.348.0) Beyond her magnet's reach of every particle nothing is drawn; at the cloud's edge she gathers them one
        // by one, the far ones drifting lazily to her.
        var to = Vector2.Normalize(her - at);
        void Hold(float from) { w.Player.Position = w.Player.PrevPosition = at + to * from; w.Step(default); }
        Hold(w.Radius + s.Spread + w.Run.Magnet + 0.1f);
        Assert.Equal(1f, s.Value, 4);
        Hold(w.Radius + s.Spread);
        Assert.False(s.Gone);
        Assert.True(s.Value < 1f, $"none gathered: {s.Value}");
        for (int i = 0; i < 3 * PlaneWorld.TickRate && !s.Gone; i++) Hold(w.Radius + s.Spread);
        Assert.True(s.Gone);
    }

    [Fact]
    public void Her_magnet_reach_grows_with_its_level_at_the_well()
    {
        var plan = TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss);
        var tuning = new Tuning();
        float Drift(int level)
        {
            var run = new PlaneRun(Catalog.Value, tuning);
            run.Levels["magnet"] = level;
            run.Refresh();
            var w = new PlaneWorld(TestLevels.Get(plan), tuning, run,
                new PlaneOptions { Adventure = true, InkMurklings = false, Glow = false, Shots = false, Specks = true });
            w.Specks.Clear();
            var her = w.Player.Position;
            Vector2? open = null;
            for (int i = 0; i < 96 && open is null; i++)
            {
                var q = her + new Vector2(MathF.Cos(i * 0.13f), MathF.Sin(i * 0.13f)) * 4f;
                if (w.Clear(q, 1.5f) && w.Clear(her + (q - her) * 0.5f, 1.5f)) open = q;
            }
            var at = Assert.NotNull(open);
            var s = w.AddSpeck(at, 0.05f, Vector2.Zero);
            s.Spread = 0f;
            w.Player.Position = w.Player.PrevPosition = at + Vector2.Normalize(her - at) * (w.Radius + SpeckTuning.Magnet + 0.5f * SpeckTuning.MagnetPer + 0.5f);
            for (int i = 0; i < PlaneWorld.TickRate / 2; i++) w.Step(default);
            return Vector2.Distance(s.Motes![0].Position, at);
        }
        Assert.True(Drift(0) < 1e-4f, "drawn from beyond her reach");
        Assert.True(Drift(2) > 0.2f, "not drawn within her reach");
    }
}
