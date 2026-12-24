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

    [Fact]
    public void AHomingShotLocksOntoOneCreatureAndHitsIt_NotTheGapBetweenTwo()
    {
        var w = World("anglerfish_lure");
        // An open stretch from her start; two pufferlings ahead, either side of her aim, the same distance off.
        var from = w.Player.Position;
        var aim = Enumerable.Range(0, 32).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 32f), MathF.Sin(i * MathF.Tau / 32f)))
            .OrderByDescending(d => Enumerable.Range(0, 30).TakeWhile(k => w.Map.IsOpen(from + d * (k * 0.5f)) && w.Map.IsOpen(from + d * (k * 0.5f) + new Vector2(-d.Y, d.X) * 2f) && w.Map.IsOpen(from + d * (k * 0.5f) - new Vector2(-d.Y, d.X) * 2f)).Count()).First();
        var side = new Vector2(-aim.Y, aim.X);
        var left = new PlaneMob { Position = from + aim * 7f + side * 1.2f, Rng = new Rng(1), FireTimer = 99f, Hp = 1000f };
        var right = new PlaneMob { Position = from + aim * 7f - side * 1.2f, Rng = new Rng(2), FireTimer = 99f, Hp = 1000f };
        left.Home = left.Position;
        right.Home = right.Position;
        w.Mobs.Add(left);
        w.Mobs.Add(right);
        w.Step(new PlaneInput { Aim = aim, Fire = true });
        var shot = w.Shots.Single(s => s.FromPlayer);
        bool popped = false;
        for (int i = 0; i < 120 && w.Shots.Contains(shot); i++)
        {
            left.Position = left.Home;
            right.Position = right.Home;
            w.Step(new PlaneInput { Aim = aim });
            popped |= w.Events.Any(e => e.Type == PlaneEventType.ShotPopped);
        }
        Assert.True(left.Hp < 1000f || right.Hp < 1000f, "it struck one of them");
        Assert.True(popped);
    }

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
    public void AHomingShotBendsAtMostSixtyDegreesOffItsAim()
    {
        var w = World("anglerfish_lure");
        var aim = OpenAim(w, 3f);
        var side = new Vector2(-aim.Y, aim.X);
        // A creature well off to the side, close: the shot bends toward it, but no further than 60° off her aim.
        var mob = Still(w.Player.Position + aim * 2.5f + side * 2.5f, 1);
        w.Mobs.Add(mob);
        w.Step(new PlaneInput { Aim = aim, Fire = true });
        var shot = w.Shots.Single(s => s.FromPlayer);
        float most = 0f;
        for (int i = 0; i < 120 && w.Shots.Contains(shot); i++)
        {
            mob.Position = mob.Home;
            if (shot.Velocity.LengthSquared() > 1e-6f)
                most = MathF.Max(most, MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(shot.Velocity), aim), -1f, 1f)) * 180f / MathF.PI);
            w.Step(new PlaneInput { Aim = aim });
        }
        Assert.True(most > 15f, $"it bent ({most}°)");
        Assert.True(most <= PlaneCombatTuning.HomingMaxDeg + 0.5f, $"at most 60° ({most}°)");
    }

    [Fact]
    public void AVolleyOfHomingShotsSharesOutTheCreatures()
    {
        var w = World("anglerfish_lure", "triple_tentacle");
        var aim = OpenAim(w, 3f);
        var side = new Vector2(-aim.Y, aim.X);
        // Both a little left of her aim, one nearer it: every shot alone would take the nearer.
        var near = Still(w.Player.Position + aim * 6f + side * 0.3f, 1);
        var far = Still(w.Player.Position + aim * 6f + side * 2.3f, 2);
        w.Mobs.Add(near);
        w.Mobs.Add(far);
        w.Step(new PlaneInput { Aim = aim, Fire = true });
        Assert.True(w.Shots.Count(s => s.FromPlayer) >= 2);
        for (int i = 0; i < 120 && w.Shots.Any(s => s.FromPlayer); i++)
        {
            near.Position = near.Home;
            far.Position = far.Home;
            w.Step(new PlaneInput { Aim = aim });
        }
        Assert.True(near.Hp < 1000f && far.Hp < 1000f, $"both struck (near {near.Hp}, far {far.Hp})");
    }

    [Fact]
    public void EveryPortedPearlIsInTheCatalogAndDoesSomethingOnThePlane()
    {
        foreach (string id in PlaneRun.PortedPearls)
        {
            Assert.True(Catalog.Value.Contains(id), id);
            var item = Catalog.Value[id];
            if (item.Kind == ItemKind.Active)
                Assert.Contains(item.Active!.Action, new[] { ActiveAction.BubbleShield, ActiveAction.Prism, ActiveAction.PushWave, ActiveAction.InkCloud, ActiveAction.ConchHorn, ActiveAction.GlowBurst, ActiveAction.Whirl });
            else
                Assert.True(item.Shot is not null || item.Stats.Count > 0 || item.Flags.Count > 0 || item.Effects.Count > 0, id);
        }
    }

    [Fact]
    public void CoralCrownRaisesMaxHpHealsAndHitsHarder()
    {
        var w = World();
        w.Player.Hp = 50f;
        w.Pearls.Add(new PlanePearl { ItemId = "coral_crown", Position = w.Player.Position });
        w.StepRitual();
        Assert.Equal(170f, w.Run.MaxHp);
        Assert.Equal(70f, w.Player.Hp, 0.05f);

        w.Step(Fire);
        var shot = w.Shots.Single(s => s.FromPlayer);
        Assert.Equal(PlaneCombatTuning.ShotDamage * (3.5f + 0.3f) / 3.5f, shot.Damage, 3);
    }

    [Fact]
    public void ShopPearlsHealOnPickupToo()
    {
        var w = World();
        w.Player.Hp = 90f;
        w.Pearls.Add(new PlanePearl { ItemId = "moon_jelly_heart", Position = w.Player.Position });
        w.StepRitual();
        Assert.Equal(170f, w.Run.MaxHp);
        Assert.Equal(110f, w.Player.Hp, 0.05f);
    }

    [Fact]
    public void SharkToothHitsHarder()
    {
        var w = World("shark_tooth");
        w.Step(Fire);
        Assert.Equal(PlaneCombatTuning.ShotDamage * 4f / 3.5f, w.Shots.Single(s => s.FromPlayer).Damage, 3);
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
    public void StarfishArmBubblesGrowAsTheyFly()
    {
        var w = World("starfish_arm");
        w.Step(Fire);
        var shot = w.Shots.Single(s => s.FromPlayer);
        float start = shot.Radius;
        for (int i = 0; i < 20 && shot.Life > 0f; i++) w.Step(default);
        Assert.True(shot.Traveled > 2f);
        Assert.True(shot.Radius > start * 1.15f, $"{start} → {shot.Radius}");
    }

    [Fact]
    public void StarburstGlandShotsBurstIntoLightThatStrikesEveryoneNear()
    {
        var w = World("ink_sac");
        var at = w.Player.Position + new Vector2(4f, 0f);
        var a = new PlaneMob { Position = at, Home = at, Rng = new Rng(1) };
        var b = new PlaneMob { Position = at + new Vector2(0f, 1.2f), Home = at, Rng = new Rng(2) };
        w.Mobs.Add(a);
        w.Mobs.Add(b);
        w.Shots.Add(new PlaneShot { Position = at, Line = at, Velocity = Vector2.UnitX, Life = 1f, FromPlayer = true, Damage = 10f, Explosive = true });
        w.Step(default);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.LightBurst);
        Assert.True(a.Hp <= PlaneCombatTuning.MobHp - 10f - 10f * PlaneCombatTuning.BurstDamage + 0.01f, $"hit and blast: {a.Hp}");
        Assert.True(b.Hp < PlaneCombatTuning.MobHp, "the blast reaches the one beside it");
    }

    [Fact]
    public void RemoraSuckerPullsShellsFromFarther()
    {
        foreach (bool remora in new[] { false, true })
        {
            var w = remora ? World("remora_sucker") : World();
            w.Shells.Clear();
            var shell = new PlaneShell { Position = w.Player.Position + new Vector2(0f, 5f) };
            if (!w.Map.IsOpen(shell.Position)) shell.Position = w.Player.Position + new Vector2(5f, 0f);
            w.Shells.Add(shell);
            for (int i = 0; i < 120; i++) w.Step(default);
            Assert.Equal(remora, w.Run.Shells == 1);
        }
    }

    [Fact]
    public void CaptainsHookKnocksMobsBackHarder()
    {
        float Shove(params string[] pearls)
        {
            var w = World(pearls);
            var at = w.Player.Position + new Vector2(3f, 0f);
            var mob = new PlaneMob { Position = at, Home = at, Rng = new Rng(3) };
            w.Mobs.Add(mob);
            w.Shots.Add(new PlaneShot { Position = at, Line = at, Velocity = Vector2.UnitX * 10f, Life = 1f, FromPlayer = true, Damage = 1f });
            w.Step(default);
            return mob.Knock.Length();
        }
        float plain = Shove(), hooked = Shove("captains_hook");
        Assert.True(plain > 0f);
        Assert.Equal(plain * 2.5f, hooked, 3);
    }

    [Fact]
    public void LanternPearlBrightensHerGlow()
    {
        Assert.Equal(1.8f, World("lantern_pearl").Run.Loadout.Stats[Stat.Glow], 3);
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
    public void ANewActivePearlReplacesTheOldOneCharged()
    {
        var w = World("bubble_shield");
        w.Step(new PlaneInput { UseActive = true });
        w.Pearls.Add(new PlanePearl { ItemId = "glow_burst", Position = w.Player.Position });
        w.StepRitual();
        Assert.Equal("glow_burst", w.Run.Active!.Id);
        Assert.Equal(1f, w.Run.ActiveCharge);
    }
}
