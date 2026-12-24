using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>Her last spark (0.427.0): nothing she does takes her below the reserve; only a hit or a drink can.</summary>
public class LastSparkTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    internal static PlaneWorld OpenWater(params string[] pearls)
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -2f);
        var start = new Vector2(30f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start + new Vector2(20f, 0f) });
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning) { Pips = true };
        run.BeginWithTreasures(Array.Empty<string>());
        foreach (string id in pearls) run.Add(id);
        return new PlaneWorld(map, tuning, run, new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, RubyMurklings = true, Specks = true, LumenGrowth = true,
            SwitchableLight = true, BeamOnly = true, Glow = false, LightFades = true, Shots = true, Gun = true, BeamBurn = 0f,
        });
    }

    [Fact]
    public void The_fade_her_shots_and_her_beam_stop_at_the_reserve()
    {
        var w = OpenWater();
        w.Player.Hp = LumenTuning.ReserveHp + 0.2f;
        for (int i = 0; i < 20 * PlaneWorld.TickRate; i++) w.Step(new PlaneInput { Beam = true, Fire = true, Aim = Vector2.UnitX });
        Assert.Equal(LumenTuning.ReserveHp, w.Player.Hp);
        Assert.False(w.Defeated);
        Assert.True(w.BeamOn);
    }

    [Fact]
    public void Her_shots_at_the_reserve_are_faint_and_free()
    {
        float Shot(float hp)
        {
            var w = OpenWater();
            w.Player.Hp = hp;
            w.Step(new PlaneInput { Fire = true, Aim = Vector2.UnitX });
            return w.Shots.Where(s => s.FromPlayer).Sum(s => s.Damage);
        }
        float full = Shot(LumenTuning.Hp);
        Assert.True(full > 0f);
        Assert.Equal(full * LumenTuning.BeamReserveStrength, Shot(LumenTuning.ReserveHp), 3);
    }

    [Fact]
    public void Her_active_pearl_is_refused_when_it_would_take_her_below_the_reserve()
    {
        var w = OpenWater("bubble_shield");
        w.Player.Hp = (w.ActiveCost + LumenTuning.BeamReserve) * LumenTuning.Hp - 0.5f;
        float before = w.Player.Hp;
        w.Step(new PlaneInput { UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ActiveNotReady);
        Assert.Equal(before, w.Player.Hp);

        w.Player.Hp = before + 1f;
        w.Step(new PlaneInput { UseActive = true });
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.ActiveUsed);
        Assert.True(w.Player.Hp >= LumenTuning.ReserveHp);
    }

    [Fact]
    public void A_hit_takes_her_below_the_reserve_and_ends_the_dive()
    {
        var w = OpenWater();
        w.Player.Hp = LumenTuning.ReserveHp;
        Assert.True(w.DebugHurt(1f));
        Assert.True(w.Player.Hp < LumenTuning.ReserveHp);
        w.Step(default);
        Assert.True(w.Defeated);
    }
}
