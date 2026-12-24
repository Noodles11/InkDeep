using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>The lost swarm's lights (LostSwarm): sinking away as a dive begins, then far pulses, and answers in the dark.</summary>
public class LostSwarmTests
{
    const float Dt = 1f / 60f;
    const float View = 10.4f;

    [Fact]
    public void A_pulse_comes_quickly_and_goes_slowly()
    {
        Assert.Equal(0f, LostSwarm.Glow(0f, 2.5f));
        Assert.Equal(1f, LostSwarm.Glow(0.15f, 2.5f), 3);
        Assert.InRange(LostSwarm.Glow(1f, 2.5f), 0.2f, 0.8f);
        Assert.Equal(0f, LostSwarm.Glow(2.65f, 2.5f), 3);
    }

    /// <summary>The pulses of so many seconds with her light on, she at rest in open water.</summary>
    static int Pulses(int depth, float seconds)
    {
        var swarm = new LostSwarm(7, depth);
        int count = 0;
        for (float t = 0f; t < seconds; t += Dt)
            if (swarm.Step(Dt, Vector2.Zero, Vector2.Zero, dark: false, beat: false, View, _ => true)) count++;
        return count;
    }

    [Fact]
    public void They_come_oftener_the_deeper_and_the_last_depth_is_silent()
    {
        Assert.InRange(Pulses(1, 9000f), 80, 120);
        Assert.InRange(Pulses(10, 9000f), 320, 400);
        Assert.Equal(0, Pulses(Crossover.FinalDepth, 3000f));
    }

    [Fact]
    public void A_pulse_is_far_off_in_open_water_and_not_where_she_is_going()
    {
        var swarm = new LostSwarm(3, 10);
        // Water only to her left and above; she swims up.
        static bool Open(Vector2 p) => p.X < 0f || p.Y < 0f;
        int seen = 0;
        for (float t = 0f; t < 3000f; t += Dt)
        {
            if (!swarm.Step(Dt, Vector2.Zero, new Vector2(0f, -4f), false, false, View, Open)) continue;
            var at = swarm.Lights[^1].At;
            seen++;
            Assert.True(Open(at));
            Assert.InRange(at.Length(), 0.6f * View, View);
            Assert.True(Vector2.Dot(Vector2.Normalize(at), -Vector2.UnitY) < 0.71f);
        }
        Assert.True(seen > 30);
    }

    [Fact]
    public void With_no_open_water_about_there_is_none()
    {
        var swarm = new LostSwarm(3, 10);
        for (float t = 0f; t < 600f; t += Dt) Assert.False(swarm.Step(Dt, Vector2.Zero, Vector2.Zero, false, false, View, _ => false));
        Assert.Empty(swarm.Lights);
    }

    [Fact]
    public void Some_of_the_times_her_light_is_out_someone_answers_in_her_own_rhythm()
    {
        var swarm = new LostSwarm(11, 1);
        int answers = 0;
        const int tries = 300, beat = 100;
        for (int i = 0; i < tries; i++)
        {
            // Out for 25 s, then on for 40.
            var beats = new List<(float T, Vector2 At)>();
            for (int k = 0; k < 65 * 60; k++)
            {
                bool dark = k < 25 * 60, hers = k % beat == 0;
                if (!swarm.Step(Dt, Vector2.Zero, Vector2.Zero, dark, hers, View, _ => true)) continue;
                var light = swarm.Lights[^1];
                if (!light.Answers) continue;
                Assert.True(dark && hers);
                beats.Add((k * Dt, light.At));
            }
            if (beats.Count == 0) continue;
            answers++;
            Assert.True(beats[0].T >= LostSwarm.DarkFor);
            Assert.InRange(beats.Count, 3, 5);
            Assert.Single(beats.Select(b => b.At).Distinct());
        }
        Assert.InRange(answers, 75, 125);
    }

    [Fact]
    public void Her_light_flicked_off_and_on_is_not_answered()
    {
        var swarm = new LostSwarm(11, 1);
        for (int k = 0; k < 600 * 60; k++)
            if (swarm.Step(Dt, Vector2.Zero, Vector2.Zero, dark: k % 360 < 200, beat: k % 100 == 0, View, _ => true))
                Assert.False(swarm.Lights[^1].Answers);
    }

    [Fact]
    public void As_a_dive_begins_they_go_out_one_by_one()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var family = LostSwarm.Family(seed);
            Assert.InRange(family.Count, 9, 12);
            for (int i = 1; i < family.Count; i++) Assert.True(family[i].Out > family[i - 1].Out + 0.1f);
            Assert.True(family[^1].Out <= LostSwarm.SinkSeconds);
            Assert.True(family.Select(l => l.Tone).Distinct().Count() >= 4);
            Assert.Equal(family, LostSwarm.Family(seed));
        }
    }

    [Fact]
    public void No_tone_is_gold_or_red()
    {
        // (Gold is her light's and red the corruption's cores': neither may be taken for one of the family.)
        foreach (var tone in LostSwarm.Tones) Assert.False(tone.X >= tone.Y && tone.X > 1.3f * tone.Z, tone.ToString());
    }
}
