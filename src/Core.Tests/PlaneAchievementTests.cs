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

/// <summary>Achievements: the data, the gating of their pearls, each condition, and the five pearls they unlock.</summary>
public class PlaneAchievementTests
{
    static readonly Lazy<ItemCatalog> Items = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));
    static readonly Lazy<AchievementCatalog> Catalog = new(() =>
        AchievementCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "achievements.json")), Items.Value));

    static readonly Lazy<LevelMap> Level = new(TestLevels.OneTreasure);

    static PlaneWorld World(params string[] pearls)
    {
        var run = new PlaneRun(Items.Value, new Tuning());
        foreach (string id in pearls) run.Add(id);
        var w = new PlaneWorld(Level.Value, new Tuning(), run);
        return w;
    }

    [Fact]
    public void AnAchievementMayBeEarnedWithoutLockingAPearl()
    {
        var all = Catalog.Value.All;
        Assert.Equal(new[] { Achievements.BubbleBath, Achievements.ShuckedInFifteen, Achievements.Untouchable, Achievements.HermitHoarder, Achievements.SpinCycle },
            all.Select(a => a.Id));
        Assert.Empty(all.Single(a => a.Id == Achievements.BubbleBath).Pearl);
        var rewards = all.Where(a => a.Pearl.Length > 0).ToArray();
        Assert.Equal("maelstrom", Assert.Single(rewards).Pearl);
        foreach (var a in rewards)
        {
            Assert.Contains(a.Pearl, PlaneRun.InPlay);
            Assert.Equal(a.Id, Items.Value[a.Pearl].Unlock);
        }
        // The rest of the ported pearls are the basic set: open from the first run.
        var locked = rewards.Select(a => a.Pearl).ToHashSet();
        Assert.All(PlaneRun.InPlay.Where(id => !locked.Contains(id)), id => Assert.Null(Items.Value[id].Unlock));
    }

    [Fact]
    public void ACatalogWithAPearlUnlockedTwiceIsRefused()
    {
        string json = """{ "achievements": [ { "id": "untouchable", "title": "A", "line": "B", "hint": "C", "pearl": "mitosis" }, { "id": "bubble_bath", "title": "A", "line": "B", "hint": "C", "pearl": "mitosis" } ] }""";
        Assert.Throws<InvalidOperationException>(() => AchievementCatalog.FromJson(json, Items.Value));
    }

    [Fact]
    public void LockedPearlsAreNeverOfferedUntilTheirAchievementIsEarned()
    {
        var locked = Catalog.Value.All.Where(a => a.Pearl.Length > 0).Select(a => a.Pearl).ToHashSet();
        var run = new PlaneRun(Items.Value, new Tuning());
        Assert.All(locked, id => Assert.False(run.CanOffer(id)));
        Assert.True(run.CanOffer("triple_tentacle"));
        // Earned mid-run, it is offered from then on.
        run.Unlocked.Add(Achievements.Untouchable);
        Assert.True(run.CanOffer("mitosis"));
        Assert.True(run.CanOffer("mitosis"));

        // Over many levels, no locked pearl turns up in a treasure room or shop.
        foreach (var id in TestLevels.All(p => !p.HasBoss).Take(12))
        {
            var w = new PlaneWorld(TestLevels.Get(id), new Tuning(), new PlaneRun(Items.Value, new Tuning()));
            Assert.DoesNotContain(w.Pearls, p => locked.Contains(p.ItemId));
            Assert.DoesNotContain(w.Stands, s => locked.Contains(s.ItemId));
        }
    }

    [Fact]
    public void BubbleBathIsTenBubblesInOneVolleyAndSeededRunsEarnNothing()
    {
        foreach (bool seeded in new[] { false, true })
        {
            var profile = new Profile();
            var ach = new PlaneAchievements(profile, seeded);
            var run = new PlaneRun(Items.Value, new Tuning());
            run.Add("hammerhead");
            var w = new PlaneWorld(Level.Value, new Tuning(), run, new PlaneOptions { Gun = true });
            w.Mobs.Clear();
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
            Assert.Contains(w.Events, e => e.Type == PlaneEventType.Shot && e.Size >= 10);
            var earned = ach.Observe(w);
            if (seeded)
            {
                Assert.Empty(earned);
                Assert.Empty(profile.Achievements);
            }
            else
            {
                Assert.Equal(new[] { Achievements.BubbleBath }, earned);
                // Once only.
                w.Player.ShotTimer = 0f;
                w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
                Assert.Empty(ach.Observe(w));
            }
        }
    }

    [Fact]
    public void ShuckedInFifteenIsABossFreedWithinFifteenSecondsOfLanding()
    {
        foreach (float seconds in new[] { 12f, 18f })
        {
            var ach = new PlaneAchievements(new Profile(), false);
            var w = World();
            w.Mobs.Clear();
            w.Step(default);
            w.Events.Add(new PlaneEvent(PlaneEventType.BossLanded, Vector2.Zero, Vector2.Zero));
            ach.Observe(w);
            for (int i = 0; i < (int)(seconds * PlaneWorld.TickRate); i++)
            {
                w.Player.Hp = w.Run.MaxHp;
                w.Step(default);
            }
            w.Events.Add(new PlaneEvent(PlaneEventType.BossDefeated, Vector2.Zero, Vector2.Zero));
            var earned = ach.Observe(w);
            Assert.Equal(seconds <= PlaneAchievements.ShuckSeconds, earned.Contains(Achievements.ShuckedInFifteen));
        }
    }

    [Fact]
    public void UntouchableIsALevelLeftWithoutDamage()
    {
        var ach = new PlaneAchievements(new Profile(), false);
        var w = World();
        Assert.Equal(new[] { Achievements.Untouchable }, ach.LevelCleared(w));

        var ach2 = new PlaneAchievements(new Profile(), false);
        var w2 = World();
        w2.Stats.DamageTaken = 4f;
        Assert.Empty(ach2.LevelCleared(w2));
    }

    [Fact]
    public void HermitHoarderIsAHundredShellsOnOneLevel()
    {
        var ach = new PlaneAchievements(new Profile(), false);
        var w = World();
        w.Stats.ShellsCollected = 99;
        w.Step(default);
        Assert.Empty(ach.Observe(w));
        w.Stats.ShellsCollected = 100;
        Assert.Equal(new[] { Achievements.HermitHoarder }, ach.Observe(w));
    }

    [Fact]
    public void MitosisSplitsABubbleThatPopsOnAFoeIntoTwoHalves()
    {
        var w = World("mitosis");
        var mob = w.Mobs[0];
        var shot = new PlaneShot { Position = mob.Position, Line = mob.Position, Velocity = Vector2.UnitX * 10f, Speed0 = 10f, Range = 10f, Life = 1f, FromPlayer = true, Damage = 10f, Volley = 1, Split = true };
        w.Shots.Add(shot);
        w.Step(default);
        var halves = w.Shots.Where(s => s.FromPlayer && s != shot).ToList();
        Assert.Equal(2, halves.Count);
        Assert.All(halves, h => Assert.Equal(5f, h.Damage, 3));
        Assert.All(halves, h => Assert.False(h.Split));
        // Off either side of its way on.
        float a0 = MathF.Atan2(halves[0].Velocity.Y, halves[0].Velocity.X), a1 = MathF.Atan2(halves[1].Velocity.Y, halves[1].Velocity.X);
        Assert.InRange(MathF.Abs(a0 - a1) * 180f / MathF.PI, 70f, 90f);
    }

}
