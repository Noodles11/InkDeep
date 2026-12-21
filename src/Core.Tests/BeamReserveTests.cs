using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

public class BeamReserveTests
{
    static PlaneWorld OpenWater(bool beamOnly = true)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -2f);
        var start = new Vector2(30f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start });
        var options = new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, Specks = false, Shots = false,
            SwitchableLight = true, Glow = true, BeamOnly = beamOnly, RubyMurklings = true, BeamBurn = 0f,
        };
        return new PlaneWorld(map, new Tuning(), options: options);
    }

    [Fact]
    public void The_beam_dims_and_stops_spending_at_the_reserve_without_restoring_lost_health()
    {
        var world = OpenWater();
        var beam = new PlaneInput { Beam = true, Aim = Vector2.UnitX };
        // (A creature held in the beam: only lighting one does it drink her lumens, 0.204.0.)
        var at = world.Player.Position + new Vector2(6f, 0f);
        var mob = new Murkling { Position = at, Bud = 0f, ThrowTimer = 100f };
        world.Murklings.Add(mob);
        void Step()
        {
            mob.Position = at;
            mob.Velocity = Vector2.Zero;
            world.Step(beam);
        }
        float fullHp = world.Player.Hp;
        Step();
        Assert.True(world.Player.Hp < fullHp);
        float full = world.Beam.Intensity;

        float reserveHp = LumenTuning.BeamReserve * LumenTuning.Hp;
        world.Player.Hp = reserveHp + LumenTuning.Beam * LumenTuning.Hp * PlaneWorld.Dt * 0.5f;
        for (int i = 0; i < 60; i++) Step();
        Assert.Equal(reserveHp, world.Player.Hp);
        Assert.Equal(reserveHp, world.Run.Hp);
        Assert.True(world.BeamOn);
        Assert.InRange(world.Beam.Intensity, 0.01f, full * 0.15f);
        Assert.False(world.Aura.Shining);

        world.Player.Hp = 0.00001f;
        for (int i = 0; i < 60; i++) Step();
        Assert.Equal(0.00001f, world.Player.Hp);
        Assert.True(world.BeamOn);
        Assert.False(world.Defeated);
        Assert.True(world.DebugHurt(1f));
        Step();
        Assert.True(world.Defeated);
    }

    [Fact]
    public void The_reserve_beam_requires_centred_aim_and_sustained_light_to_trigger()
    {
        var world = OpenWater();
        world.Player.Hp = 0.01f * LumenTuning.Hp;
        var at = world.Player.Position + Vector2.UnitX * 5f;
        var murk = new Murkling { Position = at, Bud = 0f };
        world.Murklings.Add(murk);
        float edgeAngle = LightTuning.BeamHalfAngleDeg * MathF.PI / 180f * 0.75f;
        var edge = new Vector2(MathF.Cos(edgeAngle), MathF.Sin(edgeAngle));

        // The beam reaches this point geometrically, but its edge does not reveal the creature.
        Watch(edge, PlaneWorld.MurklingWakeTicks + 1);
        Assert.True(world.BeamLight(world.Beam, at, 0f, murk.Radius, murk) > 0f);
        Assert.False(world.BeamSees(murk, at, murk.Radius));
        Assert.Equal(0, murk.IlluminationTicks);
        Assert.False(murk.Activated);

        Watch(Vector2.UnitX, 1);
        Assert.True(world.BeamSees(murk, at, murk.Radius));
        Assert.Equal(MurklingAwareness.Aware, murk.Awareness);
        Watch(Vector2.UnitX, PlaneWorld.MurklingWakeTicks - 1);
        Assert.Equal(MurklingAwareness.Triggered, murk.Awareness);
        world.Step(new PlaneInput { ToggleGlow = true });
        Assert.True(murk.Activated);
        Assert.False(world.BeamOn);
        Assert.False(world.Aura.Shining);

        void Watch(Vector2 aim, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                murk.Position = at;
                murk.Velocity = Vector2.Zero;
                world.Step(new PlaneInput { Beam = true, Aim = aim });
            }
        }
    }

    [Theory]
    [InlineData(0.55f, MurkKind.Basic)]
    [InlineData(0.90f, MurkKind.Basic)]
    [InlineData(1.35f, MurkKind.Basic)]
    [InlineData(0.90f, MurkKind.Backwake)]
    public void Normal_beam_edges_wake_every_grade_and_the_mob_pursues_her_after_the_beam_turns_off(float radius, MurkKind kind)
    {
        var world = OpenWater();
        var start = world.Player.Position;
        var at = start + Vector2.UnitX * 9f;
        var murk = new Murkling { Position = at, Bud = 0f, Full = radius, Radius = radius, Body = radius, Grade = MurkSizeTuning.GradeOf(radius), Kind = kind };
        world.Murklings.Add(murk);
        float angle = LightTuning.BeamHalfAngleDeg * MathF.PI / 180f * 0.75f;
        var edge = new Vector2(MathF.Cos(angle), MathF.Sin(angle));

        for (int i = 0; i < PlaneWorld.MurklingWakeTicks; i++)
            world.Step(new PlaneInput { Beam = true, Aim = edge });
        Assert.True(world.BeamSees(murk, at, radius));
        Assert.True(murk.Activated);
        Assert.Same(world.Her, murk.LockedLight!.Owner);
        if (murk.IsMagnet) Assert.True(murk.Sucking);

        var from = murk.Position;
        world.Player.Position = world.Player.PrevPosition = start + new Vector2(-13f, 3f);
        world.Player.Velocity = Vector2.Zero;
        // A magnet must straighten its shell before its fins can propel it again.
        int ticks = murk.IsMagnet ? PlaneWorld.TickRate * 2 : 16;
        for (int i = 0; i < ticks; i++) world.Step(default);
        Assert.Equal(world.Player.Position, murk.Target);
        Assert.True(Vector2.Dot(murk.Position - from, Vector2.Normalize(murk.Target - from)) > 0.1f);
        Assert.False(world.BeamOn);
    }

    [Fact]
    public void A_mob_waking_under_her_beam_says_so_once()
    {
        var world = OpenWater();
        var at = world.Player.Position + Vector2.UnitX * 8f;
        var murk = new Murkling { Position = at, Bud = 0f };
        world.Murklings.Add(murk);
        var beam = new PlaneInput { Beam = true, Aim = Vector2.UnitX };
        int woke = 0, wokeAt = -1;
        for (int i = 0; i < 4 * PlaneWorld.TickRate; i++)
        {
            world.Step(beam);
            foreach (var e in world.Events)
                if (e.Type == PlaneEventType.MurklingWoke) { woke++; if (wokeAt < 0 && murk.Activated) wokeAt = i; Assert.True(Vector2.Distance(murk.Position, e.Position) < 0.5f); }
        }
        Assert.True(murk.Activated);
        Assert.Equal(1, woke);
        Assert.True(wokeAt >= 0);
    }

    [Fact]
    public void Ambient_light_does_not_reveal_a_dormant_mob_and_only_Clementines_beam_starts_the_wake_timer()
    {
        var world = OpenWater();
        var at = world.Player.Position + Vector2.UnitX * 8f;
        var murk = new Murkling { Position = at, Bud = 0f };
        world.Murklings.Add(murk);
        var lamp = world.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = at + Vector2.UnitX, Range = 4f, Intensity = 30f });

        // (0.361.0: only her light shows a Murkling.)
        Watch(default, PlaneWorld.MurklingWakeTicks + 1);
        Assert.False(murk.Illuminated);
        Assert.Equal(MurklingAwareness.Dormant, murk.Awareness);
        Assert.Equal(0, murk.IlluminationTicks);
        Assert.Null(murk.LockedLight);

        var beam = new PlaneInput { Beam = true, Aim = Vector2.UnitX };
        Watch(beam, PlaneWorld.MurklingWakeTicks - 1);
        Assert.Equal(MurklingAwareness.Aware, murk.Awareness);
        Assert.Null(murk.LockedLight);

        Watch(default, 1);
        Assert.False(murk.Illuminated);
        Assert.Equal(MurklingAwareness.Dormant, murk.Awareness);
        Assert.Equal(0, murk.IlluminationTicks);

        Watch(beam, 2 * PlaneWorld.TickRate - 1);
        Assert.Equal(MurklingAwareness.Aware, murk.Awareness);
        Watch(beam, 1);
        Assert.Equal(MurklingAwareness.Triggered, murk.Awareness);
        Assert.Same(world.Her, murk.LockedLight!.Owner);
        Assert.Equal(world.Player.Position, murk.Target);

        Watch(default, PlaneWorld.MurklingCalmTicks - 1);
        Assert.Equal(MurklingAwareness.Triggered, murk.Awareness);
        Watch(default, 1);
        Assert.Equal(MurklingAwareness.Dormant, murk.Awareness);
        Assert.False(murk.Illuminated);
        Assert.Null(murk.LockedLight);
        Assert.False(murk.Clinging);

        lamp.Active = false;
        Watch(default, 1);
        Assert.False(murk.Illuminated);

        void Watch(PlaneInput input, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                murk.Position = at;
                murk.Velocity = Vector2.Zero;
                world.Step(input);
            }
        }
    }

    [Fact]
    public void Hitting_a_dark_murkling_triggers_it_without_revealing_the_shell_or_letting_it_calm()
    {
        var world = OpenWater();
        var murk = new Murkling { Position = world.Player.Position + Vector2.UnitX * 8f, Bud = 0f };
        world.Murklings.Add(murk);
        world.Step(default);
        Assert.Equal(MurklingAwareness.Dormant, murk.Awareness);

        world.DebugBurst(murk.Position, 0f, 1f);
        Assert.Equal(MurklingAwareness.Triggered, murk.Awareness);
        for (int i = 0; i < PlaneWorld.MurklingCalmTicks + 1; i++) world.Step(default);
        Assert.Equal(MurklingAwareness.Triggered, murk.Awareness);
        Assert.False(murk.Illuminated);

        world.DebugBurst(murk.Position, 0f, murk.Corruption.Max * 2f);
        Assert.Contains(world.Events, e => e.Type == PlaneEventType.MurklingBurst && !e.Visible);
    }

    [Fact]
    public void A_restored_mob_that_was_chasing_an_ambient_light_returns_to_dormancy()
    {
        var original = OpenWater(beamOnly: false);
        var anchors = original.SaveAnchors();
        var at = original.Player.Position + Vector2.UnitX * 9f;
        var ambient = original.Lights.Add(new LightEmitter { Owner = new LightPool(40f), Position = at + Vector2.UnitX, Range = 4f, Intensity = 30f });
        var murk = new Murkling { Position = at, Bud = 0f };
        original.Murklings.Add(murk);
        for (int i = 0; i < PlaneWorld.MurklingWakeTicks; i++) original.Step(default);
        Assert.Same(ambient, murk.LockedLight);

        var restored = OpenWater();
        restored.LoadState(restored.SaveAnchors(), original.SaveState(anchors));
        restored.Step(default);
        var pursuer = Assert.Single(restored.Murklings);
        Assert.Equal(MurklingAwareness.Dormant, pursuer.Awareness);
        Assert.False(pursuer.Illuminated);
        Assert.Null(pursuer.LockedLight);
    }
}
