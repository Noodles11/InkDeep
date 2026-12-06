using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class OralArmSnapTests
{
    static readonly Vector2 Start = new(25.5f);
    static readonly Vector2 Aim = Vector2.UnitX;

    static PlaneWorld OpenWater(bool wall = false)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -2f);
        if (wall)
            for (int z = 0; z < map.Samples; z++) map[27, z] = 4f;
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = Start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = Start });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions { OpenSea = true });
    }

    static PlaneEvent Snap(PlaneWorld world, int arm = 0)
    {
        world.Step(new PlaneInput { Aim = Vector2.UnitY, SnapArm = true, SnapArmAim = Aim, SnapArmIndex = arm });
        for (int i = 0; i < 15; i++)
        {
            if (world.Events.Any(e => e.Type == PlaneEventType.OralArmSnapped))
                return Assert.Single(world.Events, e => e.Type == PlaneEventType.OralArmSnapped);
            world.Step(default);
        }
        throw new InvalidOperationException("The arm did not snap.");
    }

    [Fact]
    public void The_arm_stops_on_rock_or_the_nearest_bubble()
    {
        var world = OpenWater(wall: true);
        var beyondRock = new PlaneVault { Position = Start + Aim * 2.45f, Radius = 0.22f };
        world.Vaults.Add(beyondRock);
        var strike = Snap(world);
        Assert.False(beyondRock.Burst);
        Assert.True(world.Map.IsOpen(strike.Position));
        Assert.False(world.Map.IsOpen(strike.Position + Aim * 0.02f));

        world = OpenWater();
        var far = new PlaneVault { Position = Start + Aim * 2.5f, Radius = 0.24f };
        var near = new PlaneVault { Position = Start + Aim * 1.7f, Radius = 0.28f };
        var below = new PlaneVault { Position = Start + Aim, Height = -VaultTuning.Band - 0.5f, Radius = 0.3f };
        world.Vaults.AddRange(new[] { far, below, near });
        strike = Snap(world);
        Assert.True(near.Burst);
        Assert.False(far.Burst);
        Assert.False(below.Burst);
        Assert.Equal(1.7f - near.Radius - OralArmSnapTuning.TipRadius, strike.Size, 3);
    }

    [Fact]
    public void The_arm_pops_a_floating_shot_without_hitting_a_mob_behind_it()
    {
        var world = OpenWater();
        var at = Start + Aim * 1.65f;
        var bubble = new PlaneShot { FromPlayer = true, Position = at, Line = at, Radius = 0.21f, Life = 1f, Hover = 1f };
        var mob = new PlaneMob { Position = Start + Aim * 2.6f, Wait = 1f, Rng = new Rng(1) };
        world.Shots.Add(bubble);
        world.Mobs.Add(mob);

        Snap(world);

        Assert.DoesNotContain(bubble, world.Shots);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.ShotPopped);
        Assert.Equal(PlaneCombatTuning.MobHp, mob.Hp);
    }

    [Fact]
    public void The_nearest_mob_takes_damage_and_knockback_once_and_early_presses_only_flick()
    {
        var world = OpenWater();
        var behind = new PlaneMob { Position = Start + Aim * 2.65f, Wait = 1f, Rng = new Rng(2) };
        var front = new PlaneMob { Position = Start + Aim * 1.9f, Wait = 1f, Rng = new Rng(1) };
        world.Mobs.AddRange(new[] { behind, front });
        Snap(world, arm: 2);
        Assert.Equal(2, world.SnapPose.Arm);
        Assert.True(front.Hp < PlaneCombatTuning.MobHp);
        Assert.True(front.Knock.X > 0f);
        Assert.Equal(PlaneCombatTuning.MobHp, behind.Hp);
        float hp = front.Hp;
        bool flicked = false;
        for (int i = 0; i < 28; i++)
        {
            world.Step(new PlaneInput { Aim = Vector2.UnitY, SnapArm = i == 2, SnapArmIndex = 1 });
            Assert.DoesNotContain(world.Events, e => e.Type == PlaneEventType.OralArmSnapped);
            flicked |= world.SnapPose.Direction.Y > 0.6f;
        }
        Assert.True(flicked);
        Assert.Equal(hp, front.Hp);
        Assert.Equal(PlaneCombatTuning.MobHp, behind.Hp);

        world.Mobs.Clear();
        var openSnap = Snap(world, arm: 1);
        Assert.Equal(OralArmSnapTuning.ArmLength(AdventureTuning.ArmBase, 1) * OralArmSnapTuning.ReachShare, openSnap.Size, 3);
    }
}
