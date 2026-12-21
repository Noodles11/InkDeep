using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Murkling size, attacks, and core growth (docs/CORRUPTION.md).</summary>
public class MurkSizeTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static readonly PlaneOptions War = new() { Corruption = true, Pufferlings = false, Boss = OctoShoots.Core.Bosses.BossGenerator.QueenClam(1UL, 1, 1) };

    static PlaneWorld World(PlaneOptions? options = null)
    {
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => TestLevels.General(p) && !p.HasBoss && p.Id.Level > 1)), new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), options ?? War);
        // (0.154.0: her light alone only wears them down; here it frees them, as these tests are about the rest.)
        w.LightShare = 1f;
        foreach (var area in w.Areas) area.Spent = true;
        w.Murklings.Clear();
        w.Blotters.Clear();
        w.Bombs.Clear();
        w.ChargeStones.Clear();
        return w;
    }

    static Vector2 Line(PlaneWorld w, float far)
    {
        var her = w.Player.Position;
        for (int i = 0; i < 64; i++)
        {
            float a = i * MathF.Tau / 64f;
            var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
            bool open = true;
            for (float s = 0.5f; s <= far && open; s += 0.5f) open = w.Clear(her + d * s, 0.9f);
            if (open && w.LineOfSight(her, her + d * far)) return d;
        }
        throw new InvalidOperationException("no open line");
    }

    /// <summary>A murkling budded (out at once) on an open line from her, held there, and the way to it.</summary>
    static (PlaneWorld W, Murkling M, Vector2 D, Vector2 At) Budded(float? full = null)
    {
        var w = World();
        var d = Line(w, 6f);
        var at = w.Map.Start.Position + d * 4f;
        var m = w.DebugBud(at, prime: false);
        m.Bud = 0f;
        m.ThrowTimer = 100f;
        m.Kind = MurkKind.Thrower;
        if (full is { } f)
        {
            float meter = m.Corruption.Max / MurkSizeTuning.MeterScale(m.Full);
            m.Full = f;
            m.Grade = MurkSizeTuning.GradeOf(f);
            m.Corruption.Max = m.Corruption.Value = meter * MurkSizeTuning.MeterScale(f);
        }
        return (w, m, d, at);
    }

    static void Step(PlaneWorld w, Murkling m, Vector2 at, Vector2 aim, bool beam)
    {
        m.Position = at;
        m.Velocity = Vector2.Zero;
        m.ThrowTimer = 100f;
        w.Player.Position = w.Player.PrevPosition = w.Map.Start.Position;
        w.Player.Velocity = Vector2.Zero;
        w.Player.Hp = 100f;
        w.Step(new PlaneInput { Aim = aim, Beam = beam });
    }

    [Fact]
    public void Each_has_its_own_full_size_and_a_grade_by_it_skewed_small()
    {
        var sizes = Enumerable.Range(0, 1000).Select(i => MurkSizeTuning.FullOf(i * 0.1f)).ToList();
        Assert.All(sizes, s => Assert.InRange(s, MurkSizeTuning.Least, MurkSizeTuning.Most));
        var grades = sizes.Select(MurkSizeTuning.GradeOf).ToList();
        int lesser = grades.Count(g => g == MurkGrade.Lesser), regular = grades.Count(g => g == MurkGrade.Regular), elite = grades.Count(g => g == MurkGrade.Big);
        Assert.True(regular > lesser && lesser > elite && elite > 50, $"{lesser} {regular} {elite}");

        var (w, m, _, _) = Budded();
        Assert.True(m.Sized);
        Assert.Equal(MurkSizeTuning.GradeOf(m.Full), m.Grade);
        Assert.Equal(m.Full * MurkSizeTuning.BodyShare, m.Radius, 3);
    }

    [Fact]
    public void A_bigger_one_holds_more_corruption()
    {
        var (_, small, _, _) = Budded(0.38f);
        var (_, big, _, _) = Budded(0.66f);
        Assert.True(big.Corruption.Max > 2f * small.Corruption.Max);
    }

    [Fact]
    public void Its_core_grows_but_its_shell_and_collision_size_stay_full()
    {
        var (w, m, d, at) = Budded(0.6f);
        m.Corruption.Value = m.Corruption.Max * 0.5f;
        Step(w, m, at, d, false);
        Assert.Equal(0.5f, m.CoreFill, 2);
        Assert.Equal(0.6f * MurkSizeTuning.BodyShare, m.Radius, 2);
        Assert.Equal(m.Radius, m.Body, 4);
    }

    [Fact]
    public void Freed_when_its_core_fills_the_shell()
    {
        var (w, m, d, at) = Budded(0.5f);
        for (int i = 0; i < 20 * PlaneWorld.TickRate && m.Alive; i++)
        {
            Step(w, m, at, d, true);
            Assert.Equal(0.5f * MurkSizeTuning.BodyShare, m.Radius, 2);
        }
        Assert.False(m.Alive);
        Assert.Equal(1f, m.CoreFill);
    }

    [Fact]
    public void Its_core_recedes_as_corruption_recovers_after_a_grace()
    {
        var (w, m, d, at) = Budded(0.6f);
        // Burned down a while, then left.
        for (int i = 0; i < 20 * PlaneWorld.TickRate && m.Corruption.Fraction > 0.5f; i++) Step(w, m, at, d, true);
        float burned = m.Corruption.Value;
        Assert.True(burned < m.Corruption.Max);
        for (int i = 0; i < (int)(0.8f * PlaneWorld.TickRate); i++) Step(w, m, at, d, false);
        Assert.Equal(burned, m.Corruption.Value, 2);
        for (int i = 0; i < (int)(1.2f * PlaneWorld.TickRate); i++) Step(w, m, at, d, false);
        Assert.True(m.Corruption.Value > burned + 0.1f * m.Corruption.Max && m.Corruption.Value < m.Corruption.Max, "growing back");
        for (int i = 0; i < 6 * PlaneWorld.TickRate; i++) Step(w, m, at, d, false);
        Assert.Equal(m.Corruption.Max, m.Corruption.Value, 2);
        Assert.Equal(0f, m.CoreFill, 2);
        Assert.Equal(0.6f * MurkSizeTuning.BodyShare, m.Radius, 2);
    }

    [Theory]
    [InlineData(0.55f)]
    [InlineData(0.9f)]
    [InlineData(1.4f)]
    public void None_leaves_shells_and_every_one_leaves_its_core(float full)
    {
        // (0.167.0) Whatever its grade, its loot is lumens: no shells.
        var (w, m, d, at) = Budded(full);
        int shells = w.Shells.Count, cores = w.Cores.Count;
        for (int i = 0; i < 30 * PlaneWorld.TickRate && m.Alive; i++) Step(w, m, at, d, true);
        Assert.False(m.Alive);
        Assert.Equal(shells, w.Shells.Count);
        Assert.Equal(cores + 1, w.Cores.Count);
        Assert.Equal(CoreTuning.Light * full / CoreTuning.StandardRadius, w.Cores.Last().Light, 3);
    }

    /// <summary>A sized murkling of this size 4 m from her, ready to go for her; stepped with her holding still, unlit.</summary>
    static (PlaneWorld W, Murkling M) Facing(float full)
    {
        var (w, m, d, at) = Budded(full);
        m.Radius = m.Body = full;
        m.ThrowTimer = 0f;
        return (w, m);
    }

    [Fact]
    public void A_regular_one_dashes_at_her_strikes_and_knocks_her_away()
    {
        var (w, m) = Facing(0.9f);
        bool dashed = false, struck = false;
        for (int i = 0; i < 4 * PlaneWorld.TickRate && !struck; i++)
        {
            float hp = w.Player.Hp;
            w.Player.Velocity = Vector2.Zero;
            w.Step(new PlaneInput());
            dashed |= m.Dash > 0f;
            struck = w.Player.Hp < hp - 0.5f;
            if (struck) Assert.True(w.Player.Velocity.Length() > 5f, $"{w.Player.Velocity}");
        }
        Assert.True(dashed && struck);
        Assert.False(m.Clinging);
        Assert.Empty(w.MurkShots);
    }

    static (PlaneWorld World, Murkling Murk) MurklingInOpenWater(float full, float range, PlaneOptions? options = null)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f, 30f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(50f, 30f), Radius = 4f });
        var tuning = new Tuning();
        var world = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning), options ?? War);
        var murk = new Murkling { Position = world.Player.Position - Vector2.UnitX * range, Full = full, Bud = 0f };
        world.Murklings.Add(murk);
        return (world, murk);
    }

    [Fact]
    public void The_shell_catches_hits_beyond_the_radius_used_for_movement_and_threat()
    {
        const float radius = 0.9f;
        var (world, murk) = MurklingInOpenWater(radius, 8f, new PlaneOptions
        {
            LumenGrowth = true, RubyMurklings = true, BeamOnly = true, Glow = false,
        });
        world.Step(default);
        Assert.Equal(radius * MurkSizeTuning.BodyShare, murk.Radius, 4);
        Assert.Equal(radius * MurkSizeTuning.BodyShare, murk.Body, 4);
        // (0.354.0) A regular one's shell is twice her radius.
        Assert.Equal(2f * world.Radius, murk.ShellRadius, 2);
        // (0.354.0) A regular one's ram on the first depth takes about 0.07 of a lumen.
        Assert.Equal(0.07f, MurkStrikeTuning.DashDamage * world.MurklingDamageScale(murk) / LumenTuning.Hp, 3);
        Assert.Equal(BlightTuning.MurkCorruption, murk.Corruption.Max, 4);
        Assert.Equal(1f, world.MurklingDamageScale(murk), 4);
        Assert.Equal(BlightTuning.ClingDrain, world.MurklingDrainRate(murk), 4);

        world.DebugBurst(murk.Position + Vector2.UnitY * 0.6f, 0f, 2f);
        Assert.Equal(BlightTuning.MurkCorruption - 2f, murk.Corruption.Value, 4);
    }

    [Theory]
    [InlineData(0.72f)]
    [InlineData(1.20f)]
    public void The_ram_hop_eases_both_ends_and_pauses_after_traveling_its_edge_based_distance(float full)
    {
        var (w, m) = MurklingInOpenWater(full, 10f);
        var start = m.Position;
        m.ThrowTimer = 100f;
        int ticks = (int)MathF.Ceiling(MurkStrikeTuning.HopSeconds / PlaneWorld.Dt);
        var steps = new float[ticks];
        for (int tick = 0; tick < ticks; tick++)
        {
            float previous = m.Position.X;
            w.Step(default);
            steps[tick] = m.Position.X - previous;
        }

        Assert.Equal(MurkStrikeTuning.HopDistance(full), m.Position.X - start.X, 3);
        Assert.Equal(start.Y, m.Position.Y, 3);
        Assert.Equal(MurkStrikeTuning.HopDistance(full), m.HopTravel, 3);
        Assert.InRange(steps[0], 0.001f, steps[ticks / 2] * 0.25f);
        Assert.InRange(steps[^1], 0.001f, steps[ticks / 2] * 0.25f);
        var end = m.Position;
        for (int tick = 0; tick < (int)MathF.Ceiling(MurkStrikeTuning.HopCooldown / PlaneWorld.Dt); tick++) w.Step(default);
        Assert.Equal(end, m.Position);
        w.Step(default);
        Assert.True(m.Position.X > end.X);
    }

    [Theory]
    [InlineData(0.72f)]
    [InlineData(1.20f)]
    public void The_ram_locks_its_aim_before_dashing_without_rolling_or_easing_out(float full)
    {
        var (w, m) = MurklingInOpenWater(full, 5f);
        for (int tick = 0; tick < PlaneWorld.TickRate && (m.Windup <= 0f || m.Windup > BlightTuning.SnapSeconds); tick++)
            w.Step(default);
        Assert.InRange(m.Windup, PlaneWorld.Dt, BlightTuning.SnapSeconds);
        Assert.Equal(Vector2.UnitX, m.Aim);
        w.Player.Position = w.Player.PrevPosition = w.Player.Position + Vector2.UnitY * 6f;
        while (m.Windup > 0f) w.Step(default);
        Assert.Equal(Vector2.UnitX, m.Aim);
        Assert.True(m.Dash > 0f);

        var start = m.Position;
        var steps = new List<float>();
        while (m.Dash > 0f)
        {
            float previous = m.Position.X;
            w.Step(default);
            steps.Add(m.Position.X - previous);
        }
        Assert.Equal(MurkStrikeTuning.RamDashDistance(full), m.Position.X - start.X, 3);
        Assert.Equal(start.Y, m.Position.Y, 3);
        Assert.Equal(0f, m.HopTravel);
        Assert.True(steps[0] > MurkStrikeTuning.HopDistance(full) * 1.5f / MurkStrikeTuning.HopSeconds * PlaneWorld.Dt);
        Assert.True(steps[^1] > steps[steps.Count / 2] && steps[steps.Count / 2] > steps[0]);
        Assert.Equal(Vector2.Zero, m.Velocity);
        w.Step(default);
        Assert.Equal(start.X + MurkStrikeTuning.RamDashDistance(full), m.Position.X, 3);
    }

    [Fact]
    public void A_larger_regular_murkling_deals_more_damage_on_contact_during_a_charge()
    {
        float Hit(float radius)
        {
            var (w, m) = Facing(radius);
            m.Position = w.Player.Position + Line(w, 2f) * 0.7f;
            m.Dash = MurkStrikeTuning.RamDashSeconds;
            float hp = w.Player.Hp;
            w.Step(default);
            return hp - w.Player.Hp;
        }

        float small = Hit(0.72f);
        Assert.True(small > 0f);
        Assert.True(Hit(1.20f) > small);
    }

    [Fact]
    public void A_lesser_one_dashes_and_sticks_to_her()
    {
        var (w, m) = Facing(0.55f);
        for (int i = 0; i < 4 * PlaneWorld.TickRate && !m.Clinging; i++) w.Step(new PlaneInput());
        Assert.True(m.Clinging);
        Assert.Empty(w.MurkShots);
        // (0.155.0) Clinging, it circles her close.
        w.Player.Hp = 100f;
        w.Step(new PlaneInput());
        var first = Vector2.Normalize(m.Position - w.Player.Position);
        for (int i = 0; i < PlaneWorld.TickRate && m.Clinging; i++)
        {
            w.Player.Hp = 100f;
            w.Step(new PlaneInput());
        }
        Assert.True(m.Clinging);
        Assert.Equal(w.OffHer(m) + MurkStrikeTuning.ClingGap, Vector2.Distance(m.Position, w.Player.Position), 2);
        Assert.True(Vector2.Dot(first, Vector2.Normalize(m.Position - w.Player.Position)) < 0.95f);
    }

    [Fact]
    public void With_leeches_off_a_lesser_one_never_sticks_to_her()
    {
        var (w, m) = Facing(0.55f);
        // (The test worlds share their options: put it back.)
        w.Options.Leeches = false;
        try
        {
            bool near = false;
            for (int i = 0; i < 4 * PlaneWorld.TickRate; i++)
            {
                w.Player.Hp = 100f;
                w.Step(new PlaneInput());
                Assert.False(m.Clinging);
                near |= Vector2.Distance(m.Position, w.Player.Position) < w.Radius + w.HullOf(m) + 0.3f;
            }
            Assert.True(near, "it never reached her");
        }
        finally { w.Options.Leeches = true; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_aimed_shot_can_free_a_murkling_while_it_clings(bool fast)
    {
        var w = World(new PlaneOptions
        {
            Corruption = true, Pufferlings = false, Glow = false, BeamBurn = 0f, RubyMurklings = true,
            Gun = fast, FastShots = fast,
        });
        var dir = Line(w, 4f);
        var murk = new Murkling { Position = w.Player.Position + dir * 3.5f, Bud = 0f };
        w.Murklings.Add(murk);
        Vector2 Aim() => Vector2.Normalize(murk.Position - w.Player.Position);
        for (int tick = 0; tick < PlaneWorld.TickRate * 3 && !murk.Clinging; tick++)
            w.Step(new PlaneInput { Aim = Aim(), Beam = true });
        Assert.True(murk.Clinging);

        murk.Corruption.Value = 1f;
        w.Step(default);
        w.Step(new PlaneInput { Aim = Aim(), Fire = true });
        for (int tick = 0; tick < 24 && murk.Alive; tick++) w.Step(default);

        Assert.False(murk.Alive);
        Assert.False(murk.Clinging);
        Assert.Equal(0, w.Clingers);
    }

    [Fact]
    public void An_elite_one_holds_still_and_draws_her_in()
    {
        var (w, m) = Facing(1.4f);
        var at = m.Position;
        float was = Vector2.Distance(w.Player.Position, at);
        for (int i = 0; i < PlaneWorld.TickRate; i++) w.Step(new PlaneInput());
        Assert.True(Vector2.Distance(w.Player.Position, m.Position) < was - 0.5f);
        Assert.True(Vector2.Distance(m.Position, at) < 0.3f);
        Assert.Equal(0f, m.Dash);
    }

    /// <summary>An elite one 3.5 m back along an open line from where she floats, the line leading on away from it.</summary>
    static (PlaneWorld W, Murkling M, Vector2 Away) Puller(float full = 1.4f)
    {
        var (w, m) = Facing(full);
        var start = w.Player.Position;
        var away = Line(w, 11f);
        m.Position = start;
        m.Velocity = Vector2.Zero;
        w.Player.Position = w.Player.PrevPosition = start + away * 3.5f;
        w.Player.Velocity = Vector2.Zero;
        return (w, m, away);
    }

    [Fact]
    public void A_larger_elite_pulls_harder_and_from_farther_away()
    {
        var (smallWorld, small, _) = Puller(1.26f);
        var (bigWorld, big, _) = Puller(1.50f);
        var before = smallWorld.Player.Position;
        smallWorld.Step(default);
        bigWorld.Step(default);
        Assert.True(small.Sucking && big.Sucking);
        Assert.True(Vector2.Distance(bigWorld.Player.Position, before) > Vector2.Distance(smallWorld.Player.Position, before));
        Assert.True(MurkStrikeTuning.PullReach(big.Full) > MurkStrikeTuning.PullReach(small.Full));
    }

    [Fact]
    public void She_swims_slowly_out_of_even_the_largest_elites_pull()
    {
        // (0.399.0) The pull slows her, never holds her.
        var (w, m, away) = Puller(MurkSizeTuning.Most);
        float was = Vector2.Distance(w.Player.Position, m.Position);
        for (int i = 0; i < PlaneWorld.TickRate; i++) w.Step(new PlaneInput { Move = away });
        float now = Vector2.Distance(w.Player.Position, m.Position);
        Assert.True(now > was + 0.3f, $"she did not get away: {was:0.00} -> {now:0.00} m");
        Assert.True(now < was + w.CruiseSpeed * 0.8f, "its pull did not slow her");
    }

    [Fact]
    public void Her_dash_breaks_a_big_ones_pull()
    {
        var (w, m, away) = Puller();
        float was = Vector2.Distance(w.Player.Position, m.Position);
        for (int i = 0; i < PlaneWorld.TickRate / 2; i++) w.Step(new PlaneInput { Move = away, Dash = i == 0 });
        Assert.True(Vector2.Distance(w.Player.Position, m.Position) > was + 2f, "her dash did not get her out");
    }

    [Fact]
    public void An_elite_one_swims_to_her_till_she_is_in_its_reach()
    {
        var (w, m, away) = Puller();
        // Out of its reach, in its sense: it comes, then stops once she is within its reach.
        float reach = MurkStrikeTuning.PullReach(m.Full);
        float far = reach + 1f;
        var her = m.Position + away * Math.Min(far, 10.5f);
        m.Position = her - away * far;
        Assert.True(w.Clear(m.Position, m.Radius) && w.LineOfSight(m.Position, her), "no open water for the test");
        var start = m.Position;
        for (int i = 0; i < 2 * PlaneWorld.TickRate; i++)
        {
            w.Player.Position = w.Player.PrevPosition = her;
            w.Step(new PlaneInput());
        }
        Assert.True(Vector2.Distance(m.Position, start) > 0.5f, "it did not come");
        Assert.True(Vector2.Distance(m.Position, her) < reach);
        Assert.True(m.Sucking);
    }

    [Fact]
    public void The_magnet_alternates_its_power_stroke_between_the_two_ends()
    {
        var (w, m) = MurklingInOpenWater(1.35f, 18f);
        m.Grade = MurkGrade.Big;
        var start = m.Position;
        float range = MurkStrikeTuning.PullReach(m.Full) + 2f;
        bool right = false, left = false;
        for (int tick = 0; tick < PlaneWorld.TickRate; tick++)
        {
            w.Player.Position = w.Player.PrevPosition = m.Position + Vector2.UnitX * range;
            w.Step(default);
            var motion = Assert.IsType<MagnetMotion>(m.Magnet);
            Assert.True(motion.CanSwim);
            Assert.False(m.Sucking);
            if (tick < MagnetMotion.StrokeSeconds * PlaneWorld.TickRate)
                right |= motion.FinThrust.Y > 0.1f && motion.FinThrust.X <= 0f && motion.FinOffset.Y < -0.1f;
            else
                left |= motion.FinThrust.X > 0.1f && motion.FinThrust.Y <= 0f && motion.FinOffset.X < -0.1f;
        }
        Assert.True(right && left);
        Assert.True(m.Position.X > start.X + 0.5f);
    }

    [Fact]
    public void Pursuit_uses_more_paddle_travel_and_thrust_than_a_dormant_drift()
    {
        (float Travel, float Force) Stroke(bool dormant)
        {
            var (w, m) = MurklingInOpenWater(1.35f, 10f, new PlaneOptions { Boss = War.Boss, RubyMurklings = dormant });
            m.Grade = MurkGrade.Big;
            float travel = 0f, force = 0f;
            for (int tick = 0; tick < MagnetMotion.StrokeSeconds * PlaneWorld.TickRate; tick++)
            {
                w.Step(default);
                var motion = Assert.IsType<MagnetMotion>(m.Magnet);
                travel = MathF.Max(travel, MathF.Abs(motion.FinOffset.Y));
                force = MathF.Max(force, motion.FinThrust.Y);
            }
            return (travel, force);
        }

        var drift = Stroke(dormant: true);
        var chase = Stroke(dormant: false);
        Assert.True(chase.Travel > drift.Travel && drift.Travel > 0f);
        Assert.True(chase.Force > drift.Force && drift.Force > 0f);
    }

    [Fact]
    public void Each_magnet_morph_takes_a_second_and_overshoots_with_paddles_tucked()
    {
        var (w, m) = MurklingInOpenWater(1.35f, 4f);
        m.Grade = MurkGrade.Big;
        var start = m.Position;
        var near = w.Player.Position;
        var far = start + Vector2.UnitX * (MurkStrikeTuning.PullReach(m.Full) + 2f);
        int ticks = (int)(MagnetMotion.MorphSeconds * PlaneWorld.TickRate);

        void StepToward(Vector2 target)
        {
            w.Player.Position = w.Player.PrevPosition = target;
            w.Player.Velocity = Vector2.Zero;
            w.Step(default);
        }

        float high = 0f, low = 1f;
        for (int tick = 0; tick < ticks; tick++)
        {
            StepToward(near);
            var motion = Assert.IsType<MagnetMotion>(m.Magnet);
            Assert.False(motion.CanSwim);
            Assert.Equal(Vector2.Zero, motion.FinThrust);
            Assert.Equal(start, m.Position);
            high = MathF.Max(high, motion.Curl);
            if (tick == ticks / 2) Assert.InRange(motion.Curl, 0.5f, 0.9f);
        }
        Assert.True(high > 1f);
        Assert.Equal(1f, m.Magnet!.Curl, 4);

        for (int tick = 0; tick < ticks - 1; tick++)
        {
            StepToward(far);
            Assert.False(m.Magnet.CanSwim);
            Assert.Equal(Vector2.Zero, m.Magnet.FinThrust);
            Assert.Equal(start, m.Position);
            low = MathF.Min(low, m.Magnet.Curl);
        }
        Assert.True(low < 0f);
        StepToward(far);
        Assert.True(m.Magnet.CanSwim);
        Assert.Equal(0f, m.Magnet.Curl, 4);
    }
}
