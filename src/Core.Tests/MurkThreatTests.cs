using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>The golden-ratio Menace and each Murkling's threat rating, set once as it buds (0.259.0).</summary>
public class MurkThreatTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    [Fact]
    public void The_menace_grows_by_the_golden_ratio_every_four_depths()
    {
        float At(int depth) => PlaneWorld.MenaceScaleOf(LevelPlan.MenaceOf(Crossover.AtDepth(depth)));
        Assert.Equal(1f, At(1), 3);
        Assert.Equal(1.618f, At(5), 3);
        Assert.Equal(2.618f, At(9), 3);
    }

    [Fact]
    public void A_threat_is_the_share_of_her_light_a_fight_to_the_end_would_cost_her()
    {
        // A plain basic one on Depth 1: 6 every 1.5 s, while she takes 72 ÷ 45.45 s to free it, against her 75.
        Assert.Equal(0.0845f, MurkThreatTuning.Of(6f, 1.5f, 72f, 10f / 0.22f, 75f), 3);
        Assert.Equal(MurkThreat.Easy, MurkThreatTuning.Band(0.224f));
        Assert.Equal(MurkThreat.Normal, MurkThreatTuning.Band(0.225f));
        Assert.Equal(MurkThreat.Normal, MurkThreatTuning.Band(0.674f));
        Assert.Equal(MurkThreat.Hard, MurkThreatTuning.Band(0.675f));
    }

    [Fact]
    public void A_harder_one_wakes_sooner_and_leaves_more_light()
    {
        Assert.Equal(2f, MurkThreatTuning.WakeSeconds[(int)MurkThreat.Easy]);
        Assert.True(MurkThreatTuning.WakeSeconds[(int)MurkThreat.Hard] < MurkThreatTuning.WakeSeconds[(int)MurkThreat.Normal]);
        Assert.Equal(1f, MurkThreatTuning.Reward[(int)MurkThreat.Easy]);
        Assert.Equal(1.618f, MurkThreatTuning.Reward[(int)MurkThreat.Normal], 3);
        Assert.Equal(2.618f, MurkThreatTuning.Reward[(int)MurkThreat.Hard], 3);
    }

    [Fact]
    public void A_murkling_is_rated_once_as_it_buds_and_keeps_its_rating_through_a_fight()
    {
        var tuning = new Tuning();
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, 2, 2));
        var w = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Adventure = true, InkMurklings = false, RubyMurklings = true, LumenGrowth = true });
        w.Player.Hp = 75f;
        var m = w.DebugBud(w.Player.Position + new Vector2(6f, 0f), prime: false);
        m.Bud = 0f;
        w.Step(default);
        Assert.True(m.Rated);
        Assert.True(m.ThreatValue > 0f);
        var band = m.Threat;
        float rated = m.ThreatValue;
        // Hurt, and she nearly out of light: its rating stands.
        w.Player.Hp = 5f;
        m.Corruption.Value *= 0.2f;
        for (int i = 0; i < 10; i++) w.Step(default);
        Assert.Equal(rated, m.ThreatValue);
        Assert.Equal(band, m.Threat);
    }
}
