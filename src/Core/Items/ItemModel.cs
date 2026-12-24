using System.Collections.Generic;

namespace InkDeep.Core.Items;

public enum Stat
{
    MaxHp,
    Damage,
    FireRate,
    ShotSpeed,
    Range,
    Speed,
    Luck,
    ShotSize,
    Sink,
    DashCooldown,
    Glow,
    EnemyShotSpeed,
    Knockback,
    Regen,
    BubbleCapacity,
    BubbleRegrow,
    BubblesPerThrow,
    /// <summary>How fast the held active item recharges (1 = its listed recharge time).</summary>
    ActiveRecharge,
    /// <summary>How long a bubble hovers where it stopped before it pops (a factor on its own 0.8–1.2 s).</summary>
    BubbleHover,
    /// <summary>Her fireflies: motes of her light orbiting at her glow's edge (PlaneFireflies.cs).</summary>
    Fireflies,
    /// <summary>How long a firefly a murkling drank takes to come back (a factor on FireflyTuning.Return).</summary>
    FireflyReturn,
    /// <summary>The lumens she can carry (PlaneRun.Carry, 0.263.0): she gathers no more once she holds this many.</summary>
    LumenCarry,
    /// <summary>(0.348.0) How far past her body lumens' particles drift to her (PlaneRun.Magnet, SpeckTuning.Magnet).</summary>
    LumenMagnet,
}

public enum StatOp { Add, Mult }

/// <summary>One stat change. All Adds apply before all Mults (2D §9.1 "fixed order").</summary>
public sealed class StatMod
{
    public Stat Stat { get; set; }
    public StatOp Op { get; set; } = StatOp.Add;
    public float Value { get; set; }
}

public enum ShotPattern { Fan, Cone, Kraken8 }

/// <summary>
/// Composable projectile behaviour (2D §9.1). Items, synergies and transformations each carry one;
/// the loadout merges them: flags OR, counts add, chances combine, multipliers multiply.
/// </summary>
public sealed class ShotSpec
{
    /// <summary>Total shots per volley. Merging adds the extras: Triple (3) + Double Helix (2) = 4.</summary>
    public int Multishot { get; set; } = 1;
    public ShotPattern Pattern { get; set; } = ShotPattern.Fan;
    public float SpreadDeg { get; set; } = 8f;
    /// <summary>
    /// A shotgun (Hammerhead): her gun's volley (PlaneOptions.Gun) is Pellets to PelletsMax pellets, scattered at random
    /// across its cone, in place of Multishot's even fan (her beam keeps the fan). Merging keeps the most.
    /// </summary>
    public int Pellets { get; set; }
    public int PelletsMax { get; set; }

    public bool Homing { get; set; }
    public bool Pierce { get; set; }
    public bool Spectral { get; set; }
    public int Bounces { get; set; }
    public bool Split { get; set; }
    public bool Boomerang { get; set; }
    public bool Wave { get; set; }
    public bool Spiral { get; set; }
    public bool Grow { get; set; }
    public bool Explosive { get; set; }
    public bool Charge { get; set; }
    public bool Laser { get; set; }
    public bool Rear { get; set; }

    public int ChainTargets { get; set; }
    public float ChainRange { get; set; } = 4f;
    public float ChainDamage { get; set; } = 0.5f;

    public float CritChance { get; set; }
    public float CritMult { get; set; } = 1f;

    public float SizeMult { get; set; } = 1f;
    public float DamageMult { get; set; } = 1f;

    /// <summary>Her light's colours (docs/LIGHT-AND-GRAPH.md §10): ember (red), bloom (green), frost (blue); copies deepen them.</summary>
    public int Ember { get; set; }
    public int Bloom { get; set; }
    public int Frost { get; set; }

    public ShotSpec Clone() => (ShotSpec)MemberwiseClone();

    public void MergeFrom(ShotSpec o)
    {
        if (o.Multishot > 1)
            SpreadDeg = Multishot == 1 ? o.SpreadDeg : System.Math.Max(SpreadDeg, o.SpreadDeg);
        Multishot += o.Multishot - 1;
        if (o.Pattern != ShotPattern.Fan) Pattern = o.Pattern;
        Pellets = System.Math.Max(Pellets, o.Pellets);
        PelletsMax = System.Math.Max(PelletsMax, o.PelletsMax);
        Homing |= o.Homing;
        Pierce |= o.Pierce;
        Spectral |= o.Spectral;
        Bounces += o.Bounces;
        Split |= o.Split;
        Boomerang |= o.Boomerang;
        Wave |= o.Wave;
        Spiral |= o.Spiral;
        Grow |= o.Grow;
        Explosive |= o.Explosive;
        Charge |= o.Charge;
        Laser |= o.Laser;
        Rear |= o.Rear;
        if (o.ChainTargets > 0)
        {
            ChainTargets += o.ChainTargets;
            ChainRange = System.MathF.Max(ChainRange, o.ChainRange);
            ChainDamage = System.MathF.Max(ChainDamage, o.ChainDamage);
        }
        CritChance = Combine(CritChance, o.CritChance);
        CritMult = System.MathF.Max(CritMult, o.CritMult);
        SizeMult *= o.SizeMult;
        DamageMult *= o.DamageMult;
        Ember += o.Ember;
        Bloom += o.Bloom;
        Frost += o.Frost;
    }

    static float Combine(float a, float b) => 1f - (1f - a) * (1f - b);
}

public enum Trigger { OnPickup, OnShoot, OnHit, OnKill, OnDamaged, OnFloorStart }

public enum EffectAction { Heal, Foam, Coins, Bombs, Frenzy, Shards }

/// <summary>"When X happens, do Y" (2D §9.1 triggers).</summary>
public sealed class TriggerEffect
{
    public Trigger Trigger { get; set; }
    public EffectAction Action { get; set; }
    public float Value { get; set; }
    public float Duration { get; set; }
    public float Chance { get; set; } = 1f;
}

/// <summary>What an item, synergy or transformation grants.</summary>
public class EffectBundle
{
    public List<StatMod> Stats { get; set; } = new();
    public ShotSpec? Shot { get; set; }
    public List<TriggerEffect> Effects { get; set; } = new();
    public List<string> Flags { get; set; } = new();
}

public enum ItemKind { Passive, Active }

/// <summary>How good a found pearl is (docs/PEARLS.md, "Classes"): above Common it has one modifier.</summary>
public enum PearlClass { Common, Rare, Legendary }

/// <summary>
/// The numbers a pearl's modifier raises: her shots' own (or Maelstrom's), never her beam's, so none of them is a Stat
/// or a ShotSpec field. Every value adds to the number it names, and modifiers of the same number add up
/// (Loadout.Boosted holds the limits).
/// </summary>
public enum Boost
{
    /// <summary>Shares: +damage, less wait between shots, fewer lumens a shot, +range, +shot speed.</summary>
    Damage, Wait, Cost, Range, ShotSpeed,
    /// <summary>Degrees either side: a shotgun's pellets, the machine gun's stray, between Tri-Shot's lanes.</summary>
    PelletSpread, Stray, FanSpread,
    /// <summary>Seconds to a full charge, and the share of it that already pierces; seconds to spin up, and the top rate (×).</summary>
    ChargeTime, PierceCharge, SpinTime, TopRate,
    /// <summary>Metres: the helix's weave, a grenade's blast.</summary>
    Weave, Blast,
    /// <summary>Bounces, the damage each adds (a share), and the range the first adds (a share).</summary>
    Bounces, BounceDamage, BounceRange,
    /// <summary>Damage for each creature passed (a share), and a critical hit's chance and extra damage (shares).</summary>
    PassDamage, CritChance, CritDamage,
    /// <summary>Split Rounds: each piece's share of the shot, how far it flies (m), its angle off the way (degrees), more pieces.</summary>
    SplitShare, SplitRange, SplitAngle, SplitPieces,
    /// <summary>Concussion Rounds: the bang's reach (m), its share of the shot's damage, its shove (a share).</summary>
    BangReach, BangDamage, BangShove,
    /// <summary>Longshot Lens: damage a metre, the most it comes to, where it starts (shares).</summary>
    LensPerMetre, LensMost, LensStart,
    /// <summary>Heavy Rounds: the shove wave's reach (m) and strength (a share).</summary>
    WaveReach, WaveShove,
    /// <summary>Maelstrom: seconds at full speed, the lumens a use costs, its reach (m).</summary>
    WhirlTime, UseCost, WhirlReach,
}

/// <summary>One of the modifiers a pearl may be found with (items.json, "modifiers").</summary>
public sealed class PearlModifier
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public PearlClass Class { get; set; }
    public Dictionary<Boost, float> Boosts { get; set; } = new();
}

public enum ActiveAction
{
    ConchHorn,
    BubbleShield,
    TidalWave,
    TreasureMap,
    MimicClam,
    GlowBurst,
    SeaDice,
    KrakenCall,
    InkCloud,
    AnchorDrop,
    /// <summary>Prism Pearl: her light splits into red, green and blue Clementines for its duration (PlanePrism.cs).</summary>
    Prism,
    /// <summary>Tide Pulse: three waves from her bell over its duration push everything loose out past its radius (PlanePushWave.cs).</summary>
    PushWave,
    /// <summary>Maelstrom: she whirls up to full speed, holds it for its duration and slows again, the water pushing all away (PlaneWhirl.cs).</summary>
    Whirl,
}

public sealed class ActiveSpec
{
    /// <summary>Seconds to recharge fully after use.</summary>
    public float Recharge { get; set; }
    public ActiveAction Action { get; set; }
    public float Value { get; set; }
    public float Duration { get; set; }
    public float Radius { get; set; }
}

/// <summary>The icon engraved on a pearl, for the kind of thing it does (PearlKey; pearl_engraving.gdshaderinc, in this order).</summary>
public enum PearlIcon
{
    Arrow, Chevron, Shield, Nautilus, Feather, Swirl, Star,
    Shotgun, TriShot, Helix, MachineGun, Rifle, Ricochet, Piercing, Heavy, Longshot, Split, Concussion, Grenade, Whirl,
}

public sealed class PearlLook
{
    /// <summary>Gradient stops as "#rrggbb", 2 or 3 of them.</summary>
    public List<string> Colors { get; set; } = new();
    public PearlIcon Icon { get; set; }
}

public sealed class ItemDef : EffectBundle
{
    /// <summary>Items are found and carried as glowing pearls: its look, read from what it does (PearlKey, set as the catalog loads).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public PearlLook? Pearl { get; set; }

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public ItemKind Kind { get; set; } = ItemKind.Passive;

    /// <summary>0–4, like Isaac.</summary>
    public int Quality { get; set; }
    public float Weight { get; set; } = 1f;
    public List<string> Pools { get; set; } = new();
    public List<string> Tags { get; set; } = new();

    /// <summary>Achievement id that adds this item to the pools, or null if always available.</summary>
    public string? Unlock { get; set; }

    /// <summary>
    /// A unique pearl is absorbed once a run and then leaves the pools. A non-unique one (docs/PEARLS.md) may be
    /// absorbed again: it stays in the pools at a lower chance (ItemPools.RepeatWeight per copy held).
    /// </summary>
    public bool Unique { get; set; } = true;

    /// <summary>
    /// What each extra copy of a non-unique pearl adds (e.g. one more bounce). Null: an extra copy adds the whole
    /// pearl again.
    /// </summary>
    public EffectBundle? Stack { get; set; }
    public ActiveSpec? Active { get; set; }

    /// <summary>The modifiers it may be found with, and the one this copy has (null: a Common one).</summary>
    public List<PearlModifier> Modifiers { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore]
    public PearlModifier? Modifier { get; private set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public PearlClass Class => Modifier?.Class ?? PearlClass.Common;

    /// <summary>What names this copy where pearls are held, laid out or saved: "pearl", or "pearl:modifier".</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => Modifier is null ? Id : KeyOf(Id, Modifier);

    public static string KeyOf(string id, PearlModifier modifier) => $"{id}:{modifier.Id}";

    /// <summary>Which pearl a key names, whatever its modifier.</summary>
    public static string PearlOf(string key) => key.IndexOf(':') is >= 0 and var at ? key[..at] : key;

    /// <summary>The same pearl with a modifier (its Id stays the pearl's).</summary>
    public ItemDef With(PearlModifier modifier)
    {
        var copy = (ItemDef)MemberwiseClone();
        copy.Modifier = modifier;
        return copy;
    }
}

/// <summary>A named combo of specific items (2D §9.4). Bespoke behaviour is keyed by Id in the sim.</summary>
public sealed class SynergyDef : EffectBundle
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Requires { get; set; } = new();
    /// <summary>And at least AnyCount of these (Aurora: any two of her colours).</summary>
    public List<string> RequiresAny { get; set; } = new();
    public int AnyCount { get; set; }
    public string Description { get; set; } = "";
}

/// <summary>Granted by owning Count items with Tag (2D §9.4).</summary>
public sealed class TransformationDef : EffectBundle
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tag { get; set; } = "";
    public int Count { get; set; } = 3;
    public string Description { get; set; } = "";
}
