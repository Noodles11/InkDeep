using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Plane-locked movement and heightfield collision (DESIGN-TOPDOWN §2.2, §4.5).</summary>
public class PlaneWorldTests
{
    static readonly Lazy<LevelMap> Shared = new(() => TopDownGenerator.Generate(new RunStreams(SeedCode.Parse("KELP7Q2Z")), new LevelId(1, 1, 3)));

    static PlaneWorld World() => new(Shared.Value, new Tuning());

    /// <summary>The way from her start with the longest run of open water.</summary>
    static Vector2 DownTheCorridor(PlaneWorld w)
    {
        Vector2 best = Vector2.UnitX;
        float longest = -1f;
        for (int k = 0; k < 64; k++)
        {
            var dir = new Vector2(MathF.Cos(k * MathF.Tau / 64f), MathF.Sin(k * MathF.Tau / 64f));
            float d = 0f;
            while (d < 80f && w.Clear(w.Player.Position + dir * (d + 0.5f), w.Radius)) d += 0.5f;
            if (d > longest) (longest, best) = (d, dir);
        }
        return best;
    }

    static void Hold(PlaneWorld w, Vector2 move, int ticks, bool dash = false)
    {
        for (int i = 0; i < ticks; i++) w.Step(new PlaneInput { Move = move, Dash = dash && i == 0 });
    }

    [Fact]
    public void SheCruisesAtSixMetresASecondAfterAJetStart()
    {
        var w = World();
        Vector2 dir = DownTheCorridor(w);
        float peak = 0f;
        for (int i = 0; i < 18; i++)
        {
            w.Step(new PlaneInput { Move = dir });
            peak = MathF.Max(peak, w.Player.Velocity.Length());
        }
        Assert.True(peak > 6f * 1.5f, $"jet start peak {peak:0.0} m/s");
        Hold(w, dir, 42);
        Assert.Equal(6f, w.Player.Velocity.Length(), 1);
    }

    [Fact]
    public void LettingGoStopsHerQuickly()
    {
        var w = World();
        Vector2 dir = DownTheCorridor(w);
        Hold(w, dir, 40);
        Hold(w, Vector2.Zero, 8); // 0.13 s
        Assert.True(w.Player.Velocity.Length() < 0.5f, $"{w.Player.Velocity.Length():0.00} m/s");
    }

    [Fact]
    public void HoldingTheDashKeySheSwimsOnFastAfterItsBurst_LettingGoSheSlowsToHerCruise()
    {
        var t = new Tuning();
        var w = World();
        Vector2 dir = DownTheCorridor(w);
        w.Step(new PlaneInput { Move = dir, Dash = true, DashHeld = true });
        // Past the burst (0.24 s), still held: her sprint, not her cruise.
        for (int i = 0; i < 40; i++) w.Step(new PlaneInput { Move = dir, DashHeld = true });
        Assert.True(w.Player.Sprinting);
        Assert.Equal(6f * t.SprintMultiplier, w.Player.Velocity.Length(), 0);
        // Let go: back to her cruise.
        for (int i = 0; i < 60; i++) w.Step(new PlaneInput { Move = dir });
        Assert.False(w.Player.Sprinting);
        Assert.Equal(6f, w.Player.Velocity.Length(), 0);
    }

    [Fact]
    public void TheInkDashBurstsLeavesInkAndCoolsDown()
    {
        var t = new Tuning();
        var w = World();
        Vector2 dir = DownTheCorridor(w);
        w.Step(new PlaneInput { Move = dir, Dash = true });
        Assert.Equal(6f * t.DashMultiplier, w.Player.Velocity.Length(), 1);
        Assert.True(w.Player.DashInvulnerableTimer > 0.3f);
        Assert.Single(w.Clouds);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.DashStarted);
        // No second dash until the cooldown (0.85 s) runs out.
        Hold(w, dir, 20);
        w.Step(new PlaneInput { Move = dir, Dash = true });
        Assert.Single(w.Clouds);
        Hold(w, dir, 40);
        w.Step(new PlaneInput { Move = dir, Dash = true });
        Assert.Equal(2, w.Clouds.Count);
    }

    [Fact]
    public void RidgesBlockHerAndSheSlidesAlongThem()
    {
        var w = World();
        // Straight at the nearest edge of the square: the rim stops her, a little way into its soft edge (PlaneGoo.cs) and
        // never further.
        Vector2 start = w.Map.Start.Position;
        float[] edges = { start.Y, LevelMap.Seeded - start.X, LevelMap.Seeded - start.Y, start.X };
        int side = Array.IndexOf(edges, edges.Min());
        Vector2 outward = side switch { 0 => -Vector2.UnitY, 1 => Vector2.UnitX, 2 => Vector2.UnitY, _ => -Vector2.UnitX };
        for (int i = 0; i < 180; i++)
        {
            w.Step(new PlaneInput { Move = outward });
            Assert.True(w.GooAt(w.Player.Position).Depth <= GooTuning.Most + 0.05f, $"too deep in rock at {w.Player.Position}");
        }
        var held = w.Player.Position;
        Hold(w, outward, 30);
        Assert.True(Vector2.Distance(held, w.Player.Position) < 0.3f, "she still sinks on into the rock");

        // Pressing diagonally into the wall, she keeps gliding along it.
        Vector2 along = new(-outward.Y, outward.X);
        Vector2 before = w.Player.Position;
        Hold(w, Vector2.Normalize(outward + along), 30);
        float slid = Vector2.Dot(w.Player.Position - before, along);
        Assert.True(MathF.Abs(slid) > 1f || !w.Clear(before + along * 1.5f, w.Radius), $"slid {slid:0.0} m");
    }

    [Fact]
    public void ShePassesUnderArchesButNeverIntoTheWalls()
    {
        // Swim the shortest route to the rift: every step stays in open water and she gets there.
        var w = World();
        // The rock alone: no pots (she would break them) in a narrow throat.
        w.Vases.Clear();
        // A route with a body-width margin, as a player would swim it (not grazing every lip).
        var path = LevelValidator.ShortestPath(w.Map, w.Map.Start.Position, w.Map.Exit.Position, clearance: 1f);
        Assert.NotEmpty(path);
        int target = 0, progress = 0;
        for (int tick = 0; tick < 60 * 120 && Vector2.Distance(w.Player.Position, w.Map.Exit.Position) > 3f; tick++)
        {
            // Steer a couple of cells ahead of the nearest point of the route.
            for (int i = progress; i < Math.Min(path.Count, progress + 12); i++)
                if (Vector2.Distance(path[i], w.Player.Position) < Vector2.Distance(path[progress], w.Player.Position)) progress = i;
            target = Math.Min(path.Count - 1, progress + 2);
            Vector2 to = path[target] - w.Player.Position;
            w.Step(new PlaneInput { Move = to.LengthSquared() > 1e-4f ? Vector2.Normalize(to) : Vector2.Zero });
            Assert.True(w.Clear(w.Player.Position, w.Radius));
        }
        Assert.True(Vector2.Distance(w.Player.Position, w.Map.Exit.Position) <= 3f, $"she stopped at {w.Player.Position} (waypoint {target}/{path.Count} at {path[target]}, h {w.Map.HeightAt(w.Player.Position):0.00}, start {w.Map.Start.Position}, rift {w.Map.Exit.Position})");
    }

    [Fact]
    public void ALongSealedWallOpensOnlyAGateInItsMiddle()
    {
        var map = TestLevels.All(p => p.HasBoss).Select(TestLevels.Get).First(m => m.WeakRocks.Any(r => r.Gate < r.Radius));
        var w = new PlaneWorld(map, new Tuning());
        var seal = w.Seals.First(s => s.Rock.Gate < s.Rock.Radius);
        var rock = seal.Rock;
        for (int k = 0; k < 60 && !seal.Open; k++) w.DebugStrikeSeal();
        Assert.True(seal.Open);
        // Its gate is open; either side of it the wall still stands.
        Assert.True(w.Clear(rock.Center, 0.4f));
        Assert.False(w.Clear(rock.Center + rock.Across * (rock.Radius - 0.6f), 0.4f));
        Assert.False(w.Clear(rock.Center - rock.Across * (rock.Radius - 0.6f), 0.4f));
    }

    [Fact]
    public void MovementIsDeterministic()
    {
        ulong Run()
        {
            var w = World();
            for (int i = 0; i < 600; i++)
            {
                float a = i * 0.013f;
                w.Step(new PlaneInput { Move = new Vector2(MathF.Cos(a), MathF.Sin(a)), Dash = i % 97 == 0 });
            }
            return w.StateHash();
        }
        Assert.Equal(Run(), Run());
    }
}
