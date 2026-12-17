using System.Collections.Generic;
using System.Linq;
using OctoShoots.Core;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>The well's stat levels, bought before a dive with banked lumens (0.256.0).</summary>
public class WellTests
{
    [Fact]
    public void Thresholds_rise_by_two_from_four()
    {
        Assert.Equal(4f, WellTuning.Threshold(0), 3);
        Assert.Equal(6f, WellTuning.Threshold(1), 3);
        Assert.Equal(14f, WellTuning.Threshold(5), 3);
        Assert.Equal(5, WellTuning.Taken(new Dictionary<string, int> { ["damage"] = 2, ["luck"] = 3 }));
    }

    [Fact]
    public void Offer_gives_three_distinct_stats_below_the_top()
    {
        var levels = new Dictionary<string, int> { ["damage"] = WellTuning.MostLevel };
        for (int seed = 0; seed < 50; seed++)
        {
            var offer = WellTuning.Offer(levels, null, new System.Random(seed));
            Assert.Equal(3, offer.Count);
            Assert.Equal(3, offer.Distinct().Count());
            Assert.DoesNotContain("damage", offer);
        }
    }

    [Fact]
    public void Offer_skips_stats_at_the_top_and_gives_fewer_when_few_remain()
    {
        var levels = WellTuning.Stats.ToDictionary(s => s.Id, _ => WellTuning.MostLevel);
        levels["rate"] = 4;
        levels["luck"] = 0;
        Assert.Equal(new[] { "luck", "rate" }, WellTuning.Offer(levels, null, new System.Random(1)).OrderBy(x => x));
        levels["rate"] = levels["luck"] = WellTuning.MostLevel;
        Assert.Empty(WellTuning.Offer(levels, null, new System.Random(1)));
    }

    [Fact]
    public void The_last_upgrade_is_offered_more_often()
    {
        var levels = new Dictionary<string, int>();
        var rng = new System.Random(7);
        int last = 0, plain = 0;
        for (int i = 0; i < 2000; i++)
        {
            var offer = WellTuning.Offer(levels, "range", rng);
            if (offer.Contains("range")) last++;
            if (offer.Contains("speed")) plain++;
        }
        Assert.True(last > 1100, $"last {last}");
        Assert.True(plain < 1000, $"plain {plain}");
    }

    [Fact]
    public void Her_levels_change_her_real_stats()
    {
        var plain = new PlaneRun(null, new Tuning());
        var run = new PlaneRun(null, new Tuning());
        run.Levels["damage"] = 2;
        run.Levels["speed"] = 3;
        run.Refresh();
        Assert.Equal(plain.Loadout.Stats.Damage * 1.2f, run.Loadout.Stats.Damage, 3);
        Assert.Equal(plain.Loadout.Stats.Speed * 1.15f, run.Loadout.Stats.Speed, 3);
        Assert.All(WellTuning.Stats, s => Assert.False(string.IsNullOrEmpty(WellTuning.Effect(s.Id, 1))));
    }
}
