using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Lumens' colours and the mix of her light they make (0.296.0).</summary>
public class LumenColourTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld OpenWater()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(30f, 30f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(50f, 30f), Radius = 4f });
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        run.BeginWithTreasures(Array.Empty<string>());
        return new PlaneWorld(map, tuning, run, new PlaneOptions { Adventure = true, LumenGrowth = true, RubyMurklings = true, Specks = true, Glow = false });
    }

    [Fact]
    public void Loose_lumens_are_white()
    {
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        run.BeginWithTreasures(Array.Empty<string>());
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), tuning, run,
            new PlaneOptions { Adventure = true, LumenGrowth = true, Specks = true });
        Assert.NotEmpty(w.Specks);
        Assert.All(w.Specks, s => Assert.Equal(LightHue.White, s.Hue));
    }

    [Fact]
    public void A_freed_murklings_lumen_is_red_green_or_blue_and_gathering_it_tells_its_colour()
    {
        var w = OpenWater();
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * 1f, Radius = 0.7f };
        w.Murklings.Add(m);
        w.Specks.Clear();
        w.DebugFreeMurkling(m);
        var cloud = Assert.Single(w.Specks);
        Assert.Contains(cloud.Hue, new[] { LightHue.Red, LightHue.Green, LightHue.Blue });
        LightHue? told = null;
        for (int i = 0; i < PlaneWorld.TickRate && !cloud.Gone; i++)
        {
            w.Step(default);
            foreach (var e in w.Events.Where(e => e.Type == PlaneEventType.SpeckGathered)) told = e.Hue;
        }
        Assert.Equal(cloud.Hue, told);
    }

    [Fact]
    public void Freed_murklings_lumens_are_red_green_and_blue_alike()
    {
        var w = OpenWater();
        w.Specks.Clear();
        for (int i = 0; i < 300; i++)
        {
            var m = new Murkling { Position = new Vector2(10f + i % 20 * 2f, 10f + i / 20 * 2f), Radius = 0.7f };
            w.Murklings.Add(m);
            w.DebugFreeMurkling(m);
        }
        Assert.Equal(300, w.Specks.Count);
        foreach (var hue in new[] { LightHue.Red, LightHue.Green, LightHue.Blue })
            Assert.InRange(w.Specks.Count(c => c.Hue == hue), 70, 130);
    }

    [Fact]
    public void Gathering_a_loose_lumen_tells_white()
    {
        var w = OpenWater();
        w.Specks.Clear();
        w.AddSpeck(w.Player.Position + Vector2.UnitX * 0.3f, 0.05f, Vector2.Zero);
        w.Step(default);
        // (0.348.0) Each of its particles tells it as she gathers it.
        var told = w.Events.Where(e => e.Type == PlaneEventType.SpeckGathered).ToList();
        Assert.NotEmpty(told);
        Assert.All(told, e => Assert.Equal(LightHue.White, e.Hue));
    }

    [Fact]
    // The design's own example: her half lumen of white, then red 0.2 and green 0.33 (1.03 in all), then blue 0.15 (1.18).
    public void Her_light_is_the_mix_of_every_lumen_she_gathered_with_her_own_half_lumen_of_white()
    {
        var mix = new LightMix();
        Assert.Equal(0.5f, mix.Total, 4);
        Assert.Equal(Vector3.One, mix.Colour());
        mix.Add(LightHue.Red, 0.2f);
        mix.Add(LightHue.Green, 0.33f);
        Assert.Equal(1.03f, mix.Total, 4);
        var olive = mix.Colour();
        Assert.Equal(new Vector3(0.7f / 0.83f, 1f, 0.5f / 0.83f), olive, new ApproxV(1e-4f));
        mix.Add(LightHue.Blue, 0.15f);
        Assert.Equal(1.18f, mix.Total, 4);
        var bluer = mix.Colour();
        Assert.True(bluer.Z > olive.Z);
        Assert.Equal(1f, MathF.Max(bluer.X, MathF.Max(bluer.Y, bluer.Z)), 4);
        // Her own white given as her warm light: her colour starts as it, and lumens move it the same way.
        var warm = new Vector3(1f, 0.82f, 0.45f);
        Assert.Equal(warm, new LightMix().Colour(warm), new ApproxV(1e-4f));
    }

    sealed class ApproxV(float tolerance) : System.Collections.Generic.IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= tolerance;
        public int GetHashCode(Vector3 v) => 0;
    }
}
