using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// Combat numbers for Clementine's shots and the plane's mobs (the corrupted pufferlings; their own numbers are in
/// PufferlingTuning). Provisional, tuned in play.
/// </summary>
public static class PlaneCombatTuning
{
    /// <summary>Conch Horn: the murklings it shakes loose are knocked away this fast (m/s).</summary>
    public const float ConchKnock = 9f;
    public const float PlayerMaxHp = 100f;
    /// <summary>Untouchable for a moment after a hit.</summary>
    public const float PlayerHurtGrace = 0.6f;

    /// <summary>
    /// Her shots are light (docs/archive/LIGHT-BUBBLES.md; the rules still call them bubbles), each a small lantern lighting the
    /// water round it (docs/ADVENTURE.md §8). Thrown at ShotSpeed the way she aims, it eases out: it slows steadily, as
    /// if to stop at the end of her range (how near the pointer is to her does not matter: what is in the way is hit
    /// anyway), then gentler in the water's drag (LingerDrag), floats a moment (PopHoverMin–Max seconds)
    /// and pops, its light going with it, clearing a little of the ground's corruption where it does.
    /// BubbleRange is her range with no pearls: about a third of the screen's height at the 100% camera zoom (the framing
    /// shows 25.6 m of the swim band top to bottom). ShotLife is only a safety net.
    /// </summary>
    public const float ShotSpeed = 20f;
    public const float BubbleRange = 8.3f, LightSettle = 8f;
    /// <summary>
    /// Below this speed a bubble hovers: still drifting and slowing, each for its own time (PopHoverMin–Max), then it pops.
    /// </summary>
    public const float BubbleStop = 0.9f;
    public const float PopHoverMin = 0.12f, PopHoverMax = 0.22f;
    /// <summary>
    /// The ease out: thrown at ShotSpeed, a shot slows steadily (the deceleration that would stop it at its range), then — once the water's drag (LingerDrag × its speed, per second) is the gentler —
    /// eases off. Slower than BubbleStop it hovers (still drifting, still slowing) for its own hover time, then pops.
    /// </summary>
    public const float LingerDrag = 6f;
    /// <summary>
    /// A bubble that bumps into rock or another bubble pops this often; otherwise it bounces off (Ricochet's bounces are
    /// sure). A bubble that hits a mob always pops.
    /// </summary>
    public const float BubblePopChance = 0.4f;
    /// <summary>
    /// Two of her bubbles that touch (never two of the same volley) bounce off each other: pushed apart, each turned off
    /// the other with BubbleBounce of the meeting speed kept.
    /// </summary>
    public const float BubbleBounce = 0.8f;
    public const float ShotLife = 3f;
    /// <summary>How long a mob flashes when a shot hits it.</summary>
    public const float HitFlash = 0.12f;
    public const float ShotInterval = 0.22f;
    /// <summary>
    /// What her shots' shape costs in rate (ShotDelay): each shot of a volley past the first, and each 100 % more size, add
    /// this much of the plain wait; at most DelayMost times it.
    /// </summary>
    public const float DelayPerShot = 0.1f, DelayPerSize = 0.5f, DelayMost = 2.6f;

    /// <summary>How many times the plain wait a volley of <paramref name="count"/> shots of this size leaves before the next.</summary>
    public static float ShotDelay(int count, float size = 1f) => MathF.Min(DelayMost,
        1f + DelayPerShot * Math.Max(0, count - 1) + DelayPerSize * MathF.Max(0f, size - 1f));
    public const float ShotDamage = 10f;
    /// <summary>
    /// A volley shares her light: its whole power grows only as its count to the power VolleyGrowth (2 shots ×1.23, 3 ×1.39,
    /// 5 ×1.62, 7 ×1.79), however the shots came, so a spread of shots is wider and surer, not several times stronger.
    /// </summary>
    public const float VolleyGrowth = 0.3f;
    /// <summary>What a volley costs with Tri-Shot, in plain shots' lumens, and a shot with Split Rounds (× each other).</summary>
    public const float TriShotCost = 2f, SplitCost = 1.5f;
    /// <summary>Ricochet Rounds: the share of its damage each of its bounces leaves a shot.</summary>
    public const float BounceKeep = 0.75f;
    /// <summary>A volley's whole power, and each of its shots' share of a plain shot.</summary>
    public static float VolleyPower(int count) => MathF.Pow(Math.Max(count, 1), VolleyGrowth);
    public static float VolleyShot(int count) => VolleyPower(count) / Math.Max(count, 1);
    /// <summary>What hurts her is this much harder per point of Menace (the creatures' own numbers are for Depth 1).</summary>
    public const float HurtPerMenace = 0.75f;
    public const float ShotRadius = 0.15f;

    public const float MobHp = PufferlingTuning.Hp;
    /// <summary>A calm pufferling's body (it grows when it blows up: <see cref="PlaneMob.Radius"/>).</summary>
    public const float MobRadius = PufferlingTuning.CalmRadius;

    /// <summary>Spawn points: at most this many, this far apart, and this far from the start.</summary>
    public const int MaxMobs = 16;
    public const float MobSpacing = 10f;
    public const float MobStartClearance = 30f;

    /// <summary>No diving while a creature that has noticed her is this close (an active battle).</summary>
    public const float DiveSafeDistance = 12f;

    /// <summary>A pearl is picked up within this distance of her edge.</summary>
    public const float PearlReach = 0.8f;
    /// <summary>Wave shots weave this far either side of their line, this many times a second.</summary>
    public const float WaveAmplitude = 0.35f;
    public const float WaveTurns = 3f;

    /// <summary>
    /// Pearl Diver: holding fire charges the next throw, full after ChargeSeconds; let go and it flies as a pearl with up
    /// to ChargeDamage× the damage and ChargeSize× the size of a bubble (a tap throws a plain one).
    /// </summary>
    public const float ChargeSeconds = 1f, ChargeDamage = 3f, ChargeSize = 2.2f;
    /// <summary>String of Pearls: the stream's shots are charged this far at full spin.</summary>
    public const float StreamCharge = 0.98f;
    /// <summary>A hit shoves a mob along the shot at Tuning.ShotKnockback (m/s), easing off at this rate.</summary>
    public const float KnockDecay = 6f;
    /// <summary>
    /// Mitosis: a bubble that pops on a foe, rock or a pot splits into two, SplitAngle either side of its way on, each
    /// with half its damage, SplitSize of its size, thrown at SplitSpeed (or its own speed, if faster) to fly SplitRange.
    /// The halves never split again.
    /// </summary>
    public const float SplitAngleDeg = 40f, SplitSize = 0.75f, SplitSpeed = 9f, SplitRange = 4f;
    /// <summary>Pearl Necklace (Pearl Diver + Mitosis): a full-charge pearl bursts into a ring of this many.</summary>
    public const int NecklaceCount = 8;
    /// <summary>
    /// Sardine Run: held, her fire rate spins up to MinigunMax times its own over SpinUp seconds, and spins down over
    /// SpinDown once let go; each shot strays up to MinigunJitterDeg off her aim.
    /// </summary>
    public const float MinigunMax = 4f, SpinUp = 1.2f, SpinDown = 0.5f, MinigunJitterDeg = 6f;
    /// <summary>
    /// Pistol Shrimp Claw: a bubble collapses with a bang where it pops or goes out, striking everything within
    /// CavitationRadius (plus its own size) for CavitationDamage of its damage. Depth Charge (with Pearl Diver): a
    /// full-charge pearl's blast reaches DepthChargeReach times as far and hits DepthChargeDamage times as hard.
    /// </summary>
    public const float CavitationRadius = 2.2f, CavitationDamage = 0.4f, BangWakes = 6f, DepthChargeReach = 2f, DepthChargeDamage = 1.5f;
}

/// <summary>
/// A corrupted pufferling (docs/archive/PUFFERLING-PROPOSAL.md): the plane's mob. Freed when its health runs out, it carries on
/// as a healthy pufferling (a <see cref="PlaneFish"/>); the mob itself never comes back.
/// </summary>
public sealed class PlaneMob : PlaneSwimmer
{
    public int Spawn;
    public float Hp = PlaneCombatTuning.MobHp;
    /// <summary>It may not blow up until this runs out.</summary>
    public float FireTimer;
    public bool Aggro;
    /// <summary>Counts down from HitFlash when it is hit (the view flashes it meanwhile).</summary>
    public float HitFlash;
    public PufferState State;
    public float StateTime;
    /// <summary>How much of its spines are on its skin: 0 just after it has fired them, 1 grown back.</summary>
    public float Spines = 1f;
    /// <summary>How long it has not seen her while facing her.</summary>
    public float LostSight;
    /// <summary>Knocked back by her hits: this velocity, easing off (KnockDecay).</summary>
    public Vector2 Knock;
    public bool Alive => Hp > 0f;
    /// <summary>Its body: calm, or the ball it blows up into.</summary>
    public float Radius => PufferlingTuning.CalmRadius + (PufferlingTuning.InflatedRadius - PufferlingTuning.CalmRadius) * Inflate;
}

public sealed class PlaneShot
{
    public Vector2 Position;
    public Vector2 Velocity;
    public float Life;
    public bool FromPlayer;

    // Her shots, shaped by her pearls (ShotSpec).
    public float Damage = PufferlingTuning.NeedleDamage;
    public float Radius = PlaneCombatTuning.ShotRadius;
    public float Age;
    public float Traveled;
    public bool Pierce, Wave;
    /// <summary>Split Rounds: it splits on a pop.</summary>
    public bool Split;
    /// <summary>Pistol Shrimp Claw: it collapses with a bang where it pops or goes out.</summary>
    public bool Cavitation;
    /// <summary>Pearl Diver: how charged it was when thrown, 0–1 (the view draws a charged one as a pearl).</summary>
    public float Charged;
    /// <summary>Bubbles: thrown at Speed0, slowing as if to stop at Range, then easing off with drag (0: a plain shot at constant speed).</summary>
    public float Speed0, Range;
    /// <summary>A gun's shot (PlaneGun.cs): straight at Speed0 to Range, then out; its shove on a creature, × the bubbles' (1 for a bubble).</summary>
    public bool Gun;
    public bool Fast;
    internal GrenadeFlight? Grenade;
    public bool IsGrenade => Grenade is not null;
    public bool GrenadeArmed => IsGrenade && Age >= GrenadeTuning.ArmTime;
    internal HeavyImpact? HeavyImpact;
    internal bool SplitSpent, RicochetSplitSpent;
    /// <summary>How often it has bounced, and how many creatures it has struck (Ricochet's and Piercing's modifiers grow it by them).</summary>
    internal int Bounced, Passed;
    internal (Vector2 From, Vector2 At)? PendingObstacle;
    internal bool PendingSceneContact;
    public float Knock = 1f;
    /// <summary>How long a bubble has hovered (drifting below BubbleStop), and how long it will before it pops.</summary>
    public float Rest, Hover = 1f;
    /// <summary>The volley it came from, and its radius when fired.</summary>
    public int Volley;
    public float BaseRadius = PlaneCombatTuning.ShotRadius;
    public int BouncesLeft;
    public float WavePhase;
    /// <summary>Wave shots: the point on their line (Position weaves around it).</summary>
    public Vector2 Line;
    /// <summary>
    /// Her light: where it was at the start of this step (NaN before its first). It flies fast enough to pass a small
    /// creature between two steps, so what it meets is found along its whole flight since then (PlaneWorld.Reaches).
    /// </summary>
    public Vector2 From = new(float.NaN);
    /// <summary>Prism Pearl: the colour of her split light it is (none: her own).</summary>
    public PrismHue Hue;
    /// <summary>Queen Clam's pearls: corruption, which her light cannot clear; the royal one homes. (PearlHp is no longer used.)</summary>
    public bool BossPearl, Royal;
    /// <summary>Her bubbles' light, 1 → dimmer (a murkling, its throw, a Blightroot's ring); damage dims with it.</summary>
    public float Dim = 1f;
    /// <summary>The last Blightroot ring that dimmed it (each ring dims a bubble once).</summary>
    public int Pulse;
    /// <summary>A piercing shot's last corrupted creature struck (it is struck once as the shot passes through).</summary>
    public object? Struck;
    /// <summary>It has struck a secret's seal (a bubble that bounces off counts once).</summary>
    public bool SealStruck;
    /// <summary>It has struck a leak's mouth already (once a bubble).</summary>
    /// <summary>A pufferling's needle: fast, and it pops any bubble it meets (flying on).</summary>
    public bool Needle;
    public int PearlHp;
    /// <summary>A piercing shot hits each mob once.</summary>
    public HashSet<PlaneMob>? Hit;
}

/// <summary>A pearl lying in a treasure room until Clementine swims over it.</summary>
public sealed class PlanePearl
{
    public string ItemId = "";
    public Vector2 Position;
    public bool Taken;
    /// <summary>
    /// The absorbing ritual (docs/PEARLS.md): seconds since she touched it, or below zero while it waits. It is hers
    /// only once the ritual completes (Taken).
    /// </summary>
    public float Ritual = -1f;
    /// <summary>Set where it lies (a boss's cleansed pearl): it does not float down into place.</summary>
    public bool Placed;
    public bool Absorbing => Ritual >= 0f && !Taken;
    /// <summary>How long she has stayed at it (s): full (PearlRitual.Stay), the ritual begins; away, it runs back.</summary>
    public float Hold;
    /// <summary>Bought from the crab: the claw takes its price when it is absorbed.</summary>
    public bool Deal;
    /// <summary>One of a choice (the Pearl Altar's, CROSSOVER.md §5.2): touching one fades the others of the same choice; 0 none.</summary>
    public int Choice;
}

/// <summary>
/// The absorbing ritual's beats (all while she swims on): she takes on the pearl's colours, glow and pattern as it
/// pales (Mimic), holds the new look (Hold), the pearl shatters and dissolves (Shatter), and her light bursts out as
/// she returns to her own colours: that burst is the moment it is absorbed.
/// </summary>
public static class PearlRitual
{
    public const float Mimic = 1.2f, Hold = 0.45f, Shatter = 0.3f;
    /// <summary>She takes a pearl by staying at it this long (0.437.0), not by brushing past.</summary>
    public const float Stay = 0.6f;
    public const float ShatterAt = Mimic + Hold, Total = Mimic + Hold + Shatter;
}

public sealed partial class PlaneWorld
{
    /// <summary>A scene can supply a first contact along a shot's unobstructed step, for obstacles outside the level map.</summary>
    [field: NonSerialized] public Func<Vector2, Vector2, Vector2?>? ShotSceneContact { private get; set; }

    public List<PlaneMob> Mobs { get; } = new();
    public List<PlaneShot> Shots { get; } = new();
    public List<PlanePearl> Pearls { get; } = new();

    /// <summary>She ran out of HP: the run is over and the world no longer steps.</summary>
    public bool Defeated { get; private set; }

    /// <summary>What she carries through the rift: HP and pearls.</summary>
    public PlaneRun Run { get; private set; } = null!;

    /// <summary>The last pearl she picked up (for the HUD), with the event that announces it.</summary>
    public string? LastPearl { get; private set; }

    /// <summary>A treasure room holds one pearl she may take: one she lacks, or a better one than hers (from the room's own seed).</summary>
    void PlacePearls()
    {
        var rng = new Rng(Map.Seed * 0x9E3779B97F4A7C15UL ^ (ulong)(Map.Cycle * 100000 + Map.Depth * 1000 + Map.Level) ^ ((ulong)Map.Attempt << 40));
        for (int pi = 0; pi < Map.Pois.Count; pi++)
            if (Map.Pois[pi].Kind == PoiKind.TreasureCave) PlaceClam(pi, rng, trap: Clams.Count > 0);
    }

    /// <summary>A clam at a place (PlaneClams.cs), shut: a pearl in it, or now and then a murkling.</summary>
    void PlaceClam(int pi, Rng rng, bool trap, bool guarded = false)
    {
        var poi = Map.Pois[pi];
        var clam = new PlaneClam { Position = poi.Position, Poi = pi, Guarded = guarded, Murk = trap };
        Clams.Add(clam);
        if (clam.Murk) return;
        string? found = Run.Draw(rng, c => Run.Offer("treasure", Pearls.Select(q => q.ItemId), c))
            ?? Run.Draw(rng, c => Run.Offer("treasure", System.Array.Empty<string>(), c));
        if (found is null) return;
        clam.Pearl = new PlanePearl { ItemId = found, Position = poi.Position };
        Pearls.Add(clam.Pearl);
    }

    /// <summary>The way down: open, except on a boss level until the boss is freed.</summary>
    public bool ExitOpen { get; set; } = true;

    /// <summary>She floats over a hole down (any of the reef's).</summary>
    public bool OverShaft => Map.InShaft(Player.Position);

    /// <summary>The hole she floats over (its index in Map.Holes), or −1.</summary>
    public int HoleUnder => Map.HoleAt(Player.Position);

    /// <summary>An active battle: the arena is sealed, or a creature that has noticed her is close.</summary>
    public bool InBattle => BossBattle || Mobs.Any(m => m.Alive && m.Aggro && Vector2.Distance(m.Position, Player.Position) < PlaneCombatTuning.DiveSafeDistance)
                            || Murklings.Any(m => m.Alive && !m.Budding && (m.Phasing
                                || Vector2.Distance(m.Position, Player.Position) < PlaneCombatTuning.DiveSafeDistance));

    /// <summary>
    /// She may dive now (DESIGN-TOPDOWN §4.6): over a hole that is open (its leak sealed), and no battle on. On a template
    /// level (docs/proposals/CROSSOVER.md §3): over any of its holes, at any time.
    /// </summary>
    public bool CanDive => !Defeated && !Map.FinalArena && (Map.DiveAnywhere ? OverShaft || OpenBelow : OverShaft && HoleOpen(HoleUnder) && !InBattle);

    /// <summary>
    /// She may dive here besides a hole (an open level: the next slice of its reef is water under her), as the game reads
    /// it each frame (a plain flag: the level's state holds no reference to the sea it reads it from).
    /// </summary>
    public bool OpenBelow { get; set; }

    /// <summary>Menace as the sim applies it (DESIGN-TOPDOWN §6.2), capped so later loops stay playable.</summary>
    public float Menace => MathF.Min(Map.Menace, 3f);

    /// <summary>
    /// Mob spawn points: the level's spawn table first, then spots in the canyons she can swim to (in a seeded order) —
    /// open water, apart, clear of the start and the rift's arena.
    /// </summary>
    void PlaceMobs()
    {
        var reach = LevelValidator.Distances(Map, Map.Start.Position);
        var spots = Map.Spawns.Select(s => s.Position).ToList();
        var extra = new List<Vector2>();
        for (float y = LevelMap.RimWidth + 2f; y < Map.Size - LevelMap.RimWidth - 2f; y += 4f)
        for (float x = LevelMap.RimWidth + 2f; x < Map.Size - LevelMap.RimWidth - 2f; x += 4f)
            extra.Add(new Vector2(x, y));
        var rng = new Rng(Map.Seed ^ 0x6D0B5UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 28) ^ ((ulong)Map.Attempt << 44));
        for (int i = extra.Count - 1; i > 0; i--)
        {
            int j = rng.Int(i + 1);
            (extra[i], extra[j]) = (extra[j], extra[i]);
        }
        spots.AddRange(extra);
        foreach (var p in spots)
        {
            if (Mobs.Count >= (int)(PlaneCombatTuning.MaxMobs * (1f + 0.4f * Menace))) break;
            if (float.IsPositiveInfinity(LevelValidator.DistanceAt(reach, p))) continue;
            if (Vector2.Distance(p, Map.Start.Position) < PlaneCombatTuning.MobStartClearance) continue;
            if (Vector2.Distance(p, Map.Exit.Position) < Map.Exit.Radius + 4f) continue;
            if (!DarkSpawnAt(p) || !Clear(p, PlaneCombatTuning.MobRadius)) continue;
            if (Mobs.Any(m => Vector2.Distance(m.Position, p) < PlaneCombatTuning.MobSpacing)) continue;
            Mobs.Add(new PlaneMob { Spawn = Mobs.Count, Position = p, Home = p, Heading = rng.Range(0f, MathF.Tau), Wait = rng.Range(0f, 3f), Rng = new Rng(rng.NextU64()) });
        }
    }

    /// <summary>LineOfSight as one delegate: passing the method group made a new one on every light query (garbage each frame).</summary>
    Func<Vector2, Vector2, bool> Sight => _sight ??= LineOfSight;
    Func<Vector2, Vector2, bool>? _sight;

    /// <summary>True when nothing solid stands between two points on the plane.</summary>
    public bool LineOfSight(Vector2 a, Vector2 b)
    {
        float d = Vector2.Distance(a, b);
        for (float s = 0.5f; s < d; s += 0.5f)
        {
            var q = Vector2.Lerp(a, b, s / d);
            if (!Map.IsOpen(q)) return false;
            // (A plain loop, as Stops: asked thousands of times a frame, and a lambda would make garbage each time.)
            for (int i = 0; i < _rocks.Count; i++)
                if (_rocks[i].Contains(q)) return false;
        }
        // (A grown kelp's stalk stands in the way: PlaneFlora.cs.)
        // (And local water: a brine pool's surface, thick silt: PlaneWaterPockets.cs.)
        return (Flora.Count == 0 || !KelpBlocks(a, b)) && (Pockets.Count == 0 || !PocketHides(a, b));
    }

    /// <summary>
    /// How far <see cref="LineOfSight"/> reaches from a point along a direction, up to <paramref name="range"/>: a point
    /// that far along or nearer is in sight. Rock is found by the same samples; a kelp stalk or a pool across the line is
    /// narrowed down to a few centimetres. (One ray stands for many sight lines: LightMemory's beam fan, 0.266.0.)
    /// </summary>
    public float SightReach(Vector2 from, Vector2 dir, float range)
    {
        float reach = range;
        for (float s = 0.5f; s < range && reach == range; s += 0.5f)
        {
            var q = from + dir * s;
            if (!Map.IsOpen(q)) reach = s;
            for (int i = 0; i < _rocks.Count && reach == range; i++)
                if (_rocks[i].Contains(q)) reach = s;
        }
        if (LineOfSight(from, from + dir * reach)) return reach;
        float lo = 0f, hi = reach;
        for (int k = 0; k < 7; k++)
        {
            float mid = (lo + hi) * 0.5f;
            if (LineOfSight(from, from + dir * mid)) lo = mid;
            else hi = mid;
        }
        return lo;
    }

    void StepCombat(in PlaneInput input)
    {
        var p = Player;
        p.ShotTimer -= Dt;
        p.HurtTimer -= Dt;
        _shieldPing -= Dt;
        StepActive(input);

        // Clementine's shots, toward her aim while fire is held, shaped by her pearls.
        bool aimed = p.Aim.LengthSquared() > 0.5f;
        // (Her bubble shots, PlaneOptions.Shots: on in the game again since 0.57.0, her attack while her beam lights the way.)
        bool fire = input.Fire && Options.Shots;
        // String of Pearls (Sardine Run + Pearl Diver): no holding to charge — the stream fires as Sardine Run's does,
        // and each shot is a pearl charged as far as the stream has spun up.
        bool pearlStream = Run.Loadout.Has("string_of_pearls");
        if (Run.Loadout.Shot.Charge && !pearlStream)
        {
            // Pearl Diver: held, the next throw charges; let go, it flies.
            if (fire && aimed)
            {
                if (p.ShotTimer <= 0f)
                {
                    float before = p.Charge;
                    p.Charge = MathF.Min(p.Charge + Dt, ChargeTime);
                    if (before < ChargeTime && p.Charge >= ChargeTime)
                        Events.Add(new PlaneEvent(PlaneEventType.ChargeFull, p.Position, p.Aim));
                }
            }
            else if (p.Charge > 0f)
            {
                int first = Shots.Count;
                int thrown = Volley(p.Aim, p.Charge / ChargeTime, from: HerBody);
                PayShots(first);
                Wait(thrown);
                p.Charge = 0f;
                Events.Add(new PlaneEvent(PlaneEventType.Shot, p.Position, p.Aim, thrown));
            }
        }
        else
        {
            p.Charge = 0f;
            // Sardine Run: the stream spins up while she holds fire, and down when she lets go.
            if (Run.Loadout.Flags.Contains("minigun"))
                p.Spin = fire && aimed ? MathF.Min(1f, p.Spin + Dt / (PlaneCombatTuning.SpinUp + Boosted(Boost.SpinTime))) : MathF.Max(0f, p.Spin - Dt / PlaneCombatTuning.SpinDown);
            else p.Spin = 0f;
            if (p.Spin < 0.999f) _grenadeStream = 0;
            if (fire && p.ShotTimer <= 0f && aimed)
            {
                // Just short of a full charge: the full-charge pearl's own tricks (Pearl Necklace, Depth Charge) stay
                // the held throw's.
                int first = Shots.Count;
                int thrown = Volley(p.Aim, pearlStream ? p.Spin * PlaneCombatTuning.StreamCharge : 0f, from: HerBody);
                PayShots(first);
                Wait(thrown);
                Events.Add(new PlaneEvent(PlaneEventType.Shot, p.Position, p.Aim, thrown));
            }
        }
        p.WasFiring = fire;
        // Prism Pearl: the red and the blue beside her fire on their own beats.
        StepPrism(fire && aimed);

        // Pearls: staying at one begins the absorbing ritual (one at a time); it plays round her as she swims on, and
        // the pearl is hers when its light bursts.
        StepRituals();
        StepPearlHold();

        foreach (var mob in Mobs)
        {
            if (!mob.Alive) continue;
            mob.HitFlash -= Dt;
            // Knocked back by her hits, easing off.
            if (mob.Knock.LengthSquared() > 1e-4f)
            {
                Move(ref mob.Position, ref mob.Knock, PufferlingTuning.CalmRadius, report: false);
                mob.Knock *= MathF.Exp(-PlaneCombatTuning.KnockDecay * Dt);
            }
            StepPufferling(mob);
        }

        foreach (var shot in Shots)
        {
            if (shot.Grenade is { } grenade)
            {
                if (shot.Life > 0f) StepGrenade(shot, grenade);
                continue;
            }
            if (shot.FromPlayer)
            {
                var was = shot.Position;
                StepHerShot(shot);
                // Her light clears the ink dots it flies through (they float at her plane), all along its way.
                if (Dots is not null) ClearAlong(was, shot.Position, shot.Radius);
            }
            else
            {
                // The royal pearl homes on her.
                if (shot.Royal)
                {
                    Vector2 to = SafeNormalize(p.Position - shot.Position);
                    if (to != Vector2.Zero)
                        shot.Velocity = Turn(SafeNormalize(shot.Velocity), to, PlaneBossTuning.RoyalTurnDegPerSec * MathUtil.Deg2Rad * Dt) * shot.Velocity.Length();
                }
                Vector2 was = shot.Position;
                shot.Position += shot.Velocity * Dt;
                shot.Life -= Dt;
                // A needle pops any bubble it meets, and flies on.
                if (shot.Needle)
                    foreach (var bubble in Shots)
                        if (bubble.FromPlayer && bubble.Life > 0f && Geo.SegmentDistance(bubble.Position, was, shot.Position) < bubble.Radius + shot.Radius)
                            Pop(bubble, was - bubble.Position);
                // Rock and pots stop shots, and so does the sealed arena's wall.
                if (!Map.IsOpen(shot.Position) || _rocks.Any(r => r.Contains(shot.Position)) || VaseAt(shot.Position, shot.Radius) is not null) shot.Life = 0f;
            }
            if (shot.Life <= 0f) continue;
            // A shot that meets one of her light bombs sets it off, and stops there (hers as on a creature); one that meets a
            // crystal shatters it alike (0.255.0).
            if (SetOffLightBombHitBy(shot) || ShatterChargeStoneHitBy(shot))
            {
                if (!shot.FromPlayer) shot.Life = 0f;
                else if (!shot.Pierce) Pop(shot);
                if (shot.Life <= 0f) continue;
            }
            if (shot.FromPlayer)
            {
                if (BubbleHitsBoss(shot)) continue;
                // Queen Clam's pearls are corruption: her light cannot clear them, and passes through.
                foreach (var mob in Mobs)
                {
                    if (!mob.Alive || !Reaches(shot, mob.Position, mob.Radius)) continue;
                    if (shot.Hit is not null && !shot.Hit.Add(mob)) continue;
                    DamageMob(mob, HitDamage(shot, mob, mob.Position), shot.Velocity, shot.Knock > 0f ? 1f : 0f);
                    if (!shot.Pierce)
                    {
                        Pop(shot, mob.Position - shot.Position);
                    }
                    if (shot.Life <= 0f) break;
                }
            }
            else if (ReachesHer(shot.Position, shot.Radius, out var struck))
            {
                shot.Life = 0f;
                var source = shot.Royal ? DamageSource.RoyalPearl : shot.BossPearl ? DamageSource.BossPearl : DamageSource.PufferNeedle;
                if (HurtPlayer(shot.Damage, shot.Velocity, source, struck) && shot.Royal) p.SlowTimer = PlaneBossTuning.SlowSeconds;
            }
        }
        ResolveGrenadeBursts();
        // Halves split off during the step join now (the shots were being walked).
        Shots.AddRange(_spawned);
        _spawned.Clear();
        BounceBubbles();
        Shots.RemoveAll(s => s.Life <= 0f);

        // Out of HP: the run is over (the world stops; the game shows the death splash and starts a new run).
        if (p.Hp <= 0f)
        {
            p.Hp = 0f;
            p.Velocity = Vector2.Zero;
            Defeated = true;
            Events.Add(new PlaneEvent(PlaneEventType.PlayerDefeated, p.Position, Vector2.Zero, 0f, LastHitSource));
        }

        Run.Hp = p.Hp;

        if (input.Dive && CanDive)
        {
            // A ritual still playing completes as she dives: the pearl is never lost to the dive.
            foreach (var pearl in Pearls)
                if (pearl.Absorbing) FinishRitual(pearl);
            Events.Add(new PlaneEvent(PlaneEventType.Dived, p.Position, Vector2.Zero));
        }
    }

    /// <summary>What hurt her last (on her defeat: what ended the run).</summary>
    public DamageSource LastHitSource { get; private set; }

    /// <summary>A mob notices her: it hunts her from now on.</summary>
    void Notice(PlaneMob mob)
    {
        mob.Aggro = true;
        Events.Add(new PlaneEvent(PlaneEventType.MobNoticed, mob.Position, Vector2.Zero));
    }

    /// <summary>A mob takes a hit: it notices her, flashes, is shoved along dir, and is freed when its health runs out.</summary>
    void DamageMob(PlaneMob mob, float damage, Vector2 dir, float knockScale = 1f)
    {
        mob.Hp -= damage;
        if (!mob.Aggro) Notice(mob);
        mob.HitFlash = PlaneCombatTuning.HitFlash;
        mob.Knock += SafeNormalize(dir) * (Tuning.ShotKnockback * knockScale);
        if (mob.Knock.LengthSquared() > KnockTuning.Fastest * KnockTuning.Fastest) mob.Knock = Vector2.Normalize(mob.Knock) * KnockTuning.Fastest;
        Events.Add(new PlaneEvent(mob.Alive ? PlaneEventType.MobHit : PlaneEventType.MobDefeated, mob.Position, dir, damage, Health: PlaneCombatTuning.MobHp));
        if (mob.Alive) return;
        Stats.MobsDefeated++;
        Free(mob);
    }

    /// <summary>The nearest pearl in her reach fills as she stays at it, and is taken once full; every other runs back.</summary>
    void StepPearlHold()
    {
        PlanePearl? at = null;
        float nearest = Radius + PlaneCombatTuning.PearlReach;
        bool busy = Pearls.Exists(q => q.Absorbing);
        foreach (var pearl in Pearls)
            if (!busy && !pearl.Taken && Vector2.Distance(pearl.Position, Player.Position) is var d && d <= nearest && !Shut(pearl)) (at, nearest) = (pearl, d);
        foreach (var pearl in Pearls)
            pearl.Hold = pearl == at ? pearl.Hold + Dt : MathF.Max(0f, pearl.Hold - Dt);
        if (at is null || at.Hold < PearlRitual.Stay) return;
        at.Hold = 0f;
        BeginRitual(at);
    }

    void BeginRitual(PlanePearl pearl)
    {
        pearl.Ritual = 0f;
        Events.Add(new PlaneEvent(PlaneEventType.PearlTouched, pearl.Position, Vector2.Zero));
        ChoiceMade(pearl);
    }

    void StepRituals()
    {
        foreach (var pearl in Pearls)
        {
            if (!pearl.Absorbing) continue;
            float was = pearl.Ritual;
            pearl.Ritual += Dt;
            // The pearl stays by her while the ritual plays.
            pearl.Position = Player.Position;
            if (was < PearlRitual.ShatterAt && pearl.Ritual >= PearlRitual.ShatterAt)
                Events.Add(new PlaneEvent(PlaneEventType.PearlShattered, pearl.Position, Vector2.Zero));
            if (pearl.Ritual >= PearlRitual.Total) FinishRitual(pearl);
        }
    }

    /// <summary>The ritual completes (or is cut short by a dive): her light bursts and the pearl is hers.</summary>
    void FinishRitual(PlanePearl pearl)
    {
        if (pearl.Taken) return;
        pearl.Taken = true;
        Absorb(pearl.ItemId, Player.Position);
        if (pearl.Deal) PayDeal();
    }

    /// <summary>A pearl taken (found or bought): absorbed into her loadout.</summary>
    void Absorb(string itemId, Vector2 at)
    {
        Run.Add(itemId);
        LastPearl = itemId;
        Stats.PearlsFound++;
        Events.Add(new PlaneEvent(PlaneEventType.PearlCollected, at, Vector2.Zero));
    }

    /// <summary>
    /// The active pearls (F): each use costs her LumenTuning.Active lumens (0.159.0: no recharge), refused when it
    /// would leave her less than her last spark (0.427.0).
    /// </summary>
    void StepActive(in PlaneInput input)
    {
        var p = Player;
        p.ShieldTimer -= Dt;
        if (!input.UseActive || Run.Active?.Active is not { } spec) return;
        if (!ActiveAffordable)
        {
            Events.Add(new PlaneEvent(PlaneEventType.ActiveNotReady, p.Position, Vector2.Zero));
            return;
        }
        switch (spec.Action)
        {
            case ActiveAction.Whirl:
                if (PearlWhirls) return;
                BeginWhirl(spec.Duration + Boosted(Boost.WhirlTime));
                break;
            case ActiveAction.BubbleShield:
                p.ShieldTimer = spec.Duration;
                break;
            case ActiveAction.Prism:
                BeginPrism(spec.Duration);
                break;
            case ActiveAction.PushWave:
                BeginPushWave(spec.Duration, spec.Radius);
                break;
        }
        Spend(ActiveCost, LightUse.Pearl);
        Events.Add(new PlaneEvent(PlaneEventType.ActiveUsed, p.Position, Vector2.Zero));
    }

    /// <summary>Bubble Shield turned a hit away: told at most this often.</summary>
    float _shieldPing;

    /// <summary>She is hurt, unless shielded, dashing or still in the grace after the last hit (at: where, if not at her: the red or the blue of her split light).</summary>
    bool HurtPlayer(float damage, Vector2 dir, DamageSource source, Vector2? at = null, int? pipHalves = null, bool fromMurkling = false)
    {
        var p = Player;
        // In a haven's water nothing harms her.
        if (Defeated) return false;
        if (p.ShieldTimer > 0f)
        {
            if (_shieldPing <= 0f) Events.Add(new PlaneEvent(PlaneEventType.ShieldBlocked, p.Position, dir));
            _shieldPing = 0.2f;
            return false;
        }
        if (p.DashInvulnerableTimer > 0f || p.HurtTimer > 0f) return false;
        bool relative = UsesRelativeMurklingDamage(source, fromMurkling);
        if (!relative) damage *= HurtScale;
        // In light pips (LightPips): a hit takes whole half pips.
        if (Run.Pips && !relative)
        {
            float cap = Options.LumenGrowth ? MathF.Max(p.Hp, Run.MaxHp) : Run.MaxHp;
            damage = p.Hp - LightPips.Add(p.Hp, -(pipHalves ?? LightPips.HitHalves(damage)), cap);
        }
        var body = Run.Body;
        damage *= body.Hits;
        float had = p.Hp;
        Lose(damage, source);
        Stats.DamageTaken += damage;
        if (body.Regrow > 0f && !Map.Barren) ThrowLight((had - p.Hp) * body.Regrow / LumenTuning.Hp, dir);
        p.HurtTimer = PlaneCombatTuning.PlayerHurtGrace;
        LastHitSource = source;
        Events.Add(new PlaneEvent(PlaneEventType.PlayerHit, at ?? p.Position, dir, damage, source));
        return true;
    }

    /// <summary>Tests: a hit on her of this damage (before the menace), as a creature's.</summary>
    public bool DebugHurt(float damage) => HurtPlayer(damage, Vector2.UnitX, DamageSource.None);

    /// <summary>Verification: a Murkling's blow for all she has.</summary>
    public void DebugEnd()
    {
        LastHitSource = DamageSource.Murkling;
        Lose(Player.Hp, DamageSource.Murkling);
    }

    /// <summary>How much harder what hurts her is at this level's Menace.</summary>
    public float HurtScale => 1f + PlaneCombatTuning.HurtPerMenace * Menace;
    bool UsesRelativeMurklingDamage(DamageSource source, bool fromMurkling = false) =>
        Options.LumenGrowth && (source == DamageSource.Murkling || fromMurkling);

    /// <summary>How much of a plain shot's light this shot carries (at most all of it): what a leak or a seal counts.</summary>
    float ShotLight(PlaneShot shot) => MathF.Min(shot.Damage / (PlaneCombatTuning.ShotDamage * DamageScale), 1f);

    /// <summary>Her damage stat as a factor on a bubble's damage (1 with no springs).</summary>
    float DamageScale => Run.Loadout.Stats.Damage / MathF.Max(Tuning.Damage, 0.01f);

    /// <summary>Her light's damage against a plain one's (her damage stat, her pearls' boosts): how bright her beam is drawn.</summary>
    public float LightPower => DamageScale;

    /// <summary>Her stats against the tuning's own (1 with no pearls): how fast she throws, how fast and far her light flies.</summary>
    float FireScale => Run.Loadout.Stats.FireRate / MathF.Max(Tuning.FireRate, 0.01f);
    float ShotSpeedScale => Run.Loadout.Stats.ShotSpeed / MathF.Max(Tuning.ShotSpeed, 0.01f);
    float RangeScale => Run.Loadout.Stats.Range / MathF.Max(Tuning.Range, 0.01f);

    /// <summary>How far this throw flies: her full range, wherever along her aim the pointer is.</summary>
    float ThrowReach => PlaneCombatTuning.BubbleRange * RangeScale;

    /// <summary>What her pearls' modifiers add to one of her shots' numbers (Loadout.Boosted).</summary>
    float Boosted(Boost boost) => Run.Loadout.Boosted(boost);

    /// <summary>How long she holds fire for a full charge (s).</summary>
    public float ChargeTime => PlaneCombatTuning.ChargeSeconds + Boosted(Boost.ChargeTime);

    /// <summary>Her time between shots with a modified top rate, against the plain one's (Overdrive: less, the more she has spun up).</summary>
    float SpinWait => (1f + (PlaneCombatTuning.MinigunMax - 1f) * Player.Spin) / (1f + (PlaneCombatTuning.MinigunMax + Boosted(Boost.TopRate) - 1f) * Player.Spin);

    /// <summary>The time to her next throw: her fire rate's, and quicker as Sardine Run's stream spins up.</summary>
    float ShotInterval => PlaneCombatTuning.ShotInterval / FireScale / (1f + (PlaneCombatTuning.MinigunMax - 1f) * Player.Spin);

    /// <summary>Her wait after a volley of <paramref name="count"/> shots: the plain wait, longer the heavier her shots' shape (ShotDelay).</summary>
    void Wait(int count)
    {
        float delay = ShotInterval * PlaneCombatTuning.ShotDelay(count, Run.Loadout.Stats[Stat.ShotSize]);
        if (_lastVolleyGrenades) delay = MathF.Max(delay, GrenadeTuning.Wait);
        float quick = SpinWait * (1f - Boosted(Boost.Wait));
        // (A modified wait is a share of the whole steps the plain one takes, and what a step overshoots counts toward the
        // next shot: else the steps would swallow part of it.)
        if (quick < 1f) delay = MathF.Ceiling(delay / Dt - 0.01f) * Dt * quick;
        Player.ShotWait = delay;
        Player.ShotTimer = quick < 1f && Player.ShotTimer > -Dt ? delay + Player.ShotTimer : delay;
    }

    bool _lastVolleyGrenades;

    /// <summary>How far her next shot has loaded since her last (0 just fired, 1 ready): the crosshair's gonads.</summary>
    public float ShotLoad => Player.ShotWait <= 0f ? 1f : Math.Clamp(1f - Player.ShotTimer / Player.ShotWait, 0f, 1f);

    bool UsesPellets => Options.Gun && Run.Loadout.Shot.Pellets > 0;
    bool UsesTriShot => Run.Loadout.Holds("triple_tentacle");
    int MinimumVolleySize => UsesPellets ? Run.Loadout.Shot.Pellets : Math.Max(1, Run.Loadout.Shot.Multishot);

    /// <summary>The crosshair's preview before this loadout has fired. Shot events carry the actual volley size.</summary>
    public int NominalVolleySize => GrenadeMode && !Has("minigun")
        ? GrenadeVolleySize(0f, UsesTriShot, UsesPellets, Run.Loadout.Shot.Wave)
        : MinimumVolleySize;

    /// <summary>
    /// One volley along the aim: her loadout's shot count, fan or cone, and every flag on each shot. Charge (Pearl
    /// Diver, 0–1) makes each one bigger and harder.
    /// </summary>
    /// <remarks>
    /// Prism Pearl: the red or the blue fire their own volleys, from where they are (<paramref name="from"/>), as far as
    /// where she aims (<paramref name="reach"/>), in their colour; while her light is split her own are green.
    /// </remarks>
    int Volley(Vector2 aim, float charge = 0f, Vector2? from = null, PrismHue hue = PrismHue.None, float? reach = null)
    {
        LastVolleyDamage = 0f;
        _lastVolleyGrenades = false;
        var p = Player;
        var spec = Run.Loadout.Shot;
        bool minigun = Has("minigun"), cavitation = Has("cavitation"), heavy = Has("heavyRounds");
        bool pellets = UsesPellets;
        bool triShot = UsesTriShot;
        if (minigun) aim = Rotate(aim, _bubbleRng.Range(-1f, 1f) * (PlaneCombatTuning.MinigunJitterDeg + Boosted(Boost.Stray)) * MathUtil.Deg2Rad);
        _volleys++;
        if (LaunchGrenades(minigun))
            return GrenadeVolleyAt(aim, from ?? p.Position, charge, hue, triShot, pellets, spec.Wave, heavy);
        var impact = heavy ? new HeavyImpact() : null;
        int count = MinimumVolleySize;
        // A shotgun's pellets (Hammerhead, as a gun): so many this volley, scattered at random across its cone.
        if (pellets) count += _bubbleRng.Int(Math.Max(0, spec.PelletsMax - spec.Pellets) + 1);
        float speed = PlaneCombatTuning.ShotSpeed * ShotSpeedScale * (1f + Boosted(Boost.ShotSpeed)), pellet = GunTuning.PelletSpreadDeg + Boosted(Boost.PelletSpread);
        float damage = PlaneCombatTuning.ShotDamage * PlaneCombatTuning.VolleyShot(count) * DamageScale * SparkScale * (1f + Boosted(Boost.Damage)) * (1f + (PlaneCombatTuning.ChargeDamage - 1f) * charge);
        float radius = PlaneCombatTuning.ShotRadius * Run.Loadout.Stats[Stat.ShotSize] * (1f + (PlaneCombatTuning.ChargeSize - 1f) * charge);
        int first = Shots.Count;
        for (int i = 0; i < count; i++)
        {
            // Wave shots all fly along the aim, weaving out of phase; the rest fan out (a cone spreads wider).
            float spread = (spec.SpreadDeg + (triShot ? Boosted(Boost.FanSpread) : 0f)) * (spec.Pattern == ShotPattern.Cone ? 1.6f : 1f);
            float angle = count == 1 || spec.Wave && !triShot ? 0f : (i - (count - 1) * 0.5f) * spread;
            if (pellets)
            {
                float jitter = _bubbleRng.Range(-1f, 1f);
                angle = triShot ? ((i % 3) - 1) * spread + jitter * pellet / 3f : jitter * pellet;
            }
            Vector2 dir = Rotate(aim, angle * MathUtil.Deg2Rad);
            // It leaves from a little inside her bell's rim, as if born in it.
            Vector2 at = (from ?? p.Position) + dir * (Radius * (Prism ? PrismTuning.Size : 1f) * 0.6f);
            float hover = Hover();
            var shot = new PlaneShot
            {
                Position = at,
                Line = at,
                Velocity = dir * speed,
                Speed0 = speed,
                Range = (reach ?? ThrowReach) * (1f + Boosted(Boost.Range)),
                Hue = hue == PrismHue.None && Prism ? PrismHue.Green : hue,
                Life = PlaneCombatTuning.ShotLife + hover,
                FromPlayer = true,
                Damage = damage,
                Radius = radius,
                BaseRadius = radius,
                Cavitation = cavitation,
                HeavyImpact = impact,
                Split = spec.Split,
                Charged = charge,
                Hover = hover,
                Volley = _volleys,
                Pierce = spec.Pierce,
                Wave = spec.Wave,
                WavePhase = MathF.Tau * i / count,
                BouncesLeft = spec.Bounces + (int)Boosted(Boost.Bounces),
            };
            if (shot.Pierce) shot.Hit = new HashSet<PlaneMob>();
            Shots.Add(shot);
            LastVolleyDamage += shot.Damage;
        }
        // (A gun's volley: fast and straight, kicking her back, PlaneGun.cs.)
        ShapeGunVolley(first, aim, charge);
        // (Her light's potency, and the water's density on her shots: PlaneOptics.cs.)
        ShapeOpticsVolley(first);
        return count;
    }

    /// <summary>How long a shot floats before it pops.</summary>
    float Hover() => _bubbleRng.Range(PlaneCombatTuning.PopHoverMin, PlaneCombatTuning.PopHoverMax);

    /// <summary>The damage of every shot in her last volley, added up (the controller's kick on firing scales with it).</summary>
    public float LastVolleyDamage { get; private set; }

    int _volleys;

    /// <summary>
    /// Bubbles that touch push each other apart (the bigger one moving less) and, when they are closing, turn off each
    /// other like two balls of their size (weight by area). Their speed stays the bubble's own easing-out speed, so a
    /// bounce turns them; a bubble at rest is only nudged aside.
    /// </summary>
    void BounceBubbles()
    {
        for (int i = 0; i < Shots.Count; i++)
        {
            var a = Shots[i];
            if (!a.FromPlayer || a.Life <= 0f) continue;
            for (int j = i + 1; j < Shots.Count; j++)
            {
                var b = Shots[j];
                if (!b.FromPlayer || b.Life <= 0f || a.Volley == b.Volley) continue;
                Vector2 off = b.Position - a.Position;
                float dist = off.Length(), reach = a.Radius + b.Radius;
                if (dist >= reach || a.Fast || b.Fast) continue;
                Vector2 n = dist > 1e-4f ? off / dist : new Vector2(MathF.Cos(i * 2.4f + j), MathF.Sin(i * 2.4f + j));
                float ma = a.Radius * a.Radius, mb = b.Radius * b.Radius;
                // Apart: each moves by its share of the overlap (Line too, so a weaving bubble keeps its weave).
                float overlap = reach - dist;
                Vector2 pa = -n * overlap * mb / (ma + mb), pb = n * overlap * ma / (ma + mb);
                a.Position += pa;
                a.Line += pa;
                b.Position += pb;
                b.Line += pb;
                // Closing: a soft elastic knock along the line between them; each may pop on the bump.
                float closing = Vector2.Dot(a.Velocity - b.Velocity, n);
                if (closing <= 0f) continue;
                float impulse = (1f + PlaneCombatTuning.BubbleBounce) * closing / (1f / ma + 1f / mb);
                a.Velocity -= n * impulse / ma;
                b.Velocity += n * impulse / mb;
                if (_bubbleRng.NextFloat() < PlaneCombatTuning.BubblePopChance) Pop(b, -n);
                if (_bubbleRng.NextFloat() < PlaneCombatTuning.BubblePopChance)
                {
                    Pop(a, n);
                    break;
                }
            }
        }
    }

    /// <summary>What one of her shots deals on a hit (Piercing's modifiers: harder for each creature it has passed).</summary>
    float HitDamage(PlaneShot shot, object? on = null, Vector2 at = default)
    {
        if (on is not null) ShotImpact(shot, on);
        return shot.Damage * Run.Loadout.Growth(Boost.PassDamage, shot.Passed++) * CritRoll();
    }

    /// <summary>A hit's own chance at a critical one (Weak Spot, Heartseeker): what it multiplies its damage by.</summary>
    float CritRoll() => Boosted(Boost.CritChance) is > 0f and var chance && _bubbleRng.NextFloat() < chance ? 1f + Boosted(Boost.CritDamage) : 1f;

    /// <summary>
    /// One of her shots has turned off something. A bounce of Ricochet's own (<paramref name="own"/>; not a mirror's or a
    /// bubble's) leaves it BounceKeep of its damage (its modifiers: more), and its first turn may add range.
    /// </summary>
    void Bounced(PlaneShot shot, bool own = false)
    {
        if (own) shot.Damage *= PlaneCombatTuning.BounceKeep + Boosted(Boost.BounceDamage);
        if (++shot.Bounced > 1) return;
        shot.Range *= 1f + Boosted(Boost.BounceRange);
        // (A grenade's fuse sets how far it goes: it flies on faster.)
        if (shot.IsGrenade) shot.Speed0 *= 1f + Boosted(Boost.BounceRange);
    }

    /// <summary>Bubbles split off this step (Mitosis), added once the shots have all been walked.</summary>
    readonly List<PlaneShot> _spawned = new();

    void ShotImpact(PlaneShot shot, object? target = null)
    {
        if (shot.HeavyImpact is { Spent: false } impact)
        {
            impact.Spent = true;
            float reach = GrenadeTuning.HeavyImpactRadius + Boosted(Boost.WaveReach);
            ShoveWave(shot.Position, reach, GrenadeTuning.HeavyImpactKnock * (1f + Boosted(Boost.WaveShove)));
            Events.Add(new PlaneEvent(PlaneEventType.HeavyImpact, shot.Position, Vector2.Zero, reach));
        }
        SplitBubble(shot, SafeNormalize(shot.Velocity), target);
    }

    /// <summary>
    /// Mitosis: a bubble that has just popped on something splits into two halves flying on either side of
    /// <paramref name="heading"/> (its way on: on through a foe, off a wall). The foe it popped on is not hit again by them.
    /// </summary>
    void SplitBubble(PlaneShot shot, Vector2 heading, object? spare = null, bool ricochet = false)
    {
        if (!shot.Split || !shot.FromPlayer) return;
        if (ricochet)
        {
            if (shot.RicochetSplitSpent) return;
            shot.RicochetSplitSpent = true;
        }
        else
        {
            if (shot.SplitSpent) return;
            shot.SplitSpent = true;
        }
        if (heading == Vector2.Zero) heading = Player.Aim;
        float speed = MathF.Max(PlaneCombatTuning.SplitSpeed, shot.Velocity.Length());
        int volley = ++_volleys;
        // Pearl Necklace (Pearl Diver + Mitosis): a full-charge pearl bursts into a ring all round; otherwise two halves.
        bool necklace = !ricochet && shot.Charged >= 0.99f && Run.Loadout.Has("pearl_necklace");
        // (Four Shards: four pieces across the same angle, a ring of twice as many.)
        int pieces = 2 + (int)Boosted(Boost.SplitPieces), ring = PlaneCombatTuning.NecklaceCount * pieces / 2;
        float off = (PlaneCombatTuning.SplitAngleDeg + Boosted(Boost.SplitAngle)) * MathUtil.Deg2Rad, share = 0.5f + Boosted(Boost.SplitShare);
        var turns = necklace
            ? Enumerable.Range(0, ring).Select(i => MathF.Tau * i / ring).ToArray()
            : Enumerable.Range(0, pieces).Select(i => off * (2f * i / (pieces - 1) - 1f)).ToArray();
        if (necklace) Events.Add(new PlaneEvent(PlaneEventType.Necklace, shot.Position, heading, shot.Radius));
        foreach (float turn in turns)
        {
            Vector2 dir = Rotate(heading, turn);
            Vector2 at = shot.Position + dir * (shot.Radius + 0.15f);
            if (!Map.IsOpen(at)) continue;
            float radius = shot.BaseRadius * PlaneCombatTuning.SplitSize;
            var half = new PlaneShot
            {
                Position = at,
                Line = at,
                Velocity = dir * speed,
                Speed0 = speed,
                Range = PlaneCombatTuning.SplitRange + Boosted(Boost.SplitRange),
                Life = PlaneCombatTuning.ShotLife,
                FromPlayer = true,
                Gun = shot.Gun,
                Fast = shot.Fast || shot.IsGrenade && Options.FastShots,
                Damage = shot.Damage * (necklace ? 2f * share / PlaneCombatTuning.NecklaceCount : share),
                Radius = radius,
                BaseRadius = radius,
                Volley = volley,
                Cavitation = !shot.IsGrenade && shot.Cavitation,
                Hover = Hover(),
            };
            if (spare is PlaneMob mob) half.Hit = new HashSet<PlaneMob> { mob };
            else half.Struck = spare;
            _spawned.Add(half);
        }
    }

    static Vector2 Rotate(Vector2 v, float a) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));

    /// <summary>
    /// Her light meets a body (at, this radius) this step: anywhere along its flight since the last step, not only where
    /// it is now (it flies 1.5 m a step). If it does, the shot is put back where it first touched it, so it bursts there.
    /// </summary>
    static bool Reaches(PlaneShot shot, Vector2 at, float radius)
    {
        if (shot.IsGrenade) return false;
        Vector2 from = float.IsNaN(shot.From.X) ? shot.Position : shot.From;
        if (ContactAlong(from, shot.Position, at, radius + shot.Radius) is not { } entry) return false;
        if (entry > 0f) shot.Position = Vector2.Lerp(from, shot.Position, entry);
        return true;
    }

    static float? ContactAlong(Vector2 from, Vector2 to, Vector2 at, float reach)
    {
        Vector2 d = to - from, f = from - at;
        float c = f.LengthSquared() - reach * reach;
        if (c <= 0f) return 0f;
        float a = d.LengthSquared();
        if (a < 1e-9f) return null;
        float b = 2f * Vector2.Dot(f, d), disc = b * b - 4f * a * c;
        if (disc < 0f) return null;
        float t = (-b - MathF.Sqrt(disc)) / (2f * a);
        return t is >= 0f and <= 1f ? t : null;
    }

    /// <summary>
    /// The first point along a step from a to b where her light would meet rock, a sealed wall or a pot (sampled every
    /// 0.4 m, so a fast shot cannot pass through a thin one), else b.
    /// </summary>
    Vector2 FirstBlocked(Vector2 a, Vector2 b, float radius)
    {
        int n = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) / 0.4f));
        for (int k = 1; k < n; k++)
        {
            var q = Vector2.Lerp(a, b, k / (float)n);
            if (ShotBlocked(q, radius)) return q;
        }
        return b;
    }

    bool ShotBlocked(Vector2 at, float radius) =>
        !Map.IsOpen(at) || _rocks.Any(r => r.Contains(at)) || VaseAt(at, radius) is not null || OpticWalls.Count > 0 && OpticAt(at) is not null;

    // The fast step stops on the near side of an obstacle. Resolve the contact after the normal swept creature hits.
    Vector2 FastShotEnd(PlaneShot shot, Vector2 next, Vector2 origin)
    {
        bool blocked = ShotBlocked(next, shot.Radius);
        if (OpticWalls.Count > 0 && OpticCrossed(origin, next, out var crossing) is not null)
        {
            shot.PendingObstacle = (origin, next);
            return crossing;
        }
        if (!blocked) return next;
        Vector2 open = origin;
        for (int i = 0; i < 7; i++)
        {
            Vector2 middle = (open + next) * 0.5f;
            if (ShotBlocked(middle, shot.Radius)) next = middle;
            else open = middle;
        }
        shot.PendingObstacle = (origin, next);
        return open;
    }

    void FinishFastShots()
    {
        foreach (var shot in Shots)
        {
            if (!shot.Fast || shot.Life <= 0f) continue;
            shot.Position = shot.Line;
            if (shot.PendingObstacle is { } pending)
            {
                shot.PendingObstacle = null;
                ResolveShotObstacle(shot, SafeNormalize(shot.Velocity), pending.From, pending.At);
            }
            if (shot.PendingSceneContact && shot.Life > 0f) Pop(shot, shot.Velocity);
            if (shot.Life > 0f && shot.Traveled + 0.0001f >= shot.Range) Pop(shot);
        }
        Shots.RemoveAll(s => s.Fast && s.Life <= 0f);
        ResolveGrenadeBursts();
        Shots.AddRange(_spawned);
        _spawned.Clear();
    }

    /// <summary>Moves one of her shots: wave weave, bounces off rock.</summary>
    void StepHerShot(PlaneShot shot)
    {
        var p = Player;
        shot.From = shot.Position;
        shot.Age += Dt;
        shot.Life -= Dt;
        float speed = shot.Velocity.Length();
        if (shot.Life <= 0f)
        {
            Pop(shot);
            return;
        }
        // A gun's shot flies straight at its speed and goes out at its range.
        if (shot.Gun)
        {
            if (shot.Traveled >= shot.Range)
            {
                Pop(shot);
                return;
            }
        }
        // It eases out: steady slowing while fast, the water's drag
        // once that is gentler; slow, it floats its own time, then pops.
        else if (shot.Range > 0f)
        {
            float decel = shot.Speed0 * shot.Speed0 / (2f * shot.Range);
            speed = MathF.Max(speed - MathF.Min(decel, PlaneCombatTuning.LingerDrag * speed) * Dt, 0f);
            if (speed < PlaneCombatTuning.BubbleStop)
            {
                shot.Rest += Dt;
                if (shot.Rest >= shot.Hover)
                {
                    Pop(shot);
                    return;
                }
            }
        }
        Vector2 dir = shot.Velocity.LengthSquared() > 1e-8f ? Vector2.Normalize(shot.Velocity) : p.Aim;
        shot.Velocity = dir * speed;

        float distance = speed * Dt;
        if (shot.Fast) distance = MathF.Min(distance, MathF.Max(0f, shot.Range - shot.Traveled));
        Vector2 next = FirstBlocked(shot.Line, shot.Line + dir * distance, shot.Radius);
        if (shot.Fast)
            next = FastShotEnd(shot, next, shot.Line);
        if (ShotSceneContact?.Invoke(shot.Line, next) is { } contact)
        {
            if (!shot.Fast)
            {
                shot.Position = shot.Line = contact;
                Pop(shot, dir);
                return;
            }
            next = contact;
            shot.PendingObstacle = null;
            shot.PendingSceneContact = true;
        }
        else if (!shot.Fast && ResolveShotObstacle(shot, dir, shot.Line, next))
            return;
        float flown = shot.Traveled;
        shot.Traveled += Vector2.Distance(shot.Line, next);
        // (The water drinks its share of its power: PlaneOptics.cs.)
        ShotThroughWater(shot, flown, shot.Traveled);
        shot.Line = next;
        shot.Position = next;
        if (shot.Wave)
        {
            Vector2 side = new(-dir.Y, dir.X);
            shot.Position += side * (MathF.Sin(shot.WavePhase + shot.Age * PlaneCombatTuning.WaveTurns * MathF.Tau) * (PlaneCombatTuning.WaveAmplitude + Boosted(Boost.Weave)));
        }
    }

    bool ResolveShotObstacle(PlaneShot shot, Vector2 dir, Vector2 from, Vector2 next)
    {
        // A pot in the way: broken if the bubble is strong enough, else it rocks and the bubble pops or bounces off.
        if (VaseAt(next, shot.Radius) is { } vase)
        {
            BubbleMeetsVase(shot, vase, dir);
            return true;
        }
        // A mirror plate or a lightglass pane (PlaneOpticWalls.cs).
        if (OpticWalls.Count > 0 && OpticCrossed(from, next, out var short_) is { } optic)
        {
            shot.Traveled += Vector2.Distance(shot.Line, short_);
            shot.Line = shot.Position = short_;
            ShotMeetsOptic(shot, dir, optic);
            return true;
        }
        if (!Map.IsOpen(next) || _rocks.Any(r => r.Contains(next)))
        {
            // Her gun's shot meets the biome's rock: a mirror, a thin crystal, or a wall that drinks it (PlaneOptics.cs).
            if (!_rocks.Any(r => r.Contains(next)) && ShotMeetsRock(shot, dir, next)) return true;
            // Her light striking a secret's seal lights its emblem (once a bubble, whatever it carries).
            if (!shot.SealStruck && _rocks.Any(r => r.Contains(next)))
            {
                shot.SealStruck = true;
                StrikeSeal(next, ShotLight(shot));
            }
            // Mirror Scale's bounces are sure; otherwise the bump may pop it, or it bounces off.
            bool bounce = shot.BouncesLeft > 0 || !shot.Fast && _bubbleRng.NextFloat() >= PlaneCombatTuning.BubblePopChance;
            if (!bounce)
            {
                Pop(shot, dir);
                Vector2 wall = Map.Gradient(next);
                wall = wall.LengthSquared() > 1e-6f ? Vector2.Normalize(wall) : dir;
                SplitBubble(shot, SafeNormalize(dir - 2f * Vector2.Dot(dir, wall) * wall));
                return true;
            }
            bool guaranteed = shot.BouncesLeft > 0;
            if (guaranteed) shot.BouncesLeft--;
            // Off the rock face: reflect about the slope's normal (uphill = into the wall).
            Vector2 n = Map.Gradient(next);
            n = n.LengthSquared() > 1e-6f ? Vector2.Normalize(n) : dir;
            if (Vector2.Dot(shot.Velocity, n) > 0f) shot.Velocity -= 2f * Vector2.Dot(shot.Velocity, n) * n;
            else shot.Velocity = -shot.Velocity;
            Bounced(shot, own: guaranteed);
            if (guaranteed && Run.Loadout.Has("cathedral"))
                SplitBubble(shot, SafeNormalize(shot.Velocity), ricochet: true);
            return true;
        }
        return false;
    }

    /// <summary>
    /// A bubble bursts where it is (on a mob, on rock, or where it hovered). toward: from
    /// its centre to where it was struck (the film tears open there first); none, it gives way at a random spot.
    /// </summary>
    void Pop(PlaneShot shot, Vector2? toward = null)
    {
        if (shot.Life < -100f) return;
        if (shot.Grenade is { } grenade)
        {
            if (shot.GrenadeArmed) QueueGrenadeBurst(shot);
            else
            {
                grenade.Parked = true;
                shot.Velocity = Vector2.Zero;
            }
            return;
        }
        shot.Life = -1000f;
        Vector2 at = toward is { } t ? SafeNormalize(t) : Vector2.Zero;
        if (at == Vector2.Zero)
        {
            float a = _bubbleRng.Range(0f, MathF.Tau);
            at = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }
        // (A fast shot's Size: its radius where it struck something, 0 where it only ran out: the view bursts the one, fizzles the other.)
        Events.Add(new PlaneEvent(shot.Fast ? PlaneEventType.FastShotImpact : PlaneEventType.ShotPopped, shot.Position, at,
            shot.Fast && toward is null ? 0f : shot.Radius));
        if (shot.FromPlayer && shot.Cavitation) Cavitate(shot);
        LightReleased(shot);
    }

    /// <summary>
    /// Pistol Shrimp Claw: the bubble collapses with a bang, striking every creature within reach (pufferlings, the
    /// corrupted, Queen Clam while open) and breaking pots. It does not cleanse the ground. Depth Charge makes a full-charge pearl's blast wider and harder.
    /// </summary>
    void Cavitate(PlaneShot shot)
    {
        bool depth = shot.Charged >= 0.99f && Run.Loadout.Has("depth_charge");
        float reach = (PlaneCombatTuning.CavitationRadius + Boosted(Boost.BangReach) + shot.Radius) * (depth ? PlaneCombatTuning.DepthChargeReach : 1f);
        float damage = shot.Damage * (PlaneCombatTuning.CavitationDamage + Boosted(Boost.BangDamage)) * (depth ? PlaneCombatTuning.DepthChargeDamage : 1f);
        var at = shot.Position;
        Events.Add(new PlaneEvent(PlaneEventType.Cavitation, at, Vector2.Zero, reach));
        FlashBlast(at, reach);
        WakeWithin(at, PlaneCombatTuning.BangWakes);
        if (Options.Gun) ShoveWave(at, reach, (depth ? 3f : 1.5f) * (1f + Boosted(Boost.BangShove)));
        BurstOnCorruption(at, reach, damage, cleanse: false);
        foreach (var mob in Mobs)
            if (mob.Alive && Vector2.Distance(mob.Position, at) < reach + mob.Radius)
                DamageMob(mob, damage, mob.Position - at);
        BlastBoss(at, reach, damage);
        BlastVases(at, reach);
    }

    /// <summary>Her bubbles' own rolls (hover times, pops on a bump, where a film gives way), from the level's seed.</summary>
    Rng _bubbleRng = null!;

    /// <summary>Turns a unit direction toward another by at most maxRadians.</summary>
    static Vector2 Turn(Vector2 from, Vector2 to, float maxRadians)
    {
        float a = MathF.Atan2(from.X * to.Y - from.Y * to.X, Vector2.Dot(from, to));
        return Rotate(from, Math.Clamp(a, -maxRadians, maxRadians));
    }
}
