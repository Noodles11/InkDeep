using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InkDeep.Game.Controls;
using InkDeep.Core;
using InkDeep.Core.Bosses;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using InkDeep.Core.Saves;
using InkDeep.Game.Fx;
using InkDeep.Game.Settings;
using InkDeep.Game.Title;

namespace InkDeep.Game.TopDown;

/// <summary>
/// The top-down game (DESIGN-TOPDOWN), current pass: generate a level from a seed, show it, and swim it; over the level's
/// shaft, Shift dives down into the next one, which has been readied underneath meanwhile (§4.6). Opened from the title
/// screen (RunLaunch); run directly with verification flags, it starts a run on its own and saves nothing.
/// WASD swims (north is up), Space dashes, Shift dives (InputSetup), the mouse aims, F1 opens the debug menu (any
/// level, any pearls), F3 toggles the debug map, R regenerates from the seed field.
/// Verification flags: --seed=, --cycle=, --depth=, --level=, --at=start|brood|arch|arch-near|cave|exit|hole|kelp|shop|shop-out|cache|cache-near|secret|secret-in|clam|clam-pearl|mob|boss|spring|spring-out|spring-in,
/// --autopilot, --dive (dives whenever it can), --dbg-pad (on the controller from the start), --calm (no creatures), --fire, --pearls=, --light-tier=N, --hp=, --luck=, --boss-hp=, --paused, --map, --f3, --no-focus, --dbg-nofog (no floor fog),
/// --at=optic (facing the first mirror plate or lightglass pane), --at=room (beside the first light room), --dbg-f1 (the F1 menu open), --dbg-light=r,g,b,power,coherence,width,pulse (her light set by hand), --capture=dir --frames=a,b, --dbg-say=text (a message banner, a second in), --dbg-loose=id (that pearl loose near her), --dbg-clam=id (a shut clam keeping that pearl 8 m off her), --at=reef-clam (6 m west of a reef level's own clam), --at=dormant-bomb (4 m south of a dormant light bomb), --at=trio|charge (a charge stones' trio's
/// nook, before a charge stone), --dbg-shadow (her beam held
/// along the most open way, two murklings held still in it), --dbg-sense (the same with her beam dark and the murklings
/// held past her glow: unseen, sensed),
/// --dbg-charge (every charge stone charged), --at=gate (swims into the boss arena through its
/// opened way in), --dbg-free=seconds (the boss freed that long after it lands), --dbg-steer=x,y (she swims that way;
/// --dbg-steer-fight: once the boss fights), --dbg-freed=tull,… (the bay's folk freed, at home), --look=N (an art direction under study for the reef, docs/ART-LOOKS.md).
/// </summary>
public partial class TopDownMain : Node3D
{
    /// <summary>Every game starts on a random seed (--seed= pins one, for verification).</summary>
    SeedCode _seed = SeedCode.NewRandom();
    /// <summary>The reef she is on: its holes lead down to the reefs below it (Run.DiveGraph).</summary>
    LevelId _id = LevelId.FirstRun;
    CombatView _combat = null!;
    /// <summary>Defeated creatures' shells breaking apart (0.269.0).</summary>
    ShatterView _shatter = null!;
    BeamView _beam = null!;
    CoreView _cores = null!;
    LampView _lamps = null!;
    /// <summary>How lit her bell stays with her glow out (a faint shape for the player, no light for the reef).</summary>
    const float GlowOffLit = 0.12f;
    bool _dbgGlowOff, _dbgBlast;
    float _dbgBlastClock = 1f;
    /// <summary>Verification (--shoot): the auto-fire throws her bubble shots, not her beam.</summary>
    bool _dbgShoot;
    bool _dbgSecret;
    /// <summary>Verification (--dbg-sweep): the auto-fire's aim turns round her (her shots' light round her).</summary>
    bool _dbgSweep;
    float _dbgSealAt;
    /// <summary>The currents over the reef's dive shafts, tinted by where they lead.</summary>
    HoleView _holes = null!;
    /// <summary>the charge stones in the walls.</summary>
    ChargeStoneView _chargeStones = null!;
    ShopCrystalView _shopCrystals = null!;
    /// <summary>Verification (--dbg-charge): every charge stone charged full as she arrives.</summary>
    bool _dbgChargeStones;
    readonly ReefDarkness _darkness = new();
    CurrentView _currents = null!;
    CrabView _crab = null!;
    float _holeShown;
    /// <summary>(0.388.0) How far she is under the overhang (ReefStreamer.Overhead): (0.393.0) the share of the water within
    /// OverhangReach m of her that the overhang covers, so half at its edge and whole a little way under it, eased over
    /// OverhangEase s (exponentially) so its steps do not show.</summary>
    float _overhang;
    const float OverhangReach = 2.5f, OverhangEase = 0.15f;
    /// <summary>(0.398.0) The overhang's shade by place (reef_overhang_map): ShadeW × ShadeH cells of ShadeCell m round
    /// her (the view and its parallax), blurred over ShadeReach m, built again (ShadeRows rows a frame) when she has swum
    /// ShadeMove m from where it was or every ShadeEvery s (tiles streaming in).</summary>
    const float ShadeCell = 0.75f, ShadeReach = 3.5f, ShadeMove = 1.5f, ShadeEvery = 0.5f;
    const int ShadeW = 72, ShadeH = 56, ShadeRows = 14;
    Image? _shadeImage;
    ImageTexture? _shadeTexture;
    readonly byte[] _shade = new byte[ShadeW * ShadeH];
    System.Numerics.Vector2 _shadeAt = new(float.MaxValue, 0f), _shadeSeaW, _shadeCorner;
    float _shadeAge;
    int _shadeNext = -1;
    bool _shadeOn;

    void StepOverhangShade(float dt)
    {
        _shadeAge += dt;
        if (_level.Reef is not { } reef || Sea is null)
        {
            if (_shadeOn) RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_overhang_on"), _shadeOn = false);
            _shadeAt = new(float.MaxValue, 0f);
            _shadeNext = -1;
            return;
        }
        var her = _world.Player.Position + _seaW;
        // (The open sea's window moved: its map's points moved under the shade, so it is built again there.)
        if (_shadeNext < 0 || _seaW != _shadeSeaW)
        {
            if (System.Numerics.Vector2.Distance(her, _shadeAt) < ShadeMove && _shadeAge < ShadeEvery && _seaW == _shadeSeaW) return;
            _shadeAge = 0f;
            _shadeAt = her;
            _shadeSeaW = _seaW;
            _shadeNext = 0;
            // (On the grid's cells, so a rebuild does not shift the shade under the picture.)
            _shadeCorner = new System.Numerics.Vector2(
                Mathf.Floor((her.X - ShadeW * ShadeCell * 0.5f) / ShadeCell) * ShadeCell,
                Mathf.Floor((her.Y - ShadeH * ShadeCell * 0.5f) / ShadeCell) * ShadeCell);
        }
        reef.OverheadRows(_shadeCorner, ShadeCell, ShadeW, ShadeH, _shadeNext, _shadeNext + ShadeRows);
        _shadeNext += ShadeRows;
        if (_shadeNext < ShadeH) return;
        _shadeNext = -1;
        reef.OverheadShade(ShadeCell, ShadeW, ShadeH, ShadeReach, _shade);
        if (_shadeImage is null)
        {
            _shadeImage = Image.CreateFromData(ShadeW, ShadeH, false, Image.Format.R8, _shade);
            _shadeTexture = ImageTexture.CreateFromImage(_shadeImage);
            RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_overhang_map"), _shadeTexture);
        }
        else
        {
            _shadeImage.SetData(ShadeW, ShadeH, false, Image.Format.R8, _shade);
            _shadeTexture!.Update(_shadeImage);
        }
        var at = _shadeCorner - _seaW;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_overhang_rect"), new Vector4(at.X, at.Y, ShadeW * ShadeCell, ShadeH * ShadeCell));
        if (!_shadeOn) RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_overhang_on"), _shadeOn = true);
    }
    /// <summary>How far round a template level's hole the ground darkens as it falls into the deep (metres).</summary>
    const float HoleDark = 5.5f;
    /// <summary>How dark the deep down a template level's hole is, against the water's own colour.</summary>
    const float HoleShade = 0.2f;
    /// <summary>How far each of the reef's holes has opened (0 under sand → 1 open): its sand drains as its leak is sealed.</summary>
    readonly List<float> _holeOpen = new();
    AbyssView _abyss = null!;
    VaseView _vases = null!;
    OpticWallView _opticWalls = null!;
    SpeckView _specks = null!;
    WayDownView _wayDown = null!;
    PlaceClueView _clues = null!;
    BiomeRuleView _biomeRules = null!;
    FunnelWindowView _funnelWindows = null!;
    LostSwarmView _swarm = null!;
    /// <summary>The dive won: how long its end has played (s; the summary waits for it).</summary>
    float _ending;
    FloraView _flora = null!;
    /// <summary>(0.385.0) The Kelp Forest's groves.</summary>
    readonly KelpView _kelp = new();
    PocketView _pockets = null!;
    FaunaView _fauna = null!;
    VaultView _vaults = null!;
    /// <summary>Achievements: their data, what earns them on this run, and the banner that announces them (§8).</summary>
    AchievementCatalog? _achievementData;
    /// <summary>The treasures (data/treasures.json, docs/proposals/CROSSOVER.md §5.2).</summary>
    TreasureCatalog? _treasureData;
    RelicView _relics = null!;
    /// <summary>The biomes' hazards and their own things (CROSSOVER.md §8).</summary>
    HazardView _hazards = null!;
    BiomePropView _props = null!;
    InkDeep.Game.Fx.Fisheye _fisheye = null!;
    LightMap _lightMap = null!;
    InkDeep.Game.Fx.ParallaxMotes? _motes;
    /// <summary>The crossover's ink look (docs/proposals/CROSSOVER.md §12); --no-ink shows the painted look for comparison.</summary>
    bool InkLook => !OS.GetCmdlineUserArgs().Contains("--no-ink");
    /// <summary>(--treasures=pearl_altar,…: these found already, for the run.)</summary>
    string[] _dbgTreasures = Array.Empty<string>();
    PlaneAchievements _achievements = null!;
    PearlBanner _pearlBanner = null!;
    PearlHint _pearlHint = null!;
    AchievementBanner _achievementBanner = null!;
    string? _debugAward;
    string? _debugSay;
    /// <summary>Verification (`--dbg-steer=x,y`): she swims that way (map axes) the whole time (with `--dbg-steer-fight`, once the boss fights).</summary>
    Vector2? _dbgSteer;
    bool _dbgSteerFight;
    /// <summary>Verification (--dbg-shatter): a creature's shell breaks 3 m along her aim (in her beam) every 90 frames of a capture.</summary>
    bool _dbgShatter;
    bool _dbgGate;
    /// <summary>How far behind her the cutout's line lies (metres): in a sub-level, on an open level.</summary>
    const float SeeThroughRadius = 1.5f;
    /// <summary>How long the cutout stays after the last moment rock hid her (s).</summary>
    const float SeeHoldSeconds = 0.8f;
    /// <summary>How far the camera leads the way she dashes (metres), and where it leads now.</summary>
    const float DashLead = 2.4f;
    Vector3 _dashLead;
    /// <summary>Verification (--dbg-dashes, with --autopilot): she dashes every 1.5 s.</summary>
    bool _dbgDashes;
    float _dashEvery = 1.5f;
    /// <summary>How long the cutout still holds (s; 0: off).</summary>
    float _seeThrough;
    /// <summary>Verification (--dbg-nocarve): the walls are not carved away round her.</summary>
    readonly bool _dbgNoCarve = OS.GetCmdlineUserArgs().Contains("--dbg-nocarve");
    float _dbgFree;
    BossView _boss = null!;
    PufferlingView _puffers = null!;
    ReefFishView _reefFish = null!;
    ClamRoomView _clamRooms = null!;
    SealView _seals = null!;
    SurgeView _surgeView = null!;
    GeyserView _geysers = null!;
    /// <summary>
    /// The level-up (DESIGN-TOPDOWN §2.6): once a skill point waits and she is out of the fight, the game stops (she
    /// still moves in place) while the camera closes in on her at the screen's left; the drawer slides in; a point
    /// chosen, it slides away and the camera eases back; any key plays on.
    /// </summary>
    /// <summary>How far the ink overlay has flooded the screen (0.282.0): the pause menu's, the upgrade popup's and the
    /// growth drawer's (0 clear → 1 the whole sea blurred under ink and held still). The sim slows with it.</summary>
    float _menuBlend;
    /// <summary>How close the level-up brings the camera (a share of its usual distance), and where she sits across the screen.</summary>
    internal const float MenuIn = 0.6f, MenuOut = 0.4f;
    DamageEdgeGlow _damageEdge = null!;
    /// <summary>A boss level's Crack: 0 sealed under sand → 1 open (the sand drains over CrackOpenSeconds once it opens).</summary>
    float _crackOpen;
    const float CrackOpenSeconds = 3f;
    /// <summary>Verification: `--dbg-goto=level` takes the debug menu's "Go to level" (this depth) a second into the run.</summary>
    int _dbgGoTo;
    readonly BellView[] _prismBells = { new() { Part = 0 }, new() { Part = 1 } };
    float? _bossHp;
    int _dbgMoonPhase = 1;
    /// <summary>Verification: fire at the nearest mob; start the run with these pearls.</summary>
    /// <summary>Verification (the adventure): a blue tang, a clownfish and a school brought round her, full of ink, so all three murklings show.</summary>
    bool _dbgTurn;
    /// <summary>Verification (the adventure): the leak nearest her seals two seconds in.</summary>
    bool _dbgSealLeak;
    /// <summary>Verification (the adventure): every Inkwarden is struck two seconds in (it rouses and fires its spikes).</summary>
    bool _dbgRouse, _dbgRedShot, _dbgCrystal, _dbgBank;
    bool AtWell => _world.Springs.Exists(sp => sp.Bathing);
    /// <summary>Of the dive's banked lumens, what is already in her jelly's bank.</summary>
    float _bankSaved;
    /// <summary>
    /// Verification (--dbg-burn): she holds still where she starts and fires, with murklings round her — two 4 m off and a
    /// prime 7 m off — so her shots' light burning and dazzling them shows.
    /// </summary>
    bool _dbgBurn;
    bool _dbgBackwake, _dbgSucker;
    Murkling? _dbgBackwakeTarget, _dbgSuckerTarget;
    (System.Numerics.Vector2 At, System.Numerics.Vector2 Swim)? _dbgBurnHold;
    /// <summary>Verification (--pause-tab=n): the pause menu opens on that tab.</summary>
    int _pauseTab = -1;
    bool _autoFire, _autoActive, _dbgPop, _startPaused, _dbgBossLevel, _dbgGeyser, _dbgShells, _dbgMurkFish, _dbgThrow;
    readonly List<Murkling> _dbgBursts = new();
    /// <summary>Verification: `--boss=<Concept>` (or `queen`, or `drippus`) names the boss to meet; `--boss-level` starts on the depth's boss level.</summary>
    string? _dbgBoss;
    string[] _dbgFreed = Array.Empty<string>();
    float? _startHp, _dbgLuck;
    string[] _startPearls = Array.Empty<string>();
    /// <summary>--light-tier=N: a new dive starts with her light at this tier (debug).</summary>
    int _startTier;
    HudView _hud = null!;
    HealthBars _bars = null!;
    ItemCatalog? _catalog;
    /// <summary>What Clementine carries through the rift (HP, pearls); a new seed or R starts a fresh run.</summary>
    PlaneRun? _run;
    Tuning _tuning = null!;
    LevelMap _map = null!;
    PlaneWorld _world = null!;

    LevelView _level = null!;
    BellView _bell = null!;
    /// <summary>Where her light reaches over the reef (light_field.gdshaderinc reads it): redone as she moves.</summary>
    readonly InkDeep.Game.Fx.HorizonMap _lantern = new();
    CameraRig _camera = null!;
    DebugMapOverlay _debugMap = null!;
    TopoMap _fullMap = null!;
    /// <summary>(0.374.0) The Tab map left on the screen by a tap: the tap's longest press (s), and how much of it shows.</summary>
    const float MapTap = 0.25f, MapOverlayAlpha = 0.22f;
    bool _mapOverlay, _reviewLatched;
    ulong _reviewPressed;
    readonly HashSet<int> _visited = new();
    readonly FogOfWar _fog = new();
    LineEdit _seedField = null!;
    Label _info = null!;
    double _accumulator;
    /// <summary>
    /// The most sim steps a frame catches up (0.281.0: was 8). A slow frame then slows the game a moment rather than
    /// making the next frame slower still with more steps (each slow frame costing more steps, and so on).
    /// </summary>
    const int MostSteps = 3;
    bool _dashLatched, _rLatched, _f3Latched, _f4Latched, _escLatched, _backLatched;
    PauseMenu _pause = null!;
    /// <summary>When she was last told why the boss's wall will not open.</summary>
    float _sealToldAt = -10f;
    ViewOptions _view = null!;
    DamageNumbers _damage = null!;
    Sfx _sfx = null!;
    float _lastChime = -1f;
    PanelContainer _debugPanel = null!;

    // On death: fade to the death splash, wait for the player, generate a new run's first level, fade back in.
    // (Between levels there is no splash: she dives.)
    enum Transition { None, FadingIn, Loading, Waiting, FadingOut }
    const float FadeSeconds = 0.35f;
    /// <summary>The first splash waits for Enter or a click once the level is ready; the death splash
    /// waits first, then builds the new run.</summary>
    bool _runEndSplash;
    bool _confirmLatched;
    /// <summary>The run so far, for the death splash.</summary>
    int _runMobs, _runShells, _runLeaks, _runCores;
    float _runTime;
    LoadingSplash _splash = null!;
    Transition _transition;
    float _transitionTime;
    Task<LevelShape>? _nextMap;
    /// <summary>Seconds spent on the current level (sim time).</summary>
    float _levelTime;
    /// <summary>The run's play time so far (sim time: still while paused or diving), for the HUD clock.</summary>
    float _elapsed;
    bool _fireBlocked;
    bool Paused => _pause.Visible || _growth.Visible || _debug.Visible || _upgrade.Visible || _menuBlend > 0f || _pearlLook > 0f;
    /// <summary>F1: the debug menu (level jump, pearls). Once used, the run is neither saved nor recorded.</summary>
    DebugMenu _debug = null!;
    bool _debugRun;

    /// <summary>Opened from the title: the run is recorded in the profile and saved at the start of every level.</summary>
    bool _persist;
    /// <summary>A seed she chose (or a verification seed): such runs never earn achievements.</summary>
    bool _customSeed;
    /// <summary>A saved run to put her back into, at the start of its level.</summary>
    SuspendedRun? _resume;
    PlaneProfileRecorder _recorder = null!;

    // The level below (DESIGN-TOPDOWN §4.6): made off the main thread as soon as she arrives on a level, then shown
    // under the hole, drawn only through the shaft until she dives.
    LevelView? _below;
    /// <summary>The reef she is on as it was made, and the one shown under the hole (its caves with each).</summary>
    LevelShape? _levelShape, _belowShape;
    LevelMap? _belowMap;
    // The corruption (docs/CORRUPTION.md): its creatures and live texture.
    BlightView _blight = null!;
    AdventureView _adventure = null!;
    readonly InkDeep.Game.Fx.WaterSwells _swells = new();
    readonly PearlCallView _pearlCalls = new();
    SpringView _springs = null!;
    InkVapour _vapour = null!;
    /// <summary>Her health last frame: a rise is corruption cleared, which steams off her.</summary>
    float _lastHp = -1f;
    /// <summary>The HUD's root: its parts laid out on a 1080-line screen, scaled to the window.</summary>
    Control _hudRoot = null!;
    /// <summary>
    /// The HUD's scale: with the window's height against 1080 lines, but gently (its 0.6 power), so a small window keeps
    /// it readable and a large one does not blow it up (0.9 at 900 lines, 1.5 at 2160).
    /// </summary>
    float HudScale => HudView.ScaleFor(GetViewport().GetVisibleRect().Size);

    /// <summary>Lays the HUD out for the window's size this frame.</summary>
    void FitHud()
    {
        float s = HudScale;
        _hudRoot.Scale = new Vector2(s, s);
        _hudRoot.Size = GetViewport().GetVisibleRect().Size / s;
    }
    CorruptionTexture? _corruptTex;
    /// <summary>The level below's corruption field, prepared off the main thread before the dive.</summary>
    Task<CorruptionField>? _belowCorruption;
    LevelMap? _belowCorruptionMap;
    /// <summary>Where the level below sits under this one: its start right under the hole, a level's drop down.</summary>
    Vector3 _belowOffset;
    /// <summary>The absolute position (xz) of the world's origin: each dive moves the world back by the hole's offset.</summary>
    Vector2 _origin;
    bool _diving, _diveLatched, _activeLatched, _glowLatched, _bombLatched, _dbgBomb;
    /// <summary>Her beam, on or off (InputSetup.Beam toggles it; it stays as it is left), and its button's latch.</summary>
    bool _beamOn = true, _beamLatched;
    /// <summary>On an open level whose way on is another (the next slice of its reef): she may dive anywhere that is water under her.</summary>
    bool _diveAnywhere;
    /// <summary>How fast she must swim for her swimming to be heard (m/s).</summary>
    const float MovingSound = 0.6f;
    float _diveTime;
    System.Numerics.Vector2 _diveFrom;
    ReefLook _lookFrom = ReefLook.Shallows, _lookTo = ReefLook.Shallows;
    /// <summary>The dive, from the gathering stroke to settling on the level below.</summary>
    const float DiveSeconds = 1.6f;

    // Verification mode.
    string? _startAt;
    /// <summary>Verification: bud a murkling ("murk") or a prime ("prime") on the densest ink near her at the start.</summary>
    string? _dbgBud;
    /// <summary>Verification (`--dbg-numbers`): sample damage numbers round her every half second.</summary>
    bool _dbgNumbers;
    float _dbgNumbersIn;
    /// <summary>
    /// The pearl nearest her within PearlHint.Reach, wherever it is (in a clam room, on a shop's or the crab's stand, or
    /// loose on the reef), and the point over it its card floats at (world).
    /// </summary>
    (string Id, Vector3 Over)? NearPearl()
    {
        var her = _world.Player.Position;
        (string Id, Vector3 Over)? best = _clamRooms.Near(_world, PearlHint.Reach);
        float nearest = best is not null ? PearlHint.Reach * 0.5f : PearlHint.Reach;
        foreach (var stand in _world.Stands)
        {
            if (stand.Kind is not (StandKind.Pearl or StandKind.Deal) || stand.Sold) continue;
            float d = System.Numerics.Vector2.Distance(stand.Position, her);
            if (d > nearest) continue;
            nearest = d;
            best = (stand.ItemId, new Vector3(stand.Position.X, LevelMap.SwimBand + 1.5f, stand.Position.Y));
        }
        foreach (var pearl in _world.Pearls)
        {
            if (pearl.Taken || pearl.Absorbing || _world.Clams.Exists(c => c.Pearl == pearl)) continue;
            float d = System.Numerics.Vector2.Distance(pearl.Position, her);
            if (d > nearest) continue;
            nearest = d;
            best = (pearl.ItemId, new Vector3(pearl.Position.X, LevelMap.SwimBand + 1.5f, pearl.Position.Y));
        }
        return best;
    }

    /// <summary>A loose pearl's (or a stand's) glow on the water round it: its radius (m) and strength.</summary>
    const float PearlGlowRadius = 4.5f, PearlGlowStrength = 1f;
    readonly List<Vector4> _pearlGlows = new();
    readonly List<Color> _pearlGlowColors = new();

    /// <summary>The clam rooms' glows and each loose pearl's (the nearest her first), for the water's haze.</summary>
    void SyncPearlGlows()
    {
        _pearlGlows.Clear();
        _pearlGlowColors.Clear();
        _pearlGlows.AddRange(_clamRooms.Glows);
        _pearlGlowColors.AddRange(_clamRooms.GlowColors);
        var her = _world.Player.Position;
        var loose = new List<(float D, System.Numerics.Vector2 At, string Id)>();
        foreach (var stand in _world.Stands)
            if (stand.Kind is StandKind.Pearl or StandKind.Deal && !stand.Sold) loose.Add((System.Numerics.Vector2.Distance(stand.Position, her), stand.Position, stand.ItemId));
        foreach (var pearl in _world.Pearls)
            if (!pearl.Taken && !pearl.Absorbing && !_world.Clams.Exists(c => c.Pearl == pearl))
                loose.Add((System.Numerics.Vector2.Distance(pearl.Position, her), pearl.Position, pearl.ItemId));
        loose.Sort((a, b) => a.D.CompareTo(b.D));
        // A school's arrow in her light: a pale haze round it, so it shines out of the dark.
        foreach (var sc in _world.Schools)
            if (sc.Form > 0.01f && _pearlGlows.Count < CameraRig.MostPearlGlows)
            {
                _pearlGlows.Add(new Vector4(sc.Position.X, sc.Position.Y, 4f, 0.5f * sc.Form));
                _pearlGlowColors.Add(new Color(0.9f, 0.95f, 1f));
            }
        foreach (var (_, at, id) in loose)
        {
            if (_pearlGlows.Count >= CameraRig.MostPearlGlows) break;
            _pearlGlows.Add(new Vector4(at.X, at.Y, PearlGlowRadius, PearlGlowStrength));
            _pearlGlowColors.Add(_catalog is not null && _catalog.TryGet(id, out var item) ? PearlLight.Mean(item) : Colors.White);
        }
        _camera.SetClamGlows(_pearlGlows, _pearlGlowColors);
    }

    /// <summary>Verification (--dbg-leak-hits=n): the first leak held with this many staples in.</summary>
    int _dbgLeakHits;
    /// <summary>Verification (--dbg-leaks=n): this many leaks sealed from the start.</summary>
    int _dbgLeaks;
    /// <summary>Verification (--dbg-exit): the way down is open from the start.</summary>
    bool _dbgExit;
    /// <summary>Verification (--dbg-diveclock=s): each level's clock starts this far on (a boss level's current rises sooner).</summary>
    float _dbgDiveClock;
    /// <summary>Verification (--dbg-vault): she shines at the nearest bubble vault.</summary>
    /// <summary>Verification (--dbg-vault-rise): the nearest vault is set just under the top of her reach, lit by her beam, to rise out of it and dissolve.</summary>
    bool _dbgVaultRise;
    bool _dbgVault, _dbgShineSpring, _dbgShineClam, _dbgShineSchool;
    OpticWall? _dbgOptic;
    PlaneVase? _dbgVase;
    /// <summary>Verification (--dbg-loose=id): that pearl lies loose on the reef a few metres from her at the start.</summary>
    string? _dbgLoose;
    /// <summary>Verification (--dbg-clam=id): a shut clam keeping that pearl 8 m from her at the start (out of her glow).</summary>
    string? _dbgClam;
    /// <summary>Verification (--dbg-shadow): her beam held along the most open way from her, two murklings held still in it (her beam's shadows).</summary>
    bool _dbgShadow;
    bool _dbgLance;
    /// <summary>Verification of her light's paths on rock (--dbg-paths): as --dbg-shadow, aimed at the nearest wall and sweeping slowly across it.</summary>
    bool _dbgPaths;
    System.Numerics.Vector2? _dbgPathsAt;
    /// <summary>
    /// Verification of murklings' sizes (--dbg-murks): a row of five budded across the longest open way from her, held
    /// there; her beam on the middle one for its first 2.5 s, then off (it grows back).
    /// </summary>
    bool _dbgMurks, _dbgTough, _dbgStrike, _dbgTeleporter;
    /// <summary>Verification: how long her light waits before she shines it on the tough murklings (s).</summary>
    const float DbgCalm = 1.5f;
    /// <summary>She reveals the map's fog this far round her (metres), over a soft edge this wide.</summary>
    const float RevealSoft = 10f, RevealRadius = 150f / 2f / 3f - 2.5f + RevealSoft / 2f;

    /// <summary>The wakes of moving bodies (WakeField).</summary>
    readonly InkDeep.Game.Fx.WakeField _wakes = new();
    /// <summary>With --dbg-murks: the row budded worn down to 15% (freed quickly, for their echoes).</summary>
    bool _dbgWeak;
    readonly List<(Murkling M, System.Numerics.Vector2 At)> _dbgRow = new();
    System.Numerics.Vector2 _dbgRowWay;
    /// <summary>Verification (--dbg-sense): as --dbg-shadow, her beam dark and the murklings held past her glow, unseen.</summary>
    bool _dbgSense;
    System.Numerics.Vector2? _dbgShadowWay;
    /// <summary>Verification: murklings bud round an Inkwarden (the first, or a turned pufferfish set 6 m ahead of her), so its tethers show.</summary>
    bool _dbgWard;
    /// <summary>Verification: the first seal starts with this many hits less one, and takes the last a second in (0: off).</summary>
    int _dbgSeal;
    bool _autopilot, _autoDive, _calm;
    /// <summary>
    /// Where on the open reef she is (docs/archive/RPG-PROPOSAL.md §2): Lantern Bay, a region, or a leak cave behind one of a
    /// region's mouths; Run is the old run of seeded levels. From the title's Lantern Bay, or `--reef=bay|shallows|cave`.
    /// </summary>
    /// <summary>The jelly she is (the save's, or a verification one that is never saved).</summary>
    Jelly? _jelly;
    bool _jellySaved;
    PortalView _portals = null!;
    Blackout _blackout = null!;
    // The ride on a current (docs/archive/RPG-PROPOSAL.md §3): she is swept off and up as the place dissolves round her, the next
    // being made meanwhile; then she comes down into it from above and settles in its water. Through a cave's opening
    // (a Doorway) she swims on into its dark instead, and comes out of the next place's opening.
    bool _riding, _arriving, _portalsArmed;
    float _rideTime, _arriveTime;
    Task<LevelShape>? _rideTask;
    Func<LevelMap, Landing?>? _rideArrive;
    System.Numerics.Vector2 _rideDir, _rideFrom;
    /// <summary>The opening she is riding in by, and the one she is coming out of.</summary>
    Doorway? _rideDoor, _arriveDoor;
    /// <summary>A sealed cave's mouth she came out of: it closes behind her once she is out (−1: none).</summary>
    int _closeBehind = -1;
    /// <summary>
    /// How a ride in or out of a dive's leak cave goes in the dark: through an opening, or up a sealed leak's upwelling
    /// (she rises); the screen goes black while the next place is made (RideBlack), and lifts as she arrives.
    /// </summary>
    enum RideWay { Current, Door, Down, Up }
    RideWay _rideWay;
    bool _arriveBlack;
    bool RideBlack => _rideWay != RideWay.Current;
    const float RideLeast = 2.4f, RideSpeed = 16f, RideLift = 2.5f, ArriveSeconds = 1.4f, ArriveDrift = 6f, DoorSpeed = 6f;
    /// <summary>Through an opening: the screen goes black over DoorDark as she swims into its dark, and clears over DoorLight as she swims out of the far one.</summary>
    const float DoorDark = 0.45f, DoorLight = 0.5f;
    /// <summary>Down a cave's hole or up its upwelling: the screen goes black over FloorDark as she sinks FloorSink metres (or rises).</summary>
    const float FloorDark = 0.7f, FloorSink = 3f;

    /// <summary>Where a ride sets her down: a point she comes down onto from above, or an opening she swims out of.</summary>
    readonly record struct Landing(System.Numerics.Vector2 At, Doorway? Through);

    static Landing Through(Doorway door) => new(door.Inside, door);
    List<System.Numerics.Vector2> _route = new();
    int _routeProgress;
    string? _captureDir;
    readonly Queue<int> _captureFrames = new();
    int _frame;

    public override async void _Ready()
    {
        long readyStart = System.Diagnostics.Stopwatch.GetTimestamp();
        // Diving in from the title: booted a piece a frame while she sinks (TopDownMain.Boot.cs).
        _booting = RunLaunch.Pending && RunLaunch.Diving is not null;
        // Clementine carries an aimed beam. The radial lamp is still available to the older simulation modes.
        PlaneOptions.Default = GameplayOptions();
        // The bundled fonts: Nunito is every screen's default (THEME-BIBLE §6.8).
        TitleStyle.InstallDefaultFont();
        // Her colours (her plain light's till play's light takes them over: HerColor.FollowLight), for every shader and view.
        InkDeep.Game.Fx.HerColor.Load();
        InkDeep.Game.Fx.HerColor.SetWeaponTint(InkDeep.Game.Fx.HerColor.DefaultWeaponTint);
        ParseArgs();
        TakeLaunch();
        if (_dbgBossLevel) _id = _id with { Level = LevelPlan.BossLevel(_seed, _id.Cycle, _id.Depth) };
        InputSetup.Register();
        AddChild(new PadMenus());
        await Breathe();
        _tuning = SettingsStore.LoadTuning();
        _catalog = LoadCatalog();
        await Breathe();
        _achievementData = LoadAchievements(_catalog);
        await Breathe();
        _treasureData = LoadTreasures();
        await Breathe();
        // Keep the GPU cool: the frame-rate cap from the view options (60 by default; captures run uncapped).
        var view = _view = SettingsStore.LoadView();
        ViewOptions.Shadows = view.LightShadows && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-noshadow") < 0;
        ReefLook.Brightness = Mathf.Clamp(view.Brightness, 0.6f, 1.8f);
        _perf = OS.GetCmdlineUserArgs().Contains("--dbg-perf");
        Engine.MaxFps = _captureDir is null && !_perf ? view.MaxFps : 0;
        if (_captureDir is not null || _perf) RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        BuildEnvironment();
        // What the first frames show: her bell, the camera, the water's motes and its light (diving in, she goes on
        // sinking in them from here while the rest is made: BeginBoot).
        _bell = new BellView();
        AddChild(_bell);
        // The crossover's view: straight down, orthographic (docs/proposals/CROSSOVER.md §13).
        CameraRig.Flat = true;
        _camera = new CameraRig();
        AddChild(_camera);
        var sun = _sunLight = new SunLight();
        AddChild(sun);
        sun.SetStrength(view.SunLight);
        if (OS.GetCmdlineUserArgs().Contains("--dbg-noshadow"))
            foreach (var l in sun.FindChildren("*", "DirectionalLight3D", true, false)) ((DirectionalLight3D)l).ShadowEnabled = false;
        BeginBoot();
        // (Verification, --dbg-perf started straight into a level: the shaders the title's dive warms, warmed here too, so
        // its timings are play's and not a first use's.)
        if (_booting || _perf)
        {
            await Warm();
            await CompileShaders();
        }
        _level = new LevelView();
        AddChild(_level);
        await Breathe();
        // Prism Pearl: the red and the blue beside her while her light is split.
        foreach (var part in _prismBells) AddChild(part);
        await Breathe();
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_horizon"), _lantern.Texture);
        _beam = new BeamView();
        AddChild(_beam);
        await Breathe();
        _cores = new CoreView();
        AddChild(_cores);
        await Breathe();
        _chargeStones = new ChargeStoneView();
        AddChild(_chargeStones);
        _shopCrystals = new ShopCrystalView();
        AddChild(_shopCrystals);
        await Breathe();
        _holes = new HoleView();
        AddChild(_holes);
        await Breathe();
        _lamps = new LampView();
        AddChild(_lamps);
        await Breathe();
        _combat = new CombatView { Swells = _swells };
        AddChild(_combat);
        _shatter = new ShatterView();
        AddChild(_shatter);
        await Breathe();
        AddChild(_pearlCalls);
        await Breathe();
        _crab = new CrabView();
        AddChild(_crab);
        await Breathe();
        _currents = new CurrentView();
        AddChild(_currents);
        await Breathe();
        _abyss = new AbyssView { Visible = false };
        AddChild(_abyss);
        await Breathe();
        _vases = new VaseView();
        AddChild(_vases);
        await Breathe();
        _opticWalls = new OpticWallView();
        AddChild(_opticWalls);
        await Breathe();
        _specks = new SpeckView();
        AddChild(_specks);
        AddChild(_wayDown = new WayDownView());
        AddChild(_clues = new PlaceClueView());
        AddChild(_biomeRules = new BiomeRuleView());
        AddChild(_funnelWindows = new FunnelWindowView());
        AddChild(_swarm = new LostSwarmView());
        await Breathe();
        _flora = new FloraView();
        AddChild(_flora);
        AddChild(_kelp);
        await Breathe();
        _pockets = new PocketView();
        AddChild(_pockets);
        await Breathe();
        _fauna = new FaunaView();
        AddChild(_fauna);
        await Breathe();
        _biomeLandmarks = new BiomeLandmarkView();
        AddChild(_biomeLandmarks);
        await Breathe();
        _vaults = new VaultView();
        AddChild(_vaults);
        await Breathe();
        _relics = new RelicView();
        AddChild(_relics);
        await Breathe();
        _hazards = new HazardView();
        AddChild(_hazards);
        await Breathe();
        _props = new BiomePropView();
        AddChild(_props);
        await Breathe();
        _boss = new BossView();
        AddChild(_boss);
        await Breathe();
        _puffers = new PufferlingView();
        AddChild(_puffers);
        await Breathe();
        _reefFish = new ReefFishView { Visible = !OS.GetCmdlineUserArgs().Contains("--dbg-nofish") };
        AddChild(_reefFish);
        await Breathe();
        _clamRooms = new ClamRoomView();
        AddChild(_clamRooms);
        await Breathe();
        _seals = new SealView();
        AddChild(_seals);
        await Breathe();
        _surgeView = new SurgeView();
        AddChild(_surgeView);
        await Breathe();
        _geysers = new GeyserView();
        AddChild(_geysers);
        await Breathe();
        await Breathe();
        _blight = new BlightView { Swells = _swells, Shatter = _shatter };
        _beam.Bodies = _darkness.Bodies = _blight.BodyOf;
        // An unseen murkling coming near is heard from where it is (docs/CORRUPTION.md, "Sensing the unseen").
        _blight.Sensed += at => _sfx.PlayAt("gurgle", new Vector3(at.X, LevelMap.SwimBand, at.Y), -9f, 0.12f);
        AddChild(_blight);
        await Breathe();
        _adventure = new AdventureView { Steam = (at, dir, k) => _combat.Steam(at, dir, k) };
        AddChild(_adventure);
        await Breathe();
        _springs = new SpringView();
        AddChild(_springs);
        await Breathe();
        _portals = new PortalView();
        AddChild(_portals);
        await Breathe();
        _vapour = new InkVapour();
        AddChild(_vapour);
        await Breathe();
        _blight.Vapour = _vapour;
        _camera.ShakeEnabled = view.CameraShake;
        // The floating numbers of the damage her light deals (on the screen, under the HUD: BuildUi). A hit on her shows none,
        // only ink splattering off her bell (BellView.Splatter).
        _damage = new DamageNumbers();
        await Breathe();
        _sfx = new Sfx();
        _crab.Click = () => _sfx.PlayPitched("pop", 2.6f, -16f);
        AddChild(_sfx);
        await Breathe();
        if (_achievementBanner is not null) _achievementBanner.Sound = _sfx;
        // Light bubbles: a merge chimes, a semitone higher for every bubble it holds (at most one chime per 60 ms).
        _combat.Merged += (_, bubbles) =>
        {
            if (_elapsed - _lastChime < 0.06f) return;
            _lastChime = _elapsed;
            _sfx.PlayPitched("merge", Mathf.Pow(2f, (bubbles - 2) / 12f), -8f);
        };
        _camera.SetReducedMotion(view.ReducedMotion);
        await BuildUi();
        // From the title: the first level is shaped off the main thread behind the splash.
        if (_persist) StartFirstLevel();
        else Regenerate();
        if (_startPaused) CallDeferred(MethodName.TogglePause);
        if (_perf) GD.Print($"SPAN _Ready {(System.Diagnostics.Stopwatch.GetTimestamp() - readyStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
    }

    void ParseArgs()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            string Value(string prefix) => arg[prefix.Length..];
            if (arg.StartsWith("--seed=") && SeedCode.TryParse(Value("--seed="), out var seed)) _seed = seed;
            else if (arg.StartsWith("--cycle=") && int.TryParse(Value("--cycle="), out int c)) _id = _id with { Cycle = Math.Max(1, c) };
            else if (arg.StartsWith("--depth=") && int.TryParse(Value("--depth="), out int d)) _id = _id with { Depth = Math.Clamp(d, 1, LevelPlan.Depths) };
            else if (arg.StartsWith("--run-depth=") && int.TryParse(Value("--run-depth="), out int runDepth)) _id = Crossover.AtDepth(Math.Clamp(runDepth, 1, Crossover.FinalDepth));
            else if (arg == "--map-below") _dbgChartBelow = true;
            // Verification: the reef across that row of the dive's graph (from 0 at the left).
            else if (arg.StartsWith("--lane=") && int.TryParse(Value("--lane="), out int lane)) _id = _id with { Lane = Math.Max(0, lane) };
            // (The crossover's branch, Biomes: --depth=3 --branch=1 is the Shipwreck Graveyard.)
            else if (arg.StartsWith("--branch=") && int.TryParse(Value("--branch="), out int branch)) _id = _id with { Branch = Math.Clamp(branch, 0, 1) };
            // Verification: that many seconds into a dive's leak cave, she is taken back out of it (docs/DIVE.md §6).
            else if (arg == "--dive") _autoDive = true;
            else if (arg == "--dbg-arena") _autopilot = _dbgExplore = _dbgArena = true;
            else if (arg == "--calm") _calm = true;
            // Verification: four elite murklings (one to four modifiers) bud round her a moment in (0.358.0).
            else if (arg == "--elite") _dbgElite = true;
            else if (arg == "--dormant") _dbgDormant = true;
            else if (arg == "--dbg-bomb") _dbgBomb = true;
            else if (arg.StartsWith("--at=")) _startAt = Value("--at=");
            // Verification: the camera tilted by hand this many degrees (CameraRig.Nudge).
            else if (arg == "--autopilot") _autopilot = true;
            else if (arg == "--dbg-explore") _autopilot = _dbgExplore = true;
            else if (arg == "--dbg-closed") _dbgClosed = true;
            else if (arg == "--dbg-numbers") _dbgNumbers = true;
            else if (arg.StartsWith("--boss-hp=") && float.TryParse(Value("--boss-hp="), NumberStyles.Float, CultureInfo.InvariantCulture, out float bhp)) _bossHp = bhp;
            else if (arg.StartsWith("--dbg-moon-phase=") && int.TryParse(Value("--dbg-moon-phase="), out int phase)) _dbgMoonPhase = Math.Clamp(phase, 1, 4);
            else if (arg == "--fire") _autoFire = true;
            else if (arg == "--dbg-crystal") _autoFire = _dbgCrystal = true;
            else if (arg == "--dbg-bank") _dbgBank = true;
            // Verification: so many lumens banked already toward the next upgrade (a run without a jelly).
            else if (arg.StartsWith("--dbg-banked=")) _dbgBanked = float.Parse(arg["--dbg-banked=".Length..], System.Globalization.CultureInfo.InvariantCulture);
            // (Verification: as --fire, with her bubble shots in place of her beam.)
            else if (arg == "--shoot") _autoFire = _dbgShoot = true;
            // (Verification: as --fire, her aim turning slowly round her, so her light's afterimage shows.)
            else if (arg == "--dbg-sweep") _autoFire = _dbgSweep = true;
            else if (arg == "--dbg-shadow") _autoFire = _dbgShadow = true;
            else if (arg == "--dbg-lance") _autoFire = _dbgShadow = _dbgLance = true;
            else if (arg == "--dbg-sense") _autoFire = _dbgShadow = _dbgSense = true;
            else if (arg == "--dbg-paths") _autoFire = _dbgShadow = _dbgPaths = true;
            else if (arg == "--dbg-murks") _autoFire = _dbgMurks = true;
            // (Verification: a lesser, a regular and an elite murkling 4.5 m off her, let loose on her, her beam off.)
            else if (arg == "--dbg-strike") _autoFire = _dbgMurks = _dbgStrike = true;
            else if (arg == "--dbg-teleporter") _autoFire = _dbgMurks = _dbgStrike = _dbgTeleporter = true;
            else if (arg == "--dbg-weak") _dbgWeak = true;
            // Verification (with --dbg-murks): the row hardy (25 times its meter), her beam on it and off by turns (2.5 s
            // each), so its burning, its regrowing and its implosion all show.
            else if (arg == "--dbg-tough") _dbgTough = true;
            else if (arg == "--use-active") _autoActive = true;
            else if (arg.StartsWith("--dbg-leaks=")) _dbgLeaks = int.Parse(Value("--dbg-leaks="));
            else if (arg.StartsWith("--dbg-leak-hits=")) _dbgLeakHits = int.Parse(Value("--dbg-leak-hits="));
            else if (arg == "--dbg-pop") _dbgPop = true;
            else if (arg == "--dbg-geyser") _dbgGeyser = true;
            else if (arg == "--dbg-shells") _dbgShells = true;
            else if (arg == "--dbg-murkfish") _dbgMurkFish = true;
            else if (arg == "--dbg-turn") _dbgTurn = true;
            else if (arg == "--dbg-sealvent") _dbgSealLeak = true;
            else if (arg == "--dbg-rouse") _dbgRouse = true;
            else if (arg == "--dbg-throw") _dbgThrow = true;
            else if (arg == "--dbg-backwake") _dbgBackwake = true;
            else if (arg == "--dbg-sucker") _dbgSucker = true;
            else if (arg.StartsWith("--dbg-seal=") && int.TryParse(Value("--dbg-seal="), out int sealHits)) _dbgSeal = sealHits;
            else if (arg.StartsWith("--dbg-bud=")) _dbgBud = Value("--dbg-bud=");
            else if (arg == "--dbg-ward") _dbgWard = true;
            else if (arg == "--dbg-exit") _dbgExit = true;
            else if (arg == "--dbg-vault") _dbgVault = true;
            else if (arg == "--dbg-vault-rise") _dbgVaultRise = true;
            // (Verification: she holds still and shines her beam on the nearest light spring.)
            else if (arg == "--dbg-shine-spring") _dbgShineSpring = true;
            else if (arg == "--dbg-shine-clam") _dbgShineClam = true;
            else if (arg == "--dbg-shine-school") _dbgShineSchool = true;
            else if (arg.StartsWith("--dbg-diveclock=") && float.TryParse(Value("--dbg-diveclock="), NumberStyles.Float, CultureInfo.InvariantCulture, out float dc)) _dbgDiveClock = dc;
            else if (arg.StartsWith("--dbg-loose=")) _dbgLoose = Value("--dbg-loose=");
            else if (arg.StartsWith("--dbg-clam=")) _dbgClam = Value("--dbg-clam=");
            else if (arg.StartsWith("--dbg-moment=")) _dbgMoment = float.Parse(Value("--dbg-moment="), CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--boss=")) _dbgBoss = Value("--boss=");
            else if (arg == "--boss-level") _dbgBossLevel = true;
            else if (arg.StartsWith("--dbg-goto=") && int.TryParse(Value("--dbg-goto="), out int gotoLevel)) _dbgGoTo = gotoLevel;
            else if (arg.StartsWith("--award=")) _debugAward = Value("--award=");
            else if (arg.StartsWith("--dbg-say=")) _debugSay = Value("--dbg-say=");
            else if (arg.StartsWith("--dbg-free=")) _dbgFree = float.Parse(Value("--dbg-free="), System.Globalization.CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--dbg-steer=") && Value("--dbg-steer=").Split(',') is { Length: 2 } steer
                && float.TryParse(steer[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float sx) && float.TryParse(steer[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float sy))
                _dbgSteer = new Vector2(sx, sy).Normalized();
            else if (arg == "--dbg-steer-fight") _dbgSteerFight = true;
            else if (arg == "--dbg-shatter") _dbgShatter = true;
            else if (arg == "--reset-profile")
            {
                // Verification: the saved profile's achievements (and so its unlocked pearls) are cleared.
                GameSave.Current.Profile.Achievements.Clear();
                GameSave.Write();
            }
            else if (arg.StartsWith("--dbg-slowmo=") && float.TryParse(Value("--dbg-slowmo="), NumberStyles.Float, CultureInfo.InvariantCulture, out float slow))
                Engine.TimeScale = Math.Clamp(slow, 0.02f, 1f);
            else if (arg == "--paused") _startPaused = true;
            // Verification: the spring's upgrade popup opened 1.5 s into the level (its pick played at 3 s with =pick).
            else if (arg.StartsWith("--dbg-upgrade")) _dbgUpgrade = arg.EndsWith("=pick") ? 2 : 1;
            // (The F1 menu opened 20 frames in; her light set by hand: red,green,blue,power,coherence,width,pulse.)
            else if (arg == "--dbg-f1") _dbgF1 = true;
            // (The upgrade drawer opened 20 frames in with this much energy; rows clicked from frame 30, four frames apart.)
            else if (arg.StartsWith("--dbg-grow=")) _dbgGrow = float.Parse(Value("--dbg-grow="), CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--dbg-lay=")) _dbgLay = Value("--dbg-lay=").Split(',', StringSplitOptions.RemoveEmptyEntries);
            else if (arg.StartsWith("--dbg-light=") && Value("--dbg-light=").Split(',') is { Length: 7 } hand)
            {
                float F(int i) => float.Parse(hand[i], CultureInfo.InvariantCulture);
                _manualLight = new LightSettings { Spectrum = new Spectrum(F(0), F(1), F(2)), Power = F(3), Coherence = F(4), Width = F(5), PulseHz = F(6) };
            }
            else if (arg.StartsWith("--dbg-freed=")) _dbgFreed = Value("--dbg-freed=").Split(',', StringSplitOptions.RemoveEmptyEntries);
            else if (arg.StartsWith("--treasures=")) _dbgTreasures = Value("--treasures=").Split(',', StringSplitOptions.RemoveEmptyEntries);
            else if (arg == "--dbg-burn") _dbgBurn = true;
            else if (arg == "--dbg-dashes") _dbgDashes = true;
            else if (arg.StartsWith("--pause-tab=") && int.TryParse(Value("--pause-tab="), out int pauseTab))
            {
                _startPaused = true;
                _pauseTab = pauseTab;
            }
            // Verification: as on a controller from the start (its key hints).
            else if (arg == "--dbg-pad") InputSetup.UsingPad = _pad = true;
            else if (arg == "--showcase") _dbgShowcase = true;
            else if (arg == "--dbg-glowoff") _dbgGlowOff = true;
            // (Verification: her beam off, a blast of hers every two seconds beside the nearest murkling: BlastView.)
            else if (arg == "--dbg-blast") _dbgMurks = _dbgBlast = true;
            else if (arg == "--dbg-charge") _dbgChargeStones = true;
            else if (arg.StartsWith("--dbg-sealat=") && float.TryParse(Value("--dbg-sealat="), NumberStyles.Float, CultureInfo.InvariantCulture, out float sealAt)) _dbgSealAt = sealAt;
            else if (arg == "--showcase=0") _dbgShowcase = false;
            else if (arg.StartsWith("--dbg-die=") && float.TryParse(Value("--dbg-die="), NumberStyles.Float, CultureInfo.InvariantCulture, out float die)) _dbgDie = die;
            else if (arg.StartsWith("--hp=") && float.TryParse(Value("--hp="), NumberStyles.Float, CultureInfo.InvariantCulture, out float hp)) _startHp = hp;
            else if (arg.StartsWith("--luck=") && float.TryParse(Value("--luck="), NumberStyles.Float, CultureInfo.InvariantCulture, out float luck)) _dbgLuck = luck;
            else if (arg.StartsWith("--light-tier=") && int.TryParse(Value("--light-tier="), out int tier)) _startTier = tier;
            else if (arg.StartsWith("--pearls=")) _startPearls = Value("--pearls=").Split(',', StringSplitOptions.RemoveEmptyEntries);
            else if (arg.StartsWith("--capture=")) _captureDir = Value("--capture=");
            else if (arg.StartsWith("--picture=")) TakePicture(Value("--picture="));
            else if (arg.StartsWith("--frames="))
                foreach (string f in Value("--frames=").Split(','))
                    if (int.TryParse(f, out int n)) _captureFrames.Enqueue(n);
        }
        InkDeep.Game.Fx.ArtLook.Set();
        // (The crossover has no levels: its depth's start.)
        _id = Crossover.Normalize(_id);
    }

    /// <summary>What the title screen asked for: the chosen jelly's dive.</summary>
    void TakeLaunch()
    {
        if (!RunLaunch.Pending)
        {
            _customSeed = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--seed="));
            _recorder = new PlaneProfileRecorder(new Profile());
            // Verification of a dive (--dbg-dive): a jelly of its own, never saved.
            if (OS.GetCmdlineUserArgs().Contains("--dbg-dive")) _jelly = new Jelly { Name = "Clementine", Seed = _seed.ToString() };
            // (--dbg-freed=tull,…: these of the bay's folk freed, home in the bay.)
            if (_jelly is not null) foreach (string id in _dbgFreed) _jelly.Freed.Add(id);
            return;
        }
        RunLaunch.Pending = false;
        _persist = true;
        _recorder = new PlaneProfileRecorder(GameSave.Current.Profile);
        if (RunLaunch.Jelly >= 0 && RunLaunch.Jelly < GameSave.Current.Jellies.Count)
        {
            // A jelly dives (docs/DIVE.md §1): her dive where it stands, or a new one.
            _jelly = GameSave.Current.Jellies[RunLaunch.Jelly];
            _jellySaved = true;
            RunLaunch.Jelly = -1;
            (_seed, _id, _) = DiveStart(_jelly);
            _resume = _jelly.Dive;
            _finiteReef = _resume?.FiniteReef ?? true;
            _requestedBiomePlan = _resume?.BiomePlan;
            return;
        }
        _seed = RunLaunch.Seed;
        _customSeed = false;
        _id = RunStart();
    }

    /// <summary>Where a new run starts: Depth 1 (there is no tutorial).</summary>
    static LevelId RunStart() => LevelId.FirstRun;

    internal static PlaneOptions GameplayOptions() => new()
    {
        LocalWater = true,
        Adventure = true, LumenGrowth = true, RubyMurklings = true, Elites = true, Leeches = false, LightFades = true, Hunters = true, SwitchableLight = true, BeamOnly = true,
        Shots = true, Glow = false, Gun = true, FastShots = true,
        Optics = true, Specks = true, Flora = true, Pockets = true, Fauna = true, Tidy = true, Vaults = false,
        BeamBurn = 0f, ReefFish = false,
    };

    /// <summary>Verification: the options with the boss `--boss=` names: queen, drippus, a concept, a neighbour (null: the game's own).</summary>
    PlaneOptions? DebugBoss()
    {
        if (!_map.HasBoss || DebugBossSpec() is not { } spec) return null;
        var d = PlaneOptions.Default;
        GD.Print($"Debug boss: {spec.Name} ({spec.Tier} {spec.Form}, {spec.Concept}, {spec.Theme}, {spec.Exposure}, {spec.Signature})");
        return new PlaneOptions { LocalWater = d.LocalWater, Corruption = d.Corruption, Pufferlings = d.Pufferlings, Vases = d.Vases, Vaults = d.Vaults, Adventure = d.Adventure, LumenGrowth = d.LumenGrowth, Shots = d.Shots, Glow = d.Glow, BeamBurn = d.BeamBurn, Gun = d.Gun, FastShots = d.FastShots, RubyMurklings = d.RubyMurklings, SwitchableLight = d.SwitchableLight, BeamOnly = d.BeamOnly, ReefFish = d.ReefFish, Leeches = d.Leeches, Boss = spec };
    }

    /// <summary>The boss `--boss=` names (a boss level's, or an open level's arena's), or null.</summary>
    InkDeep.Core.Bosses.BossSpec? DebugBossSpec()
    {
        if (_dbgBoss is null) return null;
        int depth = Math.Max(1, _map.Depth);
        return _dbgBoss == "queen" ? InkDeep.Core.Bosses.BossGenerator.QueenClam(_map.Seed, _map.Cycle, depth)
            : _dbgBoss is "drippus" || _dbgBoss.Equals(nameof(InkDeep.Core.Bosses.BossConcept.TheBrood), StringComparison.OrdinalIgnoreCase)
                ? InkDeep.Core.Bosses.BossGenerator.DrippusPrime(_map.Seed, _map.Cycle, depth)
            : Enum.TryParse<InkDeep.Core.Bosses.BossConcept>(_dbgBoss, true, out var concept)
                ? InkDeep.Core.Bosses.BossGenerator.ForConcept(_map.Seed, _map.Cycle, depth, concept)
            // A neighbour by name (tull, kip, fennel, ottilie, bubbles), as the Leak made her.
            : Folk.Get(_dbgBoss) is { } folk ? InkDeep.Core.Bosses.FolkBosses.For(folk.Id, folk.Level, _map.Menace)
                : null;
    }

    /// <summary>An open level's sim: her and the water, her shots and glow as ever, the murklings out of the dark, the specks (its other light features not yet).</summary>
    static PlaneOptions SeaOptions()
    {
        var d = PlaneOptions.Default;
        return new PlaneOptions { LocalWater = d.LocalWater, OpenSea = true, Corruption = false, Vaults = d.Vaults, Adventure = d.Adventure, LumenGrowth = d.LumenGrowth, InkMurklings = d.InkMurklings, Specks = d.Specks, Tidy = d.Tidy, Optics = d.Optics, Flora = d.Flora, Pockets = d.Pockets, Fauna = d.Fauna, Shots = d.Shots, Glow = d.Glow, BeamBurn = d.BeamBurn, Gun = d.Gun, FastShots = d.FastShots, RubyMurklings = d.RubyMurklings, SwitchableLight = d.SwitchableLight, BeamOnly = d.BeamOnly, ReefFish = d.ReefFish, Leeches = d.Leeches, Elites = d.Elites, Hunters = d.Hunters };
    }

    /// <summary>Saves the run as it stands at the start of this level (continuing puts her back here).</summary>
    void SaveRun()
    {
        if (_jelly is { } diver)
        {
            SaveDive(diver, ended: false);
            return;
        }
        if (!_persist || _debugRun || _run is null) return;
        GameSave.Current.Run = RunRecord();
        GameSave.Write();
    }

    /// <summary>The run as it stands at the start of this level.</summary>
    SuspendedRun RunRecord() =>
        new()
        {
            Seed = _seed.ToString(),
            CustomSeed = _customSeed,
            Cycle = _id.Cycle,
            Depth = _id.Depth,
            Level = _id.Level,
            Lane = _id.Lane,
            Branch = _id.Branch,
            FinaleLayout = _map.Barren,
            HollowMoonEncounter = _world?.Boss?.HollowMoon?.Encounter ?? 0,
            FiniteReef = _map.FiniteReef,
            BiomePlan = RecordBiomePlan(),
            SeaArrival = _levelShape?.SeaArrival,
            Reefs = _reefs.Select(SuspendedRun.ReefKey).ToList(),
            Items = _run.Items.ToList(),
            Hp = _run.Hp,
            ArmCuts = _run.ArmCuts,
            Shells = _run.Shells,
            LightBombs = _run.LightBombs,
            ActiveCharge = _run.ActiveCharge,
            Energy = _run.Energy,
            Growth = _run.Growth.ToDictionary(k => k.Key.ToString(), k => k.Value),
            Gathered = _run.Gathered,
            Banked = _run.Banked,
            Light = _run.Light.Copy(),
            Luck = _map.Luck,
            Elapsed = _elapsed,
            Foes = _runMobs,
            ShellsCollected = _runShells,
            LeaksSealed = _runLeaks,
            CoresTaken = _runCores,
            SavedAt = DateTime.Now.ToString("s", CultureInfo.InvariantCulture),
        };

    Task<LevelShape>? _firstMap;

    void StartFirstLevel()
    {
        if (_jelly is not null) FillDiveSplash(_splash, _jelly, _id);
        else FillFirstSplash(_splash, _seed, _customSeed, _id, _resume, _catalog, _tuning);
        // (Diving in, she sinks under her caption instead: BeginBoot.)
        _splash.Modulate = Colors.White;
        _splash.Visible = !_booting;
        // The title has it under way when it started the run.
        _firstMap = RunLaunch.Shaping is { } made && made.Seed.Equals(_seed) && made.Id == _id && made.Luck == Luck ? made.Shape
            : Shape(_id);
        RunLaunch.Shaping = null;
    }

    /// <summary>Where a jelly's dive takes up (docs/DIVE.md §1): her dive under way, or a new one from her seed.</summary>
    public static (SeedCode Seed, LevelId Id, float Luck) DiveStart(Jelly jelly) =>
        jelly.Dive is { } dive && SeedCode.TryParse(dive.Seed, out var seed) ? (seed, DiveLevel(dive), dive.Luck) : (Dives.SeedOf(jelly), Dives.StartOf(jelly), 0f);

    /// <summary>A saved dive's reef.</summary>
    static LevelId DiveLevel(SuspendedRun dive) => dive.Reef();


    /// <summary>The loading page as a jelly dives: her level, where the dive stands, what she has banked.</summary>
    public static void FillDiveSplash(LoadingSplash splash, Jelly jelly, LevelId id)
    {
        var stats = new List<(string, string)>
        {
            (jelly.Dive is null ? "Diving to" : "Back down to", id.ToString()),
            ("Banked", $"{jelly.Passives.Count} pearls · {jelly.Shells} shells"),
        };
        splash.Fill(jelly.Name, stats, jelly.Dive is null ? $"Dive {jelly.Dives + 1}: down into the reef" : "Back into the dive");
    }

    /// <summary>
    /// Her dive as it stands (docs/DIVE.md §2): what she grew is hers at once; the dive itself, with all she carries,
    /// saved at its level's start, or (ended) gone, and her next dive a new one.
    /// </summary>
    void SaveDive(Jelly jelly, bool ended)
    {
        if (_run is null) return;
        // (Her growth is hers for good; her energy was this dive's only, 0.243.0.)
        jelly.Growth = _run.Growth.ToDictionary(k => k.Key.ToString(), k => k.Value);
        // What she banked since the last save is hers for good (a level left unfinished is played again, so it banks again).
        jelly.Lumens += _run.Banked - _bankSaved;
        _bankSaved = _run.Banked;
        if (ended)
        {
            jelly.Dive = null;
            jelly.Dives++;
            // What she spent of her banked shells is spent.
            jelly.Shells = Math.Min(jelly.Shells, _run.Shells);
        }
        else jelly.Dive = RunRecord();
        jelly.Played = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
        if (_jellySaved && !_debugRun) GameSave.Write();
    }

    /// <summary>The loading page of a run's first level.</summary>
    public static void FillFirstSplash(LoadingSplash splash, SeedCode seed, bool custom, LevelId id, SuspendedRun? resume, ItemCatalog? catalog, Tuning tuning)
    {
        var stats = new List<(string, string)> { ("Seed", seed.ToString() + (custom ? "  (seeded)" : "")) };
        if (resume is { } saved) stats.Add(("Carrying", $"{saved.Items.Count} pearls · {saved.Shells} shells · {CorruptionText(saved.Hp, saved.Items, catalog, tuning)}"));
        splash.Fill(resume is not null ? "Back into the sea" : "The new dive", stats, Crossover.Where(id));
    }

    /// <summary>The adventure's levels are abyss reefs (AbyssReef): no seabed outside the caves and tunnels.</summary>
    static LevelMap Abyss(LevelMap map)
    {
        if (map.Barren) return map;
        return PlaneOptions.Default.Adventure ? AbyssReef.Apply(map) : map;
    }

    readonly InkDeep.Game.Fx.FlowField _flow = new();

    Task<LevelShape> Shape(LevelId id, bool background = false) =>
        Shape(_seed, id, Luck, background, id == _id ? _resume?.SeaArrival : null, _finiteReef, _requestedBiomePlan);

    public static Task<LevelShape> Shape(SeedCode seed, LevelId id, float luck, bool background = false,
        SeaPoint? seaArrival = null, bool finiteReef = true, BiomeRunPlan? biomePlan = null)
    {
        // An open level: its sea, only round her start (TopDownMain.Sea.cs).
        if (OpenLevel(seed, id, finiteReef)) return Task.Run(() => SeaShape(seed, id, luck, seaArrival?.Position, finiteReef, biomePlan));
        var streams = new RunStreams(seed);
        return Task.Run(() => LevelShape.Prepare(Abyss(TopDownGenerator.Generate(streams, id, background: background, luck: luck))));
    }

    /// <summary>
    /// Her luck as levels are made (--luck= overrides it, for verification). A resumed run's level is made again with the
    /// luck it was made with the first time (else it would not be the same level).
    /// </summary>
    float Luck => _dbgLuck ?? _run?.Loadout.Stats.Luck ?? _resume?.Luck ?? 0f;

    void GoToTitle()
    {
        _haptics.Stop();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (_persist)
        {
            SaveMoment();
            GameSave.Write();
        }
        GetTree().ChangeSceneToFile(RunLaunch.TitleScene);
    }

    /// <summary>Closing the game mid-level saves the moment too.</summary>
    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest || !_persist || _booting) return;
        SaveMoment();
        GameSave.Write();
    }

    /// <summary>The objects a level made again from its seed shares with this one (Snapshot), found as it was made.</summary>
    InkDeep.Core.Saves.Snapshot.Anchors? _anchors;

    /// <summary>
    /// Saves the level as it stands this very moment, so continuing resumes it exactly (the save's level-start record
    /// stays, to fall back on). Not while she is dying, diving or between levels: then the level's start is kept.
    /// </summary>
    bool SaveMoment()
    {
        // A jelly's dive keeps the moment on her (docs/DIVE.md §1).
        if (!_persist || _debugRun || (_jelly is { } diver ? diver.Dive : GameSave.Current.Run) is not { } saved) return false;
        if (saved.Cycle != _id.Cycle || saved.Depth != _id.Depth || saved.Level != _id.Level || saved.Lane != _id.Lane || saved.Branch != _id.Branch) return false;
        // (With no moment to save the last one saved stays: the level's start would give back what she has banked since.)
        if (Moment() is not { } moment) return false;
        saved.State = moment;
        saved.Elapsed = _elapsed;
        saved.Foes = _runMobs;
        saved.ShellsCollected = _runShells;
        // (The level's own so far come back with its moment.)
        saved.LeaksSealed = _runLeaks;
        saved.CoresTaken = _runCores;
        saved.SavedAt = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// (0.427.0) What she has banked is hers from now on, whatever becomes of the game: the bank and this very moment go
    /// to the save together, so the lumens she banked are not in the sea or in her as well. No moment: neither goes.
    /// </summary>
    void SaveDeposit()
    {
        if (_jelly is not { Dive: { } dive } jelly || !_jellySaved || !SaveMoment()) return;
        jelly.Lumens += _run.Banked - _bankSaved;
        dive.Banked = _bankSaved = _run.Banked;
        GameSave.WriteLater();
    }

    /// <summary>This very moment of the level (null while she is dying, diving or between levels, or if it cannot be saved).</summary>
    LevelState? Moment()
    {
        if (_run is null || _anchors is null) return null;
        if (_transition != Transition.None || _runEndSplash || _diving || _world.Player.Hp <= 0f) return null;
        try
        {
            return new LevelState
            {
                World = Convert.ToBase64String(_world.SaveState(_anchors)),
                Fog = _fog.Save(),
                SeaChart = UsesSeaChart ? _chart.Save(ChartOrigin) : null,
                Visited = _visited.ToList(),
                LevelTime = _levelTime,
                Items = _run.Items.ToList(),
                Hp = _world.Player.Hp,
                Shells = _run.Shells,
                LightBombs = _run.LightBombs,
            };
        }
        catch (Exception e)
        {
            GD.PushWarning($"The moment could not be saved ({e.Message}); continuing will start the level again.");
            return null;
        }
    }

    /// <summary>
    /// Verification (--dbg-moment=seconds): that long into the first level, its moment is saved (in memory only) and the
    /// level is made again from its seed and put back at it, as quitting and continuing would.
    /// </summary>
    float _dbgMoment;
    SuspendedRun? _dbgMomentStart;

    void DebugMoment()
    {
        if (_dbgMoment <= 0f || _levelTime < _dbgMoment || _dbgMomentStart is not { } start || Moment() is not { } moment) return;
        _dbgMoment = 0f;
        start.State = moment;
        start.Elapsed = _elapsed;
        GD.Print($"Moment saved: tick {_world.Tick}, her at {_world.Player.Position}, HP {_world.Player.Hp:F1}, {_world.Murklings.Count} murklings, {_world.Shots.Count} shots, {moment.World.Length / 1024} KB");
        _resume = start;
        _run = null;
        Regenerate(keepRun: false);
        GD.Print($"Moment restored: tick {_world.Tick}, her at {_world.Player.Position}, HP {_world.Player.Hp:F1}, {_world.Murklings.Count} murklings, {_world.Shots.Count} shots");
    }

    /// <summary>Puts the level back at the moment it was left; false (and the level as it starts) if that cannot be done.</summary>
    bool RestoreMoment(LevelState moment)
    {
        if (Sea is not null && moment.SeaChart is null)
        {
            // Older sea saves have no recorded arrival or window origin. Keep the saved loadout at the reef's start.
            var carried = _run!.Items.ToList();
            foreach (string item in moment.Items)
            {
                if (!carried.Remove(item) && _catalog?.Contains(item) == true) _run.Add(item);
            }
            _run.Hp = _world.Player.Hp = Mathf.Max(0f, moment.Hp);
            _run.Shells = moment.Shells;
            _run.LightBombs = moment.LightBombs;
            return false;
        }
        try
        {
            _world.LoadState(_anchors!, Convert.FromBase64String(moment.World));
            if (moment.SeaChart is { } chart) RestoreSeaChart(chart);
            _beamOn = _world.BeamOn;
            // Synergies she had by then are not news either.
            foreach (string id in _run!.Loadout.Synergies) _announced.Add(id);
            return true;
        }
        catch (Exception e)
        {
            GD.PushWarning($"The moment she left could not be restored ({e.Message}); back at the level's start.");
            return false;
        }
    }

    WorldEnvironment _environment = null!;
    SunLight _sunLight = null!;

    /// <summary>Debug (F1, --dbg-nofog): the floor's fog — the depth focus pass's murk and blur, and the water's fog.</summary>
    bool _floorFog = !OS.GetCmdlineUserArgs().Contains("--dbg-nofog");

    void SetFloorFog(bool on)
    {
        _floorFog = on;
        _camera.SetFloorFog(on);
        _environment.Environment.FogEnabled = false;
    }

    void BuildEnvironment()
    {
        _environment = MakeEnvironment(ReefLook.Of(_id));
        AddChild(_environment);
    }

    /// <summary>The depth's look on the water, the sun and every reef shader.</summary>
    void ApplyLook() => ApplyLook(Look);

    /// <summary>
    /// This level's look: its depth's, a leak cave's dark, or in a haven the bay's summer evening.
    /// </summary>
    ReefLook Look => _map is { } map ? LookAt(map, _world?.Player.Position ?? map.Start.Position) : ReefLook.Of(_id);

    /// <summary>A level's own look: a hand-drawn map's depth's, else its own.</summary>
    static ReefLook LookOf(LevelMap map) =>
        map.LookDepth is { } shown ? ReefLook.For(shown)
        : !map.FinalArena && map.BiomeBlendAt(map.Start.Position) is not null ? ReefLook.For(map.Id.Depth)
        : map.FiniteReef && !map.FinalArena ? ReefLook.ForBiome(map.Biome, map.Id.Depth) : ReefLook.Of(map.Id);

    static ReefLook LookAt(LevelMap map, System.Numerics.Vector2 p) => LookOf(map);

    /// <summary>(0.377.0) The palette's depth (reef_palette.gdshaderinc): 0 at Depth 1, 1 at the deepest; (0.378.0) eased
    /// from one depth's to the next through a dive or a slide, so the colours change smoothly as she sinks.</summary>
    static float DepthTone(LevelMap? map) =>
        map is null ? 0f : (Mathf.Clamp(map.LookDepth ?? map.Id.Depth, 1, LevelPlan.Depths) - 1f) / (LevelPlan.Depths - 1f);
    static void SetDepthTone(float tone) => RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_depth_tone"), tone);
    void SetDepthToneBetween(float k) => SetDepthTone(Mathf.Lerp(DepthTone(_map), _belowMap is { } below ? DepthTone(below) : DepthTone(_map), k));

    void ApplyLook(ReefLook look)
    {
        look.Apply();
        SetDepthTone(DepthTone(_map));
        look.ApplyTo(_environment.Environment);
        ApplyPassageEnvironment(_environment.Environment);
        SetFloorFog(_floorFog);
        _sunLight.Configure(look.Sun, look.SunEnergy * 0.24f);
        _bell.Lantern = look.Lantern;
        BlightView.Lantern = look.Lantern;
    }

    /// <summary>The water: shared with the title screen's backdrop.</summary>
    /// <summary>
    /// The water a depth is seen through (THEME-BIBLE §6.2): its ambient light and colour from the depth's look; the
    /// depth focus pass (topdown_post.gdshader) adds the murk, the rays and the grade on top. Shared with the title.
    /// </summary>
    public static WorldEnvironment MakeEnvironment(ReefLook look)
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.84f,
            FogEnabled = true,
            GlowEnabled = true,
            GlowIntensity = 0.46f,
            GlowBloom = 0f,
            GlowHdrThreshold = 1.08f,
            SsaoEnabled = true,
            SsaoRadius = 2.5f,
            SsaoIntensity = 2.2f,
        };
        look.ApplyTo(env);
        look.Apply();
        InkDeep.Game.Fx.ArtLook.Apply(env);
        ApplyPassageEnvironment(env);
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nossao")) env.SsaoEnabled = false;
        return new WorldEnvironment { Environment = env };
    }

    public static void ApplyPassageEnvironment(Godot.Environment environment)
    {
        environment.AmbientLightEnergy *= 0.46f;
        environment.FogEnabled = false;
    }

    async Task BuildUi()
    {
        // The view bent slightly toward its edges, over the whole 3D picture, under everything drawn on the screen.
        AddChild(_fisheye = new InkDeep.Game.Fx.Fisheye());
        // The light map and its view (F4), over the picture and under the HUD.
        AddChild(_lightMap = new LightMap { Camera = _camera.Camera });
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--dbg-lightmap=")) is { } lightView)
            _lightMap.SetShown((LightMap.Show)int.Parse(lightView["--dbg-lightmap=".Length..]));
        // Tiny motes on layers over her plane, slid by their parallax so her movement reads (0.304.0).
        AddChild(_motes = new InkDeep.Game.Fx.ParallaxMotes());
        await Breathe();
        // The screen's edge lights (a pearl's call, a hit's red), over the reef, under the HUD (no low-health veil since 0.196.0).
        // (Diving in, the screen's overlays wait till she lands: Landed.)
        var darkLayer = new CanvasLayer { Layer = 1, Visible = !_booting };
        _bootUi.Add(darkLayer);
        AddChild(darkLayer);
        await Breathe();
        // A pearl's call (PearlCallView): a warm light at the edge, under a hit's red.
        _pearlCalls.Glow = new PearlCallGlow();
        darkLayer.AddChild(_pearlCalls.Glow);
        _damageEdge = new DamageEdgeGlow();
        darkLayer.AddChild(_damageEdge);
        await Breathe();
        var layer = new CanvasLayer { Layer = 2, Visible = !_booting };
        _bootUi.Add(layer);
        AddChild(layer);
        await Breathe();
        _debugMap = new DebugMapOverlay { Visible = OS.GetCmdlineUserArgs().Contains("--f3") };
        layer.AddChild(_debugMap);
        await Breathe();
        BuildCrosshair(layer);
        await Breathe();
        // Thin health bars over the creatures she can see, under the HUD.
        _bars = new HealthBars();
        layer.AddChild(_bars);
        layer.AddChild(_damage);
        await Breathe();
        _hud = new HudView();
        // The HUD is laid out on a 1080-line screen and scaled with the window (HudScale), so it keeps its share of it.
        _hudRoot = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_hudRoot);
        await Breathe();
        // (Under the rest of the HUD.)
        _hudRoot.AddChild(_hud);
        await Breathe();
        // The crossover's arrows at the screen's edges, in place of the minimap (TopDownMain.Arrows.cs).
        _arrows = new EdgeArrows();
        _hudRoot.AddChild(_arrows);
        await Breathe();
        // Tab: the whole level on one sheet, drawn by the minimap's rules (wall edges, fog, places only once spotted).
        _fullMap = new TopoMap
        {
            Visible = OS.GetCmdlineUserArgs().Contains("--map"), Cutout = true, EmblemScale = 1.5f, MetresAcross = LevelMap.Seeded + 4f,
            ShowDetail = false, EdgesOnly = true, ArrowScale = 1.3f, ArrowColor = new Color(1f, 0.72f, 0.35f),
        };
        layer.AddChild(_fullMap);
        await Breathe();
        MakeSeaChart(layer);
        await Breathe();
        // Her arrow on the map follows her colour.
        void Arrows() => _fullMap.ArrowColor = InkDeep.Game.Fx.HerColor.Light.Lerp(InkDeep.Game.Fx.HerColor.Body, 0.35f);
        Arrows();
        InkDeep.Game.Fx.HerColor.Changed += Arrows;
        TreeExiting += () => InkDeep.Game.Fx.HerColor.Changed -= Arrows;
        // Achievement banners: above the HUD, below the pause menu.
        var bannerLayer = new CanvasLayer { Layer = 3, Visible = !_booting };
        _bootUi.Add(bannerLayer);
        AddChild(bannerLayer);
        await Breathe();
        // A cave mouth's name over it as she nears it.
        _achievementBanner = new AchievementBanner { ReducedMotion = _view.ReducedMotion };
        bannerLayer.AddChild(_achievementBanner);
        await Breathe();
        // The pearl she is absorbing, as the pause menu lists it.
        _pearlBanner = new PearlBanner();
        bannerLayer.AddChild(_pearlBanner);
        await Breathe();
        _pearlHint = new PearlHint();
        bannerLayer.AddChild(_pearlHint);
        await Breathe();
        // The dark of a cave opening, over the HUD and its banners.
        var blackLayer = new CanvasLayer { Layer = 4 };
        AddChild(blackLayer);
        await Breathe();
        _blackout = new Blackout();
        blackLayer.AddChild(_blackout);
        await Breathe();
        // Its sounds come from the game's Sfx (made in _Ready, before or after this).
        if (_sfx is not null) _achievementBanner.Sound = _sfx;
        // ESC: pause, restart the run, see the pearls she has absorbed. Drawn above the rest of the HUD.
        var pauseLayer = new CanvasLayer { Layer = 5 };
        AddChild(pauseLayer);
        await Breathe();
        _pause = new PauseMenu();
        pauseLayer.AddChild(_pause);
        await Breathe();
        _pause.ResumePressed += Resume;
        _pause.AimAssistChanged += enabled =>
        {
            _view.AimAssist = enabled;
            SettingsStore.SaveView(_view);
        };
        // The upgrade drawer at a light spring: her light's energy laid on what she grows (PlaneGrowth.cs).
        _growth = new GrowthMenu();
        pauseLayer.AddChild(_growth);
        await Breathe();
        _growth.Closed += CloseGrowth;
        // Her upgrade at a spring (0.282.0): three stat cards as her banked lumens reach the next threshold.
        _upgrade = new UpgradePopup();
        pauseLayer.AddChild(_upgrade);
        _upgrade.Picked += Upgrade;
        _growth.Mutated += laid =>
        {
            if (_world is null || !_world.Grow(laid)) return;
            _sfx.PlayPitched("synergy", 1.1f, -6f);
            _hud.Track(_world, _catalog, 0f);
        };
        // Her death: the black and her dissolving silhouette, under the dive's summary (DeathVeil).
        _veil = new DeathVeil();
        pauseLayer.AddChild(_veil);
        await Breathe();
        _splash = new LoadingSplash();
        pauseLayer.AddChild(_splash);
        await Breathe();
        _pause.RestartPressed += () =>
        {
            // A new run is a new reef: a fresh random seed. The one she leaves counts as abandoned.
            Resume();
            _recorder.RunAbandoned(_elapsed);
            _seed = SeedCode.NewRandom();
            ResetBiomePlan();
            _customSeed = false;
            _id = RunStart();
            Regenerate();
            Say("New run");
        };
        _debug = new DebugMenu();
        pauseLayer.AddChild(_debug);
        await Breathe();
        _debug.Closed += CloseDebug;
        _debug.GoTo += DebugGoTo;
        _debug.FloorFogToggled += SetFloorFog;
        _debug.ZoomChanged += zoom => _camera.ZoomSetting = zoom;
        _debug.LightMapShown += _lightMap.SetShown;
        // Her light set by hand (kept for every level after, till it is given back to her pearls).
        _debug.LightChanged += light =>
        {
            MarkDebugRun();
            _manualLight = light;
            if (_world is not null) _world.ManualLight = light;
        };
        _debug.PearlToggled += (id, on) =>
        {
            MarkDebugRun();
            if (on) _run!.Add(id);
            else _run!.Remove(id);
            DebugPearlsChanged();
        };
        _debug.AllPearls += on =>
        {
            MarkDebugRun();
            foreach (string id in _run!.Items.ToList()) _run.Remove(id);
            if (on)
                foreach (string id in PlaneRun.PortedPearls)
                    if (_catalog?.Contains(id) == true) _run.Add(id);
            DebugPearlsChanged();
        };
        // The level is saved as it stands (SaveMoment): she resumes right there.
        _pause.QuitPressed += GoToTitle;

        // The debug panel (seed field, numbers, controls): hidden unless F3 is on.
        var panel = _debugPanel = new PanelContainer { Position = new Vector2(12f, 12f), Visible = OS.GetCmdlineUserArgs().Contains("--f3") };
        layer.AddChild(panel);
        await Breathe();
        var box = new VBoxContainer();
        panel.AddChild(box);
        await Breathe();
        var row = new HBoxContainer();
        box.AddChild(row);
        await Breathe();
        row.AddChild(new Label { Text = "Seed" });
        await Breathe();
        _seedField = new LineEdit { Text = _seed.ToString(), CustomMinimumSize = new Vector2(130f, 0f), FocusMode = Control.FocusModeEnum.Click };
        _seedField.TextSubmitted += _ =>
        {
            _seedField.ReleaseFocus();
            Regenerate(fromField: true);
        };
        row.AddChild(_seedField);
        await Breathe();
        var random = new Button { Text = "Random", FocusMode = Control.FocusModeEnum.None };
        random.Pressed += () =>
        {
            _seed = SeedCode.NewRandom();
            ResetBiomePlan();
            _id = RunStart();
            _seedField.Text = _seed.ToString();
            Regenerate();
        };
        row.AddChild(random);
        await Breathe();
        _info = new Label { Text = "" };
        box.AddChild(_info);
        await Breathe();
    }

    static TreasureCatalog? LoadTreasures()
    {
        try
        {
            using var file = FileAccess.Open("res://data/treasures.json", FileAccess.ModeFlags.Read);
            return TreasureCatalog.FromJson(file.GetAsText());
        }
        catch (Exception e)
        {
            GD.PushError($"No treasures: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// She found a treasure: its banner, and it is the jelly's for good (saved at once), waiting in the start cave of
    /// every run from the next on.
    /// </summary>
    void TreasureFound(string id)
    {
        _sfx.PlayPitched("bell_ring", 0.85f, -3f);
        if (_treasureData is not null && _treasureData.TryGet(id, out var def))
            _achievementBanner.Enqueue(new AchievementDef { Id = def.Id, Title = def.Title, Line = def.Line, Tone = "candy", Hint = def.Does }, null, "TREASURE");
        if (_jelly is { } jelly && jelly.Treasures.Add(id) && _persist) GameSave.Write();
        Say("From now on it waits at the start of every run");
    }

    static AchievementCatalog? LoadAchievements(ItemCatalog? items)
    {
        if (items is null) return null;
        try
        {
            using var file = FileAccess.Open("res://data/achievements.json", FileAccess.ModeFlags.Read);
            return AchievementCatalog.FromJson(file.GetAsText(), items);
        }
        catch (Exception e)
        {
            GD.PushError($"No achievements: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Newly earned achievements: each is announced by its banner (with the pearl it unlocked, which the offers now
    /// draw from), and the profile is saved at once.
    /// </summary>
    void Earned(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return;
        foreach (string id in ids)
            if (_achievementData is not null && _achievementData.TryGet(id, out var def))
                _achievementBanner.Enqueue(def, _catalog is not null && _catalog.TryGet(def.Pearl, out var pearl) ? pearl : null);
        if (_persist) GameSave.Write();
    }

    static ItemCatalog? LoadCatalog()
    {
        try
        {
            using var file = FileAccess.Open("res://data/items.json", FileAccess.ModeFlags.Read);
            return ItemCatalog.FromJson(file.GetAsText());
        }
        catch (Exception e)
        {
            GD.PushError($"No items: {e.Message}");
            return null;
        }
    }

    void Regenerate(bool fromField = false, bool keepRun = false)
    {
        if (fromField)
        {
            if (!SeedCode.TryParse(_seedField.Text, out var parsed))
            {
                _info.Text = "Not a seed: 8 characters from A–Z and 2–9 (no 0, O, 1 or I)";
                return;
            }
            if (!parsed.Equals(_seed))
            {
                _id = RunStart();
                ResetBiomePlan();
            }
            _seed = parsed;
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var shape = OpenLevel(_seed, _id, _finiteReef) ? SeaShape(_seed, _id, Luck, _resume?.SeaArrival?.Position, _finiteReef, _requestedBiomePlan)
            : LevelShape.Prepare(Abyss(TopDownGenerator.Generate(new RunStreams(_seed), _id, luck: Luck)));
        ShowLevel(shape, keepRun, watch.ElapsedMilliseconds);
    }

    /// <summary>
    /// A level shown afresh (a new run, a resumed one, a regenerated one): the world back at the origin, no level below
    /// until it is made.
    /// </summary>
    void ShowLevel(LevelShape shape, bool keepRun, long ms, System.Numerics.Vector2? arriveAt = null) =>
        Done(ShowLevelAsync(shape, keepRun, ms, arriveAt));

    /// <summary>The level put in (it gives frames back only while the game boots: Breathe).</summary>
    async Task ShowLevelAsync(LevelShape shape, bool keepRun, long ms, System.Numerics.Vector2? arriveAt = null)
    {
        ResetMenu();
        DropBelow();
        _origin = Vector2.Zero;
        _camera.SetWorldOrigin(_origin);
        _level.Show(shape);
        await Breathe();
        _level.Place(Vector3.Zero, _origin);
        _levelShape = shape;
        _wakes.Clear();
        _camera.SetWakes(_wakes, _view.ReducedMotion);
        await EnterLevelAsync(shape.Map, keepRun, ms, arriveAt);
        // A verification start applies to the first level only (later levels begin at their start).
        PlaceAt(_startAt);
        _startAt = null;
        if (OS.GetCmdlineUserArgs().Contains("--dbg-pufferling"))
        {
            var her = _world.Player.Position;
            for (int i = 0; i < 8; i++)
            {
                float angle = -Mathf.Pi * 0.5f + i * Mathf.Tau / 8f;
                var at = her + new System.Numerics.Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 3.5f;
                if (!_world.Clear(at, PufferlingTuning.InflatedRadius) || !_world.LineOfSight(her, at)) continue;
                _world.Mobs.Add(new PlaneMob { Position = at, Home = at, Heading = angle + Mathf.Pi, Rng = new Rng(317) });
                break;
            }
        }
        if (_dbgShells)
        {
            // Verification: a few shells round her, 2–3 m out, so the pickup's flight to the counter shows.
            var her = _world.Player.Position;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f;
                _world.Shells.Add(new PlaneShell { Position = her + new System.Numerics.Vector2(MathF.Cos(a), MathF.Sin(a)) * (2f + 0.3f * i) });
            }
            _dbgShells = false;
        }
        if (_dbgTurn)
        {
            var her = _world.Player.Position;
            var spots = new[] { new System.Numerics.Vector2(-5f, -3f), new System.Numerics.Vector2(5f, -3f), new System.Numerics.Vector2(0f, 5f) };
            var kinds = new[] { ReefFishKind.BlueTang, ReefFishKind.Clownfish, ReefFishKind.Chromis };
            for (int k = 0; k < kinds.Length; k++)
            {
                var spot = her + spots[k];
                if (!_world.Clear(spot, 0.6f)) spot = her + spots[k] * 0.5f;
                var fish = _world.ReefFish.Where(f => f.Kind == kinds[k] && !f.Corrupted).OrderBy(f => System.Numerics.Vector2.Distance(f.Position, her)).FirstOrDefault();
                if (fish is null) continue;
                var school = _world.ReefFish.Where(f => kinds[k] == ReefFishKind.Chromis && f.Kind == ReefFishKind.Chromis && f.Host == fish.Host).ToList();
                if (school.Count == 0) school.Add(fish);
                foreach (var f in school)
                {
                    f.Position = spot + (f.Position - fish.Position) * 0.3f;
                    if (!_world.Clear(f.Position, 0.3f)) f.Position = spot;
                }
                fish.Ink = 1f;
            }
            // ...and a pufferfish, north of her, to be the spiky Inkwarden.
            var puffer = _world.Fish.Where(f => !f.Freed).OrderBy(f => System.Numerics.Vector2.Distance(f.Position, her)).FirstOrDefault();
            if (puffer is not null)
            {
                var at = her + new System.Numerics.Vector2(0f, -4.5f);
                puffer.Position = _world.Clear(at, 0.8f) ? at : her + new System.Numerics.Vector2(0f, -2.5f);
                puffer.Ink = 1f;
            }
            _dbgTurn = false;
        }
        if (_dbgMurkFish && _world.Schools.Count > 0)
        {
            // Verification: half the first school starts turning (a swarm of lesser murklings in a moment).
            int k = 0;
            foreach (var f in _world.ReefFish.Where(f => f.Kind == ReefFishKind.Chromis && f.Host == 0))
                if (k++ % 2 == 0) f.Turning = MurkFishTuning.TurnSeconds;
            _dbgMurkFish = false;
        }
        if (_dbgBurn)
        {
            var her = _world.Player.Position;
            for (int k = 0; k < 32; k++)
            {
                float a = k * Mathf.Tau / 32f;
                var swim = new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var across = new System.Numerics.Vector2(-swim.Y, swim.X);
                System.Numerics.Vector2 behind = her - swim * 4f + across * 1.5f, ahead = her + swim * 4f, edge = her - swim * 7f;
                if (!_world.Clear(behind, 0.6f) || !_world.Clear(ahead, 0.6f) || !_world.Clear(edge, BlightTuning.PrimeBody + 0.3f)
                    || !_world.LineOfSight(her, behind) || !_world.LineOfSight(her, edge)) continue;
                _world.DebugBud(behind, false).Bud = 0f;
                _world.DebugBud(ahead, false).Bud = 0f;
                _world.DebugBud(edge, true).Bud = 0f;
                _dbgBurnHold = (her, swim);
                break;
            }
            _dbgBurn = false;
        }
        if (_dbgBud is not null && _world.Corruption is { } ink)
        {
            // A spot of dense ink with room round it, and her 7 m off it in sight, so its gathering shows.
            bool prime = _dbgBud == "prime";
            for (int c = 0; c < ink.Density.Length; c += 7)
            {
                var at = CorruptionField.CellCentre(c % CorruptionField.N, c / CorruptionField.N);
                if (ink.Density[c] < 0.95f || !_world.Clear(at, prime ? 2.5f : 1f) || ink.At(at + new System.Numerics.Vector2(1.5f, 0f)) < 0.9f) continue;
                var her = at + new System.Numerics.Vector2(0f, 7f);
                if (!_world.Clear(her, 0.8f) || !_world.LineOfSight(at, her)) continue;
                _world.Player.Position = _world.Player.PrevPosition = her;
                TrackCamera(Focus(1f), 0f, snap: true);
                _world.DebugBud(at, prime);
                // Its bud's event now (the next step clears the events), so its gathering shows.
                foreach (var e in _world.Events)
                    if (e.Type == PlaneEventType.MurklingBud) _blight.OnEvent(e);
                break;
            }
            _dbgBud = null;
        }
        if (_dbgWard && _world.Corruption is not null)
        {
            if (_world.Inkwardens.Count == 0)
                _world.Inkwardens.Add(new Inkwarden { Position = _world.Player.Position + new System.Numerics.Vector2(0f, -6f), Puffer = _world.Options.Adventure, Seed = 1f });
            var warden = _world.Inkwardens[0];
            for (int k = 0; k < 8; k++)
            {
                float a = Mathf.Tau * k / 8f;
                var at = warden.Position + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (3f + k % 3 * 1.5f);
                if (_world.Clear(at, 1f)) _world.DebugBud(at, prime: false);
            }
            _dbgWard = false;
        }
        if (_dbgExit) _world.ExitOpen = true;
        if (_dbgClam is { } kept)
        {
            _dbgClam = null;
            for (int k = 0; k < 16; k++)
            {
                float a = -Mathf.Pi * 0.5f + Mathf.Tau * k / 16f;
                var at = _world.Player.Position + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8f;
                if (!_world.Clear(at, 3f)) continue;
                var pearl = new PlanePearl { ItemId = kept, Position = at };
                _world.Pearls.Add(pearl);
                _world.Clams.Add(new PlaneClam { Position = at, Poi = -1, Pearl = pearl });
                break;
            }
        }
        if (_dbgLoose is { } loose)
        {
            _dbgLoose = null;
            for (int k = 0; k < 16; k++)
            {
                float a = Mathf.Tau * k / 16f;
                var at = _world.Player.Position + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.5f;
                if (!_world.Clear(at, 1f)) continue;
                _world.Pearls.Add(new PlanePearl { ItemId = loose, Position = at, Placed = true });
                break;
            }
        }
        if (_dbgSeal > 0 && _world.Seals.Count > 0) _world.Seals[0].Hits = Math.Max(0, _dbgSeal - 1);
        if (_dbgThrow)
        {
            // Verification: a murkling 5 m off her (up the screen first), its throw due at once (the slingshot telegraph from
            // the start); and a slow throw flying up her beam at her (a corrupted lumen over the beam, 0.254.0).
            var her = _world.Player.Position;
            for (int i = 0; i < 16; i++)
            {
                var at = her + new System.Numerics.Vector2(Mathf.Cos(i * 0.4f - 1.9f), Mathf.Sin(i * 0.4f - 1.9f)) * 5f;
                if (!_world.Clear(at, 0.6f) || !_world.LineOfSight(at, her)) continue;
                _world.Murklings.Add(new Murkling { Position = at, Bud = 0f, ThrowTimer = 0f });
                break;
            }
            _dbgRedShot = true;
            _dbgThrow = false;
        }
        if (_dbgBackwake)
        {
            var her = _world.Player.Position;
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.Tau / 32f - Mathf.Pi * 0.5f;
                var way = new System.Numerics.Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var at = her + way * 3.5f;
                if (!_world.Clear(at, 0.9f) || !_world.LineOfSight(her, at) || !_world.NavLine(at, at + way * 4f)) continue;
                _dbgBackwakeTarget = _world.DebugBud(at, prime: false);
                _dbgBackwakeTarget.Kind = MurkKind.Backwake;
                _dbgBackwakeTarget.Bud = 0f;
                AddMurklingCaptureLight(at + way * (BackwakeTuning.RetreatDistance * 0.5f), BackwakeTuning.RetreatDistance);
                break;
            }
            _dbgBackwake = false;
        }
        if (_dbgSucker)
        {
            var her = _world.Player.Position;
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.Tau / 16f + Mathf.Pi * 0.5f;
                var way = new System.Numerics.Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var at = her + way * 2.8f;
                if (!_world.Clear(at, 1.15f) || !_world.LineOfSight(her, at)) continue;
                var sucker = _dbgSuckerTarget = _world.DebugBud(at, prime: false);
                sucker.Kind = MurkKind.Basic;
                sucker.Bud = 0f;
                sucker.Full = sucker.Radius = sucker.Body = 0.60f;
                sucker.Grade = MurkSizeTuning.GradeOf(sucker.Full);
                AddMurklingCaptureLight(her, 8f);
                break;
            }
            _dbgSucker = false;
        }
        TrackCamera(Focus(1f), 0f, snap: true);
        Route();
    }

    // Keep an activated shell visible for captures without changing when her beam wakes it.
    void AddMurklingCaptureLight(System.Numerics.Vector2 at, float range) => _world.Lights.Add(new LightEmitter
    {
        Owner = new LightPool(1f), Position = at, Range = range, Intensity = 0.22f, Drinkable = false,
    });

    /// <summary>
    /// She is on a level (shown already): its world, its places on the maps, the HUD, the save; and the level below starts
    /// being made.
    /// </summary>
    void EnterLevel(LevelMap map, bool keepRun, long ms, System.Numerics.Vector2? arriveAt = null) =>
        Done(EnterLevelAsync(map, keepRun, ms, arriveAt));

    async Task EnterLevelAsync(LevelMap map, bool keepRun, long ms, System.Numerics.Vector2? arriveAt = null)
    {
        // Every loose lumen of the level she left gathered: shells as she lands here (0.256.0, PlaneLevelLumens.cs).
        int lumenReward = keepRun && _world is { PlannedLumens: > 0, TrappedLumens: 0 } left ? LevelLumenTuning.Reward(left.Map.Depth) : 0;
        _map = map;
        _levelTime = 0f;
        // Continuing a run left mid-level: the moment it was left (restored once the level is made again).
        var moment = keepRun || map.Barren && _resume?.FinaleLayout != true ? null : _resume?.State;
        int hollowMoonEncounter = keepRun ? 0 : _resume?.HollowMoonEncounter ?? 0;
        // The look where she arrives (her world is the last place's still).
        ApplyLook(Look);
        _camera.SetDarkArena(map.FinalArena);
        _lightMap.SetDarkArena(map.FinalArena);
        _darkness.Begin(map, Sea?.Finite, Sea?.Slice ?? Crossover.DepthOf(_id));
        _beam.RevealOnly = _darkness.Active;
        // Where the sun reaches into this level's water (its god rays and caustics end at the rock that shades them).
        ReefLook.SetExtent(map.Size);
        // (An open level's wide map is cast once its chunks are in: EnterSea.)
        InkDeep.Game.Fx.SunMap.Wide = null;
        InkDeep.Game.Fx.SunMap.Build(map, InkDeep.Game.Fx.SunLight.Direction);
        await Breathe();
        if (!keepRun || _run is null)
        {
            // (Verification, --dark: her light off from the start.)
            _beamOn = !OS.GetCmdlineUserArgs().Contains("--dark");
            ResetRunTotals();
            _reefs.Clear();
            _announced.Clear();
            _run = new PlaneRun(_catalog, _tuning) { Pips = true };
            _bankSaved = 0f;
            _looseSpent = 0f;
            // Her stat levels bought at the well (WellCard), on every dive of hers.
            if (_jelly is { } levelled)
                foreach (var (id, level) in levelled.Levels) _run.Levels[id] = level;
            // (--luck: hers too, for what it gives as she plays and the classes of the pearls she finds.)
            if (_dbgLuck is { } debugLuck) _run.Levels["luck"] = Mathf.RoundToInt(debugLuck);
            // Her earned achievements are the run's unlocks (the profile's own set: one earned mid-run applies at once).
            _run.Unlocked = _recorder.Profile.Achievements;
            _achievements = new PlaneAchievements(_recorder.Profile, _customSeed);
            // The open reef: she is her jelly, with all she keeps.
            // A dive's first level: she is her jelly, with all she has banked (a resumed dive brings back what it carried).
            if (_jelly is { } jelly && _resume is null) LoadJelly(jelly);
            // Every run starts with these (a resumed one brings back what it carried).
            else if (_resume is null)
                foreach (string id in PlaneRun.StartingPearls)
                    if (_catalog?.Contains(id) == true) _run.Add(id);
            foreach (string id in _startPearls)
                if (_catalog?.Contains(id) == true) _run.Add(id);
            if (_startTier > 0) _run.Gathered = LightTierTuning.Thresholds[Math.Min(_startTier, LightTierTuning.Top) - 1];
            // Her treasures (docs/proposals/CROSSOVER.md §5.2): the Spare Bell's pip; a new run's start cave holds the rest.
            _run.TreasureCatalog = _treasureData;
            var found = (_jelly?.Treasures ?? new HashSet<string>()).Concat(_dbgTreasures).ToList();
            _run.BeginWithTreasures(found, startCave: _resume is null);
            if (_startHp is { } hp) _run.Hp = hp;
            _startHp = null;
            bool continuing = _resume is not null;
            if (_resume is { } saved)
            {
                // Back where the save left her: what she carried onto this level, and the run's totals so far.
                foreach (string id in saved.Items)
                    if (_catalog?.Contains(id) == true) _run.Add(id);
                _run.ArmCuts = saved.ArmCuts;
                LoadGrowth(saved.Energy, saved.Growth);
                _run.Gathered = saved.Gathered;
                _run.Banked = _bankSaved = saved.Banked;
                _run.Light = saved.Light.Copy();
                _run.Refresh();
                _run.Hp = Mathf.Max(0f, saved.Hp);
                _run.Shells = saved.Shells;
                _run.LightBombs = saved.LightBombs;
                _run.ActiveCharge = saved.ActiveCharge;
                _elapsed = _runTime = (float)saved.Elapsed;
                _runMobs = saved.Foes;
                _runShells = saved.ShellsCollected;
                _runLeaks = saved.LeaksSealed;
                _runCores = saved.CoresTaken;
                foreach (string key in saved.Reefs)
                    if (SuspendedRun.FromReefKey(key) is { } reef) _reefs.Add(reef);
                _resume = null;
            }
            _recorder.StartRun(_seed.ToString(), _customSeed, _run.Items, continuing);
        }
        _run.Level = _id;
        _reefs.Add(_id);
        EnterSea();
        await Breathe();
        if (map.FinalArena && moment is null) _beamOn = false;
        var options = Sea is not null ? SeaOptions() : DebugBoss();
        if (_dbgVault || _dbgVaultRise) (options ??= GameplayOptions()).Vaults = true;
        if (OS.GetCmdlineUserArgs().Contains("--dbg-vases")) (options ??= GameplayOptions()).Vases = true;
        _world = new PlaneWorld(_map, _tuning, _run, options);
        _swells.Motion = _world.LocalWater;
        await Breathe();
        if (_world.Options.BeamOnly)
        {
            _world.Beam.Active = _beamOn;
            _bell.CastsLight = false;
            foreach (var part in _prismBells) part.CastsLight = false;
            RenderingServer.GlobalShaderParameterSet(SN.Of("her_glow_on"), 0f);
        }
        _world.RunBefore = _elapsed;
        EnterSeaChart();
        await Breathe();
        await AddSeaPlaces();
        await Breathe();
        // On an open level whose way on is another (the next slice of its reef), she may dive anywhere that is water under her.
        _diveAnywhere = Sea is not null && !map.FinalArena && (map.SilentApproach || Slides(DestinationOf(-1)));
        // (Her light as set by hand in the F1 menu, if it is.)
        _world.ManualLight = _manualLight;
        if (_dbgDiveClock > 0f) _world.DebugClockTo(_dbgDiveClock);
        ShowMouths();
        await Breathe();
        if (_captureDir is not null)
            foreach (var door in map.Way is { } way ? map.Mouths.Append(way) : map.Mouths) GD.Print($"Ride door at {door.At} into {door.Into}");
        // A flounder's patch is open sand: no coral head of the view's scatter on it.
        _anchors = _world.SaveAnchors(_recorder.Profile, _achievements, _recorder);
        await Breathe();
        // Synergies she came in with (a resumed run, debug pearls) are not news.
        foreach (string id in _run.Loadout.Synergies) _announced.Add(id);
        if (arriveAt is { } at) _world.Player.Position = _world.Player.PrevPosition = at;
        if (_calm)
        {
            _world.Mobs.Clear();
        }
        for (int i = 0; i < _dbgLeaks; i++) _world.DebugSealLeak();
        // Verification: the level's first geyser sprays a second from now (8 s).
        if (_dbgGeyser && _world.Director.Geysers.Count > 0)
            _world.Director.Inject(new ReefEvent { Kind = ReefEventKind.GeyserSpray, Start = _world.Time + 1f, Duration = GeyserTuning.Warn + 8f, Geyser = 0 });
        EnterShowcase();
        if (_dbgChargeStones)
            foreach (var crystal in _world.ChargeStones) crystal.Charge = ChargeStoneTuning.MaxGlow;
        _achievements.EnterLevel();
        // A pearl unlocked by an achievement, offered here for the first time, wears a NEW chip.
        var fresh = new HashSet<string>();
        if (_catalog is not null)
            foreach (string pid in _world.Pearls.Select(q => q.ItemId).Concat(_world.Stands.Where(st => st.Kind == StandKind.Pearl).Select(st => st.ItemId)))
                if (_catalog.TryGet(pid, out var offered) && offered.Unlock is not null && !_recorder.Profile.SeenItems.Contains(ItemDef.PearlOf(pid))) fresh.Add(pid);
        _recorder.EnterLevel(_world, _id);
        // Back at the moment she left (the save keeps it, should she leave again before saving anew); else the level's
        // start is saved.
        if (moment is not null && !RestoreMoment(moment)) moment = null;
        if (_persist && !_debugRun) _world.BeginHollowMoonEncounter(_recorder.Profile, hollowMoonEncounter);
        await Breathe();
        if (lumenReward > 0)
        {
            _run.Shells += lumenReward;
            _runShells += lumenReward;
            Say($"All lumens freed: +{lumenReward} shells");
            _sfx.PlayPitched("bell_ring", 1.2f, -6f);
        }
        if (moment is null) SaveRun();
        await Breathe();
        if (_dbgMoment > 0f && _dbgMomentStart is null) _dbgMomentStart = RunRecord();
        _combat.Show(_world, _catalog, fresh);
        await Breathe();
        _currents.Clear(_camera);
        _pearlCalls.Clear();
        // (No kelp beds or abyss kelp under her plane since 0.233.0: decoration below it is not drawn, for the frame rate.)
        _abyss.Build(map, LookOf(map));
        await Breathe();
        _vases.Show(_world);
        await Breathe();
        _opticWalls.Show(_world);
        await Breathe();
        _specks.Clear();
        _flora.Show(_world);
        await Breathe();
        _pockets.Clear();
        _fauna.Clear();
        _biomeLandmarks.Clear();
        _vaults.Show(_world);
        await Breathe();
        _relics.Show(_world);
        await Breathe();
        // (An open level's sea has none yet: its window moves.)
        if (Sea is null && !map.Barren) _props.Show(_map);
        else
        {
            // (An open level's come with its tiles: TopDownMain.Sea.)
            _props.Clear();
        }
        await Breathe();
        _puffers.Show(_world);
        await Breathe();
        _reefFish.Show(_world);
        await Breathe();
        // Verification: `--clam-pearl=<id>` lays that pearl in the level's clam rooms.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--clam-pearl=")) is { } clamPearl)
            foreach (var pearl in _world.Pearls)
                if (_map.Pois.Exists(q => q.Kind == PoiKind.TreasureCave && q.Position == pearl.Position)) pearl.ItemId = clamPearl["--clam-pearl=".Length..];
        _clamRooms.Show(_world);
        await Breathe();
        _seals.Show(_world, _level);
        await Breathe();
        _geysers.Show(_world);
        await Breathe();
        _crackOpen = _world.ExitOpen ? 1f : 0f;
        _level.SetCrackOpen(_crackOpen);
        // The reef's holes: open as she finds them (a level put back keeps those she opened), the rest under sand.
        _holeOpen.Clear();
        for (int i = 0; i < _map.Holes.Count; i++)
        {
            _holeOpen.Add(_world.HoleOpen(i) ? 1f : 0f);
            _level.SetHoleOpen(i, _holeOpen[i]);
        }
        _combat.Visible = _boss.Visible = _puffers.Visible = true;
        _damage.Clear();
        _camera.SetBubbleLights(_combat.Lights, 0);
        SetupCorruption();
        await Breathe();
        _boss.Show(_world);
        await Breathe();
        // Verification: enter the specified phase with its full health segment, then fight normally.
        if (_dbgMoonPhase > 1 && _world.Boss is { HollowMoon: not null } moonBoss)
        {
            moonBoss.Phase = _dbgMoonPhase;
            moonBoss.Hp = moonBoss.MaxHp * (5 - _dbgMoonPhase) / 4f;
        }
        if (_bossHp is { } bossHp && _world.Boss is { } queen) queen.Hp = bossHp;
        _debugMap.SetMap(_map);
        await Breathe();
        // The Tab map spans the whole level, however big.
        _fullMap.MetresAcross = _map.Size + 4f;
        _fullMap.Center = new System.Numerics.Vector2(_map.Size / 2f);
        _fullMap.SetMap(_map, _world.SealedCaves);
        await Breathe();
        // Places are unknown ("?") until visited; she starts at the start.
        _visited.Clear();
        _visited.Add(_map.Pois.IndexOf(_map.Start));
        _fog.Reset(map.Samples);
        if (moment is not null)
        {
            foreach (int place in moment.Visited) _visited.Add(place);
            _fog.Load(moment.Fog);
            _levelTime = (float)moment.LevelTime;
        }
        _fullMap.Fog = _fog;
        _fullMap.Seen = _fog;
        _fullMap.Visited = _visited;
        _fullMap.Notes.Clear();
        _seedField.Text = _seed.ToString();
        // The level's title, for a moment as she arrives.
        var (title, where) = PlaceTitle();
        _hud.ShowTitle(title, where);
        // Heard through deeper water: more muffled.
        _sfx.SetDepth(Crossover.DepthOf(_id));
        // The Tab map's title: the level's template (else what the arrival card calls it), and where it is.
        _fullMap.Title = title;
        _fullMap.Subtitle = Crossover.Where(_id);
        GD.Print($"Top-down level {_seed} {Crossover.Where(_id)}{(_id.Lane > 0 ? $" (lane {_id.Lane})" : "")}: attempt {_map.Attempt + 1}, {ms} ms, {_map.Pois.Count} POIs{(_map.HasBoss ? ", boss" : "")}, {_map.Canopies.Count} canopy pieces, {_map.Decor.Count} decor{(_world.Options.Adventure ? $", {_world.Leaks.Count} leaks, {_world.ReefFish.Count} fish, {_world.Murklings.Count} murklings ({_world.Murklings.Count(m => m.Prime)} prime)" : "")}");
        PrepareHoles();
    }

    /// <summary>
    /// The level's title and what lies over it, as she arrives: what the level is about (its template's name,
    /// DESIGN-TOPDOWN §4.1; the default template has none), else the depth's name on its first level, else the level;
    /// where it is over it (a new depth's first level names the depth too). On the open reef: Lantern Bay in the bay's
    /// water, else her zone and its area level; a leak cave, under its zone's name.
    /// </summary>
    (string Title, string Where) PlaceTitle() => PlaceTitle(_map, _id, _world.Player.Position);

    /// <param name="at">Where she is (her habitat names the level), if known.</param>
    public static (string Title, string Where) PlaceTitle(LevelMap map, LevelId id, System.Numerics.Vector2? at = null)
    {
        if (map.SilentApproach || map.FinalArena) return (ReefLook.Of(id).Name, Crossover.Where(id));
        if (at is { } her && map.HabitatAt(her) is { } habitat) return (habitat.Name, Crossover.Where(id));
        // (A crossover level's place is its biome, CROSSOVER.md §8.)
        string place = map.Templated ? Biomes.Name(map.Biome) : ReefLook.For(id.Depth).Name;
        string title = map.Template is { Name.Length: > 0 } template ? template.Name : id.Level == 1 ? place : $"Level {id.Level}";
        return (title, id.Level == 1 ? $"{place} · {Crossover.Where(id)}" : Crossover.Where(id));
    }

    /// <summary>The dive's caption as it loads (DiveCaption): where she dives (its level's own title once it is shaped), and her name, her dive and what she banked.</summary>
    public static void FillDiveCaption(DiveCaption caption, Jelly jelly, LevelId id, LevelMap? map)
    {
        var (title, where) = map is not null ? PlaceTitle(map, id) : (ReefLook.For(id.Depth).Name, Crossover.Where(id));
        caption.Fill(title, where, new[]
        {
            jelly.Name.ToUpperInvariant(),
            jelly.Dive is null ? $"Dive {jelly.Dives + 1} · down into the reef" : "Back into the dive",
            $"Banked {jelly.Passives.Count} pearls · {jelly.Shells} shells",
        });
    }

    /// <summary>
    /// She is her jelly: her pearls (a new jelly's first, the run's starting ones), her level, experience and skill
    /// points, her shells; full of health.
    /// </summary>
    void LoadJelly(Jelly jelly)
    {
        // Her look: her bell and arms, her glow (her light, her shots), her tentacle tips, her gonads' shape.
        InkDeep.Game.Fx.HerColor.SetLook(jelly.Look);
        bool fresh = jelly.Played.Length == 0 && jelly.Passives.Count == 0;
        foreach (string id in fresh ? PlaneRun.StartingPearls : jelly.Passives.ToArray())
            if (_catalog?.Contains(id) == true) _run.Add(id);
        // The starter pearls she bought at the well for this dive.
        foreach (string id in jelly.Starters)
            if (_catalog?.Contains(id) == true) _run.Add(id);
        jelly.Starters.Clear();
        LoadGrowth(0f, jelly.Growth);
        _run.Refresh();
        _run.Hp = _run.MaxHp;
        _run.Shells = jelly.Shells;
    }

    /// <summary>
    /// One frame of the ride: she gathers speed with the current and is lifted off the floor, and the place dissolves round
    /// where she was, its life fading with it, until only water and streaming snow are left. Through an opening she swims
    /// on into its dark instead, the screen going black, her loader turning in it while the place beyond is made. Once the
    /// next place is made (and the ride has run its least), she arrives.
    /// </summary>
    void StepRide(float dt)
    {
        _rideTime += dt;
        float t = _rideTime;
        var p = _world.Player;
        p.PrevPosition = p.Position;
        float lift;
        bool through = RideBlack;
        float dark = _rideDoor is null ? FloorDark : DoorDark;
        if (_rideDoor is { } door)
        {
            // On into its dark at the pace she came in, the screen going black round her.
            var next = p.Position + _rideDir * DoorSpeed * dt;
            if (door.Measure(next).In < Doorway.Depth - 0.4f) p.Position = next;
            p.Velocity = _rideDir * DoorSpeed;
            lift = 0f;
            _blackout.Set(Ease(t / DoorDark), loading: _rideTask is not { IsCompleted: true });
        }
        else if (_rideWay is RideWay.Down or RideWay.Up)
        {
            // Down a hole she sinks into its dark, slowing; up an upwelling she is lifted away; the screen going black.
            p.Velocity *= Mathf.Exp(-3f * dt);
            var next = p.Position + p.Velocity * dt;
            if (_world.Clear(next, _world.Radius)) p.Position = next;
            lift = (_rideWay == RideWay.Down ? -FloorSink : RideLift * 1.5f) * Ease(t / FloorDark);
            _blackout.Set(Ease(t / FloorDark), loading: _rideTask is not { IsCompleted: true });
        }
        else
        {
            float speed = RideSpeed * Ease(t / 0.6f);
            p.Position += _rideDir * speed * dt;
            p.Velocity = _rideDir * speed;
            lift = RideLift * Ease(t / 0.8f);
        }
        _bell.DiveDepth = -lift;
        _bell.Sync(_world, 1f, dt);
        SyncLantern();
        var focus = new Vector3(p.Position.X, LevelMap.SwimBand + lift, p.Position.Y);
        TrackCamera(focus, dt);
        if (!through)
        {
            var from = new Vector2(_rideFrom.X, _rideFrom.Y);
            float radius = Mathf.Lerp(-3f, 160f, Mathf.Pow(Ease(t / 1.6f), 1.5f));
            _level.SetPortal(from, radius, 1);
            float stay = 1f - Ease(t / 1.2f);
            FadeLevelLife(from, radius, stay);
            _arrows.DiveOut(Ease(t / 0.9f));
        }
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (t < (through ? dark : RideLeast) || _rideTask is not { IsCompleted: true } task) return;
        _rideTask = null;
        _riding = false;
        if (task.IsFaulted)
        {
            GD.PushError(task.Exception?.ToString());
            _blackout.Set(0f, loading: false);
            return;
        }
        // Out of the dark (an opening, a hole, an upwelling) the black lifts as she arrives; down a hole she settles
        // straight down into the floor below.
        _arriveBlack = RideBlack;
        if (_rideWay == RideWay.Down) _rideDir = System.Numerics.Vector2.Zero;
        var shape = task.Result;
        var landing = _rideArrive?.Invoke(shape.Map);
        _rideDoor = null;
        // Out of an opening she swims out on her plane, the way out of it; else she comes down from above.
        _arriveDoor = landing?.Through;
        if (_arriveDoor is { } outOf) _rideDir = -outOf.Into;
        _bell.DiveDepth = _arriveDoor is null ? -LevelMap.LevelDrop : 0f;
        ShowLevel(shape, keepRun: true, (long)(t * 1000f), landing?.At);
        _closeBehind = -1;
        foreach (var view in LevelLife) ResetFade(view);
        ResetFade(_level);
        _arrows.Arrive();
        _portalsArmed = false;
        _arriving = true;
        _arriveTime = 0f;
        if (_captureDir is not null) GD.Print($"Ride arrives at frame {_frame}");
    }

    /// <summary>
    /// She comes down into the new place from above, still carried the way the current took her, the place opening out
    /// round her (or swims out of its opening's dark the way she swam in, the black lifting); then she settles in its
    /// water and is hers to swim.
    /// </summary>
    void StepArrive(float dt)
    {
        _arriveTime += dt;
        float k = Ease(_arriveTime / ArriveSeconds);
        float drop = _arriveDoor is null ? LevelMap.LevelDrop * (1f - k) : 0f;
        _bell.DiveDepth = -drop;
        var p = _world.Player;
        var drift = _rideDir * (ArriveDrift * (1f - k) * dt);
        p.PrevPosition = p.Position;
        if (_world.Clear(p.Position + drift, _world.Radius)) p.Position += drift;
        p.Velocity = _rideDir * ArriveDrift * (1f - k);
        _bell.Sync(_world, 1f, dt);
        SyncLantern();
        TrackCamera(Focus(1f) + Vector3.Up * (drop * 0.5f), dt);
        // Out of an opening's dark the place is all there, the black lifting off it; else it opens out round her.
        if (_arriveBlack) _blackout.Set(1f - Ease(_arriveTime / DoorLight), loading: false);
        else _level.SetPortal(new Vector2(p.Position.X, p.Position.Y), Mathf.Lerp(0f, 160f, Mathf.Pow(Ease(_arriveTime / ArriveSeconds), 1.5f)), 2);
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (_arriveTime < ArriveSeconds) return;
        _arriving = false;
        _arriveDoor = null;
        _blackout.Set(0f, loading: false);
        _bell.DiveDepth = 0f;
        _hud.Diving = false;
        _level.SetPortal(Vector2.Zero, 0f, 0);
        p.Velocity = _rideDir * ArriveDrift * 0.5f;
        if (_closeBehind >= 0)
        {
            _world.ShutMouths.Add(_closeBehind);
            _closeBehind = -1;
            ShowMouths();
            _sfx.PlayPitched("snap", 0.5f, -8f);
        }
    }

    /// <summary>A region's cave mouths as they stand: the open ones dark with the Leak, the shut ones closed with rock.</summary>
    void ShowMouths()
    {
        // (A dive's leak caves weep the Leak's ink, every one: docs/DIVE.md §6.)
        // (A labyrinth's mouth has no ink about it: nothing of the Leak's lies behind it.)
        _portals.Show(_map, _world.ShutMouths, Enumerable.Range(0, _map.Mouths.Count).Select(i => _map.LeakMouth(i) ? ReefTuning.MostDanger : 0).ToList());
        _level.ShutDoors(_world.ShutMouths);
    }

    /// <summary>Verification: the autopilot's way to the exit.</summary>
    void Route()
    {
        _route = _autopilot ? LevelValidator.ShortestPath(_map, _world.Player.Position, _map.Exit.Position, clearance: 1f) : new();
        _routeProgress = 0;
    }

    /// <summary>Forgets the levels below (a new run, a regenerated level).</summary>
    void DropBelow()
    {
        _holeShapes.Clear();
        _diveHole = -1;
        DropBelowView();
    }

    /// <summary>Takes the level below away from under its hole (its shape kept).</summary>
    void DropBelowView()
    {
        _belowHole = -1;
        _below?.QueueFree();
        _below = null;
        _belowMap = null;
        _belowCorruption = null;
        _belowCorruptionMap = null;
    }

    /// <summary>
    /// The level below is ready: shown under this one, its start right under the hole and a level's drop down, drawn only
    /// through the shaft (under a boss level's Crack, the Crack's glow fills it until the boss is freed).
    /// </summary>
    void ShowBelow(LevelShape shape, int at, bool slide = false)
    {
        _belowHole = at;
        _belowShape = shape;
        _belowMap = shape.Map;
        _below = new LevelView();
        AddChild(_below);
        Timed("below.Show", () => _below.Show(shape, below: true));
        if (slide)
        {
            // The next slice of the same reef, under this one in the sea's own coordinates: hidden while the cut sweeps
            // down to it through this level's reef, then it takes over the reef where it stands.
            var shift = shape.SeaOrigin - _seaW;
            _belowOffset = new Vector3(shift.X, 0f, shift.Y);
            _below.Place(_belowOffset, _origin + new Vector2(shift.X, shift.Y));
            _below.Visible = false;
        }
        else
        {
            var hole = HoleCenter(at);
            var start = shape.Map.Start.Position;
            float drop = shape.Map.FinalArena ? RunFinale.Drop : LevelMap.LevelDrop;
            _belowOffset = new Vector3(hole.X - start.X, -drop, hole.Y - start.Y);
            _below.Place(_belowOffset, _origin + new Vector2(_belowOffset.X, _belowOffset.Z));
            _below.SetPortal(new Vector2(hole.X, hole.Y), BelowPortal, 2);
        }
        // Prepare the floor's ink for the dive.
        if (PlaneOptions.Default.Corruption && !shape.Map.Barren)
        {
            var map = _belowCorruptionMap = shape.Map;
            _belowCorruption = Task.Run(() => CorruptionField.ForMap(map));
        }
    }

    /// <summary>Show the new level's corruption texture and creatures.</summary>
    void SetupCorruption()
    {
        _vapour.Clear();
        _lastHp = -1f;
        _corruptTex = _world.Corruption is { } field ? new CorruptionTexture(field) : null;
        _level.SetCorruption(_corruptTex?.Texture);
        _blight.Show(_world);
        _adventure.Show(_world);
        _crab.Show(_world);
        _springs.Show(_world);
    }

    /// <summary>Update the corruption texture, cleansing effects and creatures.</summary>
    void SyncCorruption(float dt, float alpha)
    {
        if (_world.Corruption is { } field && _corruptTex is not null)
        {
            _corruptTex.Update(field, dt);
            _vapour.FromField(_corruptTex, _world.Map);
        }
        // Her own corruption clearing (a spring, or any healing) steams off her.
        float hp = _world.Player.Hp, max = _world.Run.MaxHp;
        if (_lastHp >= 0f && hp > _lastHp && max > 0f) _vapour.FromHer(Focus(alpha), (hp - _lastHp) / max);
        _lastHp = hp;
        _vapour.Tick(dt, _camera.Camera);
        if (_dbgElite && _world.Tick > 30) DebugElites();
        if (_dbgDormant && _world.Tick > 30) DebugDormant();
        _blight.Sync(_world, dt, _camera.Camera);
        _camera.SetPulls(_blight.Pulls, _blight.PullDirections, _blight.PullCount);
        _bars.Visible = _damage.Visible = _hudRoot.Visible;
        _bars.Sync(_world, _camera.Camera, _blight);
        _adventure.Sync(_world, dt, _camera);
        _crab.Sync(_world, dt);
        // A regular way down has no seabed; on the dive itself the level below takes over.
        _holeShown = Mathf.MoveToward(_holeShown, _map.HasBoss || _diving ? 0f : 1f, dt * 2f);
        // (A template level's ways down are its holes, the ground fading into the deep as it falls into each.)
        _camera.SetHoles(_map.DiveAnywhere ? _map.Holes.Select(h => (h.Shaft.Center, HoleDark)).ToList() : new[] { (_map.Exit.Position, _map.Exit.Radius) }, _holeShown, _map.DiveAnywhere ? HoleShade : 1f);
        if (_dbgLeakHits > 0 && _world.Leaks.Count > 0)
        {
            _world.Leaks[0].Light = Mathf.Min(_dbgLeakHits, _world.Leaks[0].StapleCount - 1) * AdventureTuning.StapleSeconds + 0.01f;
            _world.Leaks[0].Since = 0f;
        }
        CheckUpgrade();
        _springs.Sync(dt, _camera.Camera, Focus(alpha) with { Y = LevelMap.SwimBand }, _world);
        _fullMap.FillSprings(_world);
    }

    /// <summary>Verification: start somewhere interesting.</summary>
    /// <summary>Verification (--at=kelp): the sea point on her plane with the most Kelp Forest strands within 4 m, near her start.</summary>
    System.Numerics.Vector2? ThickestGrove(FiniteReef reef, OpenSea sea)
    {
        var her = _world.Player.Position + _seaW;
        float plane = sea.Slice * ReefField.Band;
        var strands = new List<KelpStrand>();
        int tx = (int)MathF.Floor(her.X / ReefField.Tile), tz = (int)MathF.Floor(her.Y / ReefField.Tile);
        for (int z = tz - 1; z <= tz + 1; z++)
        for (int x = tx - 1; x <= tx + 1; x++)
            strands.AddRange(KelpForest.Grow(reef, x, z, sea.ReefSeed).Where(s => s.Top < plane + 18f && s.Bottom > plane));
        return strands.Count == 0 ? null
            : strands.MaxBy(s => strands.Count(o => System.Numerics.Vector2.DistanceSquared(o.Root, s.Root) < 16f)).Root;
    }

    void PlaceAt(string? where)
    {
        _pictured = where;
        _dbgSecret = false;
        // A reef boss can be outside the initial streaming window used by the capture run.
        if (where is "boss-near" or "boss-wide" && !_world.HasArena && Sea is { Finite: not null, Arena: { } arena })
        {
            var shift = WindowFor(arena.At) - _seaW;
            if (shift != System.Numerics.Vector2.Zero) ShiftSea(shift);
        }
        System.Numerics.Vector2? at = where switch
        {
            // Under the level's first shortcut tunnel's roof, and at the chamber at its one end ("tunnel-mouth").
            "tunnel" => _map.Canopies.Where(c => c.Kind == CanopyKind.TunnelRoof).Select(c => (System.Numerics.Vector2?)c.Center).FirstOrDefault(),
            "tunnel-mouth" => _map.Canopies.Where(c => c.Kind == CanopyKind.TunnelRoof).Select(c => (System.Numerics.Vector2?)_map.Corridors[c.Corridor].Points[0]).FirstOrDefault(),
            "arch" => _map.Canopies.Where(c => c.Kind == CanopyKind.Arch).Select(c => (System.Numerics.Vector2?)c.Center).FirstOrDefault(),
            // Down the corridor from the level's first arch, clear of it (captures of the arch itself).
            "arch-near" => _map.Canopies.Where(c => c.Kind == CanopyKind.Arch)
                .Select(c => (System.Numerics.Vector2?)(c.Center + new System.Numerics.Vector2(-c.Axis.Y, c.Axis.X) * (c.HalfWidth + 6f))).FirstOrDefault(),
            "cave" => _map.Caves.Select(c => (System.Numerics.Vector2?)(c.Mouth + c.Facing * 5f)).FirstOrDefault(),
            "exit" => _map.Exit.Position + new System.Numerics.Vector2(0f, _map.Exit.Radius + 3f),
            "hole" => _map.Exit.Position,
            "biome-site" => BiomeSiteArrival(),
            // By a habitat's landmark of that kind (biome-site=SunkenTreasury: captures of its habitat).
            _ when where is { } w2 && w2.StartsWith("biome-site=") => BiomeSiteArrival(w2["biome-site=".Length..]),
            _ when where?.StartsWith("spot") == true => PictureSpot(where),
            // Shining into a funnel from a side of it (side0n: the first, from the north; also s, e, w).
            _ when where is { Length: 6 } && where.StartsWith("side") => FunnelSide(where[4] - '0', where[5]),
            // By the Spore Grottos' nearest cap.
            "spore" => _world.Spores.OrderBy(s => System.Numerics.Vector2.Distance(s.Position, _map.Start.Position)).Select(s => (System.Numerics.Vector2?)(s.Position - new System.Numerics.Vector2(0f, 3f))).FirstOrDefault(),
            // Before the charge stone nearest her start, a few metres out from its wall.
            "charge" => _world.ChargeStones.OrderBy(c => System.Numerics.Vector2.Distance(c.Position, _map.Start.Position)).Select(c => (System.Numerics.Vector2?)(c.Position + c.Out * 3f)).FirstOrDefault(),
            // Over a reef's holes left to right (hole0 the leftmost), or a few metres south of one (rim0…).
            _ when where is { } w0 && w0.StartsWith("hole") && int.TryParse(w0[4..], out int k) && k >= 0 =>
                Sea is { Finite: not null } reef && k < reef.DiveSites.Count ? reef.DiveSites[k] - _seaW
                : k < _map.Holes.Count ? _map.Holes[k].Shaft.Center : null,
            _ when where is { } w1 && w1.StartsWith("rim") && int.TryParse(w1[3..], out int r) && r >= 0 && r < _map.Holes.Count => _map.Holes[r].Shaft.Center + new System.Numerics.Vector2(0f, 7f),
            // Six metres out from a region's first cave mouth, or a leak cave's way out (with --dbg-steer she swims into it).
            "mouth" => _map.Mouths.Count > 0 ? _map.Mouths[0].At - _map.Mouths[0].Into * 6f : null,
            "way" => _map.Way is { } way ? way.At - way.Into * 6f : null,
            // (0.385.0) In the Kelp Forest's thickest grove near her start, or just west of it (with --dbg-steer=1,0 she
            // swims straight through it).
            "kelp" or "kelp-west" when Sea is { Finite: { } forest } kelpSea && ThickestGrove(forest, kelpSea) is { } grove =>
                grove - _seaW - (where == "kelp-west" ? new System.Numerics.Vector2(8f, 0f) : System.Numerics.Vector2.Zero),
            // Just west of the biggest kelp bed (with --dbg-steer=1,0 she swims straight through it).
            "kelp-west" => _map.Kelp.OrderByDescending(k => k.Roots.Count).Select(k => (System.Numerics.Vector2?)(k.Center - new System.Numerics.Vector2(k.Radius + 2f, 0f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // In the biggest kelp bed, a little in from its edge.
            "kelp" => _map.Kelp.OrderByDescending(k => k.Roots.Count).Select(k => (System.Numerics.Vector2?)(k.Center + new System.Numerics.Vector2(k.Radius * 0.5f, 0f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Just outside Queen Clam's arena, in water that leads in.
            "boss" => Enumerable.Range(0, 24).Select(i => i * Mathf.Tau / 24f)
                .Select(a => (System.Numerics.Vector2?)(_map.Exit.Position + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (_map.Exit.Radius + 2.5f)))
                .FirstOrDefault(q => q is { } v && _world.Clear(v, 0.8f) && _world.LineOfSight(v, _map.Exit.Position)),
            // Inside Queen Clam's arena: the fight starts at once.
            "arena" => _world.HasArena ? _world.ArenaCenter + new System.Numerics.Vector2(0f, _world.ArenaRadius * 0.55f) : null,
            // Close in front of the boss (captures of its body).
            "boss-near" => _world.HasArena ? _world.ArenaCenter + new System.Numerics.Vector2(0f, 6.5f) : null,
            // The same encounter from lower in the arena, leaving room for the walls in a capture.
            "boss-wide" => _world.HasArena ? _world.ArenaCenter + new System.Numerics.Vector2(-3.8f, 11f) : null,
            // Out from the first bubble vault, facing it (--dbg-vault shines at it).
            // By the light shrine, and on it (it gives its pearl).
            "relic" => _world.Relics.Where(r => !r.InStartCave).Select(r => (System.Numerics.Vector2?)(r.Position + new System.Numerics.Vector2(0f, 3f))).FirstOrDefault(),
            "relic-on" => _world.Relics.Where(r => !r.InStartCave).Select(r => (System.Numerics.Vector2?)r.Position).FirstOrDefault(),
            // In front of the Ruins' first dart trap, in its line (it fires at her).
            "dart" => _world.DartTraps.Select(t => (System.Numerics.Vector2?)(t.Position + t.Facing * 5f)).FirstOrDefault(),
            // Before the Kelp Forest's first curtain, facing it (with --fire her beam parts it).
            "curtain" => _world.Curtains.Select(c => (System.Numerics.Vector2?)(c.Rock.Center - c.Rock.Facing * 4f)).FirstOrDefault(),
            "vault" => _world.Vaults.Where(v => !v.Suppressed).Select(v => (System.Numerics.Vector2?)(v.Position - v.Wall * 2.5f)).FirstOrDefault(),
            // (A reef's shop has no cave: in its chamber, 2.5 m toward its tunnel from the stands.)
            "shop" => _map.Caves.Where(c => _map.Pois[c.Poi].Kind == PoiKind.Shop).Select(c => (System.Numerics.Vector2?)(c.Mouth - c.Facing * 1.5f)).FirstOrDefault()
                ?? (Sea is { Finite: { } reef } sea ? reef.Places(sea.Slice).Where(p => p.Kind == PoiKind.Shop)
                    .Select(p => (System.Numerics.Vector2?)(p.At - _seaW + (p.Facing ?? System.Numerics.Vector2.Zero) * 2.5f)).FirstOrDefault() : null),
            // Out along the shop's passage, facing its gateway.
            // Inside a Crab Deal room, its fake wall already down.
            "crab" => _world.Seals.Where(x => x.Rock.Fake).Select(x =>
            {
                _world.DebugOpenSeal(x);
                _level.Slide(x.Rock.Center);
                foreach (var e in _world.Events) _seals.OnEvent(_world, e);
                return (System.Numerics.Vector2?)(_map.Caves[x.Rock.Cave].Mouth - x.Facing * 3f);
            }).FirstOrDefault() ?? (_world.CrabAt is { } crab ? crab + new System.Numerics.Vector2(0f, 4f) : null),
            "deal" => _world.Stands.Where(s => s.Kind == StandKind.Deal && !s.Sold).Select(s => (System.Numerics.Vector2?)s.Position).FirstOrDefault(),
            "shop-out" => _map.Caves.Where(c => _map.Pois[c.Poi].Kind == PoiKind.Shop).Select(c => (System.Numerics.Vector2?)(c.Mouth + c.Facing * 6f)).FirstOrDefault(),
            // Just outside the murklings' brood (0.251.0).
            "brood" => _world.BroodAt is { } brood ? brood + new System.Numerics.Vector2(0f, MurkHabitatTuning.BroodRadius + 3f) : null,
            // Beside the level's light spring, if it has one.
            "spring" => _world.Springs.Select(sp => (System.Numerics.Vector2?)(sp.Position + new System.Numerics.Vector2(0f, SpringTuning.Radius + 1.5f))).FirstOrDefault(),
            "spring-in" => _world.Springs.Select(sp => (System.Numerics.Vector2?)sp.Position).FirstOrDefault(),
            // Outside its cave, before the tunnel's mouth.
            "spring-out" when Sea is { Finite: { } finite } sea && finite.Well(sea.Slice) is { } cave => cave.Mouth - System.Numerics.Vector2.Normalize(cave.At - cave.Mouth) * 1.5f - _seaW,
            // A few metres south of a tall wall facing her (captures of its face).
            "wall" => Enumerable.Range(0, 70 * 70).Select(i => new System.Numerics.Vector2(i % 70 * 2f, i / 70 * 2f))
                .Where(v => _world.Clear(v, 1f) && _map.HeightAt(v - new System.Numerics.Vector2(0f, 5f)) > 4f && _map.HeightAt(v - new System.Numerics.Vector2(0f, 3f)) < 0f)
                .Select(v => (System.Numerics.Vector2?)v).FirstOrDefault(),
            // Where the rock stands between her and the camera (captures of the cutout): the first such open spot (with
            // --dbg-hidden2, the 41st).
            "hidden" => Enumerable.Range(0, 70 * 70).Select(i => new System.Numerics.Vector2(i % 70 * 2f, i / 70 * 2f))
                .Where(v => _world.Clear(v, 0.5f) && _level.Hides(new Vector3(v.X, LevelMap.SwimBand, v.Y), new Vector3(v.X, LevelMap.SwimBand, v.Y) + CameraRig.ViewOffset(CameraRig.Distance)))
                .Select(v => (System.Numerics.Vector2?)v).Skip(OS.GetCmdlineUserArgs().Contains("--dbg-hidden2") ? 40 : 0).FirstOrDefault(),
            // Beside the level's first bubble geyser.
            "geyser" => _world.Director.Geysers.Count > 0 ? _world.Director.Geysers[0] + new System.Numerics.Vector2(0f, 3f) : null,
            "secret" when _map.SecretChamber is { } chamber => chamber.Outside - chamber.Inward * 1.3f - _seaW,
            "secret-in" when _map.SecretChamber is { } chamber => chamber.Centre - _seaW,
            // Some metres south of the level's first dormant light bomb.
            "dormant-bomb" => _world.LightBombs.Where(b => b.Dormant).Select(b => (System.Numerics.Vector2?)(b.Position + new System.Numerics.Vector2(0f, 4f))).FirstOrDefault(),
            // Out in front of a streamed reef's own clam, eight metres off the rock it stands against.
            "reef-clam" when Sea is { Finite: not null } sea => sea.Places.In(new System.Numerics.Vector2(-1e6f), new System.Numerics.Vector2(1e6f)).Where(q => q.Kind == PoiKind.TreasureCave)
                .Select(q => (System.Numerics.Vector2?)(q.At + (q.Facing ?? -System.Numerics.Vector2.UnitX) * 8f - _seaW)).FirstOrDefault(),
            // Among the clues before one of a reef level's own places (FiniteReef.Clues).
            "reef-shop" or "reef-nest" or "reef-crab" when Sea is { Finite: { } finite } sea => ClueStart(finite, sea.Slice, where switch { "reef-shop" => PoiKind.Shop, "reef-nest" => PoiKind.Nest, _ => PoiKind.CrabDeal }),
            // Out in front of a secret room's sealed way in.
            "secret" => _map.WeakRocks.Where(r => r.Kind == SealKind.Secret).Select(r => (System.Numerics.Vector2?)(r.Center + LevelView.SealFacing(_map, r) * (r.Thick + 5f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Outside the boss arena's first way in, that wall already down; she swims in through it (so a barred arena shuts
            // it behind her).
            "gate" => _world.Seals.Where(x => x.Kind == SealKind.Boss).Select(x =>
            {
                while (_world.LeaksOpen > 0) _world.DebugSealLeak();
                while (!x.Open) _world.DebugStrikeSeal(x);
                _level.Slide(x.Rock.Center);
                foreach (var e in _world.Events) _seals.OnEvent(_world, e);
                return (System.Numerics.Vector2?)(x.Rock.Center + x.Facing * (x.Rock.Thick + 4f));
            }).FirstOrDefault(),
            // Before the level's secret room's mouth (or inside its pocket), its wall already down.
            "secret-in" => _world.Seals.Where(x => x.Kind == SealKind.Secret).Select(x =>
            {
                while (!x.Open) _world.DebugStrikeSeal(x);
                _level.Slide(x.Rock.Center);
                foreach (var e in _world.Events) _seals.OnEvent(_world, e);
                return (System.Numerics.Vector2?)(x.Rock.Cave >= 0 ? _map.Caves[x.Rock.Cave].Chambers[0].Center : x.Rock.Center + x.Facing * (x.Rock.Thick + 4f));
            }).FirstOrDefault(),
            // In a labyrinth: at its heart.
            "heart" => _map.Labyrinth ? _map.Pois.Where(p => p.Kind == PoiKind.Secret).Select(p => (System.Numerics.Vector2?)p.Position).FirstOrDefault() : null,
            // In front of the first sealed wall of any kind (the boss's, on a boss level).
            "seal" => _map.WeakRocks.OrderByDescending(r => r.Kind).Select(r => (System.Numerics.Vector2?)(r.Center + LevelView.SealFacing(_map, r) * (r.Thick + 5f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Beside the level's first flounder (south of it, in sight); "hearth": it is a Hearthguard, and she in its reach;
            // "hearth-far": just out of its reach, where it shimmies.
            "flounder" or "hearth" or "hearth-far" => _world.Flounders.SelectMany(f =>
            {
                if (where != "flounder" && !f.Corrupted) _world.DebugTurnFlounder(f);
                float off = where switch { "hearth" => 2.4f, "hearth-far" => 4.5f, _ => 4f };
                return Enumerable.Range(0, 16).Select(k => (System.Numerics.Vector2?)(f.Home + new System.Numerics.Vector2(MathF.Sin(k * 0.39f), MathF.Cos(k * 0.39f)) * off));
            }).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // A few metres off the level's first Thumpsquirt.
            // A few metres off the level's first Inkwarden.
            // In front of the level's first Lashjaw, in its reach.
            // A few metres south of the first Blightroot, in sight of it.
            // In a Blightroot's hammer reach (its swing comes at her).
            "root-near" => _world.Blightroots.SelectMany(r => Enumerable.Range(0, 16).Select(k => (System.Numerics.Vector2?)(r.Position + new System.Numerics.Vector2(MathF.Cos(k * 0.39f), MathF.Sin(k * 0.39f)) * 2.2f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "root" => _world.Blightroots.Select(r => (System.Numerics.Vector2?)(r.Position + new System.Numerics.Vector2(0f, 6f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "lashjaw" => _world.Lashjaws.Select(l => (System.Numerics.Vector2?)(l.Position + l.Facing * 6f)).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "warden" => _world.Inkwardens.Select(w => (System.Numerics.Vector2?)(w.Position + new System.Numerics.Vector2(0f, 7f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "thump" => _world.Thumpsquirts.Select(t => (System.Numerics.Vector2?)(t.Position + new System.Numerics.Vector2(0f, 8f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Just outside the level's first den with a heart (else any den), in its nave's mouth.
            "den" => _world.Dens.OrderByDescending(d => d.Heart != DenHeart.None).Select(d => (System.Numerics.Vector2?)(d.At + new System.Numerics.Vector2(0f, d.Radius + 3f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // A few metres south of the level's first Blotter.
            "blotter" => _world.Blotters.Select(b => (System.Numerics.Vector2?)(b.Position + new System.Numerics.Vector2(0f, 3.4f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // A few metres out before the level's first leak, facing it.
            "leak" => _world.Leaks.Select(v => (System.Numerics.Vector2?)(v.Position + new System.Numerics.Vector2(0f, 4f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // On the level's first leak (with --dbg-sealvent, a leak cave's upwelling then carries her out).
            "leak-on" => _world.Leaks.Select(v => (System.Numerics.Vector2?)v.Position).FirstOrDefault(),
            "cache" => _map.Pois.Where(p => p.Kind == PoiKind.ShellCache).Select(p => (System.Numerics.Vector2?)p.Position).FirstOrDefault(),
            // A few metres from the first shell cache, its shells still lying there (captures of them).
            "cache-near" => _map.Pois.Where(p => p.Kind == PoiKind.ShellCache)
                .SelectMany(p => Enumerable.Range(0, 12).Select(k => p.Position + new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 12f), Mathf.Sin(k * Mathf.Tau / 12f)) * 6f))
                .Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Beside the first light room, in water that sees it (PlaneFlora.cs).
            "room" => _world.LightRooms.SelectMany(r => Enumerable.Range(0, 16).Select(k => r.Centre + new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 16f), Mathf.Sin(k * Mathf.Tau / 16f)) * (FloraTuning.Ring + 2.5f)))
                .Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Beside an animal (fauna=kind, else the first), three metres off it (PlaneFauna.cs).
            _ when where?.StartsWith("fauna") == true => _world.Fauna.Where(f => !where.Contains('=') || f.Kind.ToString().Equals(where[(where.IndexOf('=') + 1)..], System.StringComparison.OrdinalIgnoreCase))
                .SelectMany(f => Enumerable.Range(0, 12).Select(k => f.Home + new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 12f), Mathf.Sin(k * Mathf.Tau / 12f)) * 3f))
                .Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Facing the first mirror plate or lightglass pane, three metres off its face (PlaneOpticWalls.cs).
            "optic" or "mirror" or "lightglass" => OpticCaptureStart(where),
            // A few metres south of the first pot, in water that sees it.
            "vase" => _world.Vases.Select(v => (System.Numerics.Vector2?)(v.Position + new System.Numerics.Vector2(0f, 4f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Some metres south of the first clam (shut until her light reaches it), and on it (it opens, its pearl is touched).
            "clam" => _world.Clams.SelectMany(c => new[] { 9f, 7f, 5f }.Select(d => c.Position + new System.Numerics.Vector2(0f, d))).Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Some metres south of a template level's first hole down.
            "pit" => _map.Holes.SelectMany(h => new[] { 6.8f, 6f, 5f }.Select(d => h.Shaft.Center + new System.Numerics.Vector2(0f, d))).Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "clam-pearl" => _world.Clams.Select(c => (System.Numerics.Vector2?)c.Position).FirstOrDefault(),
            "mob" => _world.Mobs.Select(m => (System.Numerics.Vector2?)(m.Position + new System.Numerics.Vector2(0f, 7f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            // Outside the curse den's mouth, halfway down its tunnel, and at its end.
            // The open water nearest the west rim, to look past the square's edge.
            // Beside the first anemone, its clownfish in view.
            "fish" => _world.Anemones.Select(a => (System.Numerics.Vector2?)(a.Position + new System.Numerics.Vector2(0f, 3f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "tang" => _world.ReefFish.Where(f => f.Kind == ReefFishKind.BlueTang).Select(f => (System.Numerics.Vector2?)(f.Position + new System.Numerics.Vector2(0f, 2.5f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "school" => _world.Schools.Select(sc => (System.Numerics.Vector2?)(sc.Position + new System.Numerics.Vector2(0f, 2.5f))).FirstOrDefault(q => q is { } v && _world.Clear(v, 0.6f)),
            "edge" => Enumerable.Range(0, _map.Size).SelectMany(y => Enumerable.Range(0, _map.Size).Select(x => new System.Numerics.Vector2(x, y)))
                .Where(q => _world.Clear(q, 0.8f)).OrderBy(q => q.X).Select(q => (System.Numerics.Vector2?)q).FirstOrDefault(),
            // A point of the level's grid, "x,y" (metres).
            _ when where?.Split(',') is [var sx, var sy] && float.TryParse(sx, NumberStyles.Float, CultureInfo.InvariantCulture, out float ax)
                && float.TryParse(sy, NumberStyles.Float, CultureInfo.InvariantCulture, out float ay) => new System.Numerics.Vector2(ax, ay),
            _ => null,
        };
        if (at is not { } p) return;
        if ((where?.StartsWith("hole") == true || where is "secret" or "secret-in" or "reef-clam" or "reef-shop" or "reef-nest" or "reef-crab" or "dormant-bomb")
            && Sea is { Finite: not null } && !InWindow(p, 4f))
        {
            var shift = WindowFor(p + _seaW) - _seaW;
            ShiftSea(shift);
            p -= shift;
        }
        _world.Player.Position = _world.Player.PrevPosition = p;
        if (where == "vase") _dbgVase = _world.Vases.MinBy(v => System.Numerics.Vector2.DistanceSquared(p, v.Position));
        _dbgSecret = where is "secret" or "secret-in" && _map.SecretChamber is not null;
        _dbgBiomeSite = where?.StartsWith("biome-site") == true;
        if (_dbgBiomeSite)
        {
            var (title, depth) = PlaceTitle();
            _hud.ShowTitle(title, depth);
            _fullMap.Title = title;
        }
        if (where == "gate")
        {
            var toward = _world.ArenaCenter - p;
            _dbgSteer = new Vector2(toward.X, toward.Y).Normalized();
            _dbgGate = true;
        }
    }

    System.Numerics.Vector2? ClueStart(FiniteReef reef, int band, PoiKind kind)
    {
        var place = reef.Places(band).FirstOrDefault(p => p.Kind == kind);
        return place is null ? null : reef.Clues(band).Where(c => c.Place == kind).OrderBy(c => MathF.Abs(System.Numerics.Vector2.Distance(c.At, place.At) - 8f))
            .Select(c => (System.Numerics.Vector2?)(c.At - _seaW)).FirstOrDefault();
    }

    System.Numerics.Vector2? OpticCaptureStart(string target)
    {
        foreach (var wall in _world.OpticWalls)
        {
            if ((target == "mirror" && wall.Kind != OpticKind.Mirror) || (target == "lightglass" && wall.Kind != OpticKind.Lightglass)) continue;
            foreach (float side in new[] { 1f, -1f })
            {
                var at = wall.Centre + wall.Normal * (side * 3f) + wall.Axis;
                if (!_world.Clear(at, 0.6f) || !_world.LineOfSight(at, wall.Centre)) continue;
                _dbgOptic = wall;
                return at;
            }
        }
        return null;
    }

    Vector3 Focus(float alpha)
    {
        var p = System.Numerics.Vector2.Lerp(_world.Player.PrevPosition, _world.Player.Position, alpha);
        // Verification: `--dbg-follow=mob|fish|blotter|murkling` keeps the camera on the nearest pufferling (or Blotter, or
        // murkling) instead, and
        // `--dbg-follow=clownfish|bluetang|chromis` on the nearest reef fish of that kind.
        if (_follow is not null)
        {
            var from = p;
            System.Numerics.Vector2? at = _follow switch
            {
                "fish" => _world.Fish.OrderBy(f => System.Numerics.Vector2.Distance(f.Position, from)).Select(f => (System.Numerics.Vector2?)f.Position).FirstOrDefault(),
                "boss" => _world.Boss is { } b ? b.Position : null,
                "tunnel" => _map.Canopies.Where(c => c.Kind == CanopyKind.TunnelRoof).Select(c => (System.Numerics.Vector2?)c.Center).FirstOrDefault(),
                "root" => _world.Blightroots.OrderBy(r => System.Numerics.Vector2.Distance(r.Position, from)).Select(r => (System.Numerics.Vector2?)r.Position).FirstOrDefault(),
                "murkling" => _world.Murklings.Where(m => m.Alive && !m.Budding).OrderBy(m => System.Numerics.Vector2.Distance(m.Position, from)).Select(m => (System.Numerics.Vector2?)m.Position).FirstOrDefault(),
                "blotter" => _world.Blotters.OrderBy(b => System.Numerics.Vector2.Distance(b.Position, from)).Select(b => (System.Numerics.Vector2?)b.Position).FirstOrDefault(),
                "mob" => _world.Mobs.Where(m => m.Alive).OrderBy(m => System.Numerics.Vector2.Distance(m.Position, from)).Select(m => (System.Numerics.Vector2?)m.Position).FirstOrDefault(),
                _ => _world.ReefFish.Where(f => f.Kind.ToString().Equals(_follow, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => System.Numerics.Vector2.Distance(f.Position, from)).Select(f => (System.Numerics.Vector2?)f.Position).FirstOrDefault(),
            };
            if (at is { } q) p = q;
        }
        return new Vector3(p.X, LevelMap.SwimBand, p.Y);
    }

    string? _follow = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--dbg-follow="))?["--dbg-follow=".Length..];

    Vector2 _renderSizeFor;

    /// <summary>
    /// On a big window the 3D scene renders at about the pixel count of a 16:9 screen MaxRenderHeight tall and FSR
    /// upscales it (the reef's water blur hides the difference); the HUD draws at full size. Rechecked when the window
    /// changes size.
    /// </summary>
    void CapRenderScale()
    {
        var vp = GetViewport();
        var size = vp.GetVisibleRect().Size;
        if (size == _renderSizeFor) return;
        _renderSizeFor = size;
        float budget = _view.MaxRenderHeight * _view.MaxRenderHeight * 16f / 9f;
        float scale = _view.MaxRenderHeight <= 0 || size.X * size.Y <= budget ? 1f : Mathf.Sqrt(budget / (size.X * size.Y));
        vp.Scaling3DMode = scale < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        vp.Scaling3DScale = scale;
        vp.FsrSharpness = 0.4f;
    }

    /// <summary>
    /// Her light in the water (light_field.gdshaderinc): the horizon map round her light (the level sits at the origin
    /// while she plays it), where the light is, and how strongly the water scatters it — more in the murkier, darker
    /// depths, none as she turns head-down into a dive.
    /// </summary>
    void SyncLantern()
    {
        var at = _bell.LightPosition;
        float range = _bell.LightRange;
        _lantern.Update(_map, at, range);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_light_at"), new Vector4(at.X, at.Y, at.Z, range));
        // Her aura (the sim's): what is seen only in her light shows within it (her_reveal).
        if (_world is { } seen)
            RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_aura"), seen.Aura.Shining && _auraShown > 0.01f
                ? new Vector4(seen.Aura.Position.X, LevelMap.SwimBand, seen.Aura.Position.Y, seen.Aura.Range * _auraShown) : new Vector4(0f, -1000f, 0f, 0f));
        // Where her shots' light burns the corrupted (her_burn.gdshaderinc): the first few shots burning something, each
        // where it hangs and how far its light reaches.
        var burners = _world?.Burners;
        for (int i = 0; i < BurnLights; i++)
        {
            var light = burners is not null && i < burners.Count ? burners[i] : null;
            RenderingServer.GlobalShaderParameterSet(BurnLight[i], light is null ? new Vector4(0f, -1000f, 0f, 0f)
                : new Vector4(light.Position.X, LevelMap.SwimBand + 0.35f, light.Position.Y, PlaneWorld.ShotLightReach(light)));
        }
        float murk = 0.5f + Look.Fog;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_scatter"), OS.GetCmdlineUserArgs().Contains("--dbg-noscatter") ? 0f : 0.016f * _bell.LightEnergy / Mathf.Pow(_bell.Lantern, 1.3f) * murk * (1f - _bell.DiveTurn));
    }

    /// <summary>How many of her burning shots' lights the shaders sear with (her_burn0…3).</summary>
    const int BurnLights = 4;
    static readonly StringName[] BurnLight = { "her_burn0", "her_burn1", "her_burn2", "her_burn3" };

    /// <summary>Verification (--dbg-perf): uncapped, with frame costs printed every three seconds.</summary>
    bool _perf;
    double _perfClock, _perfProcess, _perfWorst;
    int _perfFrames, _perfHitches, _perfFightFrames, _perfDiveFrames;

    readonly Dictionary<string, (double Total, double Worst, long Bytes)> _perfCosts = new();
    int _gc0, _gc1, _gc2;
    long _allocated;
    TimeSpan _paused;

    void PerfAdd(string what, long start, long bytes)
    {
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        var (total, worst, sum) = _perfCosts.TryGetValue(what, out var c) ? c : (0.0, 0.0, 0L);
        _perfCosts[what] = (total + ms, Math.Max(worst, ms), sum + allocated);
    }

    /// <summary>Verification (--dbg-perf): a step of a hitch-prone moment (a chunk come, the window moved, a dive), timed and printed when it takes a millisecond or more.</summary>
    void Timed(string what, Action step)
    {
        if (!_perf)
        {
            step();
            return;
        }
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        step();
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (ms >= 1.0) GD.Print($"SPAN {what} {ms:0.0} ms");
    }

    bool PerfReport(double delta, bool skip)
    {
        if (skip) return false;
        _perfClock += delta;
        _perfFrames++;
        if (_world?.Boss?.Stage == BossStage.Fight && !_world.Defeated) _perfFightFrames++;
        if (_diving) _perfDiveFrames++;
        _perfWorst = Math.Max(_perfWorst, delta);
        if (delta > 1.0 / 30.0) _perfHitches++;
        _perfProcess += Performance.GetMonitor(Performance.Monitor.TimeProcess);
        if (_perfClock < 3.0) return false;
        var vp = GetViewport().GetViewportRid();
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        long allocated = GC.GetTotalAllocatedBytes();
        var paused = GC.GetTotalPauseDuration();
        GD.Print($"PERF gc {gc0 - _gc0}/{gc1 - _gc1}/{gc2 - _gc2} paused {(paused - _paused).TotalMilliseconds:0.0} ms alloc {(allocated - _allocated) / 1024} KB/s");
        (_gc0, _gc1, _gc2, _allocated, _paused) = (gc0, gc1, gc2, allocated, paused);
        GD.Print($"PERF fps {_perfFrames / _perfClock:0} | worst {1000.0 * _perfWorst:0.0} ms, {_perfHitches} over 33 ms | render cpu {RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp):0.00} ms gpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp):0.00} ms"
            + $" | draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} prims {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0}k objs {Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame)}"
            + $" | boss fight {_perfFightFrames}/{_perfFrames} frames | diving {_perfDiveFrames}/{_perfFrames} frames");
        // The costliest parts of a frame: average per frame, and the worst single one.
        GD.Print("  " + string.Join("  ", _perfCosts.OrderByDescending(kv => kv.Value.Total).Take(8).Select(kv => $"{kv.Key} {kv.Value.Total / _perfFrames:0.00}/{kv.Value.Worst:0.0}")));
        GD.Print("  alloc KB/s: " + string.Join("  ", _perfCosts.OrderByDescending(kv => kv.Value.Bytes).Take(10).Select(kv => $"{kv.Key} {kv.Value.Bytes / 1024}")));
        // (0.384.0) Each sub-viewport's own render time (the main viewport's above leaves them out): GPU / CPU ms.
        var views = GetTree().Root.FindChildren("*", "SubViewport", true, false);
        GD.Print("  viewports: " + string.Join("  ", views.OfType<SubViewport>().Select(v =>
        {
            var rid = v.GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(rid, true);
            return $"{v.Name}[{v.Size.X}x{v.Size.Y} {v.RenderTargetUpdateMode}] {RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid):0.00}/{RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid):0.00}";
        })));
        GD.Print($"  frame setup cpu {RenderingServer.GetFrameSetupTimeCpu():0.00} ms, process {1000.0 * _perfProcess / Math.Max(_perfFrames, 1):0.0} ms/frame");
        _perfCosts.Clear();
        _perfClock = _perfProcess = _perfWorst = 0;
        _perfFrames = _perfHitches = _perfFightFrames = _perfDiveFrames = 0;
        return true;
    }

    public override void _Process(double delta)
    {
        if (_booting)
        {
            StepBoot((float)delta);
            return;
        }
        // Her beam's fire roars while it burns a creature (not while paused, dying or diving).
        if (_sfx is not null && _world is not null)
        {
            _sfx.Burning(_world.BeamBurns && !Paused && !_world.Defeated && !_diving, (float)delta);
            // Her swimming while she moves; the danger loop louder with every exclamation mark, fading out once it clears.
            bool live = !Paused && !_world.Defeated && !_diving;
            _sfx.Banking(live && _world.Banking && !_readingChart && _transition == Transition.None, (float)delta);
            _sfx.Moving(live && _world.Player.Velocity.LengthSquared() > MovingSound * MovingSound, (float)delta);
            _sfx.Danger(live ? _world.Danger / (float)(DangerTuning.Steps - 1) : 0f, (float)delta);
        }
        if (!_perf)
        {
            ProcessFrame(delta);
            return;
        }
        // Verification: a frame that took long, with what the game's own code spent of it.
        // (The frame after a report carries the report's own printing, tens of milliseconds on Windows: not counted.)
        bool afterReport = _reported;
        if (delta > 1.0 / 30.0 && !afterReport) GD.Print($"HITCH {1000.0 * delta:0.0} ms; the frame before spent {_lastFrameMs:0.0} ms in the game's code");
        _reported = PerfReport(afterReport ? 0.0 : delta, afterReport);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        ProcessFrame(delta);
        _lastFrameMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    double _lastFrameMs;
    float _lastWardSound = -1f;
    bool _reported;

    void ProcessFrame(double delta)
    {
        _damageEdge.Step((float)delta);
        FitHud();
        StepHudIn((float)delta);
        _hud.ShowClock = _view.ShowClock;
        CapRenderScale();
        // F1, any time in a run: the debug menu.
        if (Input.IsActionJustPressed(InputSetup.DebugPanel) && _world is not null && _run is not null)
        {
            if (_debug.IsOpen) CloseDebug();
            else
            {
                if (_pause.Visible) _pause.Close();
                _debug.Open(_run, _catalog, _seed, _id, _floorFog, _world, _lightMap.Shown);
            }
        }
        if (_world is null)
        {
            if (_firstMap is { IsCompleted: true } first)
            {
                _firstMap = null;
                if (first.IsFaulted) GD.PushError(first.Exception?.ToString());
                else
                {
                    Timed("ShowLevel", () => ShowLevel(first.Result, keepRun: false, 0));
                    _transition = Transition.FadingOut;
                    _transitionTime = 0f;
                }
            }
            return;
        }
        float dt = (float)delta;
        StepPearlLook(dt);
        SyncPointer();
        SyncHaptics(dt);
        // Banners run on game time: they wait while paused and under a splash.
        if (!Paused && _transition == Transition.None && !_runEndSplash)
        {
            _achievementBanner.Step(dt);
            ItemDef? absorbing = null;
            if (_world?.Pearls.Find(q => q.Absorbing) is { } ritual && _catalog is not null && _catalog.TryGet(ritual.ItemId, out var item)) absorbing = item;
            _pearlBanner.Step(dt, absorbing, _achievementBanner.Busy);
            // A pearl near her (in a clam room, on a stand or loose): what it does, floating over it.
            var waiting = NearPearl();
            ItemDef? told = null;
            if (waiting is { } near) _catalog?.TryGet(near.Id, out told);
            _pearlHint.Step(dt, told, waiting is { } over ? _camera.Camera.UnprojectPosition(over.Over) : default);
        }
        if (_debugSay is { } said && _levelTime > 1f)
        {
            _debugSay = null;
            Say(said);
        }
        if (_debugAward is { } award && _achievementData is not null && _achievementData.TryGet(award, out var shown))
        {
            // Verification: shows the banner (it awards nothing).
            _debugAward = null;
            _achievementBanner.Enqueue(shown, _catalog is not null && _catalog.TryGet(shown.Pearl, out var p0) ? p0 : null);
        }
        // The level below, once made, goes under the hole.
        if (_belowCorruption is { IsCompleted: true } preview)
        {
            _belowCorruption = null;
            if (preview.IsFaulted) GD.PushError(preview.Exception?.ToString());
            else if (_below is not null && ReferenceEquals(_belowMap, _belowCorruptionMap))
                _below.SetCorruption(new CorruptionTexture(preview.Result).Texture);
        }
        if (_transition == Transition.None) StepHoles();
        Timed("StepSea", StepSea);
        if (AwaitSeaView())
        {
            Capture();
            return;
        }
        if (Paused || _world is { Defeated: true } || _diving || _dying || _riding || _arriving || _transition != Transition.None)
            _pearlCalls.HideCalls();
        if (_diving)
        {
            StepDive(dt);
            SyncMovementWakes();
            Capture();
            return;
        }
        if (_landing)
        {
            StepLanding(dt);
            SyncMovementWakes();
            Capture();
            return;
        }
        if (_dying)
        {
            StepDying(dt);
            SyncMovementWakes();
            Capture();
            return;
        }
        if (_riding || _arriving)
        {
            if (_riding) StepRide(dt);
            else StepArrive(dt);
            SyncMovementWakes();
            Capture();
            return;
        }
        if (_transition != Transition.None)
        {
            StepTransition(dt);
            SyncMovementWakes();
            _hud.Elapsed = _elapsed;
            _hud.Track(_world, _catalog, dt);
            Capture();
            return;
        }
        HandleKeys();
        if (_dbgGoTo > 0 && _frame == 60)
        {
            DebugGoTo(_id with { Level = _dbgGoTo }, true);
            _dbgGoTo = 0;
        }
        // The debug menu: everything stands still under it.
        if (_debug.Visible)
        {
            _accumulator = 0;
            SyncMovementWakes();
            _hud.Elapsed = _elapsed;
            _hud.Track(_world, _catalog, 0f);
            Capture();
            return;
        }

        DebugMoment();
        if (_dbgSealAt > 0f && _levelTime > _dbgSealAt && _world.Leaks.Where(v => !v.Sealed).OrderBy(v => System.Numerics.Vector2.Distance(v.Position, _world.Player.Position)).FirstOrDefault() is { } leak)
        {
            // Verification (--dbg-sealat=seconds): the leak nearest her sealed then, its wave with it.
            _dbgSealAt = 0f;
            _world.DebugSealLeak(leak);
            ShowcaseLeakSealed(leak.Position);
        }
        if (_dbgDie > 0f && _levelTime > _dbgDie)
        {
            // Verification: one blow takes all she has.
            _dbgDie = 0f;
            _world.DebugEnd();
        }
        // The pause menu holds the sea still (and the clock): only the views go on, so she still moves in place.
        StepMenu(dt);
        // (Under the ink overlay the sea slows to a stop: its time shrinks with the flood and is held once it is full.)
        float still = Mathf.Max(_menuBlend, _pearlLook);
        bool held = still >= 1f || _growth.Visible || _debug.Visible || _readingChart;
        _accumulator += delta * (1f - still) * (1f - still);
        if (held) _accumulator = 0;
        int steps = 0;
        bool dived = false;
        _diveLanding = DiveLandingHere();
        _world.OpenBelow = _diveLanding is not null;
        while (_accumulator >= PlaneWorld.Dt && steps < MostSteps && !dived && !_world.RunWon)
        {
            long simStart = _perf ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            long simBytes = _perf ? GC.GetAllocatedBytesForCurrentThread() : 0;
            // (While a menu is open, as the sea slows under the ink, she does nothing.)
            var input = Paused ? new PlaneInput { Beam = _beamOn } : ReadInput();
            // Her light bomb (any input mode); --dbg-bomb drops one half a second in, for captures.
            bool bomb = !_seedField.HasFocus() && Input.IsActionPressed(InputSetup.Bomb);
            bool dbgBomb = _dbgBomb && _levelTime > 0.5f && !(_dbgBomb = false);
            input.DropBomb = bomb && !_bombLatched || dbgBomb;
            _bombLatched = bomb;
            _world.Step(input);
            // (The capture's bomb lies 2.5 m east of her, so she does not hide it.)
            if (dbgBomb && _world.LightBombs.Count > 0) _world.LightBombs[^1].Position += new System.Numerics.Vector2(2.5f, 0f);
            foreach (var defeat in _world.MurklingDefeats) _blight.BurstMurkling(defeat);
            if (_perf) PerfAdd("sim", simStart, simBytes);
            _recorder.Observe(_world);
            // Something found for the first time: its Sea-pedia entry unlocked (Codex.cs).
            if (_recorder.TakeNewEntries() is { Count: > 0 } found)
            {
                Say("New in the Sea-pedia: " + string.Join(", ", found.Select(id => Codex.Get(id)?.Name ?? id)));
            }
            if (_recorder.TakeNewSurveys() is { Count: > 0 } surveyed)
            {
                // The spectral survey: each facet lit (and the entries it makes whole).
                var subjects = surveyed.Select(m => m[..m.IndexOf('/')]).Distinct().ToList();
                Say("Surveyed: " + string.Join(", ", subjects.Select(s =>
                {
                    int done = Survey.Done(_recorder.Profile.Surveyed, s);
                    string name = Codex.Get(s)?.Name ?? s;
                    return done == Survey.Facets.Length ? name + " (complete: its lore is in the Sea-pedia)" : $"{name} {done}/{Survey.Facets.Length}";
                })));
            }
            Earned(_achievements.Observe(_world));
            _levelTime += PlaneWorld.Dt;
            _elapsed += PlaneWorld.Dt;
            _accumulator -= PlaneWorld.Dt;
            steps++;
            // Shoved (her recoil, a hit's knock): the view leans the way she went.
            if (_world.Player.Pushed != System.Numerics.Vector2.Zero && _view.CameraShake && !_view.ReducedMotion) _camera.Lurch(_world.Player.Pushed);
            bool struck = false, emerged = false, kicked = false, downed = false;
            // (The biggest creature defeated this step: its defeat sound's pitch.)
            float downHealth = 0f;
            foreach (var e in _world.Events)
                if (e.Type == PlaneEventType.MobDefeated) downHealth = Mathf.Max(downHealth, e.Health);
            foreach (var e in _world.Events)
            {
                // (A fight: the camera holds its distance until it is over, TrackCamera.)
                if (e.Type is PlaneEventType.PlayerHit or PlaneEventType.MobHit or PlaneEventType.MobDefeated or PlaneEventType.BossHit
                    or PlaneEventType.MurklingCling or PlaneEventType.PlayerDrained or PlaneEventType.Shot) _sinceFight = 0f;
                _blight.OnEvent(e);
                _adventure.OnEvent(_world, e);
                _crab.OnEvent(_world, e);
                _seals.OnEvent(_world, e);
                // Any explosion (hers, a creature's, the reef's): the screen shakes and the controller kicks, by its size and
                // how near her it went off.
                if (Blast(e) is float power)
                {
                    Explode(e.Position, power);
                    // Its boom, louder the bigger and nearer (not the Starburst Gland's tremor, which comes with nearly every shot).
                    if (e.Type != PlaneEventType.LightBurst && Heard(e.Position) is float boomDb) _sfx.PlayRocket(-8f + 8f * power + boomDb);
                    // The corruption's blasts: the bubble and its pop, no light (ink never lights); a small one the bubble alone.
                    if (e.Type is not (PlaneEventType.LightBurst or PlaneEventType.Cavitation or PlaneEventType.GeyserSpray) && !_view.ReducedMotion)
                        _blasts.Add(e.Position, 1f + 2.5f * power, power >= 0.5f ? BlastView.Kind.Ink : BlastView.Kind.Tiny, _combat.Swells);
                }
                // Her light struck something: flares burst round its outline (hits by a shot carry its direction).
                // A creature struck flashes whole in her light's colour (BlightView.Flash), no sparks off it.
                // (A hidden murkling struck shows itself for that flash, and recoils from the shot: BlightView.Hit, 0.242.0.)
                if (e.Type == PlaneEventType.MobHit) _blight.Hit(_world, e.Position, e.Direction);
                if (e.Type is PlaneEventType.MobHit or PlaneEventType.MobDefeated or PlaneEventType.BossHit or PlaneEventType.VaseHit && e.Direction != default)
                {
                    if (e.Type is PlaneEventType.BossHit or PlaneEventType.VaseHit) _combat.Flares(e.Position, Outline(e), e.Direction, e.Type == PlaneEventType.VaseHit ? 1f : e.Size / PlaneCombatTuning.ShotDamage);
                    // One wet hit and one harder crack at most per step. A creature freed has its own sound below.
                    if (e.Type == PlaneEventType.MobHit)
                    {
                        if (!kicked)
                        {
                            kicked = true;
                            _sfx.PlayHit();
                        }
                    }
                    else if (e.Type != PlaneEventType.MobDefeated && !struck)
                    {
                        struck = true;
                        _sfx.PlayHit(hard: true);
                    }
                    // Struck: the screen shakes a little, more for a harder hit.
                    if (e.Type is PlaneEventType.MobHit or PlaneEventType.MobDefeated) _camera.Shake(Mathf.Clamp(0.08f + 0.006f * e.Size, 0.08f, 0.22f));
                    // A tap for a hit landed, a firmer one for a creature freed.
                    if (e.Type == PlaneEventType.MobDefeated) _haptics.Pulse(0.4f, 0.25f, 0.16f);
                    else ShotKick(e.Size / PlaneCombatTuning.ShotDamage);
                }
                // Struck: her light bounces back off it toward her, and its corruption is knocked out through its far side
                // (the more of it the hit took, the more of both); a liquid body dents where it struck.
                if (e.Type is PlaneEventType.MobHit or PlaneEventType.MobDefeated or PlaneEventType.BossHit && Through(e) is { } through)
                {
                    _combat.HitBurst(e.Position, Outline(e), through, HitShare(e), particles: e.Type == PlaneEventType.BossHit);
                    if (e.Type == PlaneEventType.MobHit) _blight.Struck(_world, e.Position, through);
                }
                // Her shot landed (0.242.0): a small white-hot spark where it went in.
                if (e.Type is PlaneEventType.MobHit or PlaneEventType.MobDefeated && e.Direction != default)
                    _combat.Spark(e.Position, Outline(e), e.Direction, e.Size / PlaneCombatTuning.ShotDamage);
                CorruptionEvent(e);
                if (e.Type == PlaneEventType.Dived) dived = true;
                // The boss level's current rises (docs/proposals/CROSSOVER.md §4): a long rumble, and she is told.
                else if (e.Type == PlaneEventType.TideRose)
                {
                    _sfx.PlayPitched("sand_sink", 0.6f, -4f);
                    _camera.Shake(0.25f);
                    _haptics.Pulse(0.4f, 0.5f, 0.8f);
                    Say("The current rises: it pulls everything toward the arena");
                }
                else if (e.Type == PlaneEventType.TideDissolved) _sfx.PlayAt("gurgle", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -6f, 0.15f);
                else if (e.Type == PlaneEventType.PlayerDefeated) dived = false;
                else if (e.Type == PlaneEventType.PearlTouched)
                {
                    // The ritual begins: a soft rising chime.
                    _sfx.PlayPitched("merge", 0.8f, -6f);
                }
                else if (e.Type == PlaneEventType.PearlShattered)
                {
                    _sfx.PlayPitched("merge", 1.6f, -4f);
                    _combat.ShatterPearl(BellView.RitualAt(_bell.GlobalPosition, PearlRitual.ShatterAt));
                    // Its last: a burst of magic particles out from her.
                    _combat.MagicBurst(_bell.GlobalPosition);
                    _haptics.Pulse(0.45f, 0.2f, 0.12f);
                }
                else if (e.Type == PlaneEventType.Cavitation)
                {
                    // Pistol Shrimp Claw: the bang. Bigger blasts (Depth Charge) shake and kick harder.
                    float big = Mathf.Clamp((e.Size - 2.4f) / 2.6f, 0f, 1f);
                    if (_view.ReducedMotion) _combat.Shockwave(e.Position, e.Size, 0.38f + 0.2f * big);
                    else _blasts.Add(e.Position, e.Size, BlastView.Kind.Light, _combat.Swells);
                    _camera.Shake(0.04f + 0.2f * big);
                    _haptics.Pulse(0.05f + 0.6f * big, 0.5f * big, 0.04f + 0.12f * big);
                }
                else if (e.Type == PlaneEventType.GrenadeBurst)
                {
                    bool reduced = _view.ReducedMotion;
                    float force = Mathf.Clamp(e.Size / GrenadeTuning.Radius, 0.6f, 1.6f);
                    // An underwater blast (BlastView; its light the sim's flash); reduced motion keeps the plain ring.
                    if (reduced) _combat.Shockwave(e.Position, e.Size, 0.46f, visibleRing: true);
                    else _blasts.Add(e.Position, e.Size, BlastView.Kind.Light, _combat.Swells);
                    if (Heard(e.Position) is float boomDb) _sfx.PlayRocket(-2f + boomDb);
                    if (_view.CameraShake && !reduced) _camera.Shake(0.11f * force);
                    _haptics.Pulse(0.28f * force, 0.2f * force, 0.09f);
                }
                else if (e.Type == PlaneEventType.HeavyImpact)
                    _combat.Shockwave(e.Position, e.Size, 0.23f, visibleRing: _view.ReducedMotion);
                else if (e.Type == PlaneEventType.SchoolPoints)
                {
                    // A school gathers into an arrow: a soft rising chime. What it means she finds out herself (no hints).
                    _sfx.PlayPitched("merge", 1.35f, -9f);
                }
                else if (e.Type == PlaneEventType.PlaceRevealed)
                {
                    // Lit long enough, the school has shown her the place: its emblem comes (EdgeArrows), with a brighter chime.
                    _sfx.PlayPitched("merge", 1.7f, -6f);
                }
                else if (e.Type == PlaneEventType.ClamOpened)
                {
                    // Light on a shut clam: its valve swings open (ClamRoomView), with a low knock of shell.
                    _sfx.PlayAt("snap", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -12f);
                    _sfx.PlayPearl();
                }
                else if (e.Type == PlaneEventType.Necklace)
                {
                    // Pearl Necklace: the pearl bursts into its ring.
                    _combat.Shockwave(e.Position, 2.2f, 0.45f);
                    _sfx.PlayPitched("merge", 1.9f, -4f);
                }
                else if (e.Type == PlaneEventType.PearlCollected && _world.LastPearl is { } pearl)
                {
                    _crosshairShotLoadout = null;
                    // The climax: her light bursts out and the pearl is hers.
                    _bell.Burst();
                    _combat.RitualBurst(_bell.GlobalPosition);
                    _sfx.PlayPitched("bell_ring", 1.1f, -3f);
                    _camera.Shake(0.25f);
                    _haptics.Pulse(1f, 1f, 0.45f);
                    AnnounceSynergies();
                }
                else if (e.Type == PlaneEventType.ShellCollected)
                {
                    _sfx.PlayShellPick();
                    // The very shell flies from where she took it to the counter: from where it is shown, its size there,
                    // turned as it lay (as the camera sees it).
                    var cam = _camera.Camera;
                    var view = GetViewport().GetVisibleRect().Size;
                    var at3 = new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y);
                    var shownAt = InkDeep.Game.Fx.Fisheye.Shown(cam.UnprojectPosition(at3), view);
                    float across = (InkDeep.Game.Fx.Fisheye.Shown(cam.UnprojectPosition(at3 + cam.GlobalBasis.X * CombatView.ShellSize * CombatView.ShellScale(ShellWorth.KindOf((int)e.Size))), view) - shownAt).Length();
                    Quaternion? lie = _combat.ShellLie(e.Position) is { } basis ? (cam.GlobalBasis.Orthonormalized().Inverse() * basis).GetRotationQuaternion() : null;
                    // (In the HUD's own units: it is scaled with the window.)
                    _hud.CollectShell(shownAt / HudScale, across / HudScale, lie, Math.Max(1, (int)e.Size));
                }
                else if (e.Type == PlaneEventType.LightBombsTaken)
                {
                    // Bought light bombs fly from the stand to her counter, as shells do.
                    _sfx.PlayGather();
                    var at3 = new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y);
                    var shownAt = InkDeep.Game.Fx.Fisheye.Shown(_camera.Camera.UnprojectPosition(at3), GetViewport().GetVisibleRect().Size);
                    _hud.CollectBombs(shownAt / HudScale, (int)e.Size);
                }
                else if (e.Type == PlaneEventType.CannotAfford) Say("Not enough shells");
                // The biomes' hazards (PlaneHazards.cs): a timber landing, a dart trap's click and its shot.
                else if (e.Type == PlaneEventType.DebrisLanded)
                {
                    float near = 1f - Mathf.Clamp(System.Numerics.Vector2.Distance(e.Position, _world.Player.Position) / 14f, 0f, 1f);
                    _camera.Shake(0.25f * near);
                    _sfx.PlayPitched("sand_sink", 0.7f, -6f);
                }
                else if (e.Type == PlaneEventType.DartArmed) _sfx.PlayPitched("snap", e.Size > 0f ? 0.8f : 1.6f, -10f);
                else if (e.Type == PlaneEventType.DartFired)
                {
                    // (A cannon's boom: lower, and the view shakes a little.)
                    if (e.Size > 0f)
                    {
                        _sfx.PlayPitched("sand_sink", 0.5f, -2f);
                        _camera.Shake(0.18f);
                    }
                    else _sfx.PlayPitched("dash", 1.8f, -8f);
                }
                else if (e.Type == PlaneEventType.CurtainParted) _sfx.PlayPitched("merge", 0.7f, -8f);
                else if (e.Type == PlaneEventType.CurtainClosed) _sfx.PlayPitched("merge", 0.5f, -14f);
                // A treasure found (CROSSOVER.md §5.2): hers for good, kept on the jelly and saved at once.
                else if (e.Type == PlaneEventType.TreasureFound && _world.LastTreasure is { } treasure) TreasureFound(treasure);
                // The Pearl Altar's pearls she passed over fade.
                else if (e.Type == PlaneEventType.PearlFaded)
                {
                    _combat.LightBurst(e.Position, 0.6f);
                    _sfx.PlayPitched("merge", 0.55f, -12f);
                }
                else if (e.Type == PlaneEventType.PlayerDrained)
                {
                    _haptics.Pulse(0.25f, 0.2f, 0.25f);
                }
                else if (e.Type == PlaneEventType.DashStarted)
                {
                    _combat.DashBurst(e.Position);
                    _haptics.Pulse(0.35f, 0.3f, 0.14f);
                    _sfx.PlayDash();
                }
                // Murklings roar on waking. Other creatures keep their own cry.
                else if (e.Type == PlaneEventType.MurklingWoke && Heard(e.Position) is float roarDb)
                    _sfx.PlayMurklingRoar(-4f + roarDb);
                else if (e.Type == PlaneEventType.MobNoticed && Heard(e.Position) is float wakeDb)
                    _sfx.PlayWake(-4f + wakeDb);
                // A murkling emerging: a bloop (once a step), fainter the farther off it is.
                else if (e.Type == PlaneEventType.MurklingEmerged && !emerged && Heard(e.Position) is float emergeDb)
                {
                    emerged = true;
                    _sfx.PlayEmerge(-4f + emergeDb);
                }
                else if (e.Type == PlaneEventType.PlayerHit)
                {
                    _sfx.PlayHurt();
                    ShowHitDirection(e);
                    _hud.Hurt();
                    _bell.Splatter(e.Direction, e.Size / Mathf.Max(_world.Run.MaxHp, 1f));
                    // Being hurt thuds: harder hits, harder thuds.
                    _haptics.Pulse(0.5f, Mathf.Clamp(0.45f + e.Size * 0.02f, 0.45f, 0.9f), 0.28f);
                    // Harder hits jolt more: a mob shot (10) ~0.42, the boss's snap (18) ~0.5.
                    _camera.Shake(Mathf.Clamp(0.3f + e.Size * 0.011f, 0.3f, 0.55f));
                }
                else if (e.Type == PlaneEventType.MobDefeated)
                {
                    // A creature defeated (once a step, however many fell).
                    if (!downed)
                    {
                        downed = true;
                        _sfx.PlayMobDown(Sfx.DownPitch(downHealth / BlightTuning.MurkCorruption));
                    }
                    if (e.Visible) _damage.Show(e);
                    // Murklings burst from their own shell pose. Other creatures use the Voronoi shatter.
                    if (e.Visible && e.Source != DamageSource.Murkling)
                        _shatter.Break(e.Position, Outline(e), Through(e) ?? default, _blight.BodyAt(e.Position, 1.5f * Outline(e)));
                    // Freed by light: the flash grows with the bubble that did it; a big one rings her bell and lifts
                    // the screen's edges (not with reduced motion).
                    if (e.Visible && _combat.Kill(e.Position) >= CombatView.BigKill)
                    {
                        if (!_view.ReducedMotion) _camera.EdgeFlash();
                        _sfx.PlayPitched("bell_ring", 1f, -10f);
                    }
                }
                else if (e.Type == PlaneEventType.Shot)
                {
                    PulseCrosshair(Mathf.RoundToInt(e.Size));
                    _bell.Spend(e.Size);
                    // Her shots leaving her: the shot for each projectile of the volley (Sfx.PlayShots).
                    _sfx.PlayShots(Mathf.Max(1, Mathf.RoundToInt(e.Size)));
                    ShotKick(_world.LastVolleyDamage / PlaneCombatTuning.ShotDamage);
                    // A gun's shot (PlaneGun.cs): the view kicked a touch (no sparks sprayed from her).
                    if (_world.Options.Gun && !_view.ReducedMotion) _camera.Shake(Mathf.Min(0.03f + 0.012f * e.Size, 0.09f));
                }
                else if (e.Visible && e.Type is (PlaneEventType.MobHit or PlaneEventType.BossHit or PlaneEventType.LightBurned)) _damage.Show(e);
                // Lumens banked at a spring: a soft chime as she lets go (0.420.0: no number, the spring's light tells it).
                else if (e.Type == PlaneEventType.LumensBanked)
                {
                    _sfx.PlayBanked();
                    SaveDeposit();
                    if (_captureDir is not null) GD.Print($"Banked {e.Size:0.00} at frame {_frame}");
                }
                else if (e.Type is PlaneEventType.ShotPopped or PlaneEventType.FastShotImpact) _combat.EndShot(e, _world.Player.Position);
                // Her light on rock (PlaneOptics.cs): a spark where a shot rings off a mirror wall, a flash where it leaves a crystal bent.
                else if (e.Type == PlaneEventType.ShotBounced) _combat.LightBurst(e.Position, 0.3f);
                else if (e.Type == PlaneEventType.ShotRefracted) _combat.LightBurst(e.Position, 0.45f);
                // The flora (PlaneFlora.cs): a light room opening, a plant giving what it held, a sponge filling.
                else if (e.Type == PlaneEventType.LightRoomOpened)
                {
                    _combat.LightBurst(e.Position, 1.6f);
                    _sfx.PlaySecret();
                    _haptics.Pulse(0.4f, 0.35f, 0.2f);
                }
                else if (e.Type == PlaneEventType.FloraGave) _sfx.PlayPitched("bell_ring", 1.4f, -12f);
                else if (e.Type == PlaneEventType.FloraWoke) _sfx.PlayPitched("bell_ring", 1.1f, -14f);
                // Phase 4 (LIGHT-WORLD.md): a stone standing or fading, silt kicked up, a bloom lit.
                else if (e.Type is PlaneEventType.StoneStood or PlaneEventType.StoneFaded)
                    _sfx.PlayPitched("bell_ring", e.Type == PlaneEventType.StoneStood ? 0.7f : 0.95f, -12f);
                else if (e.Type == PlaneEventType.BloomLit) _sfx.PlayPitched("bell_ring", 1.6f, -16f);
                // Phase 5: a mantis shrimp's snap, a firefly squid setting off to lead her.
                else if (e.Type == PlaneEventType.MantisStruck) _sfx.PlayPitched("splat", 1.6f, -8f);
                else if (e.Type == PlaneEventType.SquidLeads) _sfx.PlayPitched("bell_ring", 1.3f, -12f);
                // Her light reached a new tier (PlaneLightTiers.cs): a ring of it to her glow's new reach, a rising chime, a tap.
                else if (e.Type == PlaneEventType.LightTierReached)
                {
                    _combat.TierBurst(_world.Player.Position, _world.Aura.Range);
                    _sfx.PlayPitched("bell_ring", 1.1f + 0.08f * e.Size, -8f);
                    _haptics.Pulse(0.25f, 0.15f, 0.12f);
                }
                // A lumen's particle gathered: a shine (PlaneSpecks.cs; its blink is LumenClouds', 0.348.0).
                else if (e.Type == PlaneEventType.SpeckGathered)
                {
                    _sfx.PlayShine();
                    // Its colour joins her light's for good (0.296.0).
                    Mix.Add(e.Hue, e.Size);
                }
                // A lightglass pane shattered by its own colour.
                else if (e.Type == PlaneEventType.GlassShattered)
                {
                    _combat.LightBurst(e.Position, 0.6f + 0.3f * e.Size);
                    _combat.Pop(e.Position, e.Size, e.Direction);
                    _sfx.PlayPitched("bell_ring", 1.6f, -6f);
                }
                else if (e.Type == PlaneEventType.ColourShatter)
                {
                    // Ember on what frost stilled: it shatters in a burst of steam (docs/LIGHT-AND-GRAPH.md §10).
                    var at3 = new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y);
                    _combat.Steam(at3, Vector3.Up, 1f);
                    _combat.Steam(at3, Vector3.Down, 0.7f);
                    _combat.Shockwave(e.Position, e.Size, 0.32f);
                    _sfx.PlayAt("snap", at3, -4f);
                    _sfx.PlayAt("hiss", at3, -3f);
                    if (_view.CameraShake && !_view.ReducedMotion) _camera.Shake(0.25f);
                }
                else if (e.Type == PlaneEventType.ColourSunfire)
                {
                    // Freed in sunfire: a ring of her light out from it.
                    _combat.Shockwave(e.Position, e.Size, 0.5f);
                    _sfx.PlayAt("chime", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -6f, 0.1f);
                }
                else if (e.Type == PlaneEventType.Frenzy)
                {
                    // Shark Mode's Frenzy: her beam flushes bright (BeamView); a rush and a jolt.
                    _sfx.PlayAt("active", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -6f, 0.1f);
                    if (_view.CameraShake && !_view.ReducedMotion) _camera.Shake(0.08f);
                }
                else if (e.Type == PlaneEventType.EchoFlare)
                {
                    // An echo's flare (Starburst Gland; Supernova's small ones at its spines' tips): a gold ring racing out.
                    _combat.Shockwave(e.Position, e.Size, e.Size > 2f ? 0.55f : 0.35f);
                    if (e.Size > 2f) _sfx.PlayAt("chime", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -8f, 0.15f);
                }
                else if (e.Type == PlaneEventType.LightBurst)
                {
                    _combat.LightBurst(e.Position, e.Size);
                    if (!_view.ReducedMotion) _blasts.Add(e.Position, Mathf.Clamp(e.Size * 0.6f, 0.6f, 1.6f), BlastView.Kind.Tiny, _combat.Swells);
                    // Its mark: a small round smear of the picture where it went off.
                    _camera.AddBlur(e.Position, Mathf.Clamp(e.Size * 0.75f, 1f, 2.4f));
                }
                else if (e.Type == PlaneEventType.ActiveUsed)
                {
                    // Conch Horn: the sea answers, a ring of moving water out to its reach.
                    var used = _world.Run.SlotActive((int)e.Direction.X)?.Active?.Action;
                    if (used == InkDeep.Core.Items.ActiveAction.Whirl) _sfx.PlayPitched("whoosh", 0.7f, -4f);
                    if (used == InkDeep.Core.Items.ActiveAction.ConchHorn)
                    {
                        _combat.Shockwave(e.Position, e.Size, 0.5f);
                        _sfx.PlayPitched("spout", 0.6f, -4f);
                        if (_view.CameraShake) _camera.Shake(0.15f);
                    }
                }
                else if (e.Type == PlaneEventType.Whirled) _sfx.PlayPitched("whoosh", 1.5f, -4f);
                else if (e.Type == PlaneEventType.SealRefused)
                {
                    // The boss's wall takes no light yet: a dull knock, and now and then why.
                    _sfx.PlayPitched("pop", 0.55f, -10f);
                    if (_levelTime - _sealToldAt > 4f)
                    {
                        _sealToldAt = _levelTime;
                        Say(e.Size == 1f ? "It will not open: seal one more leak" : $"It will not open: seal {(int)e.Size} more leaks");
                    }
                }
                else if (e.Type == PlaneEventType.PushWave)
                {
                    // Tide Pulse: a wave of moving water from her bell (her swells' shimmer, as the currents'), running out
                    // to its reach in step with the sim's front, then fading; each harder and wider than the last.
                    int k = Math.Clamp((int)e.Size, 0, PushTuning.At.Length - 1);
                    var pl = _world.Player;
                    float grow = PushTuning.FrontShare * pl.PushLength;
                    _swells.AddRing(new Vector2(_bell.GlobalPosition.X, _bell.GlobalPosition.Z), 1.1f + 0.3f * k,
                        PushTuning.Reach[k] * pl.PushRadius / 2.6f, grow + 0.35f, snap: 6f);
                    _sfx.PlayPitched("spout", 0.75f + 0.12f * k, -6f + 2f * k);
                    if (_view.CameraShake) _camera.Shake(0.06f + 0.04f * k);
                    _haptics.Pulse(0.3f + 0.15f * k, 0.15f + 0.1f * k, 0.1f);
                }
                else if (e.Type == PlaneEventType.ShieldBlocked) _bell.ShieldRipple();
                else if (e.Type == PlaneEventType.VaseHit) _vases.Hit(_world, e.Position, e.Direction);
                // A bubble vault bursts (docs/proposals/CROSSOVER.md §5.1): a pop, and what it held tumbles out.
                else if (e.Type == PlaneEventType.VaultBurst)
                {
                    _vaults.Burst(new Vector2(e.Position.X, e.Position.Y), e.Size);
                    _sfx.PlayBubble();
                    _haptics.Pulse(0.3f, 0.4f, 0.15f);
                }
                else if (e.Type == PlaneEventType.ChargeStoneShattered)
                {
                    // A crystal shattered (0.255.0): its shards tumble out in its colour.
                    var rgb = ChargeStoneTuning.Colours[(int)e.Size];
                    _combat.ShatterPearl(new Vector3(e.Position.X, LevelMap.SwimBand + 0.2f, e.Position.Y), new Color(rgb.X, rgb.Y, rgb.Z));
                    _sfx.PlayShatter();
                    _camera.Shake(0.08f);
                }
                else if (e.Type == PlaneEventType.VaseBroken)
                {
                    _vases.Break(_world, e.Position, e.Direction);
                    _camera.Shake(0.1f);
                }
                else if (e.Type == PlaneEventType.ActiveDenied) Say("Already at full health");
                else if (e.Type == PlaneEventType.BattleBegan && _world.Boss?.HollowMoon is { } moon)
                {
                    string pearls = _catalog is null ? "" : string.Join(" · ", moon.Pearls.Where(_catalog.Contains).Select(id => _catalog[id].Name));
                    Say(pearls.Length > 0 ? $"{HollowMoonBoss.Name}\n{pearls}" : HollowMoonBoss.Name);
                }
                else if (e.Type == PlaneEventType.BossLanded && _world.Boss?.HollowMoon is null) _camera.Shake(0.9f);
                else if (e.Type == PlaneEventType.HollowMoonWave)
                {
                    _swells.AddRing(new Vector2(e.Position.X, e.Position.Y), 2f, e.Size, HollowMoonBoss.WaveSeconds, snap: 2f);
                    _sfx.PlayAt("pop", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -4f);
                    _camera.Shake(0.27f);
                }
                else if (e.Type == PlaneEventType.BossStagger) _camera.Shake(0.45f);
                else if (e.Type == PlaneEventType.BossSnap) _camera.Shake(0.35f);
                else if (e.Type == PlaneEventType.BossDefeated)
                {
                    // Her black pearl bursts into light: a white flash to the screen's edges (not with reduced motion),
                    // a bell, a long rumble; the arena's corruption burns gold as it goes.
                    _camera.Shake(0.6f);
                    if (!_view.ReducedMotion) _camera.EdgeFlash();
                    _sfx.PlayPitched("bell_ring", 0.8f, -4f);
                    _haptics.Pulse(0.8f, 0.9f, 0.6f);
                    _combat.LightBurst(e.Position, Mathf.Min(e.Size, 8f));
                }
                else if (e.Type == PlaneEventType.BossLeap) _sfx.PlayPitched("merge", 0.4f, -6f);
                else if (e.Type == PlaneEventType.BossFreed)
                {
                    _camera.Shake(0.4f);
                    // (The Moon's end is the swarm coming out of it: no words.)
                    if (_world.Boss?.HollowMoon is null) Say($"{_world.Boss?.Spec.Name ?? PlaneBossTuning.Name} is freed!");
                }
            }
        }
        // The soundtrack follows the reef: darker the more of it the corruption holds, the combat layer while a fight is on.
        if (InkDeep.Game.Audio.MusicManager.Instance is { } music)
        {
            music.SetCorruption(-(1f - _world.Cleansed));
            if (_world.InBattle && !_world.Defeated) music.EnterCombat();
            else music.ExitCombat();
        }
        // Down the shaft: the dive takes over until she is on the level below.
        if (dived)
        {
            BeginDive();
            return;
        }
        // Out of light: it goes out, then the run is over.
        if (_world.Defeated)
        {
            BeginDying();
            return;
        }
        if (_world.RunWon && !Paused)
        {
            // (0.428.0) The swarm comes out of the Moon first (LostSwarmView), the sea held still; a press after 2 s goes on.
            if (_ending == 0f) _confirmLatched = true;
            _ending += dt;
            if (_ending > LostSwarmView.EndSeconds || Confirmed() && _ending > 2f)
            {
                BeginRunEnd(victory: true);
                return;
            }
        }
        // In a light spring with energy to lay: the upgrade drawer (PlaneGrowth.cs) when she presses the action button
        // (0.149.0; no longer opened on her way in), its prompt on the HUD meanwhile.
        if (_growthAsked && _world.CanGrow && !_pause.IsOpen && !_debug.Visible) OpenGrowth();
        _growthAsked = false;
        // (At a spring with more than the bank leaves her: hold the action button to bank, 0.256.0.)
        _hud.GrowPrompt = _world.CanGrow ? $"{InputSetup.Hint(InputSetup.Active)}  Lay your energy"
            : AtWell && _world.Lumens > LumenBankTuning.Floor + 0.005f ? $"Hold {InputSetup.Hint(InputSetup.Active)}  Bank your light" : null;
        if (steps == MostSteps) _accumulator = 0;
        float alpha = (float)(_accumulator / PlaneWorld.Dt);

        // The readouts first (her meter, the boss's bar, the clock), so they follow the world whatever the views do.
        _hud.Elapsed = _elapsed;
        SyncSeaNavigation(dt);
        _hud.Track(_world, _catalog, dt);
        // Each view on its own: one that fails is reported (once) and the rest carry on.
        bool glowOn = _world.Options.SwitchableLight ? _world.Aura.Shining : _world.Options.Glow;
        _bell.CastsLight = glowOn;
        _bell.Aura = _world.Options.SwitchableLight ? 1f : Mathf.MoveToward(_bell.Aura, _world.AuraPower, dt * 3f);
        float shownGlow = _world.Options.SwitchableLight ? (glowOn ? 1f : 0f) : Mathf.Min(_bell.Aura, 1f);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_glow_on"), shownGlow);
        Guard("bell", () => _bell.Sync(_world, alpha, dt));
        Guard("prism", () =>
        {
            foreach (var part in _prismBells)
            {
                part.Lantern = _bell.Lantern;
                part.Dim = _bell.Dim;
                if (_world.Options.SwitchableLight) part.CastsLight = glowOn;
                part.Sync(_world, alpha, dt);
            }
        });
        Guard("lantern", SyncLantern);
        InkDeep.Game.Fx.SunMap.Poll(_map);
        _combat.HerAt = _bell.GlobalPosition;
        Guard("combat", () => _combat.Sync(_world, dt));
        Guard("beam", () => _beam.Sync(_world, _bell.LightPosition, dt));
        Guard("cores", () => _cores.Sync(_world));
        Guard("lamps", () => _lamps.Sync(_world, dt));
        Guard("holes", () =>
        {
            _holes.Sync(_world, dt, Sea, _seaW);
            _camera.SetDiveCurrents(_holes);
            _camera.SetWhirl(_world, new Vector2(_bell.GlobalPosition.X, _bell.GlobalPosition.Z), Paused ? 0f : dt);
        });
        Guard("charge stones", () => _chargeStones.Sync(_world));
        Guard("shop crystals", () => _shopCrystals.Sync(_world));
        Guard("showcase", () => StepShowcase(dt));
        // Her glow out: her bell all but dark (her light going out at the end has its own).
        if (!_dying) _bell.Lit = Mathf.MoveToward(_bell.Lit, !_world.Options.SwitchableLight && _world.GlowOff ? GlowOffLit : 1f, dt * 5f);
        Guard("surge", () => _surgeView.Sync(_world, dt));
        Guard("geysers", () => _geysers.Sync(_world, dt));
        _camera.SetBubbleLights(_combat.Lights, _combat.LightCount);
        // The water she pushes against as she sets off, turns or dashes.
        {
            _swells.Sync();
            _camera.SetSwells(_swells);
        }
        // Behind a blade or under the kelp, she wears a thin outline.
        float herDepth = (Sea?.Slice ?? 0) * ReefField.Band + (_level.Reef?.Depth ?? 0f);
        // (0.388.0) Under the overhang it fades from over her (passage_frame); its shade lies by place (StepOverhangShade).
        float overhead = _level.Reef is { } overReef && Sea is not null ? overReef.Overhead(_world.Player.Position + _seaW, OverhangReach) : 0f;
        float overhang = Mathf.Abs(overhead - _overhang) < 0.002f ? overhead : Mathf.Lerp(_overhang, overhead, 1f - Mathf.Exp(-dt / OverhangEase));
        if (overhang != _overhang)
            RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_overhang"), _overhang = overhang);
        StepOverhangShade(dt);
        Guard("kelp", () => _kelp.Sync(_world, Sea, _seaW, herDepth, _level.Position.Y + LevelMap.SwimBand, _camera.Camera, dt));
        _bell.Covered = _blight.Covers(_bell.GlobalPosition, _camera.Camera) || _kelp.Covers(_world, _seaW, herDepth);
        Guard("currents", () => _currents.Sync(_world, dt, _camera));
        Guard("vases", () => _vases.Sync(dt));
        Guard("optic walls", () => _opticWalls.Sync());
        Guard("specks", () => _specks.Sync(_world));
        Guard("way down", () => _wayDown.Sync(_world, Sea, _seaW, _camera.Camera, dt));
        Guard("place clues", () => _clues.Sync(_world, Sea, _seaW, _swells, dt));
        Guard("biome rules", () => _biomeRules.Sync(_world, _seaW, dt));
        Guard("funnel windows", () => _funnelWindows.Sync(_world, Sea, _seaW, _diving || _picture is not null, dt));
        Guard("lost swarm", () => _swarm.Sync(_world, Sea, _seaW, _camera.Camera, _seed.Value, Crossover.DepthOf(_id), _bell.Beats, dt));
        Guard("flora", () => _flora.Sync(_world, dt));
        Guard("pockets", () => _pockets.Sync(_world, dt));
        Guard("fauna", () => _fauna.Sync(_world, _blight, dt));
        Guard("biome landmarks", () => _biomeLandmarks.Sync(_world, dt));
        // Her colours follow her light (HerColor.FollowLight): her body, glow, light and tips, as her beam and shots.
        if (_world is not null)
        {
            // (0.296.0) Mixed with the colours of every lumen she has gathered: her own light is the mix's white.
            var hue = Mix.Colour(_world.HerSpectrum.Colour);
            InkDeep.Game.Fx.HerColor.FollowLight(new Color(hue.X, hue.Y, hue.Z));
            // Her beam and shots: the mix on white light (unless a tint was picked in the F1 menu).
            var mixed = Mix.Colour();
            var tint = new Color(mixed.X, mixed.Y, mixed.Z);
            if (InkDeep.Game.Fx.HerColor.WeaponTint == _mixTint && tint != _mixTint)
            {
                _mixTint = tint;
                InkDeep.Game.Fx.HerColor.SetWeaponTint(tint);
            }
        }
        Guard("vaults", () => _vaults.Sync(_world, dt));
        _camera.SetHeats(_vaults.Heats, _vaults.HeatCount);
        if (_dbgBlast) DebugBlast(dt);
        _blasts.Step(dt, _combat.Swells);
        Guard("relics", () => _relics.Sync(_world, dt, _combat));
        Guard("hazards", () => _hazards.Sync(_world));
        Guard("pufferlings", () => _puffers.Sync(_world, dt));
        Guard("reef fish", () => _reefFish.Sync(_world, dt));
        Guard("corruption", () => SyncCorruption(dt, alpha));
        // Verification (`--dbg-numbers`): sample hits round her every half second, to check how the numbers read.
        if (_dbgNumbers && (_dbgNumbersIn -= dt) <= 0f)
        {
            _dbgNumbersIn = 0.5f;
            foreach (var (dx, dy, size) in new[] { (3f, 0f, 12f), (-3f, 1f, 3.4f), (0f, -3f, 27f) })
                _damage.Show(new PlaneEvent(PlaneEventType.MobHit, _world.Player.Position + new System.Numerics.Vector2(dx, dy), System.Numerics.Vector2.Zero, size));
        }
        _damage.Tick(dt);
        Guard("boss", () => _boss.Sync(_world, dt));
        Guard("clam rooms", () => _clamRooms.Sync(_world, dt));
        Guard("seals", () => _seals.Sync(_world, dt, _camera.Camera));
        // A sealed wall grinding down into the sand (or back up out of it): the ground shakes as long as it goes.
        if (_seals.Sliding) _camera.Shake(0.22f);
        // Her lumens pouring into the bank at a spring: a soft steady tremor.
        if (_world.Banking) _camera.Shake(0.06f);
        if (_dbgRedShot && _world.Time >= 1f)
        {
            _dbgRedShot = false;
            var (her, aim) = (_world.Player.Position, _world.Player.Aim);
            _world.MurkShots.Add(new MurkShot { Position = her + aim * 7f, From = her + aim * 7f, Velocity = -aim * 2.5f, FallAt = 20f });
        }
        if (_dbgRouse && _world.Time >= 2f)
        {
            _dbgRouse = false;
            foreach (var w in _world.Inkwardens) w.Corruption.Hit(0.5f);
        }
        if (_dbgSealLeak && _world.Time >= 2f)
        {
            _dbgSealLeak = false;
            int from = _world.Events.Count;
            var her = _world.Player.Position;
            _world.DebugSealLeak(_world.Leaks.Where(v => !v.Sealed).OrderBy(v => System.Numerics.Vector2.Distance(v.Position, her)).FirstOrDefault());
            for (int i = from; i < _world.Events.Count; i++)
            {
                _adventure.OnEvent(_world, _world.Events[i]);
                CorruptionEvent(_world.Events[i]);
            }
        }
        if (_dbgSeal > 0 && _world.Time >= 1f)
        {
            int from = _world.Events.Count;
            _world.DebugStrikeSeal();
            for (int i = from; i < _world.Events.Count; i++)
            {
                _seals.OnEvent(_world, _world.Events[i]);
                CorruptionEvent(_world.Events[i]);
            }
            _dbgSeal = 0;
        }
        SyncPearlGlows();
        _darkness.SpringLight = _springs.Falling;
        _darkness.SpringRunner = _springs.Runner;
        Guard("reef darkness", () => _darkness.Sync(_world, _combat, _pearlGlows, _pearlGlowColors, _holes));
        ReefWarmLights.Sync(_world);
        // (No close framing under the menus since 0.282.0: the ink overlay covers the sea instead.)
        const float arenaZoom = 1.7f;
        _camera.Zoom = _map.FinalArena ? arenaZoom : 1f;
        // In a fight the camera draws in on her (and so tells her of danger near that she cannot see yet); calm, it
        // stands back again. Not in a haven, nor while the pause menu frames her.
        // (Creatures round her never draw the camera in: only a boss's battle does.)
        _camera.Tense(!_map.FinalArena && _world.Boss is { Stage: BossStage.Fight }, dt);
        // Dashing, the camera leads a little the way she dashes (quickly), and eases back once she is through.
        var dasher = _world.Player;
        var dashTo = dasher.IsDashing && dasher.Velocity.LengthSquared() > 0.01f && !Paused
            ? new Vector3(dasher.Velocity.X, 0f, dasher.Velocity.Y).Normalized() * DashLead : Vector3.Zero;
        _dashLead = _dashLead.Lerp(dashTo, 1f - Mathf.Exp(-(dashTo == Vector3.Zero ? 2.2f : 9f) * dt));
        // (The camera follows her, never her beam.)
        var focus = Focus(alpha);
        var lead = _dashLead;
        if (_map.FinalArena)
        {
            var centre = _world.ArenaCenter;
            lead = new Vector3(centre.X, focus.Y, centre.Y) - focus;
        }
        TrackCamera(focus, dt, look: lead);
        _fisheye.TrackFocus(_camera.Camera, focus);
        _motes?.Track(_camera.Camera, focus.Y, Paused ? 0f : dt);
        if (!Paused && !_world.Defeated)
        {
            _pearlCalls.Step(_world, _level.GlobalPosition, _bell.GlobalPosition, _camera.Camera, dt);
        }
        Guard("wakes", SyncMovementWakes);
        // The cutout (inkdeep-cubes' rule, level_frame's lf_see_cut): no wall drawn but one that may be. In a sub-level on
        // at once while rock hides her and SeeHoldSeconds after, then off at once. An open level's reef volume dissolves on the camera's side
        // of her instead (reef_volume): no cut. (Our camera keeps its own cut-out ray: none, as before Lantern Passage.)
        Vector3? orthoRay = null;
        if (Sea is null)
        {
            bool hidden = _level.Hides(_bell.GlobalPosition, _camera.Camera.GlobalPosition, orthoRay);
            _seeThrough = hidden ? SeeHoldSeconds : Mathf.Max(0f, _seeThrough - dt);
            _level.SeeThrough(_bell.GlobalPosition, SeeThroughRadius, _dbgNoCarve || _seeThrough <= 0f ? 0f : 1f, orthoRay ?? Vector3.Zero);
        }
        // The water she stirs (FlowField): her wake, and the creatures'; soft things bend in it.
        _flow.Follow(Focus(alpha));
        _flow.Stir(_world.Player.Position, _world.Player.Velocity, 1.3f + 0.12f * _world.Player.Velocity.Length(), 0.55f);
        foreach (var mob in _world.Mobs)
            if (mob.Alive && mob.Velocity.LengthSquared() > 0.5f) _flow.Stir(mob.Position, mob.Velocity, 1.4f, 0.35f);
        _flow.Step(dt);
        _level.UpdateCanopy(_world.Player.Position, dt, _camera.Camera.GlobalPosition);
        // A hole opens as its leak is sealed: the sand over it drains away into it.
        for (int i = 0; i < _holeOpen.Count && i < _map.Holes.Count; i++)
        {
            if (_holeOpen[i] >= 1f || !_world.HoleOpen(i) || _world.IsCrack(i)) continue;
            if (_holeOpen[i] <= 0f)
            {
                _sfx.Play("sand_sink", -4f, 0f);
                _haptics.Pulse(0.25f, 0.5f, 1f);
            }
            _holeOpen[i] = Mathf.Min(1f, _holeOpen[i] + dt / CrackOpenSeconds);
            _level.SetHoleOpen(i, _holeOpen[i]);
        }
        // The Crack opens: the sand over it sags, turns and drains away into the dark, and its glow comes up.
        if (_map.HasBoss && _world.ExitOpen && _crackOpen < 1f)
        {
            if (_crackOpen <= 0f)
            {
                _camera.Shake(0.3f);
                _sfx.Play("sand_sink", -2f, 0f);
                _haptics.Pulse(0.3f, 0.6f, 1.2f);
            }
            _crackOpen = Mathf.Min(1f, _crackOpen + dt / CrackOpenSeconds);
            _level.SetCrackOpen(_crackOpen);
        }
        var p = _world.Player;
        _debugMap.SetPlayer(_world.Player.Position);
        // Lantern Pearl: a brighter glow shows more of the level around her.
        float glow = _world.Run.Loadout.Stats[Stat.Glow];
        _fog.Reveal(p.Position, RevealRadius * (1f + 0.5f * (glow - 1f)), RevealSoft);
        // Brass Compass: every place on the map (secret rooms stay hidden).
        _fullMap.Landmarks = _world.Run.Loadout.Flags.Contains("landmarks");
        SyncArrows(dt);
        DrawCrosshair();
        // The places she has been to.
        var inside = _map.Pois.Where(poi => _map.Shown(poi) && System.Numerics.Vector2.Distance(poi.Position, p.Position) <= poi.Radius + 1.5f)
            .OrderBy(poi => System.Numerics.Vector2.Distance(poi.Position, p.Position)).FirstOrDefault();
        if (inside is not null) _visited.Add(_map.Pois.IndexOf(inside));
        // The Tab map: the whole screen, framing the level's outline.
        _fullMap.Frame(new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size));
        _fullMap.Player = p.Position;
        _fullMap.Clock = HudView.Clock(_elapsed);
        if (p.Velocity.LengthSquared() > 0.04f) _fullMap.PlayerHeading = p.Velocity;
        int left = _world.Mobs.Count(m => m.Alive);
        _info.Text = $"{_id} · mobs {left}/{_world.Mobs.Count} · pearls {_run!.Items.Count}   attempt {_map.Attempt + 1}   pos {p.Position.X:0.0}, {p.Position.Y:0.0}   " +
                     $"{Engine.GetFramesPerSecond():0} FPS" +
                     "\nWASD swim · Space dash · click or arrows to shoot · " + "Ctrl switches glow / beam" + " · Shift over a hole dives · Tab map · Esc pause · F1 debug menu · F3 debug map · R regenerate";
        Capture();
    }

    // ───────────────────────── the dive (DESIGN-TOPDOWN §4.6) ─────────────────────────

    /// <summary>She dives: the level is cleared, the sim stops, and the dive plays out over the level below.</summary>
    void BeginDive()
    {
        _accumulator = 0;
        _recorder.LevelCleared(_world, _levelTime);
        Earned(_achievements.LevelCleared(_world));
        AddToRun();
        _diving = true;
        _darkness.HideBeams();
        SetSeaReview(false);
        _seaMini.Hide();
        // (The sun's shade stays this level's till she sinks; then the level below's, cast ahead: StepDive.)
        _belowShaded = false;
        _diveTime = 0f;
        _diveFrom = _world.Player.Position;
        // Down the hole she is over (the first, if she is somehow over none; on an open level, anywhere: none).
        _diveHole = Sea is not null ? _world.HoleUnder : Math.Max(0, _world.HoleUnder);
        var next = _diveTo = DestinationOf(_diveHole);
        _sliding = Slides(next);
        if (_sliding) BeginSlide(next);
        _lookFrom = Look;
        _lookTo = _sliding && Sea?.Finite is { } reef && !Crossover.IsFinale(next)
            ? reef.Layout is null ? ReefLook.ForBiome(reef.BiomeAt(_slideLanding, SliceOf(next)), next.Depth) : ReefLook.For(next.Depth)
            : ReefLook.Of(next);
        _bell.Kick();
        _hud.Diving = true;
        _holes.Visible = false;
        _camera.SetDiveCurrents(_holes);
        if (_captureDir is not null || _perf) GD.Print($"Dive begins at frame {_frame} from {_diveFrom + _seaW} (sea) to {Crossover.Where(_diveTo)} ({Biomes.Of(_diveTo)}){(_map.SilentApproach ? $" · {RunFinale.Drop} m descent" : "")}");
        // The level's life stays behind (only she goes down): it fades out with the iris (FadeLevelLife).
    }

    static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp(t, 0f, 1f));

    /// <summary>This dive's level below is drawn with its own sun's shade (SunMap.ShowAhead), from BelowShadeAt seconds in.</summary>
    bool _belowShaded;
    const float BelowShadeAt = 0.75f;

    /// <summary>
    /// One frame of the dive. She gathers (a flare), then a hard stroke turns her head-first and she sinks a level's drop
    /// down the shaft in pulses, then rights herself and settles. The camera falls with her and pulls in; the level above
    /// opens like an iris from the hole outward, revealing the level below; the focus, the sea surface and the water
    /// sink with her; through the Crack, the next depth's look blends in. If the level below is not made yet, she holds
    /// at the lip of the shaft until it is.
    /// </summary>
    void StepDive(float dt)
    {
        if (_sliding)
        {
            StepSlide(dt);
            return;
        }
        _diveTime += _map.SilentApproach ? dt / RunFinale.DiveBands : dt;
        // The level below whole before she sinks (docs/DIVE.md): made, its corruption laid, its sun's shade cast. Till
        // then she holds at the lip; so it never shows lit and is then covered in shade as she arrives.
        if (_below is not null && _belowMap is { } belowMap) InkDeep.Game.Fx.SunMap.Prepare(belowMap, InkDeep.Game.Fx.SunLight.Direction);
        bool ready = _below is not null && _belowHole == _diveHole && _belowCorruption is null
            && _belowMap is { } made && InkDeep.Game.Fx.SunMap.Ready(made);
        if (!ready && _diveTime > 0.25f) _diveTime = 0.25f;
        // Once the iris has opened most of the view onto the level below, its shade is what is drawn (read where that
        // level lies); the level above, nearly all cut away by then, keeps its own till that moment.
        if (ready && !_belowShaded && _diveTime > BelowShadeAt)
        {
            _belowShaded = InkDeep.Game.Fx.SunMap.ShowAhead(_belowMap!, _belowOffset);
            // (From an open level the iris leads only to a template one: from here its see-cut, not the reef volume's
            // dissolve and mist. Not sooner: the open level's walls, unclipped, would rise through its cap.)
            if (_belowShaded && Sea is not null) RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_volume"), 0f);
        }
        float t = _diveTime, k = Mathf.Clamp(t / DiveSeconds, 0f, 1f);
        // The descent: in three pulses, each a quick lurch then a glide.
        float sink = Ease((t - 0.25f) / 0.95f);
        sink = Mathf.Clamp(sink + 0.04f * Mathf.Sin(Mathf.Clamp((t - 0.25f) / 0.95f, 0f, 1f) * Mathf.Pi * 3f), 0f, 1f);
        float drop = sink * (_map.SilentApproach ? RunFinale.Drop : LevelMap.LevelDrop);
        // A small rise as she gathers, before the stroke.
        float gather = Mathf.Sin(Mathf.Clamp(t / 0.25f, 0f, 1f) * Mathf.Pi) * 0.35f;
        _bell.DiveDepth = drop - gather;
        _bell.DiveTurn = Ease((t - 0.2f) / 0.3f) * (1f - Ease((t - 1.1f) / 0.4f));
        _bell.Sync(_world, 1f, dt);
        SyncLantern();

        var focus = new Vector3(_diveFrom.X, LevelMap.SwimBand - drop, _diveFrom.Y);
        // In and back out, easing to rest at both ends (sin²): the view is still when the world is moved back.
        float pull = Mathf.Sin(Mathf.Pi * k);
        _camera.Zoom = 1f - 0.35f * pull * pull;
        TrackCamera(focus, dt);
        _camera.SetSwimLevel(-drop);
        var look = _lookFrom == _lookTo ? _lookFrom : ReefLook.Blend(_lookFrom, _lookTo, sink);
        if (_lookFrom != _lookTo) ApplyLook(look);
        SetDepthToneBetween(sink);
        look.SetDrop(drop);

        // The iris: the level above is cut away from the hole outward; the level below shows inside the same ring.
        var centre = HoleCenter(_diveHole);
        var hole = new Vector2(centre.X, centre.Y);
        // It opens from nothing (its dissolving edge reaches 3 m past the radius) to the shaft's width as she gathers,
        // then sweeps outward.
        float radius = t < 0.35f ? Mathf.Lerp(-3f, 6f, Ease(t / 0.35f)) : Mathf.Lerp(6f, 150f, Mathf.Pow(Ease((t - 0.35f) / 0.9f), 2f));
        _level.SetPortal(hole, radius, 1);
        if (ready) _below!.SetPortal(hole, Mathf.Max(radius, BelowPortal), 2);
        // What lived on the level above goes with it: each piece as the iris's edge passes, the rest with the descent;
        // the Crack's glow, light and bubbles fade as she sinks through it. All gone before the level is let go.
        float stay = 1f - Ease((t - 0.3f) / 1.0f);
        // The fading edge grows out from the shaft over the first half second (what sits over it does not just vanish),
        // then follows the iris.
        FadeLevelLife(hole, Mathf.Lerp(-5f, radius, Ease(t / 0.45f)), stay);
        _level.FadeCrack(stay);
        // The minimap dives too: it zooms in on her and fades away (the new level's fades in once she is down).
        _arrows.DiveOut(Ease(t / 0.9f));
        _damage.Tick(dt);
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (_diveTime >= DiveSeconds && ready) FinishDive();
    }

    /// <summary>
    /// She is down: the level below becomes the level, and the whole world (camera, specks, her strands) moves back by the
    /// level's offset in the same frame, so nothing on screen moves. Its patterns are drawn from its absolute origin, so
    /// they do not move either.
    /// </summary>
    void FinishDive()
    {
        var offset = _belowOffset;
        var shift = -offset;
        // (After a sweep she is at her landing: the level below's start.)
        var arrived = _sliding ? _belowMap!.Start.Position : _diveFrom - new System.Numerics.Vector2(offset.X, offset.Z);
        _sliding = false;
        // (The reef's streamer goes on with the level below: its tiles are the same volume's.)
        if (_belowShape?.Sea is not null) _below!.AdoptReef(_level.Reef ?? new ReefStreamer());
        _level.QueueFree();
        _level = _below!;
        _level.Visible = true;
        _below = null;
        var map = _belowMap!;
        _belowMap = null;
        _levelShape = _belowShape;
        _belowShape = null;
        _origin += new Vector2(offset.X, offset.Z);
        _level.Promote(_origin);
        _camera.Shift(shift);
        _camera.SetWorldOrigin(_origin);
        _camera.SetSwimLevel(0f);
        _camera.Zoom = 1f;
        _bell.Shift(shift);
        _bell.DiveDepth = 0f;
        _bell.DiveTurn = 0f;
        _hud.Diving = false;
        _holes.Visible = true;
        _diving = false;
        _id = _diveTo;
        _diveHole = -1;
        _holeShapes.Clear();
        _belowHole = -1;
        Timed("EnterLevel", () => EnterLevel(map, keepRun: true, 0, arrived));
        _arrows.Arrive();
        foreach (var view in LevelLife) ResetFade(view);
        Route();
        if (_captureDir is not null || _perf) GD.Print($"Dive finishes at frame {_frame}");
    }

    /// <summary>The views of a level's life: its creatures, pickups and shots, Queen Clam, damage numbers, currents.</summary>
    /// <summary>
    /// Everything of the level's own that is drawn beside its rock (the rock, its flora and its kelp are cut by the iris
    /// itself): its creatures and their ink, its places, leaks and lights, the reef's charge stones, seals, springs and
    /// mouths. All of it fades out with the dive or the ride (FadeLevelLife), so nothing just vanishes as the old level
    /// is let go.
    /// </summary>
    IEnumerable<Node> LevelLife => new Node[]
    {
        _crab, _combat, _puffers, _reefFish, _clamRooms, _geysers, _boss, _damage, _currents, _vases, _vaults, _relics, _abyss,
        _chargeStones, _shopCrystals, _cores, _lamps, _seals, _surgeView, _blight, _adventure, _springs, _portals,
        _vapour,
    };

    /// <summary>
    /// Fades the old level's life during the dive: each piece fades out over a few metres as the iris's dissolving edge
    /// passes over it (as the reef under it does), and whatever is left fades with <paramref name="stay"/> (1 → 0), so
    /// nothing is switched off in one frame. It only ever fades further. Its lights dim with it. Of the level itself,
    /// what the iris does not cut (its plainly drawn glows and lights) fades the same way.
    /// </summary>
    void FadeLevelLife(Vector2 hole, float radius, float stay)
    {
        foreach (var view in LevelLife) FadeTree(view, hole, radius, stay, all: true);
        FadeTree(_level, hole, radius, stay, all: false);
    }

    /// <summary>
    /// One tree faded (FadeLevelLife). <paramref name="all"/>: every mesh in it; else only those the iris does not cut
    /// (not drawn with the level's own shaders).
    /// </summary>
    static void FadeTree(Node node, Vector2 hole, float radius, float stay, bool all)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Node3D n && n.IsInsideTree())
            {
                var p = n.GlobalPosition;
                float keep = Mathf.Clamp((new Vector2(p.X, p.Z).DistanceTo(hole) - (radius - 3f)) / 5f, 0f, 1f) * stay;
                if (child is GeometryInstance3D g && (all || !IrisCuts(g)))
                {
                    g.Transparency = Mathf.Max(g.Transparency, 1f - keep);
                    // Gone, it is hidden too: a shader that sets its own alpha takes no transparency, and must not stay
                    // on after the iris has passed it, to vanish as the level is let go.
                    if (keep <= 0.02f && g.Visible)
                    {
                        g.Visible = false;
                        g.SetMeta("dive_hidden", true);
                    }
                    // Fading, it casts no shadow on the level below (a faded clam must not leave hers behind).
                    if (g.Transparency > 0f && g.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off)
                    {
                        g.SetMeta("dive_shadow", (int)g.CastShadow);
                        g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    }
                }
                else if (child is Light3D light)
                {
                    // (Its energy as it was, the first time; then only ever dimmer.)
                    if (!light.HasMeta("dive_energy")) light.SetMeta("dive_energy", light.LightEnergy);
                    light.LightEnergy = Mathf.Min(light.LightEnergy, (float)light.GetMeta("dive_energy") * keep);
                }
                else if (child is Decal decal)
                {
                    if (!decal.HasMeta("dive_modulate")) decal.SetMeta("dive_modulate", decal.Modulate);
                    var was = (Color)decal.GetMeta("dive_modulate");
                    decal.Modulate = was with { A = Mathf.Min(decal.Modulate.A, was.A * keep) };
                }
            }
            FadeTree(child, hole, radius, stay, all);
        }
    }

    /// <summary>Whether a mesh of the level is drawn with a shader of its own (the level's: the iris cuts it itself).</summary>
    static bool IrisCuts(GeometryInstance3D g) =>
        g.MaterialOverride is ShaderMaterial
        || g is MeshInstance3D { Mesh: { } mesh } m && mesh.GetSurfaceCount() > 0 && m.GetActiveMaterial(0) is ShaderMaterial
        || g is MultiMeshInstance3D { Multimesh.Mesh: { } many } && many.GetSurfaceCount() > 0 && many.SurfaceGetMaterial(0) is ShaderMaterial;

    /// <summary>A new level's life is drawn whole again.</summary>
    static void ResetFade(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is GeometryInstance3D g)
            {
                g.Transparency = 0f;
                if (g.HasMeta("dive_hidden"))
                {
                    g.Visible = true;
                    g.RemoveMeta("dive_hidden");
                }
                if (g.HasMeta("dive_shadow"))
                {
                    g.CastShadow = (GeometryInstance3D.ShadowCastingSetting)(int)g.GetMeta("dive_shadow");
                    g.RemoveMeta("dive_shadow");
                }
            }
            else if (child is Light3D light && light.HasMeta("dive_energy"))
            {
                light.LightEnergy = (float)light.GetMeta("dive_energy");
                light.RemoveMeta("dive_energy");
            }
            else if (child is Decal decal && decal.HasMeta("dive_modulate"))
            {
                decal.Modulate = (Color)decal.GetMeta("dive_modulate");
                decal.RemoveMeta("dive_modulate");
            }
            ResetFade(child);
        }
    }

    /// <summary>Adds the level she is leaving to the run's totals.</summary>
    void AddToRun()
    {
        _runMobs += _world.Stats.MobsDefeated;
        _runShells += _world.Stats.ShellsCollected;
        _runLeaks += _world.Stats.LeaksSealed;
        _runCores += _world.Stats.CoresTaken;
        _runTime += _levelTime;
    }

    void ResetRunTotals()
    {
        _runMobs = _runShells = _runLeaks = _runCores = 0;
        _runTime = 0f;
        _elapsed = 0f;
    }

    /// <summary>The final splash: the result and how far the run got, then a new run with a new seed.</summary>
    void BeginRunEnd(bool victory = false)
    {
        ResetMenu();
        _accumulator = 0;
        _ending = 0f;
        AddToRun();
        if (victory)
        {
            _recorder.RunWon(_world, _levelTime, _runTime);
            Earned(_achievements.LevelCleared(_world));
        }
        else _recorder.RunDied(_world, _runTime);
        // The run is over: nothing to continue (a debug run leaves the save as it was).
        if (_persist && !_debugRun && _jelly is null)
        {
            GameSave.Current.Run = null;
            GameSave.Write();
        }
        var time = TimeSpan.FromSeconds(_runTime);
        // The dive's summary: how deep, how far across the reefs, what she set right.
        var stats = new List<(string, string)>
        {
            ("Reached", Crossover.Where(_id)),
            ("Time", $"{(int)time.TotalMinutes}:{time.Seconds:00}"),
            ("Reefs crossed", $"{_reefs.Count}"),
            ("Leaks sealed", $"{_runLeaks}"),
            ("Light freed", $"{_runMobs} creatures · {_runCores} cores taken"),
            ("Shells collected", $"{_runShells}"),
            ("Pearls absorbed", $"{_run!.Items.Count}"),
            ("Seed", _seed.ToString()),
        };
        _runEndSplash = true;
        string finaleBoss = _world.Boss?.Spec.Name ?? HollowMoonBoss.Name;
        string? finaleTitle = victory ? "Dive complete" : _map.FinalArena ? $"{finaleBoss} ended the dive" : null;
        if (_jelly is { } diver)
        {
            // The dive is over (docs/DIVE.md §2): what she carried is lost; her level and what is banked are hers.
            int found = _run.Items.Count(id => !diver.Passives.Contains(id));
            int shells = Math.Max(0, _run.Shells - diver.Shells);
            SaveDive(diver, ended: true);
            stats.Insert(1, ("Lost", $"{found} pearls · {shells} shells"));
            stats.Insert(2, ("Kept", $"level {diver.Level} · {diver.Passives.Count} pearls · {diver.Shells} shells"));
            stats.RemoveAll(s => s.Item1 is "Pearls absorbed" or "Seed");
            _splash.Fill(finaleTitle ?? $"The Leak dimmed {diver.Name}", stats,
                victory ? $"{diver.Name} defeated {finaleBoss}." : "Her next dive starts at the top of the reef.");
        }
        else _splash.Fill(finaleTitle ?? "The corruption took Clementine", stats,
            victory ? $"Clementine defeated {finaleBoss}." : "Everything she carried is lost.");
        // Where her light came from and went (0.427.0), and what ended her.
        _splash.Balance(_run.Light, victory ? null : _run.Light.Ending());
        if (_captureDir is not null) GD.Print($"{(victory ? "Dive complete" : "Dive failed")} at frame {_frame}");
        OpenSplash();
    }

    void OpenSplash()
    {
        _splash.Modulate = new Color(1f, 1f, 1f, 0f);
        _splash.Visible = true;
        _transition = Transition.FadingIn;
        _transitionTime = 0f;
    }

    /// <summary>Enter, a click or A, as a press (a key or button already held when the prompt appears does not count).</summary>
    bool Confirmed()
    {
        bool down = Input.IsPhysicalKeyPressed(Key.Enter) || Input.IsPhysicalKeyPressed(Key.KpEnter) || Input.IsMouseButtonPressed(MouseButton.Left)
                    || Input.IsActionPressed(InputSetup.MenuAccept)
                    // Captures go on by themselves after a moment.
                    || _captureDir is not null && _transitionTime > 2f;
        bool pressed = down && !_confirmLatched;
        _confirmLatched = down;
        return pressed;
    }

    void StartLoading()
    {
        RelightBell();
        DropBelow();
        _nextMap = Shape(_id);
        _transition = Transition.Loading;
        _transitionTime = 0f;
    }

    void StepTransition(float dt)
    {
        _transitionTime += dt;
        switch (_transition)
        {
            case Transition.FadingIn:
                _splash.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_transitionTime / FadeSeconds, 0f, 1f));
                if (_transitionTime < FadeSeconds) return;
                if (_runEndSplash)
                {
                    // The run has ended. Wait for the player to choose where to go from the results.
                    _splash.Prompt(WaitPrompt());
                    _confirmLatched = true;
                    _transition = Transition.Waiting;
                    _transitionTime = 0f;
                }
                // The generator is pure and deterministic: it runs off the main thread while the splash shows.
                else StartLoading();
                break;
            case Transition.Loading:
                if (_nextMap is null || !_nextMap.IsCompleted) return;
                var task = _nextMap;
                _nextMap = null;
                if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
                else ShowLevel(task.Result, keepRun: !_runEndSplash, (long)(_transitionTime * 1000f));
                if (_runEndSplash)
                {
                    // A new run: straight in.
                    if (_jelly is null) Say($"New run · seed {_seed}");
                    _runEndSplash = false;
                    _transition = Transition.FadingOut;
                }
                else
                {
                    // The level is ready: wait until the player has read the page.
                    _splash.Prompt(WaitPrompt());
                    _confirmLatched = true;
                    _transition = Transition.Waiting;
                }
                _transitionTime = 0f;
                break;
            case Transition.Waiting:
                if (_runEndSplash && _persist && (Input.IsPhysicalKeyPressed(Key.Escape) || Input.IsActionPressed(InputSetup.MenuBack)))
                {
                    GoToTitle();
                    return;
                }
                if (!Confirmed()) return;
                // The click that closes the splash must not fire a shot.
                _fireBlocked = true;
                if (_runEndSplash && _jelly is { } diver)
                {
                    // Her next dive: a new reef from her seed, at the top, with what she has banked.
                    (_seed, _id, _) = DiveStart(diver);
                    ResetBiomePlan();
                    _customSeed = false;
                    ResetRunTotals();
                    _splash.Working("Shaping a new reef");
                    StartLoading();
                }
                else if (_runEndSplash)
                {
                    // A clean new game: new seed, the first level, no pearls or shells.
                    _seed = SeedCode.NewRandom();
                    ResetBiomePlan();
                    _customSeed = false;
                    _id = RunStart();
                    ResetRunTotals();
                    _splash.Working("Shaping a new reef");
                    StartLoading();
                }
                else
                {
                    _transition = Transition.FadingOut;
                    _transitionTime = 0f;
                }
                break;
            case Transition.FadingOut:
                _splash.Modulate = new Color(1f, 1f, 1f, 1f - Mathf.Clamp(_transitionTime / FadeSeconds, 0f, 1f));
                _veil.Modulate = _splash.Modulate;
                if (_transitionTime < FadeSeconds) return;
                _splash.Visible = false;
                _veil.End();
                _transition = Transition.None;
                break;
        }
    }

    /// <summary>A status line for the F3 debug panel (nothing on the HUD: the game shows no log of messages).</summary>
    /// <summary>A message for her: the HUD's banner (HudView.Say).</summary>
    void Say(string text) => _hud.Say(text);

    void TogglePause()
    {
        if (_pause.IsOpen) Resume();
        else if (!_debug.Visible)
        {
            _pause.Restartable = _jelly is null;
            _pause.AimAssist = _view.AimAssist;
            // Her light in physical terms in this water (PlaneOptics.cs).
            _pause.LightCard = _world.Options.Optics ? (_world.HerLightPhysics, _world.Water.Name, _world.Rock.Name) : null;
            _pause.Open(_world.Run, _catalog, _seed.ToString(), $"{Crossover.Where(_id)} · {HudView.Clock(_elapsed)}", _world.Player.Hp, _achievementData);
            if (_pad) _pause.FocusFirst();
            if (_pauseTab >= 0) _pause.ShowTab(_pauseTab);
        }
    }

    /// <summary>A saved run's corruption, from its health and the pearls it carries (they set her meter's size).</summary>
    static string CorruptionText(float hp, System.Collections.Generic.IEnumerable<string> items, ItemCatalog? catalog, Tuning tuning)
    {
        float max = Loadout.Build(catalog, items.ToList(), tuning).Stats.MaxHp;
        return $"{Mathf.RoundToInt(Mathf.Clamp(1f - hp / Mathf.Max(max, 1f), 0f, 1f) * 100f)}% corrupted";
    }

    /// <summary>Synergies her pearls have made that she has not been told of yet (each once a run).</summary>
    readonly HashSet<string> _announced = new();

    /// <summary>A pearl just made a synergy: its name and what it does, a chime, a flare of her light.</summary>
    void AnnounceSynergies()
    {
        if (_catalog is null) return;
        foreach (string id in _world.Run.Loadout.Synergies)
        {
            if (!_announced.Add(id)) continue;
            var syn = _catalog.Synergies.FirstOrDefault(s => s.Id == id);
            if (syn is null) continue;
            _sfx.Play("synergy", -2f, 0f);
            _combat.Shockwave(_world.Player.Position, 3f, 0.6f);
        }
    }

    /// <summary>The corruption war's moments: shakes, sounds and words (the sights are BlightView's).</summary>
    void CorruptionEvent(in PlaneEvent e)
    {
        switch (e.Type)
        {
            case PlaneEventType.LeakTied:
                // A staple in: a clear note, rising as the leak fills.
                _haptics.Pulse(0.2f, 0.1f, 0.08f);
                int inNow = (int)e.Size;
                if (_world.Leaks.Find(v => !v.Sealed && v.Staples == inNow) is { } stapled)
                    _sfx.PlayPitched("bell_ring", 0.9f + 0.6f * stapled.Glow, -11f);
                break;
            case PlaneEventType.LeakUntied:
                _sfx.PlayPitched("pop", 0.6f, -10f);
                break;
            case PlaneEventType.LeakArmStruck:
                // Her light slaps an arm aside (a stapled one only stops it).
                _sfx.PlayPitched("pop", e.Size > 0f ? 0.8f : 1.2f, -9f);
                break;
            case PlaneEventType.GlowToggled:
                // A lamp's pull-chain, under water: a touch lower as it goes out.
                _sfx.PlayPitched("lamp_switch", e.Size > 0f ? 1.05f : 0.92f, -4f);
                Say(e.Size > 0f ? "Glow on" : "Glow off · unseen while your beam is dark");
                break;
            case PlaneEventType.LeakSealed:
                ShowcaseLeakSealed(e.Position);
                // It pulls shut: a shudder, felt; the count of those left.
                _camera.Shake(0.4f);
                _haptics.Pulse(0.7f, 0.5f, 0.4f);
                _sfx.PlayPitched("pop", 0.35f, -2f);
                _sfx.PlayPitched("bell_ring", 0.85f, -6f);
                // (No count: a leak sealed opens the hole under it, and that is enough to go on.)
                Say("Leak sealed · the hole under it opens");
                break;
            case PlaneEventType.ExitOpened:
                _sfx.PlayPitched("bell_ring", 0.6f, -4f);
                if (_map.HasBoss && e.Size < 0f) Say("The way down is open");
                break;
            case PlaneEventType.DealRefused:
                _sfx.PlayPitched("pop", 0.5f, -8f);
                Say("Too little left to cut");
                break;
            case PlaneEventType.ClawCut:
                // The claw shuts on her arms: a heavy snap, felt.
                _camera.Shake(0.7f);
                _haptics.Pulse(0.9f, 0.7f, 0.3f);
                _sfx.PlayPitched("pop", 0.4f, -2f);
                Say("The crab takes its due");
                break;
            case PlaneEventType.LastLight:
                _camera.Shake(0.8f);
                _sfx.PlayPitched("bell_ring", 0.7f, -3f);
                break;
            case PlaneEventType.MainCurrentWoke:
                // The water remembers its way: a long swell, felt, as the healthy current starts up again.
                _haptics.Pulse(0.3f, 0.2f, 0.8f);
                _sfx.PlayPitched("bell_ring", 0.5f, -5f);
                if (!_world.ExitOpen) Say("The main current runs again");
                break;
            case PlaneEventType.AnemoneTurned:
                _sfx.PlayPitched("curse_enter", 1.6f, -12f);
                break;
            case PlaneEventType.GuardiansWoke:
                // Its guardians wake: a low call.
                _sfx.PlayPitched("curse_enter", 1.5f, -12f);
                break;
            case PlaneEventType.DenCleared:
                // A den's battle is over: a bell, a felt lift, its payout out, and its cleansing wave running out over the nave
                // (unseen but in the corruption going up in magic particles as it passes).
                _sfx.PlayPitched("bell_ring", 1.15f, -6f);
                _haptics.Pulse(0.4f, 0.3f, 0.25f);
                _camera.Shake(0.2f);
                Say("Den cleared");
                break;
            case PlaneEventType.BlightrootBurst:
                _camera.Shake(0.35f);
                _sfx.PlayPitched("bell_ring", 0.75f, -8f);
                Say("A Blightroot starves and bursts");
                break;
            case PlaneEventType.MurklingBurst:
                if (e.Direction.X > 0.5f)
                {
                    // A prime freed: a deep burst, felt.
                    _sfx.PlayPitched("bell_ring", 0.6f, -4f);
                    _camera.Shake(0.35f);
                    _haptics.Pulse(0.6f, 0.4f, 0.3f);
                }
                else _sfx.PlayPitched("pop", 0.6f, -6f);
                break;
            case PlaneEventType.MurklingVanished:
                _sfx.PlayAt("pop", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -12f);
                break;
            case PlaneEventType.MurklingReappeared:
                _sfx.PlayAt("snap", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -9f);
                break;
            case PlaneEventType.BlightrootSwing:
                // A Blightroot rears back to swing at her: a creak of its pole.
                _sfx.PlayPitched("pop", 0.55f, -10f);
                break;
            case PlaneEventType.BlightrootSlam:
                // Its head comes down like a hammer: a deep thud and a jolt (the water it shoves: BlightView.Octopus).
                _sfx.PlayPitched("pop", 0.35f, -4f);
                _camera.Shake(e.Size > 0f ? 0.4f : 0.25f);
                break;
            case PlaneEventType.CrustBroken:
                _camera.Shake(0.3f);
                _sfx.PlayPitched("bell_ring", 1.2f, -10f);
                Say(e.Size > 0f ? $"Crust broken: {Mathf.RoundToInt(e.Size)} left" : "The last of her crust falls away");
                break;
            case PlaneEventType.SpringEntered:
                _sfx.PlayPitched("merge", 1.2f, -8f);
                break;
            case PlaneEventType.SpringCleansed:
                _sfx.PlayPitched("bell_ring", 1.4f, -10f);
                Say("Wholly cleansed");
                break;
            case PlaneEventType.BiomeLandmarkOpened:
                _sfx.PlayAt("chime", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -6f, 0.1f);
                _combat.LightBurst(e.Position, 1.3f);
                break;
            case PlaneEventType.SporeBloomReleased:
                _sfx.PlayAt("gurgle", new Vector3(e.Position.X, LevelMap.SwimBand, e.Position.Y), -8f, 0.15f);
                break;
            case PlaneEventType.PrismSplit:
            case PlaneEventType.PrismJoined:
                // Her light splits into its colours (or they flow back together): a jolt, the picture's colours pulled
                // apart for a moment, and a burst of light from her.
                _camera.Shake(0.35f);
                if (!_view.ReducedMotion)
                {
                    _camera.Aberrate();
                    _camera.EdgeFlash();
                }
                _combat.LightBurst(e.Position, 3.5f);
                _sfx.PlayPitched("bell_ring", e.Type == PlaneEventType.PrismSplit ? 1.5f : 1.25f, -6f);
                _sfx.PlayPitched("synergy", 1.2f, -10f);
                _haptics.Pulse(0.5f, 0.4f, 0.25f);
                break;
            case PlaneEventType.BossBrood:
                // Drippus Prime births a murkling: a wet pop as the piece snaps off it.
                _sfx.PlayPitched("pop", 0.5f, -7f);
                _sfx.PlayPitched("merge", 0.7f, -12f);
                break;
            case PlaneEventType.BossBounceWarn:
                // Its side dimples toward her: a low, rubbery creak.
                _sfx.PlayPitched("merge", 0.35f, -10f);
                break;
            case PlaneEventType.BossBounce:
                // The bounce: a deep rubbery boing, a thump in the controller and a small shake.
                _sfx.PlayPitched("pop", 0.3f, -3f);
                _sfx.PlayPitched("spout", 0.55f, -9f);
                _haptics.Pulse(0.7f, 0.5f, 0.2f);
                _camera.Shake(0.3f);
                break;
            case PlaneEventType.BombSplash:
                // (Its boom is every explosion's: Blast.)
                if (System.Numerics.Vector2.Distance(e.Position, _world.Player.Position) < 8f) _camera.Shake(0.15f);
                break;
            case PlaneEventType.GeyserSpray:
                // A geyser bursts: a deep bubbling pop, and a jolt when she is close.
                _sfx.PlayPitched("pop", 0.45f, -8f);
                if (System.Numerics.Vector2.Distance(e.Position, _world.Player.Position) < 10f) _camera.Shake(0.12f);
                break;
            case PlaneEventType.MurkShotBurst:
                // A wet little pop, higher than a bomb's splash.
                _sfx.PlayPitched("merge", 1.6f, -12f);
                break;
            case PlaneEventType.FishFreed:
                // A fish again: a bright little chime.
                _sfx.PlayPitched("bell_ring", 1.8f, -14f);
                break;
            case PlaneEventType.ThumpLand:
                // A Thumpsquirt comes down: a deep thud, felt when it is near.
                _sfx.PlayPitched("pop", 0.4f, -6f);
                if (System.Numerics.Vector2.Distance(e.Position, _world.Player.Position) < 10f) _camera.Shake(0.22f);
                break;
            case PlaneEventType.LashOut:
                _sfx.PlayPitched("merge", 1.9f, -10f);
                break;
            case PlaneEventType.LashCatch:
                // Caught (her, not a fish): a jolt.
                if (e.Size == 0f)
                {
                    _camera.Shake(0.2f);
                    _haptics.Pulse(0.5f, 0.3f, 0.2f);
                }
                _sfx.PlayPitched("pop", 1.3f, -8f);
                break;
            case PlaneEventType.FlounderShimmy:
                // A Hearthguard shimmies into the sand: a soft scuff, only near.
                if (System.Numerics.Vector2.Distance(e.Position, _world.Player.Position) < 12f) _sfx.PlayPitched("merge", 0.7f, -16f);
                break;
            case PlaneEventType.FlounderWindup:
                // Its needle draws out: a rising creak.
                _sfx.PlayPitched("merge", 1.5f, -9f);
                break;
            case PlaneEventType.FlounderStrike:
                _sfx.PlayPitched("pop", 1.6f, -9f);
                break;
            case PlaneEventType.FlounderBite:
                _camera.Shake(0.3f);
                _haptics.Pulse(0.6f, 0.4f, 0.2f);
                _sfx.PlayPitched("pop", 0.6f, -4f);
                break;
            case PlaneEventType.LashBite:
                _camera.Shake(0.45f);
                _haptics.Pulse(0.9f, 0.7f, 0.3f);
                _sfx.PlayPitched("pop", 0.35f, -2f);
                break;
            case PlaneEventType.LashStun:
                _sfx.PlayPitched("bell_ring", 0.8f, -8f);
                break;
            case PlaneEventType.LashFreed:
                _sfx.PlayPitched("bell_ring", 1.2f, -5f);
                break;
            case PlaneEventType.Warded:
                // Her light turned aside: a dull, muffled knock (not more than a few a second).
                if (_levelTime - _lastWardSound > 0.15f)
                {
                    _lastWardSound = _levelTime;
                    _sfx.PlayPitched("merge", 0.55f, -14f);
                }
                break;
            case PlaneEventType.WardenFreed:
                _sfx.PlayPitched("bell_ring", 1.3f, -6f);
                break;
            case PlaneEventType.ThumpBurst:
                _sfx.PlayPitched("bell_ring", 1.1f, -6f);
                break;
            case PlaneEventType.SealLit:
                // The emblem takes her light: a chime rising as it fills.
                _sfx.PlayPitched("bell_ring", 1.3f + 0.7f * e.Size, -12f);
                break;
            case PlaneEventType.SealOpened:
                // The wall slides down into the sand; the charts show the way in.
                _level.Slide(e.Position);
                _camera.Shake(0.45f);
                _haptics.Pulse(0.7f, 0.5f, 0.45f);
                _sfx.PlayPitched("pop", 0.35f, -2f);
                _sfx.PlayPitched("bell_ring", 0.9f, -6f);
                _sfx.PlaySecret();
                _fullMap.SetMap(_map, _world.SealedCaves);
                break;
            case PlaneEventType.SealClosed:
                // A barred arena's way in rises back up out of the sand behind her.
                _level.Raise(e.Position);
                _camera.Shake(0.45f);
                _haptics.Pulse(0.7f, 0.5f, 0.45f);
                _sfx.PlayPitched("pop", 0.3f, -2f);
                _sfx.PlayPitched("bell_ring", 0.7f, -6f);
                break;
            case PlaneEventType.MurkShotLanded:
                _sfx.PlayPitched("merge", 0.7f, -16f);
                break;
            case PlaneEventType.BlotterBorn:
                _sfx.PlayPitched("merge", 0.5f, -6f);
                break;
            case PlaneEventType.BlotterBurst:
                _camera.Shake(0.3f);
                _sfx.PlayPitched("bell_ring", 0.9f, -8f);
                _haptics.Pulse(0.5f, 0.5f, 0.3f);
                break;
        }
    }



    /// <summary>A sound at a place is heard full near her, fainter to −14 dB at HeardFar, not past it (null).</summary>
    float? Heard(System.Numerics.Vector2 at)
    {
        float far = System.Numerics.Vector2.Distance(at, _world.Player.Position);
        return far < HeardFar ? -14f * Mathf.Clamp((far - HeardNear) / (HeardFar - HeardNear), 0f, 1f) : null;
    }
    const float HeardNear = 8f, HeardFar = 26f;

    /// <summary>Her light's energy and growth back from a save (PlaneGrowth.cs).</summary>
    void LoadGrowth(float energy, Dictionary<string, float> growth)
    {
        _run!.Energy = energy;
        _run.Growth.Clear();
        foreach (var (name, v) in growth)
            if (Enum.TryParse<GrowthStat>(name, out var stat) && v > 0f) _run.Growth[stat] = v;
    }

    GrowthMenu _growth = null!;
    UpgradePopup _upgrade = null!;
    /// <summary>The action button pressed in a light spring: open its drawer.</summary>
    bool _growthAsked;

    void OpenGrowth()
    {
        if (_run is null) return;
        _sfx.PlayPitched("bell_ring", 1.2f, -10f);
        _growth.Open(_run.Energy, _run.Growth);
    }

    void CloseGrowth()
    {
        _growth.Close();
        _fireBlocked = true;
    }

    /// <summary>Her light as set by hand in the F1 menu (null: her pearls make it).</summary>
    LightSettings? _manualLight;
    bool _dbgF1;
    float _dbgGrow;
    string[]? _dbgLay;

    void CloseDebug()
    {
        _debug.Close();
        // The click that closed the menu must not fire a shot.
        _fireBlocked = true;
    }

    /// <summary>
    /// The first debug change makes this a debug run: it is not saved, and from here on it is recorded into a throwaway
    /// profile (the statistics keep what came before).
    /// </summary>
    void MarkDebugRun()
    {
        if (_debugRun || _run is null) return;
        _debugRun = true;
        _recorder = new PlaneProfileRecorder(new Profile());
        _recorder.StartRun(_seed.ToString(), _customSeed, _run.Items, continuing: false);
        _recorder.EnterLevel(_world, _id);
        // Achievements too: a debug run never earns one into the saved profile (its banners still show).
        _achievements = new PlaneAchievements(_recorder.Profile, _customSeed);
        Say("Debug run: not saved");
    }

    /// <summary>Debug: on to any level of the seed, keeping what she carries (at full HP if asked).</summary>
    void DebugGoTo(LevelId id, bool fullHp)
    {
        if (_diving || _transition != Transition.None)
        {
            Say("Wait for the level to finish loading");
            return;
        }
        MarkDebugRun();
        _run!.Hp = fullHp ? _run.MaxHp : _world.Player.Hp;
        _id = Crossover.Normalize(id);
        CloseDebug();
        Regenerate(keepRun: true);
        Say($"Debug: {_id}");
    }

    /// <summary>Debug: pearls switched; her HP stays within the new maximum, and the menu's boxes follow.</summary>
    void DebugPearlsChanged()
    {
        _world.Player.Hp = Mathf.Min(_world.Player.Hp, _run!.MaxHp);
        _run.Hp = _world.Player.Hp;
        _debug.Refresh(_run);
    }

    // The camera and bell use the same eased scale on every frame, including transitions.
    void TrackCamera(Vector3 focus, float dt, bool snap = false, Vector3 look = default)
    {
        // (The camera follows her lumens in steps of LumenTuning.CameraStep, not her body's finer ones; since 0.224.0 not
        // in a fight: it holds its distance until FightCalm seconds after her last shot, hit or hurt, then drifts there
        // gently. A level's first moments it settles on her at once, fight or not.)
        _sinceFight += dt;
        bool settling = _levelTime < Settle;
        if (snap || settling || _sinceFight >= FightCalm) _cameraTo = _world.CameraScale;
        _cameraScale = snap ? _cameraTo : Mathf.Lerp(_cameraScale, _cameraTo, 1f - Mathf.Exp((settling ? -10f : -1.5f) * dt));
        _camera.Track(focus, dt, snap, look, _cameraScale);
    }

    void DebugBlast(float dt)
    {
        _beamOn = false;
        if ((_dbgBlastClock -= dt) > 0f) return;
        _dbgBlastClock = 2f;
        var her = _world.Player.Position;
        var murk = _world.Murklings.Where(m => m.Present).OrderBy(m => System.Numerics.Vector2.Distance(m.Position, her)).FirstOrDefault();
        if (murk is not null && System.Numerics.Vector2.Distance(murk.Position, her) > 9f) murk = null;
        var at = murk is null ? NearWall(her)
            : murk.Position + System.Numerics.Vector2.Normalize(her - murk.Position + new System.Numerics.Vector2(1e-3f, 0f)) * 2f;
        _world.FlashBlast(at, 2.5f);
        _blasts.Add(at, 2.5f, BlastView.Kind.Light, _combat.Swells);
    }

    /// <summary>Verification: a point 1.5 m short of the nearest rock round her (within 10 m), else 4 m off her.</summary>
    System.Numerics.Vector2 NearWall(System.Numerics.Vector2 her)
    {
        for (float d = 1f; d <= 10f; d += 0.5f)
            for (int k = 0; k < 16; k++)
            {
                var dir = new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 16f), Mathf.Sin(k * Mathf.Tau / 16f));
                if (!_world.Map.IsOpen(her + dir * d)) return her + dir * Mathf.Max(d - 1.5f, 1f);
            }
        return her + new System.Numerics.Vector2(4f, -2f);
    }

    float _cameraScale = 1f, _cameraTo = 1f, _sinceFight = FightCalm;
    readonly BlastView _blasts = new();
    const float FightCalm = 3f, Settle = 1.5f;

    void SyncMovementWakes()
    {
        var camera = _camera.Camera;
        var bell = _bell.GlobalPosition;
        float height = CameraRig.ViewHeight(camera, camera.GlobalPosition.DistanceTo(bell));
        float width = height * GetViewport().GetVisibleRect().Size.Aspect();
        float tilted = height / Mathf.Sin(Mathf.DegToRad(CameraRig.Tilt));
        float span = Mathf.Max(width, tilted) * 1.25f + 8f;
        _wakes.Step(_world.LocalWater, new System.Numerics.Vector2(bell.X, bell.Z), ChartOrigin, span);
        _camera.SetWakes(_wakes, _view.ReducedMotion);
    }

    void Resume()
    {
        _pause.Close();
        // The click that closed the menu must not fire a shot.
        _fireBlocked = true;
    }

    /// <summary>The ink overlay (0.282.0): it floods in while a menu is open and draws back after; the frame pass blurs
    /// and darkens under it, the level's name shows, and the HUD stays sharp over it.</summary>
    void StepMenu(float dt)
    {
        _menuBlend = _pause.IsOpen || _growth.IsOpen || _upgrade.IsOpen ? Mathf.Min(1f, _menuBlend + dt / MenuIn) : Mathf.Max(0f, _menuBlend - dt / MenuOut);
        // (0.324.0) The Tab map lies on the same blur, there at once and gone at once (no flood in or out).
        _fisheye.SetOverlay(_seaFull.Visible && _readingChart ? 1f : Mathf.Max(_menuBlend, PearlLookEased));
        _hud.Overlay = _menuBlend;
    }

    /// <summary>A new level, a restart or her end: the menu is gone and the camera back at once.</summary>
    void ResetMenu()
    {
        _menuBlend = _pearlLook = 0f;
        _fisheye.SetOverlay(0f);
        _hud.Overlay = 0f;
        _pause.Shut();
        _upgrade.Shut();
        _growth.Close();
        _camera.Zoom = 1f;
    }

    void HandleKeys()
    {
        // Esc or Start pauses and resumes; B also resumes (and closes the debug menu).
        bool esc = Input.IsActionPressed(InputSetup.Pause);
        bool back = Input.IsActionPressed(InputSetup.MenuBack);
        // The upgrade drawer: Esc and B leave it (what is not kept goes back).
        if (_growth.IsOpen)
        {
            if (esc && !_escLatched || back && !_backLatched) CloseGrowth();
        }
        // (The upgrade popup waits for her choice: Esc does not pause over it.)
        else if (_upgrade.IsOpen) { }
        else if (esc && !_escLatched)
        {
            if (_debug.Visible) CloseDebug();
            else if (_seedField.HasFocus()) _seedField.ReleaseFocus();
            else TogglePause();
        }
        else if (back && !_backLatched && (_pause.IsOpen || _debug.Visible))
        {
            if (_debug.Visible) CloseDebug();
            else Resume();
        }
        _escLatched = esc;
        _backLatched = back;
        if (Paused)
        {
            SetSeaReview(false);
            return;
        }
        bool typing = _seedField.HasFocus();
        bool r = Input.IsPhysicalKeyPressed(Key.R) && !typing;
        if (r && !_rLatched) Regenerate(fromField: true);
        _rLatched = r;
        bool f3 = Input.IsPhysicalKeyPressed(Key.F3);
        if (f3 && !_f3Latched)
        {
            _debugMap.Visible = !_debugMap.Visible;
            _debugPanel.Visible = _debugMap.Visible;
        }
        _f3Latched = f3;
        bool f4 = Input.IsPhysicalKeyPressed(Key.F4);
        if (f4 && !_f4Latched) _lightMap.Next();
        _f4Latched = f4;
        // The whole level's map, held on Tab / Select (back in 0.322.0; 0.230.0 had kept it for review, --map, alone).
        bool reviewing = Input.IsActionPressed(InputSetup.Review) && !typing;
        bool debugMap = OS.GetCmdlineUserArgs().Any(arg => arg is "--map" or "--map-below");
        // (0.374.0) A tap (shorter than MapTap s) leaves it on the screen instead, very see-through (MapOverlayAlpha) and
        // the sea going on under it, till the next tap; held, it is the whole map as before, her mark's glow pulsing.
        ulong now = Time.GetTicksMsec();
        if (reviewing && !_reviewLatched) _reviewPressed = now;
        else if (!reviewing && _reviewLatched && now - _reviewPressed < (ulong)(MapTap * 1000f)) _mapOverlay = !_mapOverlay;
        _reviewLatched = reviewing;
        bool overlay = _mapOverlay && !reviewing && !debugMap;
        SetSeaReview(UsesSeaChart && (reviewing || debugMap), chart: debugMap);
        if (UsesSeaChart && overlay) _seaFull.Visible = true;
        var seen = new Color(1f, 1f, 1f, overlay ? MapOverlayAlpha : 1f);
        _seaFull.Modulate = _fullMap.Modulate = seen;
        _seaFull.ChartView.Pulse = reviewing;
        if (_seaFull.Visible) _seaFull.ChartView.QueueRedraw();
        _fullMap.Visible = !UsesSeaChart && (reviewing || debugMap || overlay);
    }

    /// <summary>
    /// How far out from its middle the outline of the body a hit struck runs: the body nearest the hit's place (the event
    /// carries its middle as it was struck; it may have moved on a little within the step).
    /// </summary>
    float Outline(PlaneEvent e)
    {
        var at = e.Position;
        // A Blightroot's head, a Lashjaw's skull and anything else: about a metre across.
        float best = 1.2f, radius = 0.6f;
        void Near(System.Numerics.Vector2 p, float r)
        {
            float d = System.Numerics.Vector2.Distance(p, at);
            if (d < best) (best, radius) = (d, r);
        }
        if (e.Type == PlaneEventType.VaseHit)
        {
            foreach (var v in _world.Vases) Near(v.Position, v.Radius);
            return radius;
        }
        if (e.Type == PlaneEventType.BossHit)
            return _world.Boss is { } boss && System.Numerics.Vector2.Distance(boss.Position, at) < 0.5f ? boss.Radius : PlaneBossTuning.SacRadius;
        // (A murkling's drawn body, its lobes swelling round it, reaches past its radius.)
        foreach (var m in _world.Murklings) Near(m.Position, m.Radius * 1.3f);
        foreach (var m in _world.Mobs) Near(m.Position, m.Radius);
        foreach (var b in _world.Blotters) Near(b.Position, BlotterTuning.ShellRadius);
        foreach (var w in _world.Inkwardens) Near(w.Position, WardenTuning.Radius);
        foreach (var t in _world.Thumpsquirts) Near(t.Position, ThumpTuning.Radius);
        return radius;
    }

    /// <summary>The way a hit went through what it struck: the shot's own way, else from her to it (null: none).</summary>
    System.Numerics.Vector2? Through(PlaneEvent e)
    {
        if (e.Direction != default) return e.Direction;
        var to = e.Position - _world.Player.Position;
        return to.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(to) : null;
    }

    /// <summary>The share of the struck creature's whole health a hit took (0..1; the creature nearest the hit's place).</summary>
    float HitShare(PlaneEvent e)
    {
        if (e.Type == PlaneEventType.BossHit) return _world.Boss is { } boss ? Mathf.Clamp(e.Size / Mathf.Max(boss.MaxHp, 1f), 0f, 1f) : 0f;
        var at = e.Position;
        float best = 1.5f, whole = 0f;
        void Near(System.Numerics.Vector2 p, float max)
        {
            float d = System.Numerics.Vector2.Distance(p, at);
            if (d < best) (best, whole) = (d, max);
        }
        foreach (var m in _world.Mobs) Near(m.Position, PlaneCombatTuning.MobHp);
        foreach (var m in _world.Murklings) Near(m.Position, m.Corruption.Max);
        foreach (var r in _world.Blightroots) Near(r.Position, r.Corruption.Max);
        foreach (var b in _world.Blotters) Near(b.Position, b.Corruption.Max);
        foreach (var w in _world.Inkwardens) Near(w.Position, w.Corruption.Max);
        foreach (var t in _world.Thumpsquirts) Near(t.Position, t.Corruption.Max);
        foreach (var l in _world.Lashjaws) Near(l.Position, l.Corruption.Max);
        foreach (var f in _world.Flounders) Near(f.Position, f.Corruption.Max);
        return whole > 0f ? Mathf.Clamp(e.Size / whole, 0f, 1f) : 0f;
    }

    /// <summary>How big an explosion an event is (0..1), or null when it is none.</summary>
    static float? Blast(PlaneEvent e) => e.Type switch
    {
        // Hers: the Starburst Gland's burst (it comes with nearly every shot, so only a subtle tremor) and the Pistol
        // Shrimp's bang.
        PlaneEventType.LightBurst => 0.06f,
        PlaneEventType.Cavitation => 0.55f,
        // The creatures': a Blotter's bomb, a creature of ink bursting (a prime far more than a murkling), a Blightroot
        // bursting or slamming down, a Thumpsquirt bursting, a boss's ink sac.
        PlaneEventType.BombSplash => 0.5f,
        PlaneEventType.BlotterBurst => 0.7f,
        PlaneEventType.MurklingBurst => e.Direction.X > 0.5f ? 0.8f : 0.25f,
        PlaneEventType.BlightrootBurst => 0.8f,
        PlaneEventType.BlightrootSlam => 0.6f,
        PlaneEventType.ThumpBurst => 0.6f,
        PlaneEventType.BossSacBurst => 0.6f,
        PlaneEventType.MurkShotBurst => 0.2f,
        // The reef's: a geyser bursting.
        PlaneEventType.GeyserSpray => 0.45f,
        _ => null,
    };

    /// <summary>
    /// An explosion here, this big: the screen shakes and the controller kicks — fully within 5 m of her, fading out by
    /// 24 m (it is felt through the water, less the farther off).
    /// </summary>
    void Explode(System.Numerics.Vector2 at, float power)
    {
        float near = 1f - Mathf.SmoothStep(5f, 24f, System.Numerics.Vector2.Distance(at, _world.Player.Position));
        if (near <= 0.02f) return;
        _camera.Shake(Mathf.Min((0.03f + 0.42f * power) * near, 0.5f));
        _haptics.Pulse((0.1f + 0.7f * power) * near, (0.05f + 0.8f * power) * near, 0.08f + 0.22f * power);
    }

    PlaneInput ReadInput()
    {
        var input = new PlaneInput { Beam = _beamOn };
        // (A picture's thing stands in her light: PictureOf.)
        if (_picture is not null && PictureOf() - _world.Player.Position is var toward && toward.LengthSquared() > 0.01f)
        {
            input.Aim = System.Numerics.Vector2.Normalize(toward);
            return input;
        }
        if (_dbgLook is { } look)
        {
            input.Aim = System.Numerics.Vector2.Normalize(look - _seaW - _world.Player.Position);
            return input;
        }
        if (_dbgOptic is { } optic && _world.OpticWalls.Contains(optic))
        {
            input.Aim = System.Numerics.Vector2.Normalize(optic.Centre - _world.Player.Position);
            input.Beam = _frame > 35;
            return input;
        }
        if (_autoFire && _dbgVase is { } vase && _world.Vases.Contains(vase))
        {
            input.Aim = System.Numerics.Vector2.Normalize(vase.Position - _world.Player.Position);
            input.Fire = input.Beam = _frame > 45;
            return input;
        }
        // Verification (--at=gate): she stops once the battle has begun, just inside, the way in behind her.
        if (_dbgGate && _world.BossBattle) _dbgSteer = null;
        // Verification (--dbg-free=seconds): the boss is freed that long after it lands.
        if (_dbgFree > 0f && _world.Boss is { Stage: BossStage.Fight, StageTime: var fought } && fought >= _dbgFree)
        {
            _world.DebugFreeBoss();
            _dbgFree = 0f;
        }
        // Verification (--dbg-burn): she holds still and fires, her shots' light burning the murklings round her.
        if (_dbgBurnHold is { } hold)
        {
            _world.Player.Position = _world.Player.PrevPosition = hold.At;
            AutoFire(ref input);
            return input;
        }
        if (_dbgBackwakeTarget is { Alive: true, Activated: false } backwake)
        {
            input.Aim = System.Numerics.Vector2.Normalize(backwake.Position - _world.Player.Position);
            input.Beam = true;
            return input;
        }
        if (_dbgSuckerTarget is { Alive: true, Activated: false } sucker)
        {
            input.Aim = System.Numerics.Vector2.Normalize(sucker.Position - _world.Player.Position);
            input.Beam = true;
            return input;
        }
        if (_dbgSteer is { } steerTo && !(_dbgSteerFight && _world.Boss is not { Stage: BossStage.Fight }))
        {
            input.Move = new System.Numerics.Vector2(steerTo.X, steerTo.Y);
            return input;
        }
        // Verification: she shines at the nearest clam, or the nearest school (from the second half-second).
        if (_dbgShineClam && _world.Clams.Count > 0 || _dbgShineSchool && _world.Schools.Count > 0)
        {
            var her = _world.Player.Position;
            var at = _dbgShineClam ? _world.Clams.OrderBy(c => System.Numerics.Vector2.Distance(c.Position, her)).First().Position
                : _world.Schools.OrderBy(c => System.Numerics.Vector2.Distance(c.Position, her)).First().Position;
            input.Aim = System.Numerics.Vector2.Normalize(at - her);
            input.Beam = _frame > 30;
            return input;
        }
        if (_dbgShineSpring && _world.Springs.Count > 0)
        {
            var sp = _world.Springs.OrderBy(v => System.Numerics.Vector2.Distance(v.Position, _world.Player.Position)).First();
            input.Aim = System.Numerics.Vector2.Normalize(sp.Position - _world.Player.Position);
            input.Beam = _frame > 30;
            return input;
        }
        // Verification (--dbg-vault): she holds still and, after a moment, shines at the nearest bubble vault till it bursts.
        if (_dbgVaultRise && _world.Vaults.Where(v => !v.Suppressed).MinBy(v => System.Numerics.Vector2.DistanceSquared(v.Position, _world.Player.Position)) is { } rising)
        {
            if (_world.Tick == 0) rising.Height = VaultTuning.Band - 0.25f;
            input.Aim = System.Numerics.Vector2.Normalize(rising.Position - _world.Player.Position);
            input.Beam = true;
            return input;
        }
        if (_dbgVault && _world.Vaults.Where(v => !v.Burst && !v.Suppressed).MinBy(v => System.Numerics.Vector2.DistanceSquared(v.Position, _world.Player.Position)) is { } vault)
        {
            input.Aim = System.Numerics.Vector2.Normalize(vault.Position - _world.Player.Position);
            input.Fire = input.Beam = _frame > 45;
            return input;
        }
        if (_autopilot && _route.Count > 0)
        {
            // Follow the route a couple of cells ahead of the nearest point on it.
            var pos = _world.Player.Position;
            for (int i = _routeProgress; i < Math.Min(_route.Count, _routeProgress + 12); i++)
                if (System.Numerics.Vector2.Distance(_route[i], pos) < System.Numerics.Vector2.Distance(_route[_routeProgress], pos)) _routeProgress = i;
            var to = _route[Math.Min(_route.Count - 1, _routeProgress + 2)] - pos;
            if (to.Length() > 0.3f) input.Move = System.Numerics.Vector2.Normalize(to);
            input.Dive = _autoDive && _world.CanDive && (!_dbgArena || _seaBossFreed);
            // (Verification, --dbg-dashes: a dash every 1.5 s along her way.)
            if (_dbgDashes && (_dashEvery -= (float)PlaneWorld.Dt) <= 0f)
            {
                _dashEvery = 1.5f;
                input.Dash = true;
            }
            AutoFire(ref input);
            return input;
        }
        if (_seedField.HasFocus()) return input;
        // Everything comes from the bindings (InputSetup): keyboard and mouse, or a controller.
        Vector2 stick = Input.GetVector(InputSetup.Left, InputSetup.Right, InputSetup.Forward, InputSetup.Back);
        input.Move = CameraRig.SwimDirection(stick);
        bool dash = Input.IsActionPressed(InputSetup.Dash);
        input.Dash = dash && !_dashLatched;
        _dashLatched = dash;
        bool dive = Input.IsActionPressed(InputSetup.Dive);
        input.Dive = dive && !_diveLatched || _autoDive && _world.CanDive && (!_dbgArena || _seaBossFreed);
        _diveLatched = dive;
        // (Her glow's toggle: only where she has a glow, PlaneOptions.Glow.)
        bool glow = !_world.Options.SwitchableLight && _world.Options.Glow && InputMap.HasAction(InputSetup.Glow) && Input.IsActionPressed(InputSetup.Glow);
        input.ToggleGlow = glow && !_glowLatched
            // Verification (--dbg-glowoff): her glow put out a moment after she arrives.
            || _dbgGlowOff && _levelTime > 0.5f && !_world.GlowOff && (_dbgGlowOff = false) is false;
        _glowLatched = glow;
        bool use = Input.IsActionPressed(InputSetup.Active);
        input.UseActive = _pearlTapped || _autoActive && _world.Run.ActiveCharge >= 1f;
        _pearlTapped = false;
        // (In a light spring with energy to lay, the action button opens its drawer instead.)
        if (_world.CanGrow && use && !_activeLatched)
        {
            _growthAsked = true;
            input.UseActive = false;
        }
        // At a spring the action button banks her lumens instead (held, PlaneLumenBank.cs).
        // (--dbg-bank: she swims to the nearest spring and holds the button from 1 s to 3 s.)
        if (_dbgBank && !AtWell && _world.Springs.MinBy(sp => (sp.Position - _world.Player.Position).LengthSquared()) is { } well)
            input.Move = System.Numerics.Vector2.Normalize(well.Position - _world.Player.Position);
        // (0.317.0) No more than her own half lumen to bank: the bar pulses, telling her she cannot.
        if (AtWell && use && !_activeLatched && !_world.CanGrow && _world.Lumens <= LumenBankTuning.Floor + 0.005f) _hud.Refuse();
        if (AtWell)
        {
            input.Bank = use || _dbgBank && _world.Time >= 1f && _world.Time < 3f;
            input.UseActive = false;
        }
        _activeLatched = use;
        if (AutoFire(ref input)) return input;
        bool held = Input.IsActionPressed(InputSetup.Fire);
        if (!held) _fireBlocked = false;
        // The light button toggles the beam along her aim.
        bool toggle = Input.IsActionPressed(InputSetup.Beam);
        if (toggle && !_beamLatched && !_world.Defeated)
        {
            _beamOn = !_beamOn;
            _sfx.PlayLight(_beamOn);
        }
        _beamLatched = toggle;
        input.Beam = _beamOn;
        Vector2 aim = Input.GetVector(InputSetup.AimLeft, InputSetup.AimRight, InputSetup.AimUp, InputSetup.AimDown);
        bool releasingShot = _world.Player.Charge > 0f;
        float assistStrength = 0.5f;
        if (_pad)
        {
            // Controller: the right stick aims, the trigger shoots, the bumper turns her beam on and off. Left alone, she
            // aims the way she swims (standing still, the way she last aimed).
            if (aim.LengthSquared() > 0.04f) _padAim = CameraRig.SwimDirection(aim);
            else if (stick.LengthSquared() > 0.04f) _padAim = input.Move;
            else if (_padAim.LengthSquared() <= 1e-6f) _padAim = _world.Player.Aim;
            input.Aim = System.Numerics.Vector2.Normalize(_padAim);
            input.Fire = held && !_fireBlocked;
            assistStrength = aim.LengthSquared() > 0.04f || input.Fire || releasingShot ? 1f : 0f;
        }
        else if (aim.LengthSquared() > 0f)
        {
            // The aim keys (the arrows) aim and shoot at once (the twin-stick way on a keyboard).
            input.Aim = System.Numerics.Vector2.Normalize(CameraRig.SwimDirection(aim));
            input.Fire = true;
            assistStrength = 1f;
        }
        else
        {
            // The mouse: she aims at the pointer (her beam too, while it is on); the click shoots.
            var to = MouseOnBand() - _world.Player.Position;
            input.Aim = to.LengthSquared() > 1e-4f ? System.Numerics.Vector2.Normalize(to) : default;
            input.Fire = held && !_fireBlocked;
        }
        bool firing = _world.Options.Shots && (input.Fire || releasingShot);
        if (_view.AimAssist && (input.Beam || input.Lance || firing))
            input.Aim = _world.AssistAim(input.Aim, assistStrength, includeClinging: firing);
        return input;
    }

    /// <summary>
    /// Which device she is played with: a controller once a pad button or stick is used, keyboard and mouse again on a key,
    /// a click or a real mouse move. The pointer hides while the controller plays.
    /// </summary>
    public override void _Input(InputEvent e)
    {
        if (_booting) return;
        if (e is InputEventJoypadButton or InputEventJoypadMotion) _haptics.Device = e.Device;
        bool pad = e switch
        {
            InputEventJoypadButton => true,
            InputEventJoypadMotion m => Mathf.Abs(m.AxisValue) > 0.4f || _pad,
            InputEventKey or InputEventMouseButton => false,
            InputEventMouseMotion mm => mm.Relative.LengthSquared() < 9f && _pad,
            _ => _pad,
        };
        if (pad != _pad)
        {
            _pad = pad;
            InputSetup.UsingPad = pad;
            SyncPointer();
            if (pad && _pause.Visible) _pause.FocusFirst();
            _pause.ShowHints();
            if (_transition == Transition.Waiting) _splash.Prompt(WaitPrompt());
        }
        if (_readingChart && _seaReview.Handle(e)) GetViewport().SetInputAsHandled();
    }


    /// <summary>On the controller (from the last input; carried over from the title).</summary>
    bool _pad = InputSetup.UsingPad;
    System.Numerics.Vector2 _padAim;

    /// <summary>The splash's prompt while it waits for her: in the device's own buttons (the menu bindings on a controller).</summary>
    string WaitPrompt()
    {
        string go = _pad ? InputSetup.Hint(InputSetup.MenuAccept) : "Enter or click", back = _pad ? InputSetup.Hint(InputSetup.MenuBack) : "Esc";
        if (!_runEndSplash) return $"Press {go} to continue";
        return _persist ? $"{go}: a new run  ·  {back}: back to the title" : $"Press {go} to start a new run";
    }
    readonly Haptics _haptics = new();

    readonly HashSet<string> _failedViews = new();

    /// <summary>Runs one view's update; if it throws, the error is reported once and the frame carries on without it.</summary>
    void Guard(string view, Action sync)
    {
        long start = _perf ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        long bytes = _perf ? GC.GetAllocatedBytesForCurrentThread() : 0;
        try
        {
            sync();
            if (_perf) PerfAdd(view, start, bytes);
        }
        catch (Exception ex)
        {
            if (_failedViews.Add(view)) GD.PushError($"The {view} view failed: {ex}");
        }
    }

    /// <summary>
    /// Her light leaving her or landing, by its power (in plain shots' damage): an ordinary shot is a barely-there
    /// flicker; only a powerful one (a big volley, a merged, charged or empowered bubble) is a real kick.
    /// </summary>
    void ShotKick(float power)
    {
        float k = Mathf.SmoothStep(2.5f, 8f, power);
        _haptics.Pulse(Mathf.Lerp(0.05f, 0.8f, k), Mathf.Lerp(0f, 0.65f, k), Mathf.Lerp(0.03f, 0.14f, k));
    }

    /// <summary>
    /// The controller's buzz this frame: the pulses the sim's moments asked for, and a hum while a geyser or a corrupted
    /// current shoves her (stronger the harder it pushes; the main current carries her quietly). Only while she plays with
    /// a controller and vibration is on.
    /// </summary>
    void SyncHaptics(float dt)
    {
        bool playing = _world is not null && !Paused && !_runEndSplash && !_diving && _transition == Transition.None;
        if (playing)
        {
            var flow = _world!.Director.FlowAt(_world.Player.Position, _world.Time);
            float k = Mathf.Clamp(flow.Length() / VaseTuning.FullFlow, 0f, 1f);
            if (k > 0.05f) _haptics.Hold(0.1f + 0.12f * k, 0.18f * k);
            // Firefly Squid's surge: a faint steady hum while it pours out, firmer as it grows stronger.
            if (_world.LightSurge is { } surge) _haptics.Hold(0.05f + 0.05f * surge.Power, 0.02f * surge.Power);
            // Whirling: a hum that rises with her speed.
            if (_world.WhirlPower > 0.05f) _haptics.Hold(0.12f * _world.WhirlPower, 0.18f * _world.WhirlPower);
            // Banking at a spring: a warm hum, swelling and easing like a slow breath.
            if (_world.Banking) _haptics.Hold(0.16f + 0.08f * Mathf.Sin(_world.Time * 5f), 0.06f);
            // The absorbing ritual: a hum that rises as she takes the pearl's look, to a trembling peak while she holds
            // it (the shatter and the burst add their own pulses).
            foreach (var q in _world.Pearls)
            {
                if (!q.Absorbing) continue;
                float r = Mathf.Clamp(q.Ritual / PearlRitual.ShatterAt, 0f, 1f);
                float tremble = q.Ritual > PearlRitual.Mimic ? 0.08f * (0.5f + 0.5f * Mathf.Sin(q.Ritual * 60f)) : 0f;
                _haptics.Hold(0.08f + 0.5f * r * r + tremble, 0.55f * r * r * r + tremble);
            }
        }
        _haptics.Tick(dt, playing && _pad && _view.Vibration);
    }

    public override void _ExitTree()
    {
        _darkness.Release();
        ReleaseBiomeVisuals();
        if (HerColor.WeaponTint.HasValue) HerColor.SetWeaponTint(null);
        _haptics.Stop();
        // Back to the system's arrow off the reef.
        Input.MouseMode = Input.MouseModeEnum.Visible;
        InkDeep.Game.Fx.GonadCursor.Release();
    }
    /// <summary>Verification: fire at the boss in her fight, else at the nearest mob.</summary>
    bool AutoFire(ref PlaneInput input)
    {
        if (!_autoFire) return false;
        var from = _world.Player.Position;
        if (_dbgSecret && _map.SecretChamber is { } chamber)
        {
            input.Aim = chamber.Inward;
            input.Beam = !_dbgShoot;
            if (_dbgDashes && !_map.SecretFound && _world.Time >= 1f)
            {
                input.Move = chamber.Inward;
                input.Dash = true;
            }
            return true;
        }
        // (--dbg-crystal: her gun at the nearest crystal from a second in, 0.255.0.)
        if (_dbgCrystal)
        {
            if (_world.ChargeStones.Count == 0) return false;
            var near = _world.ChargeStones.MinBy(c => (c.Position - from).LengthSquared())!;
            if ((near.Position - from).LengthSquared() < 0.0001f) return false;
            input.Aim = System.Numerics.Vector2.Normalize(near.Position - from);
            input.Fire = _world.Time >= 1f;
            return true;
        }
        if (_dbgBiomeSite && _world.BiomeLandmarks.FirstOrDefault(site => (site.Position - from).LengthSquared() < 36f) is { } biomeSite)
        {
            var aim = biomeSite.Focus - from;
            if (aim.LengthSquared() < 0.0001f) return false;
            input.Aim = System.Numerics.Vector2.Normalize(aim);
            input.Beam = _frame > 30;
            return true;
        }
        if (_dbgMurks)
        {
            if (_dbgRow.Count == 0)
            {
                float best = -1f;
                for (int k = 0; k < 36; k++)
                {
                    var w = new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 36f), Mathf.Sin(k * Mathf.Tau / 36f));
                    float r = _world.LineReach(from, w, 16f, out _);
                    if (r > best) { best = r; _dbgRowWay = w; }
                }
                var across = new System.Numerics.Vector2(-_dbgRowWay.Y, _dbgRowWay.X);
                for (int k = 0; k < 5; k++)
                {
                    var spot = from + _dbgRowWay * 4.5f + across * ((k - 2) * 1.7f);
                    var m = _world.DebugBud(spot, prime: false);
                    m.Bud = 0f;
                    if (_dbgWeak) m.Corruption.Value = m.Corruption.Max * 0.15f;
                    if (_dbgTough) m.Corruption.Max = m.Corruption.Value = m.Corruption.Max * 25f;
                    if (_dbgStrike)
                    {
                        if (_dbgTeleporter ? k != 2 : k % 2 == 1) { m.Alive = false; continue; }
                        if (_dbgTeleporter) m.Kind = MurkKind.Teleporter;
                        m.Full = m.Radius = m.Body = k == 0 ? 0.55f : k == 2 ? 0.9f : 1.4f;
                        m.Grade = MurkSizeTuning.GradeOf(m.Full);
                        m.ThrowTimer = 0.5f + k * 0.3f;
                    }
                    _dbgRow.Add((m, spot));
                }
            }
            if (_dbgStrike)
            {
                input.Aim = _dbgRowWay;
                if (_dbgTeleporter) input.Beam = _frame >= 36;
                input.Fire = _dbgShoot;
                return true;
            }
            foreach (var (m, held) in _dbgRow)
            {
                m.Position = held;
                m.Velocity = System.Numerics.Vector2.Zero;
                m.ThrowTimer = 100f;
                m.Windup = 0f;
            }
            _world.Player.Velocity = System.Numerics.Vector2.Zero;
            input.Aim = _dbgRowWay;
            input.Beam = _dbgTough ? (_world.Time - DbgCalm) % 5f < 2.5f : _world.Time < DbgCalm + 0.2f + 2.5f;
            return true;
        }
        if (_dbgShadow)
        {
            if (_dbgShadowWay is null && _dbgPaths)
            {
                // (Paths: moved to open water near her start about 4 m from a wall.)
                for (float d = 0f; d < 14f && _dbgShadowWay is null; d += 1f)
                    for (int a = 0; a < 16 && _dbgShadowWay is null; a++)
                    {
                        var spot = from + new System.Numerics.Vector2(Mathf.Cos(a * Mathf.Tau / 16f), Mathf.Sin(a * Mathf.Tau / 16f)) * d;
                        if (!_world.Clear(spot, 1f)) continue;
                        for (int k = 0; k < 24; k++)
                        {
                            var w = new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 24f), Mathf.Sin(k * Mathf.Tau / 24f));
                            float r = _world.LineReach(spot, w, 16f, out bool hit);
                            if (!hit || r < 3.5f || r > 5f || _world.LineReach(spot, -w, 16f, out _) < 6f) continue;
                            _world.Player.Position = _world.Player.PrevPosition = from = spot;
                            _dbgShadowWay = w;
                            break;
                        }
                    }
            }
            else if (_dbgPaths) _world.Player.Position = _world.Player.PrevPosition = from = _dbgPathsAt ??= from;
            if (_dbgShadowWay is null)
            {
                float best = -1f;
                for (int k = 0; k < 36; k++)
                {
                    var w = new System.Numerics.Vector2(Mathf.Cos(k * Mathf.Tau / 36f), Mathf.Sin(k * Mathf.Tau / 36f));
                    float r = _world.LineReach(from, w, 16f, out bool hit);
                    // (Paths: the wall nearest past 4 m.)
                    if (_dbgPaths) r = hit && r > 4f ? 100f - r : -1f;
                    if (r > best) { best = r; _dbgShadowWay = w; }
                }
            }
            var way = _dbgShadowWay!.Value;
            if (_dbgPaths)
            {
                float swing = 0.45f * Mathf.Sin(_world.Time * 0.5f);
                way = new System.Numerics.Vector2(way.X * Mathf.Cos(swing) - way.Y * Mathf.Sin(swing), way.X * Mathf.Sin(swing) + way.Y * Mathf.Cos(swing));
            }
            var side = new System.Numerics.Vector2(-way.Y, way.X);
            System.Numerics.Vector2[] held = _dbgSense || _dbgLance ? new[] { from + way * 7.5f, from + way * 10.5f - side * 2f } : new[] { from + way * 3.5f, from + way * 7.5f - side * 1.2f };
            while (_world.Murklings.Count(m => m.Alive && !m.Budding) < held.Length) _world.Murklings.Add(new Murkling { Position = held[0], Bud = 0f, Seed = _world.Murklings.Count });
            int n = 0;
            foreach (var m in _world.Murklings.Where(m => m.Alive && !m.Budding).Take(held.Length))
            {
                m.Position = held[n++];
                m.Velocity = System.Numerics.Vector2.Zero;
                // (Held alive: filled again once her light has taken most of it, so its burn and its bleeding show.)
                if (m.Corruption.Value < m.Corruption.Max * 0.3f) m.Corruption.Value = m.Corruption.Max;
            }
            _world.Player.Velocity = System.Numerics.Vector2.Zero;
            input.Aim = way;
            input.Beam = !_dbgSense && !_dbgShoot && !_dbgLance;
            input.Lance = _dbgLance;
            input.Fire = _dbgShoot;
            return true;
        }
        System.Numerics.Vector2? target = _world.Boss is { Stage: BossStage.Fight } boss ? (_map.FinalArena ? boss.LightAt : boss.Position)
            : _world.Mobs.Where(m => m.Alive).OrderBy(m => System.Numerics.Vector2.Distance(m.Position, from)).Select(m => (System.Numerics.Vector2?)m.Position).FirstOrDefault()
              // Else the nearest corrupted creature (not the wardens: what they guard).
              ?? _world.Murklings.Where(m => m.Alive && !m.Budding).Select(m => m.Position)
                  .Concat(_world.Blightroots.Where(r => r.Alive).Select(r => r.Position))
                  .Concat(_world.Blotters.Where(b => b.Alive && b.Rise <= 0f).Select(b => b.Position))
                  .Concat(_world.Thumpsquirts.Where(t => t.Alive).Select(t => t.Position))
                  .Concat(_world.Lashjaws.Where(l => l.Alive).Select(l => l.Position))
                  .Where(q => System.Numerics.Vector2.Distance(q, from) < 14f)
                  .OrderBy(q => System.Numerics.Vector2.Distance(q, from)).Select(q => (System.Numerics.Vector2?)q).FirstOrDefault()
              // With no creature to shoot, the nearest standing pot.
              ?? _world.Vases.Where(v => !v.Broken).OrderBy(v => System.Numerics.Vector2.Distance(v.Position, from)).Select(v => (System.Numerics.Vector2?)v.Position).FirstOrDefault();
        // Nothing to shoot at: straight ahead, the way she faces.
        input.Aim = target is { } at && System.Numerics.Vector2.DistanceSquared(at, from) > 1e-4f ? System.Numerics.Vector2.Normalize(at - from) : _world.Player.Aim;
        if (_dbgSweep) input.Aim = new System.Numerics.Vector2(Mathf.Cos(_world.Time * 1.4f), Mathf.Sin(_world.Time * 1.4f));
        // With Pearl Diver, let go once the pearl is fully charged.
        input.Fire = !(_world.Run.Loadout.Shot.Charge && _world.Player.Charge >= _world.ChargeTime);
        input.Beam = !_dbgShoot;
        return true;
    }

    /// <summary>The point under the mouse on the swim band (her own position if the ray misses it).</summary>
    System.Numerics.Vector2 MouseOnBand()
    {
        var cam = _camera.Camera;
        // The original renderer corrects for its lens before aiming at the swim band.
        Vector2 mouse = InkDeep.Game.Fx.Fisheye.Source(GetViewport().GetMousePosition(), GetViewport().GetVisibleRect().Size);
        Vector3 origin = cam.ProjectRayOrigin(mouse), dir = cam.ProjectRayNormal(mouse);
        if (Mathf.Abs(dir.Y) < 1e-4f) return _world.Player.Position;
        Vector3 hit = origin + dir * ((LevelMap.SwimBand - origin.Y) / dir.Y);
        return new System.Numerics.Vector2(hit.X, hit.Z);
    }

    /// <summary>Where a point on the swim band is shown on the screen.</summary>
    Vector2 OnScreen(System.Numerics.Vector2 p) =>
        InkDeep.Game.Fx.Fisheye.Shown(_camera.Camera.UnprojectPosition(new Vector3(p.X, LevelMap.SwimBand, p.Y)), GetViewport().GetVisibleRect().Size);

    void ShowHitDirection(PlaneEvent hit)
    {
        var player = _world.Player.Position;
        // The hit event points along the blow. The glow belongs on the side it came from.
        var towardSource = hit.Direction == default ? hit.Position - player : -hit.Direction;
        var onScreen = OnScreen(player);
        var direction = towardSource.LengthSquared() > 0.000001f
            ? OnScreen(player + System.Numerics.Vector2.Normalize(towardSource)) - onScreen
            : Vector2.Up;
        _damageEdge.Flash(onScreen, direction, hit.Size);
    }

    void Capture()
    {
        _frame++;
        if (_picture == "list" && Sea?.Finite is { } listed)
        {
            ListPictures(listed);
            GetTree().Quit();
            _picture = null;
        }
        if (_picture is not null) ClearPicture();
        if (_dbgShatter && _frame % 90 == 30 && _world is not null)
            _shatter.Break(_world.Player.Position + _world.Player.Aim * 3f, 0.7f, _world.Player.Aim);
        if (_dbgF1 && _frame == 20 && _world is not null && _run is not null) _debug.Open(_run, _catalog, _seed, _id, _floorFog, _world, _lightMap.Shown);
        if (_dbgGrow > 0f && _frame == 20 && _run is not null)
        {
            _run.Energy = _dbgGrow;
            _growth.Open(_run.Energy, _run.Growth);
        }
        if (_dbgLay is { } lay && _frame >= 30 && (_frame - 30) % 4 == 0 && (_frame - 30) / 4 < lay.Length
            && Enum.TryParse<GrowthStat>(lay[(_frame - 30) / 4], out var layOn)) _growth.LayOn(layOn);
        if (_dbgPop && _frame == 22)
        {
            var her = _world.Player.Position;
            var aim = _world.Player.Aim;
            var flank = new System.Numerics.Vector2(-aim.Y, aim.X);
            var comma = _world.DebugBud(her + aim * 4f + flank * 0.9f, prime: false);
            comma.Bud = 0f;
            comma.Full = comma.Radius = comma.Body = 0.63f;
            comma.Grade = MurkGrade.Lesser;
            _dbgBursts.Add(comma);
            var prime = _world.DebugBud(her + aim * 6f - flank * 1.1f, prime: true);
            prime.Bud = 0f;
            _dbgBursts.Add(prime);
        }
        if (_dbgPop && _frame == 30)
        {
            // Verification (`--dbg-pop`): a murkling, a prime, a Thumpsquirt and a Lashjaw freed round her at once.
            var her = _world.Player.Position;
            foreach (var m in _dbgBursts)
            {
                if (!m.Alive) continue;
                _world.DebugFreeMurkling(m);
                _blight.BurstMurkling(_world.MurklingDefeats[^1] with { Visible = true });
            }
            _dbgBursts.Clear();
            _blight.OnEvent(new PlaneEvent(PlaneEventType.ThumpBurst, her + new System.Numerics.Vector2(4.5f, -1f), System.Numerics.Vector2.Zero, 0f));
            _blight.OnEvent(new PlaneEvent(PlaneEventType.LashFreed, her + new System.Numerics.Vector2(-5f, 3f), System.Numerics.Vector2.Zero, 0f));
            _dbgPop = false;
        }
        if (_captureDir is null || _captureFrames.Count == 0 || _frame < _captureFrames.Peek()) return;
        int frame = _captureFrames.Dequeue();
        string path = $"{_captureDir}/{_picture ?? $"td_{frame:0000}"}.png";
        if (_picture is null) GetViewport().GetTexture().GetImage().SavePng(path);
        else SavePicture(path);
        var p = _world.Player.Position;
        var vp = GetViewport().GetViewportRid();
        GD.Print(string.Format(CultureInfo.InvariantCulture, "Captured {0}  pos {1:0.0},{2:0.0}  canopy {3}  {4:0} FPS  gpu {6:0.0} ms  {7}  sim {5:0.00} s", path, p.X, p.Y, _map.CanopyAt(p), Engine.GetFramesPerSecond(), _elapsed,
            RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp), GetViewport().GetVisibleRect().Size));
        if (_dbgBackwakeTarget is { } backwake)
            GD.Print($"  Backwake at {backwake.Position}, {backwake.Backwake?.Phase.ToString() ?? "dormant"}, wake {backwake.Backwake?.Progress:F2}, speed {backwake.Velocity.Length():F2}, dazzled {_world.Dazzled(backwake)}");
        if (_dbgSuckerTarget is { } sucker)
            GD.Print($"  Sucker at {sucker.Position}, radius {sucker.Radius:F2}, dividing {sucker.Dividing} ({sucker.DivisionProgress:F2}), clinging {sucker.Clinging}, murklings {_world.Murklings.Count}");
        if (_dbgOptic is { } optic)
            GD.Print($"  Scenery {optic.Kind}, charge {optic.Charge:F2}, shattered {optic.Shattered}, paths {string.Join(", ", _world.Born.Select(b => b.Word))}");
        if (_dbgVase is { } vase) GD.Print($"  Scenery vase broken {vase.Broken}");
        if (_world.Boss is { } boss)
            GD.Print(string.Format(CultureInfo.InvariantCulture, "  boss {0} {1} {2} ({8}) at {3:0.0},{4:0.0}  hp {5:0}/{6:0}  phase {7}  mass {9}  buds {10}", boss.Spec.Name, boss.Stage, boss.Act, boss.Position.X, boss.Position.Y, boss.Hp, boss.MaxHp, boss.Phase, boss.Next, boss.Mass, boss.BudDirs.Count));
        if (_captureFrames.Count == 0) GetTree().Quit();
    }
}

/// <summary>Where on the open reef she is (docs/archive/RPG-PROPOSAL.md §2); Run: the old run of seeded levels.</summary>
