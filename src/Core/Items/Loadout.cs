using System;
using System.Collections.Generic;
using System.Linq;

namespace InkDeep.Core.Items;

/// <summary>Final stat values after every modifier.</summary>
public sealed class StatBlock
{
    readonly Dictionary<Stat, float> _values = new();

    public float this[Stat stat]
    {
        get => _values.TryGetValue(stat, out float v) ? v : 0f;
        set => _values[stat] = value;
    }

    public float MaxHp => this[Stat.MaxHp];
    public float Damage => this[Stat.Damage];
    public float FireRate => this[Stat.FireRate];
    public float ShotSpeed => this[Stat.ShotSpeed];
    public float Range => this[Stat.Range];
    public float Speed => this[Stat.Speed];
    public float Luck => this[Stat.Luck];

    /// <summary>The starting stats: Clementine's base block, with sim numbers taken from tuning.</summary>
    public static StatBlock Base(Tuning t)
    {
        var s = new StatBlock();
        s[Stat.MaxHp] = t.MaxHp;
        s[Stat.Damage] = t.Damage;
        s[Stat.FireRate] = t.FireRate;
        s[Stat.ShotSpeed] = t.ShotSpeed;
        s[Stat.Range] = t.Range;
        s[Stat.Speed] = 1f;
        s[Stat.Luck] = 0f;
        s[Stat.ShotSize] = 1f;
        s[Stat.DashCooldown] = 1f;
        s[Stat.LumenCarry] = InkDeep.Core.Plane.LumenCarryTuning.Base;
        s[Stat.LumenMagnet] = InkDeep.Core.Plane.SpeckTuning.Magnet;
        return s;
    }

    /// <summary>Applies all Adds, then all Mults, then clamps to sane limits.</summary>
    public void Apply(IEnumerable<StatMod> mods)
    {
        var list = mods.ToList();
        foreach (var m in list.Where(m => m.Op == StatOp.Add)) this[m.Stat] += m.Value;
        foreach (var m in list.Where(m => m.Op == StatOp.Mult)) this[m.Stat] *= m.Value;

        this[Stat.MaxHp] = Math.Clamp(this[Stat.MaxHp], 20f, HealthRules.MaxTotal);
        this[Stat.Damage] = MathF.Max(this[Stat.Damage], 0.5f);
        this[Stat.FireRate] = Math.Clamp(this[Stat.FireRate], 0.5f, 15f);
        this[Stat.ShotSpeed] = Math.Clamp(this[Stat.ShotSpeed], 0.3f, 3f);
        this[Stat.Range] = MathF.Max(this[Stat.Range], 2f);
        this[Stat.Speed] = Math.Clamp(this[Stat.Speed], 0.4f, 2f);
        this[Stat.ShotSize] = Math.Clamp(this[Stat.ShotSize], 0.3f, 3f);
        this[Stat.DashCooldown] = Math.Clamp(this[Stat.DashCooldown], 0.3f, 2f);
    }
}

public static class HealthRules
{
    /// <summary>Max HP never exceeds this.</summary>
    public const float MaxTotal = 300f;
}

/// <summary>
/// Everything the pearls she holds add up to: final stats, merged shot behaviour, flags and synergies. Rebuilt whenever
/// they change.
/// </summary>
public sealed class Loadout
{
    public StatBlock Stats { get; private init; } = new();
    public ShotSpec Shot { get; private init; } = new();
    public HashSet<string> Flags { get; } = new();
    public HashSet<string> Synergies { get; } = new();
    public ItemDef? Active { get; private init; }
    readonly HashSet<string> _held = new();

    /// <summary>She holds this pearl, whatever its modifier.</summary>
    public bool Holds(string pearl) => _held.Contains(pearl);

    readonly Dictionary<Boost, float> _boosts = new();

    /// <summary>What her pearls' modifiers add to a number, all together, within its limit.</summary>
    public float Boosted(Boost boost) => _boosts.TryGetValue(boost, out float v) ? MathF.Min(v, boost switch
    {
        Boost.Damage => 2f,
        Boost.Wait => 0.6f,
        Boost.Cost => 0.9f,
        _ => float.PositiveInfinity,
    }) : 0f;

    /// <summary>The most a shot grows by its bounces, and by the creatures it has passed (each on its own).</summary>
    public const float GrowthMost = 3f;

    /// <summary>A shot's damage after so many bounces, or creatures passed (×).</summary>
    public float Growth(Boost each, int times) => MathF.Min(GrowthMost, 1f + Boosted(each) * times);

    public bool Has(string synergy) => Synergies.Contains(synergy);

    /// <summary>The loadout of these pearls, with any further stat changes (her springs' levels) added among the pearls' own.</summary>
    public static Loadout Build(ItemCatalog? catalog, IReadOnlyList<string> itemIds, Tuning tuning, IEnumerable<StatMod>? extra = null)
    {
        // (Each pearl once: another copy, by a debug grant, adds nothing.)
        var owned = catalog is null ? new List<ItemDef>() : itemIds.Where(catalog.Contains).Select(id => catalog[id]).DistinctBy(i => i.Id).ToList();
        var ids = owned.Select(i => i.Id).ToHashSet();
        var synergies = catalog?.Synergies.Where(s => s.Requires.All(ids.Contains)).ToList() ?? new();
        var bundles = owned.Concat<EffectBundle>(synergies).ToList();

        var stats = StatBlock.Base(tuning);
        stats.Apply(bundles.SelectMany(b => b.Stats).Concat(extra ?? Array.Empty<StatMod>()));
        var shot = new ShotSpec();
        foreach (var b in bundles)
            if (b.Shot is not null) shot.MergeFrom(b.Shot);

        var loadout = new Loadout { Stats = stats, Shot = shot, Active = owned.LastOrDefault(i => i.Kind == ItemKind.Active) };
        foreach (var b in bundles) loadout.Flags.UnionWith(b.Flags);
        loadout.Synergies.UnionWith(synergies.Select(s => s.Id));
        loadout._held.UnionWith(ids);
        foreach (var (boost, by) in owned.SelectMany(i => i.Modifier?.Boosts ?? new()))
            loadout._boosts[boost] = loadout._boosts.GetValueOrDefault(boost) + by;
        return loadout;
    }
}
