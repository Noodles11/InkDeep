using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>The pearls past the shot modifiers: stats, Pearl Diver, Starfish Arm, Ink Sac, Remora, the hook, the actives.</summary>
public class PlanePearlEffectTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static readonly Lazy<LevelMap> Room = new(() => TestLevels.Get(TestLevels.Find(p => p.Treasures == 1 && !p.HasBoss)));

    /// <summary>A world on a quiet level (no mobs unless a test adds them) with these pearls.</summary>
    static PlaneWorld World(params string[] pearls)
    {
        var run = new PlaneRun(Catalog.Value, new Tuning());
        foreach (string id in pearls) run.Add(id);
        var w = new PlaneWorld(Room.Value, new Tuning(), run);
        w.Mobs.Clear();
        w.Pearls.Clear();
        return w;
    }

    static readonly PlaneInput Fire = new() { Aim = Vector2.UnitX, Fire = true };

    /// <summary>The direction from her start with the longest open run, room either side of it.</summary>
    static Vector2 OpenAim(PlaneWorld w, float side = 2.5f)
    {
        var from = w.Player.Position;
        return Enumerable.Range(0, 32).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 32f), MathF.Sin(i * MathF.Tau / 32f)))
            .OrderByDescending(d => Enumerable.Range(0, 30).TakeWhile(k => w.Map.IsOpen(from + d * (k * 0.5f)) && w.Map.IsOpen(from + d * (k * 0.5f) + new Vector2(-d.Y, d.X) * side) && w.Map.IsOpen(from + d * (k * 0.5f) - new Vector2(-d.Y, d.X) * side)).Count()).First();
    }

    static PlaneMob Still(Vector2 at, ulong seed)
    {
        var mob = new PlaneMob { Position = at, Rng = new Rng(seed), FireTimer = 99f, Hp = 1000f };
        mob.Home = at;
        return mob;
    }

    [Fact]
    public void PearlDiverChargesWhileHeldAndThrowsOnRelease()
    {
        var w = World("pearl_diver");
        int full = 0;
        for (int i = 0; i < 80; i++)
        {
            w.Step(Fire);
            full += w.Events.Count(e => e.Type == PlaneEventType.ChargeFull);
        }
        Assert.Empty(w.Shots);
        Assert.Equal(1, full);

        w.Step(new PlaneInput { Aim = Vector2.UnitX });
        var pearl = w.Shots.Single(s => s.FromPlayer);
        Assert.Equal(1f, pearl.Charged, 3);
        Assert.Equal(PlaneCombatTuning.ShotDamage * PlaneCombatTuning.ChargeDamage, pearl.Damage, 3);
        Assert.Equal(PlaneCombatTuning.ShotRadius * PlaneCombatTuning.ChargeSize, pearl.Radius, 3);
        Assert.Equal(0f, w.Player.Charge);
    }

    [Fact]
    public void PearlDiverTapThrowsAPlainBubble()
    {
        var w = World("pearl_diver");
        w.Step(Fire);
        w.Step(new PlaneInput { Aim = Vector2.UnitX });
        var shot = w.Shots.Single(s => s.FromPlayer);
        Assert.True(shot.Damage < PlaneCombatTuning.ShotDamage * 1.1f);
    }

    [Fact]
    public void BubbleShieldTurnsHitsAwayAndCostsHerLumens()
    {
        var w = World("bubble_shield");
        var p = w.Player;
        float full = p.Hp;
        Assert.Equal(LumenTuning.Active, w.ActiveCost);
        w.Step(new PlaneInput { UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ActiveUsed);
        Assert.Equal(full - LumenTuning.Active * LumenTuning.Hp, p.Hp, 0.05f);

        float hp = p.Hp;
        w.Shots.Add(new PlaneShot { Position = p.Position, Line = p.Position, Velocity = Vector2.UnitX, Life = 1f, Needle = true, Damage = 8f, Radius = 0.18f });
        w.Step(default);
        Assert.Equal(hp, p.Hp, 0.05f);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ShieldBlocked);

        // Not with less than its cost left.
        p.Hp = LumenTuning.Active * LumenTuning.Hp * 0.9f;
        w.Step(new PlaneInput { UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ActiveNotReady);
    }

    [Fact]
    public void PrismPearlSplitsHerIntoRedGreenAndBlue_EachShoots_AHitOnAnyIsHers_ThenTheyRejoin()
    {
        var w = World("prism_pearl");
        var p = w.Player;
        // The way with the most room either side of it.
        var from = p.Position;
        var aim = Enumerable.Range(0, 32).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 32f), MathF.Sin(i * MathF.Tau / 32f)))
            .OrderByDescending(d => Enumerable.Range(0, 12).TakeWhile(k => w.Clear(from + new Vector2(-d.Y, d.X) * (k * 0.25f), 0.4f) && w.Clear(from - new Vector2(-d.Y, d.X) * (k * 0.25f), 0.4f)).Count()).First();
        w.Step(new PlaneInput { Aim = aim, UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.PrismSplit);
        Assert.True(w.Prism);
        // Split: a triangle round where she steers, she (the green) at its front corner toward her aim, the red behind
        // on her left, the blue behind on her right.
        for (int i = 0; i < (int)(PrismTuning.Split * PlaneWorld.TickRate) + 2; i++) w.Step(new PlaneInput { Aim = aim });
        Assert.Equal(1f, w.PrismOpen, 2);
        var side = new Vector2(-aim.Y, aim.X);
        Assert.True(Vector2.Dot(w.PrismParts[0].Position - p.Position, side) < -1f);
        Assert.True(Vector2.Dot(w.PrismParts[1].Position - p.Position, side) > 1f);
        Assert.All(w.PrismParts, part => Assert.True(Vector2.Dot(part.Position - p.Position, aim) < -0.3f));
        Assert.True(Vector2.Dot(w.PrismLead.Position - p.Position, aim) > 0.5f);
        Assert.Equal(w.PrismLead.Position, w.HerBody);
        // Held fire: all three shoot, each in its own colour.
        for (int i = 0; i < PlaneWorld.TickRate; i++)
        {
            p.Hp = 100f;
            w.Step(new PlaneInput { Aim = aim, Fire = true });
        }
        foreach (var hue in new[] { PrismHue.Red, PrismHue.Green, PrismHue.Blue })
            Assert.Contains(w.Shots, s => s.FromPlayer && s.Hue == hue);
        // A needle striking the red is a hit on her.
        w.Shots.Clear();
        for (int i = 0; i < PlaneWorld.TickRate; i++) w.Step(new PlaneInput { Aim = aim });
        var red = w.PrismParts[0].Position;
        p.Hp = 100f;
        w.Shots.Add(new PlaneShot { Position = red, Line = red, Velocity = Vector2.UnitX * 0.01f, Life = 1f, Needle = true, Damage = 8f, Radius = 0.18f });
        w.Step(new PlaneInput { Aim = aim });
        Assert.Equal(92f, p.Hp, 2);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.PlayerHit && Vector2.Distance(e.Position, red) < 0.5f);
        // Its time over, they flow back into her; her light is her own again.
        bool joined = false;
        for (int i = 0; i < 8 * PlaneWorld.TickRate && !joined; i++)
        {
            w.Step(new PlaneInput { Aim = aim });
            joined = w.Events.Any(e => e.Type == PlaneEventType.PrismJoined);
        }
        Assert.True(joined);
        Assert.False(w.Prism);
        Assert.All(w.PrismParts, part => Assert.Equal(p.Position, part.Position));
        Assert.Equal(p.Position, w.HerBody);
    }

    [Fact]
    public void ANewActivePearlReplacesTheOldOne()
    {
        var w = World("bubble_shield");
        w.Step(new PlaneInput { UseActive = true });
        w.Pearls.Add(new PlanePearl { ItemId = "prism_pearl", Position = w.Player.Position });
        w.StepRitual();
        Assert.Equal("prism_pearl", w.Run.Active!.Id);
    }
}
