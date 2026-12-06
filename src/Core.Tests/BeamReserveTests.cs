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
        float fullHp = world.Player.Hp;
        world.Step(beam);
        Assert.True(world.Player.Hp < fullHp);
        float full = world.Beam.Intensity;

        float reserveHp = LumenTuning.BeamReserve * LumenTuning.Hp;
        world.Player.Hp = reserveHp + LumenTuning.Beam * LumenTuning.Hp * PlaneWorld.Dt * 0.5f;
        for (int i = 0; i < 60; i++) world.Step(beam);
        Assert.Equal(reserveHp, world.Player.Hp);
        Assert.Equal(reserveHp, world.Run.Hp);
        Assert.True(world.BeamOn);
        Assert.InRange(world.Beam.Intensity, 0.01f, full * 0.15f);
        Assert.False(world.Aura.Shining);

        world.Player.Hp = 0.00001f;
        for (int i = 0; i < 60; i++) world.Step(beam);
        Assert.Equal(0.00001f, world.Player.Hp);
        Assert.True(world.BeamOn);
        Assert.False(world.Defeated);
        Assert.True(world.DebugHurt(1f));
        world.Step(beam);
        Assert.True(world.Defeated);
    }

    [Theory]
    [InlineData(0.50f)]
    [InlineData(0.01f)]
    public void The_centre_reveals_and_wakes_a_murkling_at_full_or_reserve_power(float lumens)
    {
        var world = OpenWater();
        world.Player.Hp = lumens * LumenTuning.Hp;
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
        Assert.Equal(1, murk.IlluminationTicks);
        Watch(Vector2.UnitX, PlaneWorld.MurklingWakeTicks - 1);
        Assert.True(murk.Activated);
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
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Old_glow_saves_resume_with_beam_and_new_dark_saves_stay_dark(bool beamOnly, bool expectedBeam)
    {
        var original = OpenWater(beamOnly);
        var anchors = original.SaveAnchors();
        original.Step(default);
        Assert.Equal(!beamOnly, original.Aura.Shining);
        var restored = OpenWater();
        restored.LoadState(restored.SaveAnchors(), original.SaveState(anchors));
        Assert.Equal(expectedBeam, restored.BeamOn);
        Assert.False(restored.Aura.Shining);
    }
}
