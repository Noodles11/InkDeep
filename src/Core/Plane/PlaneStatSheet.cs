using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// Her stats as the pause menu shows them: what she actually has now (in the plane's own units), and how far each is from
/// her bare base (no pearls). Read from the same loadout and tuning the sim uses, so the sheet is exactly what plays.
/// </summary>
public static class PlaneStatSheet
{
    /// <summary>One stat: its name, its value (formatted), its change from her base (0: none), and whether lower is better.</summary>
    public readonly record struct Line(string Name, string Value, float Change, bool LowerIsBetter = false);

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static List<Line> Of(PlaneRun run)
    {
        var t = run.Tuning;
        var stats = run.Loadout.Stats;
        var bare = StatBlock.Base(t);
        bare.Apply(Array.Empty<StatMod>());
        Line Times(string name, Stat stat) => new(name, "×" + F(stats[stat] / bare[stat], "0.##"), stats[stat] / bare[stat] - 1f);
        float dash = stats[Stat.DashCooldown];
        return new()
        {
            new("Max HP", F(run.MaxHp, "0"), run.MaxHp / bare.MaxHp - 1f),
            Times("Damage", Stat.Damage),
            Times("Rate of fire", Stat.FireRate),
            Times("Shot speed", Stat.ShotSpeed),
            Times("Range", Stat.Range),
            new("Swim speed", F(t.PlaneCruiseSpeed * stats.Speed, "0.#") + " m/s", stats.Speed - 1f),
            new("Dash cooldown", F(t.DashCooldown * dash, "0.##") + " s", dash - 1f, LowerIsBetter: true),
            new("Luck", F(stats.Luck, "0.#"), stats.Luck),
        };
    }

    /// <summary>The synergies her pearls make, by name.</summary>
    public static List<string> Builds(PlaneRun run) =>
        run.Catalog?.Synergies.Where(y => run.Loadout.Has(y.Id)).Select(y => y.Name).ToList() ?? new();

    static string F(float v, string format) => v.ToString(format, Inv);
}
