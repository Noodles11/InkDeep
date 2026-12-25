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
    DashCooldown,
    /// <summary>The lumens she can carry (PlaneRun.Carry, 0.263.0): she gathers no more once she holds this many.</summary>
    LumenCarry,
    /// <summary>(0.348.0) How far past her body lumens' particles drift to her (PlaneRun.Magnet, SpeckTuning.Magnet).</summary>
    LumenMagnet,
}

public enum StatOp { Add, Mult }

/// <summary>One stat change. All Adds apply before all Mults.</summary>
public sealed class StatMod
{
    public Stat Stat { get; set; }
    public StatOp Op { get; set; } = StatOp.Add;
    public float Value { get; set; }
}

public enum ShotPattern { Fan, Cone }

/// <summary>
/// How her shots fly, put together from the shot pearls she holds: flags OR, counts add. Her beam reads none of it
/// (docs/PEARLS.md, "Families"): that is her optics pearls' alone.
/// </summary>
public sealed class ShotSpec
{
    /// <summary>Shots a volley. Merging adds the extras: Tri-Shot (3) + Helix (2) = 4.</summary>
    public int Multishot { get; set; } = 1;
    public ShotPattern Pattern { get; set; } = ShotPattern.Fan;
    public float SpreadDeg { get; set; } = 8f;
    /// <summary>
    /// A shotgun: her gun's volley (PlaneOptions.Gun) is Pellets to PelletsMax pellets, scattered at random across its
    /// cone, in place of Multishot's even fan. Merging keeps the most.
    /// </summary>
    public int Pellets { get; set; }
    public int PelletsMax { get; set; }

    public bool Pierce { get; set; }
    public int Bounces { get; set; }
    public bool Split { get; set; }
    public bool Wave { get; set; }
    public bool Charge { get; set; }

    public ShotSpec Clone() => (ShotSpec)MemberwiseClone();

    public void MergeFrom(ShotSpec o)
    {
        if (o.Multishot > 1)
            SpreadDeg = Multishot == 1 ? o.SpreadDeg : System.Math.Max(SpreadDeg, o.SpreadDeg);
        Multishot += o.Multishot - 1;
        if (o.Pattern != ShotPattern.Fan) Pattern = o.Pattern;
        Pellets = System.Math.Max(Pellets, o.Pellets);
        PelletsMax = System.Math.Max(PelletsMax, o.PelletsMax);
        Pierce |= o.Pierce;
        Bounces += o.Bounces;
        Split |= o.Split;
        Wave |= o.Wave;
        Charge |= o.Charge;
    }
}

/// <summary>What a pearl or a synergy grants.</summary>
public class EffectBundle
{
    public List<StatMod> Stats { get; set; } = new();
    public ShotSpec? Shot { get; set; }
    public List<string> Flags { get; set; } = new();
}

public enum ItemKind { Passive, Active }

/// <summary>How good a found pearl is (docs/PEARLS.md, "Classes"): above Common it has one modifier.</summary>
public enum PearlClass { Common, Rare, Legendary }

/// <summary>
/// The numbers a pearl's modifier raises. Every value adds to the number it names, and modifiers of the same number add
/// up (Loadout.Boosted holds the limits).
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
    /// <summary>Bounces, the share of its damage each leaves on top of its own, and the range the first adds (a share).</summary>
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
    /// <summary>An active pearl's: how long a use lasts (s), the lumens it costs, its reach (m).</summary>
    UseTime, UseCost, UseReach,
    // The optics pearls' (BeamSheet, OpticsPearls), shares of her plain beam unless told otherwise.
    /// <summary>Deep Lens: its reach and width. Any optics pearl: how fast her lamp uses her light.</summary>
    LampReach, LampWidth, LampFade,
    /// <summary>Split Beam: each beam's brightness and reach, the angle to the sides (degrees), more beams.</summary>
    SideBright, SideReach, SideAngle, SideBeams,
    /// <summary>Mirror Light: the light left by a reflection, more reflections.</summary>
    MirrorShare, MirrorTimes,
    /// <summary>Stern Light: the rear beam's brightness and reach, what it takes off the front one's reach, beams to the sides too.</summary>
    SternBright, SternReach, SternLoss, Broadside,
    /// <summary>Ghost Light: the thickest wall (m), the light left beyond it.</summary>
    GhostThick, GhostShare,
    /// <summary>Afterglow: seconds it stays, how much wider, how much slower a creature in it.</summary>
    GlowTime, GlowWide, GlowSlow,
    /// <summary>Burning Glass: seconds to focus, how much faster it burns, seconds off the creature, the most it burns.</summary>
    BurnFocus, BurnRate, BurnKeep, BurnMost,
    /// <summary>Ember Glass: its reach, how well it holds hunters, whether her touch lets them sleep.</summary>
    EmberReach, EmberHold, DeepSleep,
    // The biology pearls' (BodySheet, BodyPearls): each added to its pearl's own number.
    /// <summary>Lumen Magnet: metres farther, how much faster, lumens she carries.</summary>
    MagnetReach, MagnetPull, MagnetCarry,
    /// <summary>Slipstream: a longer dash, sooner again, its cost (lumens), more before the wait.</summary>
    SlipLength, SlipSooner, SlipCost, SlipStrokes,
    /// <summary>Regrowth: the share left to gather, how long (s), what a hit takes more, gathering it pushes.</summary>
    RegrowShare, RegrowTime, RegrowHits, RegrowBurst,
    /// <summary>Slow Pulse: how much slower the fade, how much slower she swims, how much brighter her last spark.</summary>
    PulseFade, PulseSwim, PulseSpark,
    /// <summary>Thick Mesoglea: what a hit takes less, how much slower she swims, how much shorter a dash.</summary>
    GelHits, GelSwim, GelDash,
    /// <summary>Cast-Off Light: how long the double stays, her lamp is out (s), how far it draws (m), whether it ends in a flash.</summary>
    DoubleTime, DoubleDark, DoubleDraw, DoubleFlash,
    // The active pearls' own (ActiveSheet), besides the time, the cost and the reach of a use.
    /// <summary>Bubble Shield: she can shoot inside; it throws off what touches it.</summary>
    FilmOpen, FilmThrow,
    /// <summary>Daybreak wakes nobody, or no hunter hears a Sounding.</summary>
    UseQuiet,
    /// <summary>Prism Pearl: each one's share of a shot's damage.</summary>
    PrismShare,
    /// <summary>Sounding: how long creatures stay on the map (s), and whether it charts the whole depth.</summary>
    PingMarks, PingWhole,
}

/// <summary>One of the modifiers a pearl may be found with (items.json, "modifiers").</summary>
public sealed class PearlModifier
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public PearlClass Class { get; set; }
    public Dictionary<Boost, float> Boosts { get; set; } = new();
    /// <summary>The pearl it belongs to (set as the catalogue loads).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ItemDef? Of { get; internal set; }
}

public enum ActiveAction
{
    BubbleShield,
    /// <summary>Prism Pearl: three Clementines for its duration (PlanePrism.cs).</summary>
    Prism,
    /// <summary>Tide Pulse: three waves from her bell over its duration push everything loose out past its radius (PlanePushWave.cs).</summary>
    PushWave,
    /// <summary>Maelstrom: she whirls up to full speed, holds it for its duration and slows again, the water pushing all away (PlaneWhirl.cs).</summary>
    Whirl,
    /// <summary>Daybreak: a burst of light stills everything within its radius for its duration, and wakes the sleepers after (PlaneActives.cs).</summary>
    Daybreak,
    /// <summary>Sounding: a ping charts the reef within its radius, and hunters near hear it (PlaneActives.cs).</summary>
    Sounding,
}

public sealed class ActiveSpec
{
    public ActiveAction Action { get; set; }
    /// <summary>What a use costs her (lumens).</summary>
    public float Cost { get; set; }
    public float Duration { get; set; }
    public float Radius { get; set; }
}

/// <summary>The icon engraved on a pearl (PearlKey; pearl_engraving.gdshaderinc, in this order).</summary>
public enum PearlIcon
{
    Arrow, Chevron, Shield, Nautilus, Feather, Swirl, Star,
    Shotgun, TriShot, Helix, MachineGun, Rifle, Ricochet, Piercing, Heavy, Longshot, Split, Concussion, Grenade, Whirl,
    DeepLens, SplitBeam, MirrorLight, SternLight, GhostLight, Afterglow, BurningGlass, EmberGlass,
    Magnet, Slipstream, Regrowth, SlowPulse, Mesoglea, CastOff, Daybreak, Sounding, Prism,
}

public sealed class PearlLook
{
    /// <summary>Gradient stops as "#rrggbb", 3 of them, its light in the middle.</summary>
    public List<string> Colors { get; set; } = new();
    public PearlIcon Icon { get; set; }
}

public sealed class ItemDef : EffectBundle
{
    /// <summary>A pearl's look (PearlKey, set as the catalog loads).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public PearlLook? Pearl { get; set; }

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Tagline { get; set; } = "";
    public PearlFamily Family { get; set; }
    public ItemKind Kind => Family == PearlFamily.Active ? ItemKind.Active : ItemKind.Passive;

    /// <summary>0–4: what it costs in a shop, and which places hold it.</summary>
    public int Quality { get; set; }
    public float Weight { get; set; } = 1f;
    public List<string> Pools { get; set; } = new();

    /// <summary>Achievement id that adds this pearl to the pools, or null if always available.</summary>
    public string? Unlock { get; set; }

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

/// <summary>A named combo of specific pearls. Its own behaviour is keyed by Id in the sim.</summary>
public sealed class SynergyDef : EffectBundle
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Requires { get; set; } = new();
    public string Description { get; set; } = "";
}
