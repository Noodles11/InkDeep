using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Saves;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Her light's tiers: lumens gathered this dive reach her light further (PlaneLightTiers.cs, 0.226.0).</summary>
public class LightTierTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World()
    {
        var tuning = new Tuning();
        var run = new PlaneRun(Catalog.Value, tuning);
        run.BeginWithTreasures(Array.Empty<string>());
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => p.Id.Depth == 2 && !p.HasBoss)), tuning, run,
            new PlaneOptions { Adventure = true, LumenGrowth = true, Specks = true });
        w.Murklings.Clear();
        w.Fish.Clear();
        w.ReefFish.Clear();
        w.Mobs.Clear();
        w.Specks.Clear();
        w.ChargeStones.Clear();
        w.Flora.Clear();
        w.Fauna.Clear();
        w.Springs.Clear();
        return w;
    }

    static int[] TiersReached(PlaneWorld w) =>
        w.Events.Where(e => e.Type == PlaneEventType.LightTierReached).Select(e => (int)e.Size).ToArray();

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(0.99f, 0)]
    [InlineData(1f, 1)]
    [InlineData(2.49f, 1)]
    [InlineData(2.5f, 2)]
    [InlineData(13.99f, 5)]
    [InlineData(14f, 6)]
    [InlineData(100f, 6)]
    public void TierOf_follows_the_thresholds(float gathered, int tier) =>
        Assert.Equal(tier, LightTierTuning.TierOf(gathered));

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(1.75f, 0.5f)]
    [InlineData(14f, 1f)]
    [InlineData(50f, 1f)]
    public void Progress_runs_from_one_tier_to_the_next(float gathered, float progress) =>
        Assert.Equal(progress, LightTierTuning.Progress(gathered), 4);

    [Fact]
    public void Gathering_a_speck_raises_gathered_and_spending_never_lowers_the_tier()
    {
        var w = World();
        float energy = w.Run.Energy;
        w.AddSpeck(w.Player.Position, 1.2f, Vector2.Zero);
        w.Step(default);
        Assert.Equal(1.2f, w.Run.Gathered, 4);
        Assert.Equal(1, w.LightTier);
        Assert.Equal(energy + 1.2f, w.Run.Energy, 4);
        w.Player.Hp -= 50f;
        for (int i = 0; i < 20; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true });
        Assert.Equal(1.2f, w.Run.Gathered, 4);
        Assert.Equal(1, w.LightTier);
    }

    [Fact]
    public void One_pickup_across_two_thresholds_raises_two_events()
    {
        var w = World();
        w.Run.Gathered = 0.9f;
        // (Room under her carry for all of it: 0.263.0.)
        w.Player.Hp = 0.2f * LumenTuning.Hp;
        w.AddSpeck(w.Player.Position, 1.7f, Vector2.Zero);
        w.Step(default);
        Assert.Equal(new[] { 1, 2 }, TiersReached(w));
        Assert.Equal(2, w.LightTier);
    }

    [Fact]
    public void Past_the_top_no_more_events()
    {
        var w = World();
        w.Run.Gathered = 14.5f;
        w.AddSpeck(w.Player.Position, 1f, Vector2.Zero);
        w.Step(default);
        Assert.Empty(TiersReached(w));
        Assert.Equal(6, w.LightTier);
    }

    /// <summary>Her aura's reach and her beam's reach and half-angle after a step with her beam on, at this many lumens gathered.</summary>
    static (float Aura, float Beam, float Half) Light(float gathered, float shotSize = 1f)
    {
        var w = World();
        w.Run.Gathered = gathered;
        if (shotSize != 1f) w.Run.Loadout.Stats[Stat.ShotSize] = shotSize;
        w.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        return (w.Aura.Range, w.Beam.Range, w.Beam.HalfAngle);
    }

    [Fact]
    public void A_tier_lengthens_her_glow_and_beam()
    {
        var (aura0, beam0, half0) = Light(0f);
        var (aura1, beam1, half1) = Light(1f);
        Assert.Equal(aura0 * 1.08f, aura1, aura0 * 1e-3f);
        Assert.Equal(beam0 * 1.06f, beam1, beam0 * 1e-3f);
        Assert.True(half1 > half0, $"wider ({half0} -> {half1})");
        var (_, _, half6) = Light(14f);
        Assert.True(half6 > half1, $"wider still at the top ({half1} -> {half6})");
    }

    [Fact]
    public void The_tier_never_widens_the_beam_past_its_cap()
    {
        // (A shot size that already sets her beam at its widest.)
        var (_, _, capped0) = Light(0f, shotSize: 4f);
        var (_, _, capped6) = Light(14f, shotSize: 4f);
        Assert.Equal(capped0, capped6, 5);
    }

    [Fact]
    public void The_suspended_run_keeps_what_she_gathered()
    {
        var back = SaveCodec.Deserialize(SaveCodec.Serialize(new SaveFile { Run = new SuspendedRun { Gathered = 4.6f } })).Run!;
        Assert.Equal(4.6f, back.Gathered, 4);
    }

    [Fact]
    public void A_new_run_starts_with_nothing_gathered()
    {
        var run = new PlaneRun(Catalog.Value, new Tuning());
        run.BeginWithTreasures(Array.Empty<string>());
        // (A jelly's energy carries over; this dive's count does not.)
        run.Energy = 9f;
        Assert.Equal(0f, run.Gathered);
        Assert.Equal(0, LightTierTuning.TierOf(run.Gathered));
    }
}
