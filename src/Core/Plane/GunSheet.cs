using System;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// One volley of hers as a loadout makes it, in the numbers a pearl's card tells (docs/PEARLS.md, "Before she takes it").
/// PlaneCombat, PlaneGun and PlaneGrenades fire it; The_card_says_what_the_gun_does holds the two together.
/// </summary>
public sealed record GunSheet
{
    /// <summary>Shots a volley: between Least and Most (they differ for a cloud of pellets).</summary>
    public int Least { get; init; }
    public int Most { get; init; }
    /// <summary>A volley's damage, lumens, range (m), its shots' speed (m/s) and the wait after it (s), uncharged and before it has spun up.</summary>
    public float Damage { get; init; }
    public float Lumens { get; init; }
    public float Range { get; init; }
    public float Speed { get; init; }
    public float Wait { get; init; }
    /// <summary>A rifle's: seconds to a full charge (0: none), and the volley's damage and range at one.</summary>
    public float ChargeTime { get; init; }
    public float FullDamage { get; init; }
    public float FullRange { get; init; }
    /// <summary>A machine gun's: seconds to spin up (0: none), volleys a second and lumens a minute at the top, and its stray (degrees).</summary>
    public float SpinTime { get; init; }
    public float TopRate { get; init; }
    public float TopLumens { get; init; }
    public float Stray { get; init; }
    public int Bounces { get; init; }
    /// <summary>The share of its damage each bounce leaves (1 with none).</summary>
    public float BounceKeep { get; init; } = 1f;
    public bool Pierces { get; init; }
    public bool PiercesCharged { get; init; }
    public bool Pushes { get; init; }
    /// <summary>What it splits into on impact (0: it does not), and each piece's share of its damage.</summary>
    public int Pieces { get; init; }
    public float PieceShare { get; init; }
    /// <summary>Its damage right by her and at the end of its range, against its own (Longshot Lens).</summary>
    public float Near { get; init; } = 1f;
    public float Far { get; init; } = 1f;
    /// <summary>Metres: a bang where it ends, how far that wakes sleepers, a grenade's blast, a heavy round's shove wave (0: none).</summary>
    public float Bang { get; init; }
    public float Wakes { get; init; }
    public float Blast { get; init; }
    public float Shove { get; init; }
    /// <summary>It fires grenades and nothing else (a machine gun's come between its rounds).</summary>
    public bool Grenades { get; init; }

    /// <summary>What a volley costs for its damage, against a plain shot's: Tri-Shot's and Split Rounds' prices.</summary>
    public static float Dearer(Loadout loadout) =>
        (loadout.Holds("triple_tentacle") ? PlaneCombatTuning.TriShotCost / PlaneCombatTuning.VolleyPower(3) : 1f)
        * (loadout.Shot.Split ? PlaneCombatTuning.SplitCost : 1f);

    public static GunSheet Of(Loadout loadout, Tuning tuning)
    {
        var shot = loadout.Shot;
        var stats = loadout.Stats;
        float B(Boost boost) => loadout.Boosted(boost);
        bool pellets = shot.Pellets > 0, spins = loadout.Flags.Contains("minigun"), launcher = loadout.Flags.Contains("grenadeLauncher"), grenades = launcher && !spins;
        int grenadeCount = PlaneWorld.GrenadeVolleySize(0f, loadout.Holds("triple_tentacle"), pellets, shot.Wave);
        int least = grenades ? grenadeCount : pellets ? shot.Pellets : Math.Max(1, shot.Multishot);
        int most = !grenades && pellets ? Math.Max(least, shot.PelletsMax) : least, count = (least + most) / 2;
        // (String of Pearls charges its shots as it spins up: no holding.)
        bool charges = shot.Charge && !loadout.Has("string_of_pearls"), longshot = loadout.Flags.Contains("longshot"),
            bangs = loadout.Flags.Contains("cavitation"), heavy = loadout.Flags.Contains("heavyRounds"), many = grenadeCount > 1;

        float power = PlaneCombatTuning.ShotDamage * stats.Damage / MathF.Max(tuning.Damage, 0.01f) * (1f + B(Boost.Damage));
        float damage = grenades ? power * GrenadeTuning.Damage * (many ? GrenadeTuning.SmallDamage * count : 1f) : power * PlaneCombatTuning.VolleyPower(count);
        float full = grenades ? power * GrenadeTuning.Damage * GrenadeTuning.RifleDamage : damage * PlaneCombatTuning.ChargeDamage;
        float range = grenades
            ? GrenadeTuning.Range * (many ? GrenadeTuning.SmallRange : 1f)
            : PlaneCombatTuning.BubbleRange * stats.Range / MathF.Max(tuning.Range, 0.01f) * GunTuning.Range
                * (pellets ? GunTuning.PelletRange : count > 1 && !shot.Wave ? GunTuning.ShotgunRange : 1f) * (shot.Wave ? 1f : GunTuning.FastRange);
        range *= 1f + B(Boost.Range);
        float fullRange = grenades ? GrenadeTuning.Range * (1f + B(Boost.Range)) * GrenadeTuning.RifleRange : range * (1f + GunTuning.RifleBoost);
        float wait = PlaneCombatTuning.ShotInterval / (stats.FireRate / MathF.Max(tuning.FireRate, 0.01f)) * PlaneCombatTuning.ShotDelay(count, stats[Stat.ShotSize]);
        if (grenades) wait = MathF.Max(wait, GrenadeTuning.Wait);
        wait *= 1f - B(Boost.Wait);
        float lumens = LumenTuning.Shot * damage / PlaneCombatTuning.ShotDamage / (1f + B(Boost.Damage)) * (1f - B(Boost.Cost)) * Dearer(loadout);
        float Lens(float metres) => longshot ? LensTuning.Of(metres, B(Boost.LensPerMetre), B(Boost.LensMost), B(Boost.LensStart)) : 1f;
        return new GunSheet
        {
            Least = least, Most = most, Grenades = grenades,
            Damage = damage, Lumens = lumens, Range = range, Wait = wait,
            Speed = PlaneCombatTuning.ShotSpeed * stats.ShotSpeed / MathF.Max(tuning.ShotSpeed, 0.01f) * (1f + B(Boost.ShotSpeed)) * GunTuning.Speed * (shot.Wave ? 1f : GunTuning.FastSpeed),
            ChargeTime = charges ? PlaneCombatTuning.ChargeSeconds + B(Boost.ChargeTime) : 0f,
            FullDamage = charges ? full : damage, FullRange = charges ? fullRange : range,
            SpinTime = spins ? PlaneCombatTuning.SpinUp + B(Boost.SpinTime) : 0f,
            TopRate = (spins ? PlaneCombatTuning.MinigunMax + B(Boost.TopRate) : 1f) / wait,
            // (Overdrive's extra rounds are free: the lumens are the plain top rate's.)
            TopLumens = 60f * lumens / wait * (spins ? PlaneCombatTuning.MinigunMax : 1f),
            Stray = spins ? PlaneCombatTuning.MinigunJitterDeg + B(Boost.Stray) : 0f,
            Bounces = shot.Bounces > 0 ? (grenades ? 1 : shot.Bounces) + (int)B(Boost.Bounces) : 0,
            BounceKeep = shot.Bounces > 0 ? PlaneCombatTuning.BounceKeep + B(Boost.BounceDamage) : 1f,
            Pierces = shot.Pierce, PiercesCharged = shot.Pierce || charges,
            Pushes = !shot.Pierce || grenades,
            Pieces = shot.Split ? 2 + (int)B(Boost.SplitPieces) : 0, PieceShare = shot.Split ? 0.5f + B(Boost.SplitShare) : 0f,
            Near = Lens(0f), Far = Lens(range),
            Bang = bangs ? PlaneCombatTuning.CavitationRadius + B(Boost.BangReach) : 0f, Wakes = bangs ? PlaneCombatTuning.BangWakes : 0f,
            Blast = launcher ? (GrenadeTuning.Radius + B(Boost.Blast)) * (many ? GrenadeTuning.SmallRadius : 1f) : 0f,
            Shove = heavy ? GrenadeTuning.HeavyImpactRadius + B(Boost.WaveReach) : 0f,
        };
    }
}
