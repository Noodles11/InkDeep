using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using InkDeep.Core.Saves;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>Her whirl (PlaneWhirl.cs): by the Maelstrom pearl and by hand, its light, its push and its achievement.</summary>
public class WhirlTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World()
    {
        var run = new PlaneRun(Catalog.Value, new Tuning());
        run.Add("maelstrom");
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => TestLevels.General(p) && !p.HasBoss)), new Tuning(), run,
            new PlaneOptions { Adventure = true, RubyMurklings = true, BeamOnly = true, SwitchableLight = true, Glow = false, BeamBurn = 0f });
        w.Murklings.Clear();
        w.Player.Hp = 150f;
        return w;
    }

    static float Turned(Vector2 a, Vector2 b) => MathF.IEEERemainder(MathF.Atan2(b.Y, b.X) - MathF.Atan2(a.Y, a.X), MathF.Tau);

    /// <summary>A hand turning at this speed (rad/s) for this long, seen every other step as a 30 fps mouse is; what she did.</summary>
    static float Turn(PlaneWorld w, ref float hand, float speed, float seconds, Action? each = null)
    {
        float most = 0f;
        for (int i = 0; i < seconds * PlaneWorld.TickRate; i++)
        {
            if (i % 2 == 0) hand += 2f * speed * PlaneWorld.Dt;
            w.Step(new PlaneInput { Aim = new Vector2(MathF.Cos(hand), MathF.Sin(hand)), Beam = true });
            most = MathF.Max(most, w.WhirlPower);
            each?.Invoke();
        }
        return most;
    }

    [Fact]
    public void The_pearl_whirls_her_up_holds_two_seconds_and_slows_as_it_sped_up_back_to_her_aim()
    {
        var w = World();
        float before = w.Lumens;
        int up = 0, full = 0, down = 0, total = 0;
        float last = 0f, fastest = 0f;
        for (int i = 0; i < 8 * PlaneWorld.TickRate; i++)
        {
            var was = w.Player.Aim;
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true, UseActive = i == 0 });
            if (i > 0) fastest = MathF.Max(fastest, MathF.Abs(Turned(was, w.Player.Aim)) / PlaneWorld.Dt);
            if (w.Player.WhirlPhase == WhirlPhase.None && i > 0) break;
            total++;
            if (w.WhirlPower >= 0.999f) full++;
            else if (w.WhirlPower > last) up++;
            else if (w.WhirlPower < last) down++;
            last = w.WhirlPower;
        }
        Assert.InRange(before - w.Lumens, LumenTuning.Active - 0.001f, LumenTuning.Active + 0.01f);
        Assert.InRange(fastest, WhirlTuning.TopSpeed - 0.5f, WhirlTuning.TopSpeed + 0.5f);
        Assert.InRange(full / (float)PlaneWorld.TickRate, 1.95f, 2.15f);
        Assert.InRange(up - down, -4, 4);
        Assert.InRange(up / (float)PlaneWorld.TickRate, WhirlTuning.SpinUp - 0.1f, WhirlTuning.SpinUp + 0.1f);
        // (At most a turn more at the settling pace, to come round to her aim.)
        Assert.True(total < (2f * WhirlTuning.SpinUp + 2f + MathF.Tau / WhirlTuning.Settle + 0.1f) * PlaneWorld.TickRate);
        Assert.Equal(Vector2.UnitX, w.Player.Aim);
    }

    [Fact]
    public void Used_again_while_it_whirls_her_it_costs_nothing()
    {
        var w = World();
        for (int i = 0; i < 60; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = i is 0 or 50 });
        Assert.InRange(1f - w.Lumens, LumenTuning.Active - 0.001f, LumenTuning.Active + 0.01f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Turned_fast_enough_by_hand_she_whirls_and_a_slower_hand_keeps_her_at_it(float way)
    {
        var w = World();
        float hand = 0f;
        Assert.Equal(1f, Turn(w, ref hand, way * 13f, 3f), 3);
        Assert.Equal(way, w.Player.WhirlTurn);
        // Helped: half the speed that set her off holds her there.
        Turn(w, ref hand, way * 7f, 2f, () => Assert.Equal(1f, w.WhirlPower, 3));
        // The hand stops: she slows smoothly, over as long as the pearl's, and ends where it aims.
        float was = 1f;
        int steps = 0;
        while (w.Player.WhirlPhase != WhirlPhase.None && steps++ < 300)
        {
            Turn(w, ref hand, 0f, PlaneWorld.Dt);
            Assert.InRange(was - w.WhirlPower, 0f, 0.03f);
            was = w.WhirlPower;
        }
        Assert.InRange(steps / (float)PlaneWorld.TickRate, 0.8f * WhirlTuning.SpinUp, WhirlTuning.SpinUp + MathF.Tau / WhirlTuning.Settle + 0.5f);
        Assert.InRange(MathF.Abs(Turned(w.Player.Aim, new Vector2(MathF.Cos(hand), MathF.Sin(hand)))), 0f, 0.01f);
    }

    [Fact]
    public void Aiming_about_in_a_fight_never_sets_her_whirling()
    {
        var w = World();
        float hand = 0f;
        Assert.Equal(0f, Turn(w, ref hand, 8f, 3f));
        // Flicked from side to side, and one quick turn round.
        w = World();
        for (int i = 0; i < 20; i++) Assert.Equal(0f, Turn(w, ref hand, i % 2 == 0 ? 30f : -30f, 0.1f));
        Turn(w, ref hand, 0f, 1f);
        Assert.Equal(0f, Turn(w, ref hand, 25f, 0.24f));
        Assert.Equal(0f, Turn(w, ref hand, 0f, 1f));
    }

    [Fact]
    public void At_full_speed_her_beam_shines_all_round_her()
    {
        var w = World();
        w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        float cone = w.Beam.HalfAngle;
        var behind = Enumerable.Range(0, 40).Select(i => w.Player.Position - Vector2.UnitX * 0.1f * i).TakeWhile(q => w.Map.IsOpen(q)).Last();
        Assert.False(w.BeamReaches(behind, 0f, 0.05f));
        w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true, UseActive = true });
        for (int i = 0; i < 20; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        Assert.Equal(cone, w.Beam.HalfAngle, 3);
        for (int i = 0; i < 80; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        Assert.Equal(MathF.PI, w.Beam.HalfAngle, 3);
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.Tau / 16f;
            Assert.True(w.BeamReaches(w.Player.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 0.6f, 0f, 0.05f));
        }
    }

    [Fact]
    public void The_water_pushes_harder_the_faster_she_turns_and_a_pot_only_when_she_is_fast()
    {
        var w = World();
        var way = Enumerable.Range(0, 32).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 32f), MathF.Sin(i * MathF.Tau / 32f)))
            .First(d => Enumerable.Range(1, 16).All(k => w.Clear(w.Player.Position + d * k * 0.5f, 0.6f)));
        // What a step of the whirl does to a thing 3 m off her, up to speed by this much.
        (float Shell, float Pot) At(float up)
        {
            w.Shells.Clear();
            w.Vases.Clear();
            var shell = new PlaneShell { Position = w.Player.Position + way * 3f };
            var pot = new PlaneVase { Position = w.Player.Position + way * 3f, Radius = 0.4f };
            // (One after the other: a pot stands in a shell's way.)
            void Step()
            {
                w.Player.WhirlPhase = WhirlPhase.Up;
                w.Player.WhirlUp = up;
                w.Step(new PlaneInput { Aim = way });
            }
            w.Shells.Add(shell);
            Step();
            float carried = Vector2.Distance(shell.Position, w.Player.Position) - 3f;
            w.Shells.Clear();
            w.Vases.Add(pot);
            Step();
            return (carried, Vector2.Distance(pot.Position, w.Player.Position) - 3f);
        }
        var slow = At(0.35f);
        var fast = At(0.97f);
        Assert.True(slow.Shell > 0.005f && fast.Shell > 2f * slow.Shell, $"{slow} {fast}");
        Assert.Equal(0f, slow.Pot, 3);
        Assert.True(fast.Pot > 0.02f, $"{fast}");
    }

    [Fact]
    public void Murklings_round_her_and_on_her_are_thrown_clear_and_kept_there()
    {
        var w = World();
        var murks = Enumerable.Range(0, 6).Select(i =>
        {
            var m = w.DebugBud(w.Player.Position + new Vector2(MathF.Cos(i), MathF.Sin(i)) * 1.5f, prime: false);
            m.Bud = 0f;
            return m;
        }).ToList();
        murks[0].Clinging = true;
        for (int i = 0; i < (WhirlTuning.SpinUp + 1.5f) * PlaneWorld.TickRate; i++)
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true, UseActive = i == 0 });
        Assert.All(murks, m => Assert.False(m.Clinging));
        Assert.All(murks, m => Assert.True(Vector2.Distance(m.Position, w.Player.Position) > 3f, $"{Vector2.Distance(m.Position, w.Player.Position)} m"));
    }

    [Fact]
    public void Whirling_by_hand_the_first_time_earns_the_pearl_and_the_pearl_itself_does_not()
    {
        var profile = new Profile();
        var earned = new PlaneAchievements(profile, customSeed: false);
        var w = World();
        for (int i = 0; i < 2 * PlaneWorld.TickRate; i++)
        {
            w.Step(new PlaneInput { Aim = Vector2.UnitX, UseActive = i == 0 });
            Assert.Empty(earned.Observe(w));
        }
        w = World();
        int times = 0;
        float hand = 0f;
        Turn(w, ref hand, 14f, 4f, () => times += earned.Observe(w).Count(id => id == Achievements.SpinCycle));
        Assert.Equal(1, times);
        var run = new PlaneRun(Catalog.Value, new Tuning());
        Assert.DoesNotContain("maelstrom", run.Offer("treasure", Array.Empty<string>()));
        run.Unlocked.Add(Achievements.SpinCycle);
        Assert.Contains("maelstrom", run.Offer("treasure", Array.Empty<string>()));
    }
}
