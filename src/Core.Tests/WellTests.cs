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
    public void Each_level_costs_more_and_none_is_sold_past_the_top()
    {
        // Dear: the first level is two runs' loose lumens, and each next one dearer.
        Assert.Equal(3f, WellTuning.Cost(0), 3);
        Assert.True(WellTuning.Cost(0) >= 2f * LevelLumenTuning.RunWorth);
        Assert.True(WellTuning.Cost(1) > WellTuning.Cost(0));
        Assert.Null(WellTuning.CostOrNull(WellTuning.MostLevel));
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
