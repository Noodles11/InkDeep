using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Shots and dash contact can pop bubble vaults within reach.</summary>
public class VaultShotTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    [Fact]
    public void A_shot_pops_a_vault()
    {
        PlaneVault? popped = null;
        for (int level = 1; level <= 4 && popped is null; level++)
        {
            var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, 1, level));
            var w = new PlaneWorld(map, new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), new PlaneOptions { Adventure = true, Glow = false, Gun = true, Specks = true });
            w.Murklings.Clear();
            foreach (var vault in w.Vaults)
            {
                // (Holding an orb's worth of lumens: they spill as specks.)
                vault.Shells.Clear();
                vault.Lumens = SpeckTuning.OrbWorth;
                // (From open water a few metres off its face, in sight of it.)
                var face = -vault.Wall;
                var at = Enumerable.Range(0, 7).Select(k => vault.Position + Rotate(face, (k - 3) * 0.35f) * 3.5f)
                    .FirstOrDefault(p => w.Clear(p, w.Radius + 0.1f) && w.LineOfSight(p, vault.Position));
                if (at == Vector2.Zero) continue;
                var aim = Vector2.Normalize(vault.Position - at);
                vault.Height = -VaultTuning.Band;
                for (int i = 0; i < 90 && !vault.Burst; i++)
                {
                    w.Player.Position = w.Player.PrevPosition = at;
                    w.Player.Velocity = Vector2.Zero;
                    w.Player.Hp = w.Run.MaxHp;
                    w.Step(new PlaneInput { Fire = i % 15 == 0, Aim = aim });
                }
                Assert.True(vault.Burst, "her shots did not pop the vault");
                Assert.Contains(w.Events, e => e.Type == PlaneEventType.SpecksDropped && e.Position == vault.Position && MathF.Abs(e.Size - SpeckTuning.OrbWorth) < 1e-4f);
                popped = vault;
                break;
            }
        }
        Assert.NotNull(popped);
    }

    static PlaneWorld World()
    {
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, 1, 1));
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(Catalog.Value, new Tuning()), new PlaneOptions { Adventure = true, Glow = false, Gun = true });
        w.Murklings.Clear();
        return w;
    }

    [Fact]
    public void Growth_thins_the_same_vault_sites_and_shrinking_restores_their_contents()
    {
        var w = World();
        w.Options.LumenGrowth = w.Options.LumenSize = true;
        w.Vaults.Clear();
        var near = new PlaneVault { Position = w.Player.Position, SpawnRank = 0.4f, Lumens = SpeckTuning.OrbWorth };
        var always = new PlaneVault { Position = near.Position + Vector2.UnitY * 6f, SpawnRank = 0.1f };
        w.Vaults.AddRange(new[] { near, always });
        w.Player.Hp = LumenTuning.Start * LumenTuning.Hp;
        w.Step(default);
        Assert.All(w.Vaults, v => Assert.True(v.Reachable));
        float height = near.Height;

        w.Player.Hp = 3f * LumenTuning.Hp;
        w.Step(new PlaneInput { Dash = true, Aim = -Vector2.UnitX });
        Assert.True(near.Suppressed);
        Assert.False(near.Reachable);
        Assert.False(near.Burst);
        Assert.True(always.Reachable);
        Assert.Equal(height, near.Height);

        w.Player.Hp = LumenTuning.Start * LumenTuning.Hp;
        w.Player.Position = w.Player.PrevPosition = near.Position - Vector2.UnitX * 5f;
        w.Player.Velocity = Vector2.Zero;
        w.Step(default);
        Assert.True(near.Reachable);
        Assert.True(near.Height > height);
        Assert.Equal(SpeckTuning.OrbWorth, near.Lumens);
    }

    [Fact]
    public void The_last_tick_of_a_dash_pops_only_vaults_on_its_path_and_within_reach()
    {
        var start = new Vector2(40f);
        var map = new LevelMap { Templated = true };
        Array.Fill(map.Heights, -2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start });
        var tuning = new Tuning { DashCoast = PlaneWorld.Dt, DashMultiplier = 30f };
        var w = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning), new PlaneOptions { OpenSea = true });
        var mid = start + Vector2.UnitX * 1.5f;
        var reachable = new PlaneVault { Position = mid };
        var deep = new PlaneVault { Position = mid, Height = -VaultTuning.Band - 0.5f };
        var beside = new PlaneVault { Position = mid + Vector2.UnitY * 3f };
        w.Vaults.AddRange(new[] { reachable, deep, beside });
        reachable.Shells.Add(ShellKind.Cowrie);

        w.Player.Position = mid;
        w.Step(default);
        Assert.False(reachable.Burst);

        w.Player.Position = start;
        w.Step(new PlaneInput { Dash = true, Aim = Vector2.UnitX });
        Assert.False(w.Player.IsDashing);
        Assert.True(Vector2.Distance(w.Player.Position, mid) > w.Radius + reachable.Radius);
        Assert.True(reachable.Burst);
        Assert.False(deep.Burst);
        Assert.False(beside.Burst);
        Assert.Single(w.Events, e => e.Type == PlaneEventType.VaultBurst);
        Assert.Contains(w.Shells, shell => shell.Kind == ShellKind.Cowrie);
    }

    [Fact]
    public void A_vault_takes_about_ten_seconds_to_rise_through_her_reach()
    {
        float h = -VaultTuning.Band, t = 0f;
        while (h <= VaultTuning.Band) { h += VaultTuning.Slow / PlaneWorld.TickRate; t += 1f / PlaneWorld.TickRate; }
        Assert.InRange(t, 9.5f, 10.5f);
        // (Past her reach above, it is gone soon after: 0.169.0.)
        Assert.InRange(VaultTuning.Gone - VaultTuning.Band, 0.01f, 0.5f);
    }

    [Fact]
    public void Vaults_rise_and_one_gone_above_starts_anew_from_below_somewhere_else()
    {
        var w = World();
        Assert.NotEmpty(w.Vaults);
        var v = w.Vaults[0];
        var was = v.Position;
        v.Height = VaultTuning.Gone - 0.001f;
        v.Burst = true;
        w.Step(default);
        Assert.False(v.Burst);
        Assert.Equal(1, v.Generation);
        Assert.True(v.Height < VaultTuning.Start + 0.1f);
        Assert.True(Vector2.Distance(v.Position, was) >= VaultTuning.MoveMin - 0.01f, "it came up in the same spot");
        Assert.False(w.BubbleFree(v.Position));
        float h = v.Height;
        w.Step(default);
        Assert.True(v.Height > h);
    }

    [Fact]
    public void Out_of_her_reach_a_shot_passes_it_and_her_light_fills_only_one_within_reach_full_or_empty()
    {
        var w = World();
        var v = w.Vaults.First(x => x.Holds);
        v.Height = -VaultTuning.Band - 0.5f;
        var at = w.Player.Position;
        v.Position = at + new Vector2(2.5f, 0f);
        for (int i = 0; i < 60; i++)
        {
            w.Player.Position = w.Player.PrevPosition = at;
            v.Height = -VaultTuning.Band - 0.5f;
            w.Step(new PlaneInput { Fire = i % 15 == 0, Aim = Vector2.UnitX });
        }
        Assert.False(v.Burst);

        var empty = new PlaneVault { Position = at + new Vector2(2.5f, 0f), Wall = Vector2.UnitX, Radius = 0.8f };
        var full = new PlaneVault { Position = at + new Vector2(2.5f, 0f), Wall = Vector2.UnitX, Radius = 0.8f, Lumens = SpeckTuning.OrbWorth };
        var under = new PlaneVault { Position = at + new Vector2(2.5f, 0f), Wall = Vector2.UnitX, Radius = 0.8f, Lumens = SpeckTuning.OrbWorth };
        w.Vaults.Clear();
        w.Vaults.Add(empty);
        w.Vaults.Add(full);
        w.Vaults.Add(under);
        for (int i = 0; i < 30; i++)
        {
            w.Player.Position = w.Player.PrevPosition = at;
            empty.Height = full.Height = 0f;
            under.Height = -VaultTuning.Band - 0.3f;
            w.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        }
        Assert.True(empty.Light > 0f);
        Assert.True(full.Light > 0f);
        Assert.Equal(0f, under.Light);
        Assert.True(w.Seen(empty));
        Assert.False(w.Seen(under));
    }

    static Vector2 Rotate(Vector2 v, float a) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
}
