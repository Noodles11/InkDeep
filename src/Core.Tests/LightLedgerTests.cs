using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using InkDeep.Core.Plane;
using InkDeep.Core.Saves;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>The balance of a dive (0.427.0, PlaneLightLedger.cs).</summary>
public class LightLedgerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void It_sums_to_her_light_at_every_step_of_a_random_dive(int seed)
    {
        var rng = new Random(seed);
        var w = LastSparkTests.OpenWater("bubble_shield");
        w.Springs.Add(new LightSpring { Position = w.Player.Position });
        var input = default(PlaneInput);
        for (int i = 0; i < 60 * PlaneWorld.TickRate && !w.Defeated; i++)
        {
            if (i % 20 == 0)
            {
                float a = rng.NextSingle() * MathF.Tau;
                var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
                input = new PlaneInput
                {
                    Aim = way, Beam = rng.Next(2) == 0, Fire = rng.Next(3) == 0, Bank = rng.Next(3) == 0, UseActive = rng.Next(20) == 0,
                };
                if (rng.Next(4) == 0) w.AddSpeck(w.Player.Position + way, 0.12f, Vector2.Zero);
                if (i % 300 == 100) w.DebugHurt(5f);
                if (rng.Next(40) == 0) w.Murklings.Add(new Murkling { Position = w.Player.Position + way * 6f, Bud = 0f });
            }
            w.Step(input);
            Assert.Equal(w.Player.Hp, w.Run.Light.Held, 4);
        }
        var light = w.Run.Light;
        Assert.Equal(LumenTuning.Start * LumenTuning.Hp, light.Started!.Value, 4);
        foreach (var use in new[] { LightUse.Gathered, LightUse.Banked, LightUse.Shots, LightUse.Pearl, LightUse.Faded, LightUse.Hit })
            Assert.True(light.Of(use) > 0, $"{use}");
        Assert.Equal(light.Of(LightUse.Hit), light.Hits.Values.Sum(), 4);
        Assert.Equal(w.Run.Banked * LumenTuning.Hp, light.Of(LightUse.Banked), 0.01);
    }

    [Fact]
    public void The_last_blow_keeps_what_she_had_before_it_and_only_what_there_was_is_lost()
    {
        var w = LastSparkTests.OpenWater();
        w.Player.Hp = 10f;
        w.Step(default);
        Assert.True(w.DebugHurt(500f));
        w.Step(default);
        Assert.True(w.Defeated);
        Assert.Equal(10, w.Run.Light.BeforeBlow, 4);
        Assert.Equal(10, w.Run.Light.Of(LightUse.Hit), 4);
        Assert.Equal(0, w.Run.Light.Held, 4);
        Assert.Equal((LightUse.Hit, DamageSource.None, 10d), w.Run.Light.Largest()!.Value);
    }

    [Fact]
    public void The_ending_names_the_last_blow_what_she_had_and_the_largest_loss()
    {
        var light = new LightLedger { Started = 75, Blow = DamageSource.Murkling, BeforeBlow = 30 };
        light.Uses[LightUse.Gathered] = 300;
        light.Uses[LightUse.Banked] = 200;
        light.Uses[LightUse.Shots] = 126;
        light.Uses[LightUse.Hit] = 49;
        light.Hits[DamageSource.Murkling] = 30;
        light.Hits[DamageSource.HollowMoon] = 19;
        Assert.Equal("A Murkling took her last 0.20 lumens; what cost her the most was her own shots: 0.84.", light.Ending());
        light.Uses[LightUse.Shots] = 15;
        Assert.Equal("A Murkling took her last 0.20 lumens, and more of her light on this dive than anything else: 0.20.", light.Ending());
    }

    [Fact]
    public void A_deposit_and_the_balance_come_back_with_the_moment_and_the_banked_lumens_do_not()
    {
        var w = LastSparkTests.OpenWater();
        w.Springs.Add(new LightSpring { Position = w.Player.Position });
        var anchors = w.SaveAnchors();
        w.Player.Hp = 1.5f * LumenTuning.Hp;
        for (int i = 0; i < 30; i++) w.Step(new PlaneInput { Bank = true });
        w.Step(default);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.LumensBanked);
        var state = w.SaveState(anchors);

        var back = LastSparkTests.OpenWater();
        back.LoadState(back.SaveAnchors(), state);
        Assert.True(back.Run.Banked > 0f);
        Assert.Equal(w.Run.Banked, back.Run.Banked);
        Assert.Equal(w.Player.Hp, back.Player.Hp);
        Assert.Equal(1.5f, back.Lumens + back.Run.Banked, 3);
        Assert.Equal(back.Player.Hp, back.Run.Light.Held, 4);

        var record = JsonSerializer.Deserialize<LightLedger>(JsonSerializer.Serialize(w.Run.Light.Copy()))!;
        Assert.Equal(w.Run.Light.Held, record.Held, 4);
    }
}
