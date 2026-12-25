using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;

namespace InkDeep.Core.Plane;

/// <summary>One tick of player intent on the plane. Move is in map axes (x east, y south), length ≤ 1; Dash is a press edge.</summary>
public struct PlaneInput
{
    public Vector2 Move;
    public bool Dash;
    /// <summary>Unit aim direction on the plane (mouse or arrow keys).</summary>
    public Vector2 Aim;
    /// <summary>Held: shoot along Aim (with Pearl Diver, held charges a pearl and letting go throws it).</summary>
    public bool Fire;
    /// <summary>Held: her beam shines along Aim (docs/LIGHT-AND-GRAPH.md §2.2).</summary>
    public bool Beam;
    /// <summary>Use the collimated line instead of the normal cone when lamp modes are enabled.</summary>
    public bool Lance;
    /// <summary>Pressed: use the active pearl (F; on the open reef, the first slot's).</summary>
    public bool UseActive;
    /// <summary>Held in a light spring: her lumens pour into the bank (PlaneLumenBank.cs).</summary>
    public bool Bank;
    /// <summary>Pressed: use the open reef's second and third slots' pearls (Q, E).</summary>
    /// <summary>Pressed: dive down the shaft (when she is over it and the way is open).</summary>
    public bool Dive;
    /// <summary>Pressed: her glow out, or back on (PlaneWorld.GlowOff).</summary>
    public bool ToggleGlow;
    /// <summary>Pressed: drop a light bomb where she is (PlaneLightBombs.cs).</summary>
    public bool DropBomb;
}

/// <summary>Clementine on the locked depth band: a 2D body (DESIGN-TOPDOWN §2.2).</summary>
public sealed class PlaneBody
{
    public Vector2 Position;
    public Vector2 PrevPosition;
    public Vector2 Velocity;
    /// <summary>What shoved her this step (m/s): her shots' recoil and the knock of hits (PlaneWorld.Push). The camera leans along it.</summary>
    public Vector2 Pushed;
    public Vector2 LastMoveDir = -Vector2.UnitY;
    public Vector2 Aim = -Vector2.UnitY;
    public bool WasMoving;
    public float IdleTime;
    public float JetTimer;
    public float DashTimer;
    public float DashInvulnerableTimer;
    public float DashCooldownTimer;
    /// <summary>Two Strokes: her dashes since she last rested, and how long till she has them all again.</summary>
    public int Strokes;
    public float StrokeRest;
    /// <summary>Cast-Off Light: how long her own lamp is still out.</summary>
    public float LampOut;
    /// <summary>Burst Back: how long its push is still going out from her.</summary>
    public float BurstTime;
    /// <summary>Swimming fast on from a dash while its key stays held (it ends as the key is let go).</summary>
    public float Hp = PlaneCombatTuning.PlayerMaxHp;
    public float ShotTimer;
    /// <summary>The wait set by her last shot (ShotTimer's start): how far she is from her next one (PlaneWorld.ShotLoad).</summary>
    public float ShotWait;
    /// <summary>Sardine Run: how far the stream has spun up, 0 (her normal rate) → 1 (MinigunMax times as fast).</summary>
    public float Spin;
    public float HurtTimer;
    /// <summary>Slowed (Queen Clam's royal pearl) while this counts down.</summary>
    public float SlowTimer;
    /// <summary>Prism Pearl: her light split apart while this counts down (out of PrismTotal; PlanePrism.cs).</summary>
    public float PrismTimer, PrismTotal;
    /// <summary>Bounced off Drippus Prime: tumbling out of her own control while this counts down, flung this way.</summary>
    public float TumbleTimer;
    public Vector2 TumbleDir;
    /// <summary>Pearl Diver: how long fire has been held, charging the next pearl (capped at ChargeSeconds).</summary>
    public float Charge;
    /// <summary>Fire was held last tick (letting go throws a charged pearl).</summary>
    public bool WasFiring;
    /// <summary>Bubble Shield: untouchable inside it while this counts down.</summary>
    public float ShieldTimer;
    /// <summary>Prism Pearl: the share of a shot's damage each of the three does.</summary>
    public float PrismShare = 1f;
    /// <summary>Tide Pulse (PlanePushWave.cs): seconds into its waves (−1: none under way), their whole length and the radius they clear.</summary>
    public float PushTime = -1f, PushLength = 1f, PushRadius;
    /// <summary>Her whirl (PlaneWhirl.cs): its phase, how far up to speed she is (0..1), its way (+1 or −1), where she faces
    /// (rad), how long the pearl still holds her at full speed (s), and whether her own hand keeps it up.</summary>
    public WhirlPhase WhirlPhase;
    public float WhirlUp, WhirlTurn = 1f, WhirlAngle, WhirlLeft;
    public bool WhirlByHand;
    /// <summary>The Lighthouse build: how long her beams still turn by themselves (s), and which way they face now (rad).</summary>
    public float Lighthouse, LighthouseAngle;

    public bool IsDashing => DashTimer > 0f;
}

/// <summary>The slowing ink cloud left by a dash.</summary>
public sealed class PlaneInk
{
    public Vector2 Position;
    public float Radius;
    public float Life;
    public float MaxLife;
}

public enum PlaneEventType { JetStarted, DashStarted, HitWall, Shot, MobHit, MobDefeated, MobNoticed, PlayerHit, PlayerDefeated, DoubleFlashed, BurstBack, DayBroke, Sounded, Dived, VaultBurst, TideRose, TideDissolved, ShrineGiven, ShrineDenied, TreasureFound, PearlFaded, DebrisWarned, DebrisLanded, DartArmed, DartFired, CurtainParted, CurtainClosed, PufferSwells, NeedlesFired, PearlCollected, ShellCollected, Purchased, CannotAfford, ShotPopped,
    ChargeFull, LightBurst, ShieldBlocked, ActiveUsed, ActiveNotReady, ActiveDenied,
    GeyserFizz, GeyserSpray, GeyserEnded, VaseHit, VaseBroken,
    BlightrootDrank, BlightrootInflate, GuardiansWoke, BlightrootPulse, BlightrootBurst, MurklingBud, MurklingEmerged, MurklingBurst, MurklingThrow, MurklingWindup, MurklingDash, ThumpWindup, ThumpLeap, ThumpLand, ThumpRoll, ThumpBurst, Warded, WardenFreed, LashWindup, LashOut, LashCatch, LashSwallow, LashBite, LashStun, LashFreed, SealLit, SealOpened, SealClosed, FishStruck, FishTurned, FishFreed,
    MurklingCling, BlightrootSwing, BlightrootSlam, CrackOpened, CrustBroken, PlayerDrained, SpringEntered, SpringCleansed, SpringSpent, BlotterBorn, BlotterBurst, DenCleared, ShotOut, BombThrown, BombSplash, MurkShotLanded, BossLeap, PearlTouched, PearlShattered,
    Cavitation, Necklace, SchoolPoints, GrenadeBurst, HeavyImpact,
    BattleBegan, BossLanded, BossVolley, BossTelegraph, BossPulse, BossSacBurst, BossExposed, BossMutates, BossClosed, BossHit, BossStagger, BossSnapWarning, BossSnap, BossDefeated, BossFreed, BossReach, BossBloom,
    /// <summary>Her colours (PlaneColour.cs): a frost-stilled creature shattered by ember, a creature freed in sunfire bursting (Size: the reach).</summary>
   
    /// <summary>
    /// The adventure: an ink dot cleared by her light or eaten by a fish; a leak's staple in or snapped out (at it; Size:
    /// the staples in now) or the leak sealed (Size: leaks still open); a shot meeting a leak's arm (Direction: the shot's
    /// way; Size: 1 where the arm was free to bend, 0 stapled); a murkling prime freed (Size: the school it let out); the
    /// way down opened; an anemone turned (Size: its scale).
    /// </summary>
    DotCleared, DotEaten, DotGathered, LeakTied, LeakUntied, LeakSealed, LeakDrunk, LeakArmStruck, PrimeFreed, MainCurrentWoke, DealRefused, DealStruck, ClawCut, ExitOpened, AnemoneTurned,
    /// <summary>The adventure's Inkwarden: struck, it rouses (rolls its spikes out); it fires a spike (Direction: its way).</summary>
    WardenRoused, WardenSpike,
    /// <summary>Drippus Prime: a murkling born out of it (Direction: its way out); its near side dimpling to bounce her (Direction: toward her); the bounce (at its skin; Direction: the way she is flung).</summary>
    BossBrood, BossBounceWarn, BossBounce,
    /// <summary>Prism Pearl: her light splits into its three colours; they flow back together.</summary>
    PrismSplit, PrismJoined,
    /// <summary>A Hearthguard: it shimmies (Size: how long); its sting draws up at her (Direction: its aim; Size: the wind-up), stabs, and strikes her (at the tip).</summary>
    FlounderShimmy, FlounderWindup, FlounderStrike, FlounderBite,
    /// <summary>The adventure: an ink dot cut off from every open leak long enough decays and pops on its own.</summary>
    DotDecayed,
    /// <summary>Tide Pulse: one of its waves leaves her (Size: which, 0–2).</summary>
    PushWave,
    /// <summary>She whirls at full speed (Size: 1 by her own hand, 0 by the pearl).</summary>
    Whirled,
    /// <summary>Her light on rock (LIGHT-WORLD.md §5): a shot bounced off a mirror wall (at the wall; Direction: its way on), or came out of a thin wall bent (at its far side; Direction: its way; Size: the wall's depth).</summary>
    ShotBounced, ShotRefracted,
    /// <summary>A lightglass pane shatters, rung by its own colour long enough (at its centre; Direction: its long way; Size: its half length).</summary>
    GlassShattered,
    /// <summary>A stone stands (sun-stone lit, shadow-stone in the dark) or fades (Size: its kind), at its middle.</summary>
    StoneStood, StoneFaded,
    /// <summary>Local water: a silt cloud kicked up (at it; Size: its radius); a plankton bloom lit (at it).</summary>
    SiltRaised, BloomLit,
    /// <summary>The reef's animals (PlaneFauna.cs): a mantis shrimp strikes (from it; Direction: toward what it struck; Size: its reach); a firefly squid starts leading her (Direction: its way; Size: seconds).</summary>
    MantisStruck, SquidLeads,
    /// <summary>Light specks: she gathers one (Size: its worth); a murkling drinks of one (Size: how much); specks thrown out where something was freed (Size: their worth).</summary>
    SpeckGathered, SpeckEaten, SpecksDropped,
    /// <summary>The flora (PlaneFlora.cs): a plant gives what it held (Size: its kind); a plant wakes (a sponge fills: Size its kind); a light room opens (Size: its plants).</summary>
    FloraGave, FloraWoke, LightRoomOpened,
    /// <summary>Her light on the boss's sealed wall while leaks stand open: it takes none (at the carving; Size: the leaks left).</summary>
    SealRefused,
    /// <summary>A corrupted creature comes into her light and is dazzled (Direction: from her to it; Size: its radius).</summary>
    Dazzled,
    /// <summary>A patch of a cave's wall ash cleared (at the wall; Direction: the way the wall faces; Size: its height over her plane).</summary>
    AshCleared,
    /// <summary>She takes a freed murkling's core (Size: the HP it gave her).</summary>
    CoreTaken,
    /// <summary>Her beam lights one of Ottilie's lamp-shells (at it).</summary>
    LampLit,
    /// <summary>She puts her glow out (Size 0) or lights it again (Size 1).</summary>
    GlowToggled,
    /// <summary>Her beam lights a dark charge stone (at its face, Direction the way out of the wall).</summary>
    ChargeStoneLit,
    /// <summary>She swam over a light spring for the first time: it lights up (LightSpring.Found).</summary>
    SpringFound,
    /// <summary>A shut clam opened by light; a school lit long enough to show her a place (Size: its index).</summary>
    ClamOpened, PlaceRevealed, FastShotImpact, MurklingVanished, MurklingReappeared, HollowMoonWave,
    BiomeLandmarkOpened, SporeBloomReleased,
    /// <summary>Her light's steady burn on a creature or a boss this step, not a hit (Size: what it took off; Visible: whether
    /// the creature can be seen). Only the floating numbers read it (DamageNumbers gathers it into one number).</summary>
    LightBurned,
    /// <summary>Her light reached a new tier this dive (PlaneLightTiers.cs; Size: the tier, at where she gathered it).</summary>
    LightTierReached,
    /// <summary>Her light bombs (PlaneLightBombs.cs): bought at a shop (at the stand; Size: how many), they fly to her counter.</summary>
    LightBombsTaken,
    /// <summary>A dormant light bomb touched by light: its fuse starts (PlaneLightBombs.cs, 0.265.0).</summary>
    LightBombWoke,
    /// <summary>A crystal shatters (PlaneChargeStones.cs, 0.255.0; Direction: the way its shards fly; Size: its colour).</summary>
    ChargeStoneShattered, LumensBanked,
    /// <summary>A dormant Murkling wakes (lit long enough, or struck): it hunts her from now on (0.267.0).</summary>
    MurklingWoke }

/// <summary>What hurt Clementine (the killing blow names what ended a run; saved by number, so Gloomvine stays though nothing deals it now).</summary>
public enum DamageSource { None, PufferNeedle, PufferSpines, BossPearl, RoyalPearl, BossSnap, BossContact, Murkling, MurkShot, Gloomvine, Blightroot, Blotter, Thumpsquirt, Lashjaw, Curse, Hearthguard, Leak, LeakWater, Debris, Dart, Mantis, BossTentacle, HollowMoon, LightBomb }

/// <summary>
/// Direction: for ShotPopped, the unit direction from the bubble's centre to where its film gave way. Size: a popped
/// bubble's radius; an ink blast's radius (InkBlast); the bubbles in a volley (Shot); the damage dealt
/// or taken (MobHit, MobDefeated, BossHit, PlayerHit); HP healed (ActiveUsed by Whale Song); 0 otherwise. Source: what
/// hurt her (PlayerHit, PlayerDefeated).
/// </summary>
/// <param name="Health">A creature defeated (MobDefeated): its full health (its corruption meter's Max); 0 otherwise.</param>
/// <summary>(Worth: a freed creature's specks × this, its threat band's reward, PlaneMurkThreat.cs.)</summary>
public readonly record struct PlaneEvent(PlaneEventType Type, Vector2 Position, Vector2 Direction, float Size = 0f, DamageSource Source = DamageSource.None, float Health = 0f, bool Visible = true, float Worth = 1f, bool ReleasedCore = false, LightHue Hue = LightHue.None);

/// <summary>
/// The plane-locked simulation (DESIGN-TOPDOWN §0, §11): fixed 60 Hz, deterministic, engine-free. Positions are 2D map
/// coordinates on the fixed swim band; there is no vertical movement, buoyancy, sinking or surface. Collision is a
/// circle against the level's heightfield: terrain above the swim band blocks, and the body slides along the slope.
/// Movement, combat (her bubbles and pearls, the pufferlings, Queen Clam) and the way down (PlaneCombat.cs); the rest of
/// the creatures and items are ported onto it next (DESIGN-TOPDOWN §11.1).
/// </summary>
public sealed partial class PlaneWorld
{
    public const int TickRate = 60;
    public const float Dt = 1f / TickRate;

    /// <param name="run">What she carries in from the last room (HP, pearls); a fresh run when null.</param>
    /// <param name="options">What the world runs with (the game's <see cref="PlaneOptions.Default"/> when null).</param>
    public PlaneWorld(LevelMap map, Tuning tuning, PlaneRun? run = null, PlaneOptions? options = null)
    {
        Map = map;
        // A haven (Lantern Bay) runs without the corruption and the adventure: clean water, healthy fish, its shop.
        Options = options ?? PlaneOptions.Default;
        Tuning = tuning;
        Run = run ?? new PlaneRun(null, tuning);
        // In a leak cave she comes in by its way out, from the dark at its back.
        Player.Position = Player.PrevPosition = map.Way?.Inside ?? map.Start.Position;
        Player.Hp = Run.Hp;
        PlaceSecretChamber();
        _rocks = new List<WeakRock>(map.WeakRocks);
        _bubbleRng = new Rng(map.Seed ^ 0xB0BB1EUL ^ ((ulong)map.Level << 24) ^ ((ulong)map.Depth << 32) ^ ((ulong)map.Attempt << 48));
        _drops = new Rng(map.Seed ^ 0x5E115UL ^ ((ulong)map.Level << 24) ^ ((ulong)map.Depth << 32) ^ ((ulong)map.Attempt << 48));
        Director = new ReefDirector(map, Options.Geysers && !map.Barren);
        if (map.Barren)
        {
            Visited = new bool[map.Pois.Count];
            Revealed = new bool[map.Pois.Count];
            if (map.FinalArena)
            {
                PlaceCorruption(empty: true);
                SpawnBoss(InkDeep.Core.Bosses.HollowMoonBoss.Spec(map.Seed, map.Menace, Radius));
            }
            return;
        }
        if (Options.OpenSea)
        {
            // (Its places come with their chunks: AddSeaPlace.)
            PlaceVisits();
            Revealed = new bool[Map.Pois.Count];
            PlaceShells();
            // Its corruption: murklings out of the dark round her, as on any crossover level (no leaks, no ink).
            PlaceCorruption();
            PlaceAdventure();
            // Its loose lumens: a fixed set, planned once as she lands, coming in with the window (PlaneLevelLumens.cs).
            if (Options.Specks)
            {
                PlanLevelLumens();
                SpawnPlannedLumens();
            }
            // Its dormant bombs, waiting for light (PlaneLightBombs.cs).
            PlaceDormantBombs();
            PlaceSpores();
            PlacePosts();
            return;
        }
        if (Options.Pufferlings) PlaceMobs();
        PlaceFish();
        PlaceReefFish();
        PlacePearls();
        PlaceRelics();
        PlaceHazards();
        PlaceStartCave();
        bool adventure = Options.Adventure;
        PlaceVisits();
        PlaceShop();
        PlaceCrab();
        PlaceShells();
        PlaceBoss();
        // (No amphorae in the game since 0.288.0, the Sunken Ruins' own pots too: only Options.Vases places them.)
        if (Options.Vases) PlaceVases();
        // A tidy level's few light features and its quiet water (PlaneTidy.cs).
        ChooseFeatures();
        // Mirror plates and lightglass (PlaneOpticWalls.cs).
        if (Options.Optics && Map.Templated) PlaceOpticWalls();
        // Light specks through its water (PlaneSpecks.cs).
        if (Options.Specks) PlaceSpecks();
        PlaceSprings();
        // Plants that answer light and the light rooms (PlaneFlora.cs).
        if (Options.Flora && Map.Templated) PlaceFlora();
        // Local water (PlaneWaterPockets.cs).
        if (Options.Pockets && Map.Templated) PlacePockets();
        // The reef's animals that answer light (PlaneFauna.cs).
        if (Options.Fauna && Map.Templated) PlaceFauna();
        PlaceChargeStones();
        PlaceSeals();
        // (After the seals' rocks and the quiet water: bubbles keep to open water.)
        if (Map.Templated) PlaceVaults();
        if (Options.Corruption || adventure) PlaceCorruption();
        if (adventure) PlaceAdventure();
        // The reef's zones: its murkling packs.
    }

    public LevelMap Map { get; }

    public Tuning Tuning { get; set; }
    public long Tick { get; private set; }
    /// <summary>Time on this level (s), from when it was entered.</summary>
    public float Time => Tick * Dt;

    /// <summary>Verification: the level's clock moved on to so many seconds (the boss level's current), as if she had waited.</summary>
    public void DebugClockTo(float seconds) => Tick = Math.Max(Tick, (long)(seconds / Dt));
    /// <summary>The reef director: world events on their own timers (§4.7), whether she is near or not.</summary>
    public ReefDirector Director { get; }
    public PlaneBody Player { get; } = new();
    public List<PlaneInk> Clouds { get; } = new();
    public List<PlaneEvent> Events { get; } = new();

    readonly List<WeakRock> _rocks;

    /// <summary>Secret rooms' seals still standing (her light on the emblem crumbles one: PlaneSeals.cs).</summary>
    public IReadOnlyList<WeakRock> WeakRocks => _rocks;

    public float Radius => Tuning.PlayerRadius * BodyScale;
    /// <summary>Her cruising speed: the tuning's, times her speed stat.</summary>
    public float CruiseSpeed => Tuning.PlaneCruiseSpeed * Run.Loadout.Stats.Speed * Run.Body.Swim;

    /// <summary>Shoves her (her recoil, a hit's knock), noted in Player.Pushed for the camera.</summary>
    void Push(Vector2 by)
    {
        Player.Velocity += by;
        Player.Pushed += by;
    }

    public void Step(in PlaneInput given)
    {
        Events.Clear();
        MurklingDefeats.Clear();
        Player.Pushed = Vector2.Zero;
        if (Defeated || RunWon) return;
        Run.Light.Started ??= Player.Hp;
        StepFlashes();
        PlaceStartingMurklings();
        Tick++;
        StepKicks();
        // Her light's physics in this water first (PlaneOptics.cs, LIGHT-WORLD.md): her shots and her beam both take it.
        StepOptics();
        var p = Player;
        var t = Tuning;
        p.PrevPosition = p.Position;
        // (Whirling, she aims wherever her turning has her: PlaneWhirl.cs.)
        var input = given;
        input.Aim = StepWhirl(given.Aim);
        if (input.Aim.LengthSquared() > 1e-6f) p.Aim = Vector2.Normalize(input.Aim);

        Vector2 wish = input.Move;
        float wishLen = wish.Length();
        if (wishLen > 1f)
        {
            wish /= wishLen;
            wishLen = 1f;
        }
        // Tumbling (bounced off Drippus Prime), she has no say in her way for a moment, and no dash.
        bool tumbling = p.TumbleTimer > 0f;
        p.TumbleTimer -= Dt;
        if (tumbling)
        {
            wish = Vector2.Zero;
            wishLen = 0f;
        }
        bool hasInput = wishLen > 0.01f;
        Vector2 wishDir = hasInput ? wish / wishLen : Vector2.Zero;
        // (A kelp bed's tangle slows her: PlaneHazards.cs.)
        float cruise = CruiseSpeed * (p.SlowTimer > 0f ? PlaneBossTuning.SlowFactor : 1f) * (Tangled ? HazardTuning.Tangle : 1f);
        p.SlowTimer -= Dt;

        p.DashCooldownTimer -= Dt;
        if ((p.StrokeRest -= Dt) <= 0f) p.Strokes = 0;
        p.DashInvulnerableTimer -= Dt;

        // Ink dash (DESIGN-2D §30): a burst that coasts, untouchable for a moment, leaving a slowing cloud.
        if (input.Dash && !tumbling && p.DashCooldownTimer <= 0f)
        {
            Vector2 dir = hasInput ? wishDir : p.Aim;
            var body = Run.Body;
            p.DashTimer = t.DashCoast * body.DashLength;
            p.DashInvulnerableTimer = t.DashInvulnerable + MathF.Max(0f, p.DashTimer - t.DashCoast);
            p.StrokeRest = t.DashCooldown * Run.Loadout.Stats[InkDeep.Core.Items.Stat.DashCooldown] * body.DashWait;
            // (With Two Strokes the next can follow as soon as this one ends.)
            p.DashCooldownTimer = ++p.Strokes < body.Strokes ? p.DashTimer : p.StrokeRest;
            if (p.Strokes >= body.Strokes) p.Strokes = 0;
            // (What slows her swimming does not slow a dash: BodySheet gives its length.)
            p.Velocity = dir * (cruise / body.Swim) * t.DashMultiplier;
            Spend(body.DashCost, LightUse.Pearl);
            if (body.Double > 0f) LeaveDouble();
            p.JetTimer = 0f;
            Clouds.Add(new PlaneInk { Position = p.Position, Radius = t.InkCloudRadius, Life = t.InkCloudLife, MaxLife = t.InkCloudLife });
            Events.Add(new PlaneEvent(PlaneEventType.DashStarted, p.Position, dir));
            DashFreed();
        }

        bool dashing = p.DashTimer > 0f;
        if (dashing)
        {
            p.DashTimer -= Dt;
            if (hasInput)
            {
                p.WasMoving = true;
                p.IdleTime = 0f;
                p.LastMoveDir = wishDir;
            }
        }
        else if (hasInput)
        {
            // Jet start (DESIGN-2D §20): the first stroke from rest, and sharp turns, burst ahead.
            bool fromRest = !p.WasMoving && p.Velocity.Length() < t.JetRestFraction * cruise;
            bool sharpTurn = p.WasMoving && Angle(wishDir, p.LastMoveDir) > t.JetTurnAngle * MathUtil.Deg2Rad;
            if ((fromRest || sharpTurn) && t.JetDuration > 0f)
            {
                p.JetTimer = t.JetDuration;
                Events.Add(new PlaneEvent(PlaneEventType.JetStarted, p.Position, wishDir));
            }
            float boost = 1f;
            if (p.JetTimer > 0f)
            {
                float k = MathUtil.Clamp01(p.JetTimer / t.JetDuration);
                boost = 1f + (t.JetMultiplier - 1f) * k * k * (3f - 2f * k);
            }
            float maxSpeed = cruise * boost;
            float rate = cruise / t.AccelTime * boost;
            if (p.Velocity.Length() > maxSpeed + 0.01f) rate = MathF.Max(rate, t.OverspeedDecel);
            p.Velocity = MoveToward(p.Velocity, wish * maxSpeed, rate * Dt);
            p.IdleTime = 0f;
            p.WasMoving = true;
            p.LastMoveDir = wishDir;
        }
        else
        {
            // Idle drift: she glides to a stop (the visual bob is presentation only; there is no sinking).
            p.IdleTime += Dt;
            p.WasMoving = false;
            p.JetTimer = 0f;
            float rate = cruise / t.StopTime;
            if (p.Velocity.Length() > cruise + 0.01f) rate = MathF.Max(rate, t.OverspeedDecel);
            p.Velocity = MoveToward(p.Velocity, Vector2.Zero, rate * Dt);
        }
        p.JetTimer -= Dt;

        if (!MoveSecretDash(dashing)) Move(ref p.Position, ref p.Velocity, Radius, her: true);
        // The boss level's rising current (PlaneTide.cs).
        StepTide();

        StepReef();
        StepSecretChamber();
        StepVases();
        StepVaults(dashing);
        StepRelics();
        StepHazards();
        StepSeals();

        foreach (var c in Clouds) c.Life -= Dt;
        Clouds.RemoveAll(c => c.Life <= 0f);

        StepDouble();
        StepBoss();
        SyncMurklingThreats();
        StepCombat(input);
        StepLightBombs(input.DropBomb);
        if (input.ToggleGlow && !Options.BeamOnly && !Options.SwitchableLight && !Defeated)
        {
            GlowOff = !GlowOff;
            Events.Add(new PlaneEvent(PlaneEventType.GlowToggled, Player.Position, Vector2.Zero, GlowOff ? 0f : 1f));
        }
        StepOpticWalls();
        SyncLights(input);
        StepHerLight();
        StepBiomeLandmarks();
        StepSpores();
        // Murkling corruption recovers in the dark while their shells stay full-sized.
        StepMurkSizes();
        StepElites();
        StepChargeStones();
        // Her lumens: her light's drink, and the light sources charging her (PlaneLumens.cs).
        StepLumens();
        SyncMurklingThreats();
        StepCorruption();
        RememberHollowMoonAttacks();
        if (Options.Adventure && !Map.Barren) StepAdventure();
        StepKnocks();
        StepSprings();
        StepBank(input);
        StepFish();
        StepReefFish();
        StepVisits();
        StepEconomy();
        StepPushWave();
        StepWhirlPush();
        // Light specks: gathered, drawn to her, dropped where her light freed something (PlaneSpecks.cs).
        if (!Map.Barren || Boss?.HollowMoon is not null) StepSpecks();
        // The plants answer the light on them (PlaneFlora.cs).
        StepFlora();
        // Shut clams opened by any light on them (PlaneClams.cs).
        StepClams();
        // Local water: silt settling, blooms lit, vents' shimmer (PlaneWaterPockets.cs).
        if (Options.Pockets) StepPockets();
        // The animals answer the light on them; the murklings' traits (PlaneFauna.cs, PlaneInkTraits.cs).
        StepFauna();
        StepTraits();
        FinishFastShots();
        StepLocalWater();
        StepBodies();
        // What she found for the Sea-pedia this step (PlaneCodex.cs).
        StepCodex();
        // Newly formed Murklings join the others after the simulation has stepped their parents.
        Murklings.AddRange(_madeLater);
        _madeLater.Clear();
        SyncMurklingThreats();
        if (Options.LumenGrowth) Run.Hp = p.Hp;
    }

    readonly List<ReefEvent> _started = new(), _ended = new();

    /// <summary>
    /// The reef director's turn: events whose time has come start (and finished ones end), and while a geyser sprays its
    /// push carries everything not fixed to the reef — Clementine, mobs and fish, every shot, shells, hearts and loose
    /// pearls, ink clouds — sliding along rock as they swim. Shop stands and Queen Clam hold fast.
    /// </summary>
    void StepReef()
    {
        StepCurrents();
        _started.Clear();
        _ended.Clear();
        Director.Step(Time, _started, _ended);
        foreach (var e in _started) Events.Add(new PlaneEvent(PlaneEventType.GeyserFizz, Director.Geysers[e.Geyser], Vector2.Zero, e.Duration));
        foreach (var e in _ended) Events.Add(new PlaneEvent(PlaneEventType.GeyserEnded, Director.Geysers[e.Geyser], Vector2.Zero));
        // A geyser's fizz turns into its spray.
        foreach (var e in Director.Active)
            if (Time - Dt < e.Start + GeyserTuning.Warn && Time >= e.Start + GeyserTuning.Warn)
                Events.Add(new PlaneEvent(PlaneEventType.GeyserSpray, Director.Geysers[e.Geyser], Vector2.Zero, e.Duration - GeyserTuning.Warn));
        if (Director.Active.Count == 0) return;

        var p = Player;
        Vector2 flow = Director.FlowAt(p.Position, Time);
        if (flow != Vector2.Zero) Move(ref p.Position, ref flow, Radius, report: false, her: true);
        foreach (var mob in Mobs)
        {
            if (!mob.Alive) continue;
            flow = Director.FlowAt(mob.Position, Time);
            if (flow != Vector2.Zero) Move(ref mob.Position, ref flow, PufferlingTuning.CalmRadius, report: false);
        }
        foreach (var fish in Fish)
        {
            flow = Director.FlowAt(fish.Position, Time);
            if (flow != Vector2.Zero) Move(ref fish.Position, ref flow, PufferlingTuning.CalmRadius, report: false);
        }
        // The reef fish ride it too (a school's centre with them, so it keeps its shape); light, they only drift.
        foreach (var fish in ReefFish) Carry(ref fish.Position);
        foreach (var school in Schools) Carry(ref school.Position);
        // Light things drift where there is water to drift into.
        foreach (var shot in Shots)
        {
            if (shot.Fast) continue;
            Vector2 d = Director.FlowAt(shot.Position, Time) * Dt;
            if (d == Vector2.Zero || !Map.IsOpen(shot.Position + d)) continue;
            shot.Position += d;
            shot.Line += d;
        }
        foreach (var shell in Shells) Carry(ref shell.Position);
        foreach (var pearl in Pearls)
            if (!pearl.Taken) Carry(ref pearl.Position);
        foreach (var cloud in Clouds) Carry(ref cloud.Position);
    }

    void Carry(ref Vector2 at)
    {
        Vector2 d = Director.FlowAt(at, Time) * Dt;
        if (d != Vector2.Zero && Map.IsOpen(at + d)) at += d;
    }

    /// <summary>True when a circle of the given radius at p sits wholly in open water.</summary>
    public bool Clear(Vector2 p, float radius)
    {
        if (!Map.IsOpen(p)) return false;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8f;
            if (!Map.IsOpen(p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius)) return false;
        }
        return Unblocked(p, radius);
    }

    /// <summary>True when nothing standing in the water (weak rock, a shut mouth, an optic wall, a vase) is in a circle's way.</summary>
    bool Unblocked(Vector2 p, float radius)
    {
        foreach (var rock in _rocks)
            if (rock.Contains(p, radius)) return false;
        if (ShutMouths.Count > 0 && Plug(p, radius) is not null) return false;
        if (OpticWalls.Count > 0 && OpticAt(p, radius, bodies: true) is not null) return false;
        return VaseAt(p, radius) is null;
    }

    /// <summary>
    /// (0.408.0) Whether she fits here: her whole bell as drawn clear of the rock. Only between rock on two sides, nearer
    /// than her bell is wide, does she squeeze (Squeezed): there her body's plain radius is enough, however large she
    /// has grown, so she is never shut in.
    /// </summary>
    public bool HerFits(Vector2 p) =>
        Unblocked(p, Radius) && (RockRound(p, Bell) == 0 || Squeezed(p) && Map.IsOpen(p) && RockRound(p, Tuning.PlayerRadius) == 0);

    /// <summary>
    /// Whether she is in a gap no wider than her bell: rock on two sides of her, open water between them both ways round,
    /// neither way much over half of it (at a tunnel's mouth the water behind her is). (Looked for as far as the gap's other side can be with her pressed to one.)
    /// </summary>
    public bool Squeezed(Vector2 p)
    {
        int rock = RockRound(p, 2f * Bell - Tuning.PlayerRadius), stretches = 0, open = 0, widest = 0;
        // (Twice round, so a stretch across the start is whole.)
        for (int i = 1; i < 2 * RimWays; i++)
        {
            bool here = (rock >> i % RimWays & 1) != 0;
            open = here ? 0 : open + 1;
            widest = Math.Max(widest, open);
            if (i >= RimWays && here && (rock >> (i - 1) % RimWays & 1) == 0) stretches++;
        }
        return stretches > 1 && widest <= RimWays * 5 / 8;
    }

    const int RimWays = 16;

    /// <summary>The ways (a bit each) in which a circle's rim lies in the rock.</summary>
    int RockRound(Vector2 p, float radius)
    {
        int rock = 0;
        for (int i = 0; i < RimWays; i++)
        {
            float a = i * MathF.Tau / RimWays;
            if (!Map.IsOpen(p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius)) rock |= 1 << i;
        }
        return rock;
    }

    /// <summary>Uphill direction at p: the terrain gradient, or away from weak rock.</summary>
    Vector2 WallNormal(Vector2 p, float radius, float rim = 0f)
    {
        if (rim <= 0f) rim = radius;
        foreach (var rock in _rocks)
            if (rock.Contains(p, radius))
                return rock.Inward(p);
        if (VaseAt(p, radius) is { } vase) return SafeNormalize(vase.Position - p);
        if (ShutMouths.Count > 0 && Plug(p, radius) is { } plug) return plug;
        // The wall lies where the rim of the circle meets high ground (a trench's downhill slope beside it must not count).
        Vector2 blocked = Vector2.Zero;
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.Tau / 16f;
            Vector2 d = new(MathF.Cos(a), MathF.Sin(a));
            if (!Map.IsOpen(p + d * rim)) blocked += d;
        }
        return blocked.LengthSquared() > 1e-6f ? SafeNormalize(blocked) : SafeNormalize(Map.Gradient(p));
    }

    /// <summary>Moves a circle along its velocity, blocking against high terrain and sliding along the slope.</summary>
    public void Move(ref Vector2 position, ref Vector2 velocity, float radius, bool report = true, bool her = false)
    {
        // (her: her own way through the water, held off the rock by her bell.)
        bool Fits(Vector2 q) => her ? HerFits(q) : Clear(q, radius);
        Vector2 Into(Vector2 q) => !her ? WallNormal(q, radius)
            : WallNormal(q, radius, RockRound(q, Tuning.PlayerRadius) != 0 ? Tuning.PlayerRadius : Bell);
        // Pushed out of a wall (a crater or a spawn) first.
        for (int i = 0; i < 20 && !Fits(position); i++) position -= Into(position) * 0.05f;

        Vector2 delta = velocity * Dt;
        int steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() / (radius * 0.5f)));
        Vector2 step = delta / steps;
        bool hit = false;
        for (int s = 0; s < steps; s++)
        {
            Vector2 next = position + step;
            if (Fits(next))
            {
                position = next;
                continue;
            }
            hit = true;
            Vector2 n = Into(next);
            float into = Vector2.Dot(step, n);
            if (into > 0f) step -= n * into;
            float vInto = Vector2.Dot(velocity, n);
            if (vInto > 0f) velocity -= n * vInto;
            next = position + step;
            if (Fits(next))
            {
                position = next;
                continue;
            }
            // In a bend the averaged wall normal can come out square to the push, leaving nothing to slide along: try
            // the step's two axis parts and its slide along the wall, and take what goes furthest her way.
            Vector2 wish = delta / steps;
            Vector2 tangent = new(-n.Y, n.X);
            Vector2 best = Vector2.Zero;
            float bestGain = 1e-5f;
            // (And, on a bump of rock that juts into the way along a wall, that slide eased off the wall, round it.)
            foreach (var t in new[] { new Vector2(wish.X, 0f), new Vector2(0f, wish.Y), tangent * Vector2.Dot(wish, tangent), tangent * Vector2.Dot(wish, tangent) - n * wish.Length() })
            {
                float gain = Vector2.Dot(t, wish);
                if (gain <= bestGain || !Fits(position + t)) continue;
                best = t;
                bestGain = gain;
            }
            if (best != Vector2.Zero)
            {
                position += best;
                step = best;
                // Keep only the velocity along the way she could go.
                Vector2 dir = Vector2.Normalize(best);
                velocity = dir * MathF.Max(Vector2.Dot(velocity, dir), 0f);
            }
            else
            {
                velocity = Vector2.Zero;
                break;
            }
        }
        if (hit && report) Events.Add(new PlaneEvent(PlaneEventType.HitWall, position, velocity));
    }

    static Vector2 MoveToward(Vector2 from, Vector2 to, float maxDelta)
    {
        Vector2 d = to - from;
        float len = d.Length();
        return len <= maxDelta || len < 1e-6f ? to : from + d / len * maxDelta;
    }

    static float Angle(Vector2 a, Vector2 b) => MathF.Acos(Math.Clamp(Vector2.Dot(SafeNormalize(a), SafeNormalize(b)), -1f, 1f));

    static Vector2 SafeNormalize(Vector2 v)
    {
        float l = v.Length();
        return l > 1e-6f ? v / l : Vector2.Zero;
    }

    /// <summary>Hash of the body state, for determinism tests.</summary>
    public ulong StateHash()
    {
        ulong h = 0xcbf29ce484222325UL;
        void Mix(float f)
        {
            h ^= (uint)BitConverter.SingleToInt32Bits(f);
            h *= 0x100000001b3UL;
        }
        Mix(Player.Position.X);
        Mix(Player.Position.Y);
        Mix(Player.Velocity.X);
        Mix(Player.Velocity.Y);
        Mix(Player.Hp);
        foreach (var m in Mobs)
        {
            Mix(m.Position.X);
            Mix(m.Position.Y);
            Mix(m.Heading);
            Mix(m.Inflate);
            Mix(m.Hp);
        }
        foreach (var f in Fish)
        {
            Mix(f.Position.X);
            Mix(f.Position.Y);
            Mix(f.Heading);
        }
        foreach (var s in Shots)
        {
            Mix(s.Position.X);
            Mix(s.Position.Y);
        }
        return h;
    }
}
