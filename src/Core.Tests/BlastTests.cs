using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>An underwater blast's flash (PlaneBlast.cs): a light like any other, brief, and capped.</summary>
public class BlastTests
{
    static PlaneWorld OpenWater()
    {
        var map = new LevelMap(80);
        Array.Fill(map.Heights, -2f);
        var start = new Vector2(40f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start });
        var options = new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, Specks = false, Shots = false,
            SwitchableLight = true, Glow = true, BeamOnly = true, RubyMurklings = true, BeamBurn = 0f,
        };
        return new PlaneWorld(map, new Tuning(), options: options);
    }

    static int Flashes(PlaneWorld w) => w.Lights.All.Count(l => l.Owner is BlastFlash);

    [Fact]
    public void A_blast_lights_a_dormant_murkling_and_goes_out_at_the_pop()
    {
        var w = OpenWater();
        var at = w.Player.Position + Vector2.UnitX * 9f;
        var murk = new Murkling { Position = at, Bud = 0f };
        w.Murklings.Add(murk);
        void Hold(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                murk.Position = at;
                murk.Velocity = Vector2.Zero;
                w.Step(default);
            }
        }
        Hold(2);
        Assert.False(murk.Illuminated);

        w.FlashBlast(at - Vector2.UnitX * 1.5f, 2.5f);
        Hold(1);
        Assert.True(murk.Illuminated, "her blast's flash is her light: it reveals it");
        Assert.False(murk.Activated, "too brief to wake it");

        Hold((int)MathF.Ceiling(BlastTuning.Out * PlaneWorld.TickRate));
        Assert.Equal(0, Flashes(w));
        Assert.False(murk.Illuminated);
    }

    [Fact]
    public void Blasts_together_share_a_light_and_never_pass_the_cap()
    {
        var w = OpenWater();
        var at = w.Player.Position;
        for (int i = 0; i < 6; i++) w.FlashBlast(at + new Vector2(0.2f * i, 0f), 2f);
        Assert.Equal(1, Flashes(w));
        for (int i = 0; i < 20; i++) w.FlashBlast(at + new Vector2(-30f + 3f * i, 12f), 1.2f);
        Assert.Equal(BlastTuning.MostFlashes, Flashes(w));
    }
}
