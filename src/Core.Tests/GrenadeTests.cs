using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class GrenadeTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));
    static readonly PlaneInput Fire = new() { Aim = Vector2.UnitX, Fire = true };

    static PlaneWorld World(params string[] pearls)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(14f, 25f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(51f, 25f), Radius = 4f });
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        foreach (var pearl in pearls) run.Add(pearl);
        return new PlaneWorld(map, tuning, run, new PlaneOptions { Corruption = false, Glow = false, Gun = true, FastShots = true });
    }

    static PlaneMob Target(PlaneWorld world, Vector2 at)
    {
        var mob = new PlaneMob { Position = at, Home = at, Hp = 100f, Wait = 2f, Rng = new Rng(1) };
        world.Mobs.Add(mob);
        return mob;
    }

    static List<PlaneEvent> WaitForBurst(PlaneWorld w)
    {
        var events = new List<PlaneEvent>();
        for (int i = 0; i < PlaneWorld.TickRate; i++)
        {
            w.Step(default);
            events.AddRange(w.Events.Where(e => e.Type == PlaneEventType.GrenadeBurst));
        }
        return events;
    }

    [Fact]
    public void The_launcher_brakes_and_bursts_once_at_the_end_of_its_fuse()
    {
        var world = World("grenade_launcher");
        world.Step(Fire);
        var shot = Assert.Single(world.Shots);
        Assert.True(shot.IsGrenade);
        var startSpeed = shot.Velocity.Length();
        for (int i = 0; i < 32; i++) world.Step(default);
        Assert.True(shot.GrenadeArmed);
        Assert.InRange(shot.Velocity.Length(), 0.11f * startSpeed, 0.65f * startSpeed);
        var burst = Assert.Single(WaitForBurst(world));
        Assert.InRange(shot.Traveled, 17.8f, 18.2f);
        Assert.Equal(GrenadeTuning.Radius, burst.Size, 3);
    }

    [Fact]
    public void Longshot_lens_increases_blast_damage_with_distance_flown()
    {
        var plain = World("grenade_launcher");
        var lens = World("grenade_launcher", "deep_lens");
        plain.Step(Fire);
        lens.Step(Fire);
        var round = Assert.Single(plain.Shots);
        var focused = Assert.Single(lens.Shots);
        WaitForBurst(plain);
        WaitForBurst(lens);
        Assert.Equal(round.Traveled, focused.Traveled, 3);
        Assert.Equal(round.Damage * PearlOpticsTuning.Lens(focused.Traveled), focused.Damage, 3);
    }

    [Fact]
    public void The_launcher_takes_over_the_trigger_from_a_legacy_surge()
    {
        var world = World("firefly_squid");
        world.Step(Fire);
        Assert.NotNull(world.LightSurge);
        world.Run.Add("grenade_launcher");
        world.Step(Fire);
        Assert.Null(world.LightSurge);
        Assert.True(Assert.Single(world.Shots).IsGrenade);
    }

    [Fact]
    public void Rock_parks_an_unarmed_grenade_and_blocks_the_blast()
    {
        var world = World("grenade_launcher");
        for (int y = 0; y < world.Map.Samples; y++) world.Map[17, y] = 1f;
        var front = Target(world, new Vector2(15.7f, 25.75f));
        var behind = Target(world, new Vector2(18f, 25f));
        world.Step(Fire);
        var shot = Assert.Single(world.Shots);
        for (int i = 0; i < 14; i++)
        {
            world.Step(default);
            Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.GrenadeBurst);
        }
        Assert.Equal(Vector2.Zero, shot.Velocity);
        Assert.Single(WaitForBurst(world));
        Assert.True(front.Hp < 100f);
        Assert.Equal(100f, behind.Hp);
    }

    [Fact]
    public void A_full_rifle_charge_overrides_the_scatter_but_a_quick_release_keeps_it()
    {
        var shortTap = World("grenade_launcher", "hammerhead", "pearl_diver");
        Assert.Equal(3, shortTap.NominalVolleySize);
        shortTap.Step(Fire);
        shortTap.Step(default);
        Assert.Equal(3, shortTap.Shots.Count(s => s.IsGrenade));
        Assert.All(shortTap.Shots, s => Assert.Equal(GrenadeTuning.Range * GrenadeTuning.SmallRange, s.Range, 3));
        Assert.True(shortTap.Shots[0].Velocity.Y * shortTap.Shots[2].Velocity.Y < 0f);

        var fullCharge = World("pearl_diver", "hammerhead", "grenade_launcher");
        for (int i = 0; i < PlaneWorld.TickRate + 1; i++) fullCharge.Step(Fire);
        fullCharge.Step(default);
        var round = Assert.Single(fullCharge.Shots);
        Assert.Equal(1, Assert.Single(fullCharge.Events, e => e.Type == PlaneEventType.Shot).Size);
        Assert.True(round.IsGrenade);
        Assert.Equal(GrenadeTuning.Range * GrenadeTuning.RifleRange, round.Range, 3);
        Assert.Equal(GrenadeTuning.Radius * GrenadeTuning.RifleRadius, Assert.Single(WaitForBurst(fullCharge)).Size, 3);
    }

    [Fact]
    public void Overlapping_scatter_grenades_cap_damage_and_split_into_plain_rounds()
    {
        var world = World("grenade_launcher", "hammerhead", "mitosis");
        world.Step(Fire);
        var grenades = world.Shots.ToArray();
        var target = Target(world, new Vector2(25.15f, 25f));
        foreach (var grenade in grenades)
        {
            grenade.Line = grenade.Position = new Vector2(25f, 25f);
            grenade.Age = GrenadeTuning.Fuse - PlaneWorld.Dt * 0.5f;
        }
        world.Step(default);
        Assert.Equal(3, world.Events.Count(e => e.Type == PlaneEventType.GrenadeBurst));
        Assert.InRange(100f - target.Hp, 24.9f, 25.1f);
        Assert.Equal(6, world.Shots.Count);
        Assert.All(world.Shots, s => { Assert.False(s.IsGrenade); Assert.False(s.Split); });
    }

    [Fact]
    public void Ricochet_banks_a_grenade_and_a_piercing_grenade_passes_the_first_target()
    {
        var bank = World("grenade_launcher", "mirror_scale");
        for (int y = 0; y < bank.Map.Samples; y++) bank.Map[17, y] = 1f;
        bank.Step(Fire);
        var grenade = Assert.Single(bank.Shots);
        Assert.Single(WaitForBurst(bank));
        Assert.Equal(0, grenade.BouncesLeft);
        Assert.True(grenade.Position.X < bank.Map.Start.Position.X);

        var piercing = World("grenade_launcher", "swordfish_bill");
        Target(piercing, new Vector2(24f, 25f));
        Target(piercing, new Vector2(29f, 25f));
        piercing.Step(Fire);
        Assert.InRange(Assert.Single(WaitForBurst(piercing)).Position.X, 27.5f, 29f);
    }

    [Fact]
    public void A_full_rifle_hit_sheds_one_necklace_even_though_the_round_pierces()
    {
        var world = World("pearl_diver", "mitosis");
        Target(world, new Vector2(21f, 25f));
        Target(world, new Vector2(26f, 25f));
        for (int i = 0; i <= PlaneWorld.TickRate; i++) world.Step(Fire);
        world.Step(default);
        int necklaces = world.Events.Count(e => e.Type == PlaneEventType.Necklace);
        for (int i = 0; i < 24; i++)
        {
            world.Step(default);
            necklaces += world.Events.Count(e => e.Type == PlaneEventType.Necklace);
        }
        Assert.Equal(1, necklaces);
    }

    [Fact]
    public void The_machine_gun_keeps_firing_between_spaced_grenade_volleys()
    {
        var world = World("grenade_launcher", "sardine_run", "pearl_diver");
        var launches = new List<int>();
        int normalShots = 0;
        for (int tick = 0; tick < PlaneWorld.TickRate * 4; tick++)
        {
            world.Step(Fire);
            if (!world.Events.Any(e => e.Type == PlaneEventType.Shot)) continue;
            if (world.Shots.Any(s => s.IsGrenade && s.Age <= PlaneWorld.Dt)) launches.Add(tick);
            else normalShots++;
        }
        Assert.True(normalShots > 10);
        Assert.True(launches.Count >= 2);
        Assert.True(launches[0] * PlaneWorld.Dt >= PlaneCombatTuning.SpinUp - PlaneWorld.Dt);
        Assert.All(launches.Zip(launches.Skip(1)), pair =>
            Assert.True((pair.Second - pair.First) * PlaneWorld.Dt >= GrenadeTuning.Fuse - PlaneWorld.Dt * 0.1f));
    }

    [Fact]
    public void A_blast_can_only_damage_the_open_boss_pearl()
    {
        float Detonate(bool open)
        {
            var world = World("grenade_launcher");
            var center = new Vector2(30f, 25f);
            world.AddSeaArena(center, 12f, new WeakRock(new Vector2(42f, 25f), 0.5f, -1), center, BossGenerator.QueenClam(1UL, 1, 1));
            var boss = Assert.IsType<PlaneBoss>(world.Boss);
            boss.Stage = BossStage.Fight;
            boss.Act = open ? BossAct.Act : BossAct.Rest;
            world.Step(Fire);
            var grenade = Assert.Single(world.Shots, s => s.IsGrenade);
            grenade.Line = grenade.Position = boss.PearlAt + new Vector2(0f, 0.65f);
            grenade.Age = GrenadeTuning.Fuse - PlaneWorld.Dt / 2f;
            world.Step(default);
            Assert.Contains(world.Events, e => e.Type == PlaneEventType.GrenadeBurst);
            return boss.MaxHp - boss.Hp;
        }
        Assert.Equal(0f, Detonate(open: false));
        Assert.True(Detonate(open: true) > 0f);
    }
}
