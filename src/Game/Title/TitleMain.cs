using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using OctoShoots.Game.Controls;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Settings;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Title;

/// <summary>
/// The title screen (docs/TITLE-MENU.md). It opens on black, the gonad loader turning in the middle; once the sea is made
/// the loader whitens and opens out into the menu (StepReveal: its shape the first of the opening, a white glow spreading
/// from it over the whole screen, a second in all). Clementine floats in the middle of wide open water, its floor far
/// below and blurred, in the top layer's look (Menace 0), a few fish wandering about her, and the menu's items stand in
/// a ring round her: Play (a jelly's dive in the cube reef: the one game), Sea-pedia, Statistics, Settings and Quit, in a
/// murkling's colour. The item under the pointer (or in focus, with the controller) she lights with her beam: it
/// outlines bright and sprays sparks of her light and the corruption's brackets, as a mob in her beam. Chosen, its text
/// dissolves outward along her beam in a spray, and her push wave throws the other items (and the logo) off the screen;
/// then Play dives (the game's dive between layers) and her jellies' slots show in the water below; the others open
/// their cards, the menu coming back when they close; Quit quits. She turns to face the pointer (her crosshair,
/// GonadCursor), or with the controller the item in focus, as in the game. With the controller the left stick points
/// from her: her crosshair stands round her the way it is pushed and the item that way takes the focus.
/// Starting a run (a jelly chosen), she comes to the middle of the screen as the camera settles into the game's own view
/// and starts sinking; the game scene takes over as she sinks (docs/TITLE-MENU.md, "Diving in"). Run with game flags (--seed=, --at=, …) it skips straight to a run.
/// Review flags: --title-sample (an example profile, never saved), --title-card=stats|pedia|creatures|save|settings|seed,
/// --title-pick=id (that item focused, then chosen: her shot at it), --dbg-stick=x,y (the left stick held that way),
/// --title-launch=new|continue (starts that run after a moment; the game then takes --capture), --title-launch=jelly (with
/// --title-sample: a sample jelly dives), --capture=dir --frames=a,b.
/// </summary>
public partial class TitleMain : Node3D
{
    /// <summary>The open water: its square (metres), how far below her plane its floor lies, and her place in it.</summary>
    const int WaterSize = 200;
    const float FloorDepth = 22f;
    static readonly System.Numerics.Vector2 Middle = new(WaterSize * 0.5f, WaterSize * 0.5f);
    /// <summary>The fish wandering about her: how many, and how near and far from her their homes are (metres).</summary>
    const int Fish = 7;
    const float FishNear = 4f, FishFar = 11f;
    /// <summary>
    /// Diving in: how long the camera takes to settle into the game's view (her in the middle), when in it she starts to
    /// sink, how fast she sinks once under way (m/s, the game's boot dive keeps it: TopDownMain.Boot) and how quickly she
    /// gets there (m/s²); how far the water has gone to the dive's own look once she is under way.
    /// </summary>
    public const float SettleSeconds = 1.1f, SinkFrom = 0.45f, Cruise = 7f, SinkAcceleration = 9f;
    /// <summary>The menu's fade, how long the caption waits, and its fade.</summary>
    const float MenuFade = 0.4f, PageWait = 0.55f, PageFade = 0.45f;

    ItemCatalog? _catalog;
    Tuning _tuning = null!;
    ViewOptions _view = null!;
    bool Reduced => _view.ReducedMotion;

    // The backdrop.
    LevelView _level = null!;
    BellView _bell = null!;
    PufferlingView _puffers = null!;
    BeamView _beam = null!;
    ReefFishView _fish = null!;
    WorldEnvironment _env = null!;
    ReefLook _look = null!, _lookBelow = null!;
    CameraRig _camera = null!;
    SunLight _sun = null!;
    Task<LevelShape>? _backdrop;
    PlaneWorld? _world;
    double _accumulator;

    // The menu.
    Control _ui = null!;
    /// <summary>The ring of items round her (and the inline cards under them).</summary>
    Control _ring = null!;
    Control _logo = null!;
    readonly List<(Button Button, Label Detail, string Id)> _items = new();
    /// <summary>The ring: its middle (on her) and its radii, on the 1600×900 page.</summary>
    static readonly Vector2 RingRadii = new(430f, 300f);
    Vector2 RingCentre => PageSize * 0.5f + new Vector2(0f, -8f);
    /// <summary>The last pointer she followed: the mouse, or (with the controller or the keys) the item in focus.</summary>
    bool _byPad;
    /// <summary>
    /// The left stick's crosshair round her (page units out from her middle), and how much of it shows: the mouse's own, at
    /// its own size (not scaled with the menu); the mouse pointer hides while the controller is in use, so only one shows.
    /// </summary>
    TextureRect _padCross = null!;
    const float PadCrossOut = 120f, PadPush = 0.4f;
    float _padCrossShown;
    MenuPushWave _pushWave = null!;
    /// <summary>The item the pointer is over (her beam lights it).</summary>
    Button? _hovered;

    /// <summary>
    /// Where the title stands: the sea being made (the loader), opening onto the menu, the menu, an item chosen (its text
    /// dissolving, the rest pushed away), diving (Play), below (her jellies' slots), or climbing back up to the menu.
    /// </summary>
    enum Phase { Loading, Revealing, Menu, Choosing, Diving, Below, Climbing, Returning }
    Phase _phase = Phase.Loading;
    float _phaseTime;
    /// <summary>The opening's length, and its first part (the loader whitening, its glow starting).</summary>
    const float RevealSeconds = 1f, Whiten = 0.3f;
    /// <summary>The chosen item: its row, what it does, where her beam struck it from and which way (on the screen).</summary>
    (Button Button, Label Detail, string Id)? _chosen;
    Action? _chosenAction;
    Vector2 _strikeFrom, _strikeDir;
    /// <summary>Choosing: the text's dissolve and the push wave (seconds); coming back, the items' return.</summary>
    const float DissolveSeconds = 0.5f, PushSeconds = 0.6f, ReturnSeconds = 0.4f;
    /// <summary>Each item, the logo and the footer pushed off by her wave: how far (page units) and how faded (0–1).</summary>
    readonly Dictionary<Control, float> _pushed = new();
    float _push;
    /// <summary>The game's dive between layers (TopDownMain.StepLayerMove): its length, how far down, how close the camera draws.</summary>
    const float DiveSeconds = 1.6f, DiveCloser = 0.4f;
    float _drop;
    ColorRect _reveal = null!;
    ShaderMaterial _loaderLook = null!;
    Control? _inline;
    Control? _card;
    /// <summary>
    /// The jellies' slots open (Play): the camera draws in close, Clementine holds still, and the save's jellies float
    /// side by side in her place, each as herself (SyncSlots). 0 the ring's view → 1 drawn in.
    /// </summary>
    float _dress;
    bool Dressing => _card is JellyCard;
    const float DressZoom = 0.34f, DressIn = 0.5f, DressOut = 0.35f;
    /// <summary>
    /// The slots' jellies: each a BellView of her own (wearing her look, Puppet) with a little world of her own to be
    /// drawn from; how far apart they float (metres), how far up the screen from Clementine's place (so the cards fit
    /// under them), how far they drift, and how fast one lights up or goes out.
    /// </summary>
    readonly BellView[] _slotBells = new BellView[JellyNames.MaxJellies];
    readonly PlaneWorld?[] _slotWorlds = new PlaneWorld?[JellyNames.MaxJellies];
    readonly string?[] _slotWorn = new string?[JellyNames.MaxJellies];
    const float SlotGap = 4.3f, SlotUp = 1.5f, SlotDrift = 0.35f, SlotLight = 3f;
    /// <summary>Where cards are put (under the opening's cover).</summary>
    ColorRect _fade = null!;
    Control _footer = null!;
    DiveCaption _caption = null!;
    /// <summary>Turning while the sea is made, before there is anything to see.</summary>
    GonadLoader? _bootLoader;
    bool _launching, _leaving;
    float _launchTime, _lead;
    /// <summary>Diving in: the camera's tilt and the water's look as it began, the dive's own look, how fast she sinks now (m/s).</summary>
    float _fromTilt, _sink;
    bool _captioned;
    int _launchFrame;
    /// <summary>The title's water motes (it thins them to the game's count as she dives in).</summary>
    ReefLook? _launchFrom, _launchLook;
    bool _flat;

    // Review.
    string? _captureDir;
    readonly Queue<int> _captureFrames = new(), _titleFrames = new();
    int _frame;
    string? _openCard;
    string? _autoLaunch;
    /// <summary>Review: --title-slow=N runs the opening, the choosing and the dive N times slower.</summary>
    float _slow = 1f;
    /// <summary>Review: the --title-pick item still to be chosen, once the menu has been up a moment.</summary>
    bool _pickPending;
    /// <summary>Review: --dbg-stick=x,y holds the controller's left stick that way.</summary>
    Vector2? _dbgStick;
    /// <summary>Review: --title-pick=id focuses that item and chooses it a moment in (her shot at it).</summary>
    string? _autoPick;

    static readonly string[] TitleOnlyFlags = { "--capture=", "--frames=", "--title", "--no-focus", "--dbg-", VisualStudy.LaunchFlag };

    public override void _Ready()
    {
        // The game's look: painted (docs/VISUAL-SHOWCASE.md).
        OctoShoots.Game.Fx.ArtLook.Set(OctoShoots.Game.Fx.ArtLook.Painted);
        // The bundled fonts: Nunito is every screen's default (THEME-BIBLE §6.8).
        TitleStyle.InstallDefaultFont();
        HerColor.Load();
        HerColor.FollowLight(HerColor.PlainLight);
        // The title's music is the clean theme.
        if (OctoShoots.Game.Audio.MusicManager.Instance is { } music)
        {
            music.SetCorruption(0f);
            music.ExitCombat();
        }
        // Game flags mean a verification run: straight in, as before the title existed.
        var args = OS.GetCmdlineUserArgs();
        if (args.Any(a => !TitleOnlyFlags.Any(a.StartsWith)))
        {
            CallDeferred(MethodName.SkipToGame);
            return;
        }
        // The bindings (keyboard, mouse and controller), so menus answer the D-pad, A and B too.
        InputSetup.Register();
        AddChild(new PadMenus());
        Input.MouseMode = Input.MouseModeEnum.Visible;
        // Her crosshair, as in the game.
        OctoShoots.Game.Fx.GonadCursor.Use();
        foreach (string arg in args)
        {
            string Value(string prefix) => arg[prefix.Length..];
            if (arg == "--title-sample") GameSave.UseInMemory(SampleSave());
            else if (arg.StartsWith("--title-card=")) _openCard = Value("--title-card=");
            else if (arg.StartsWith("--title-launch=")) _autoLaunch = Value("--title-launch=");
            else if (arg.StartsWith("--title-pick=")) _autoPick = Value("--title-pick=");
            else if (arg.StartsWith("--dbg-stick=") && Value("--dbg-stick=").Split(',') is { Length: 2 } st
                && float.TryParse(st[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float sx) && float.TryParse(st[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float sy))
                _dbgStick = new Vector2(sx, sy);
            else if (arg.StartsWith("--title-slow=") && float.TryParse(Value("--title-slow="), NumberStyles.Float, CultureInfo.InvariantCulture, out float slow)) _slow = Mathf.Max(slow, 0.01f);
            else if (arg.StartsWith("--capture=")) _captureDir = Value("--capture=");
            else if (arg.StartsWith("--frames="))
            {
                foreach (string f in Value("--frames=").Split(','))
                    if (int.TryParse(f, out int n)) _captureFrames.Enqueue(n);
            }
            // (Review, with --title-launch: these of the title's own frames too, as she dives in.)
            else if (arg.StartsWith("--title-frames="))
            {
                foreach (string tf in Value("--title-frames=").Split(','))
                    if (int.TryParse(tf, out int tn)) _titleFrames.Enqueue(tn);
            }
        }

        _tuning = SettingsStore.LoadTuning();
        _view = SettingsStore.LoadView();
        _catalog = LoadCatalog();
        Engine.MaxFps = _captureDir is null ? _view.MaxFps : 0;

        // The first depth's water, and the one under it for the dive.
        _look = ReefLook.Of(new LevelId(1, 1, 1));
        _lookBelow = ReefLook.Of(new LevelId(1, 3, 1));
        _env = TopDownMain.MakeEnvironment(_look);
        AddChild(_env);
        ReefLook.SetExtent(WaterSize);
        _sun = new SunLight();
        AddChild(_sun);
        _sun.Configure(_look.Sun, _look.SunEnergy);
        _level = new LevelView();
        AddChild(_level);
        _puffers = new PufferlingView();
        AddChild(_puffers);
        _fish = new ReefFishView();
        AddChild(_fish);
        _bell = new BellView { CastsLight = false };
        AddChild(_bell);
        RenderingServer.GlobalShaderParameterSet(SN.Of("her_glow_on"), 0f);
        _beam = new BeamView { RevealOnly = true };
        AddChild(_beam);
        _combat = new CombatView();
        AddChild(_combat);
        for (int i = 0; i < _slotBells.Length; i++)
        {
            _slotBells[i] = new BellView { Puppet = true, Visible = false, Lit = 0f };
            AddChild(_slotBells[i]);
        }
        _camera = new CameraRig();
        AddChild(_camera);
        _camera.SetBeamInOpenWater(true);
        _sun.SetStrength(_view.SunLight);
        _camera.SetReducedMotion(_view.ReducedMotion);

        _backdrop = Task.Run(() => LevelShape.Prepare(OpenWater()));

        BuildUi();
        PrepareLettering();
    }

    void SkipToGame()
    {
        GetTree().ChangeSceneToFile(RunLaunch.GameScene);
    }

    public override void _ExitTree()
    {
        ReleaseMenuLight();
        OctoShoots.Game.Fx.GonadCursor.Release();
        PadMenus.StickFree = false;
    }

    /// <summary>The menu is laid out on a 1600×900 page, scaled to fit the window.</summary>
    static readonly Vector2 Page = new(1600f, 900f);

    Vector2 PageSize => GetViewport().GetVisibleRect().Size / UiScale;
    float UiScale
    {
        get
        {
            var size = GetViewport().GetVisibleRect().Size;
            return Mathf.Clamp(Mathf.Min(size.X / Page.X, size.Y / Page.Y), 0.5f, 2f);
        }
    }

    void FitUi()
    {
        float s = UiScale;
        _ui.Scale = new Vector2(s, s);
        _ui.Size = GetViewport().GetVisibleRect().Size / s;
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

    // ───────────────────────── the backdrop ─────────────────────────

    /// <summary>Wide open water: a floor far below her plane (seen blurred), nothing else in it.</summary>
    static LevelMap OpenWater()
    {
        // (Its floor kept however deep, as an abyss reef's is: no shaft anywhere in it.)
        var map = new LevelMap(WaterSize) { Seed = 7, Id = new LevelId(1, 1, 1), Abyss = true };
        map.Shaft = new Shaft(new System.Numerics.Vector2(-1000f, -1000f), System.Numerics.Vector2.UnitX, 1f, 1f);
        for (int i = 0; i < map.Heights.Length; i++) map.Heights[i] = -FloorDepth;
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = Middle, Radius = 3f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new System.Numerics.Vector2(-1000f, -1000f), Radius = 1f });
        return map;
    }

    /// <summary>The water is made: show it, Clementine floating in its middle and a few fish wandering about her.</summary>
    void ShowBackdrop(LevelShape shape)
    {
        var map = shape.Map;
        _level.Show(shape);
        var options = TopDownMain.GameplayOptions();
        options.LocalWater = false;
        options.Corruption = options.Adventure = options.InkMurklings = options.LumenGrowth = false;
        options.Specks = options.Flora = options.Pockets = options.Fauna = false;
        _world = new PlaneWorld(map, _tuning, new PlaneRun(_catalog, _tuning), options) { ShotSceneContact = MenuShotContact };
        _world.Mobs.Clear();
        _world.AddWanderers(Middle, Fish, FishNear, FishFar, 0x7171UL);
        // The slots' jellies are drawn from worlds of their own (never stepped: only where each floats is set).
        for (int i = 0; i < _slotWorlds.Length; i++) _slotWorlds[i] = new PlaneWorld(map, _tuning, new PlaneRun(_catalog, _tuning), new PlaneOptions { Corruption = false, Vaults = false });
        _puffers.Show(_world);
        _fish.Show(_world);
        _world.Player.Position = _world.Player.PrevPosition = Middle;
        _camera.Track(Focus(1f), 0f, snap: true);
    }

    /// <summary>She floats where she is (diving in, she sinks: StepLaunch).</summary>
    static System.Numerics.Vector2 SwimInputNow() => default;

    /// <summary>The camera keeps her in the middle of the screen, inside the ring of items.</summary>
    Vector3 Focus(float alpha)
    {
        var p = System.Numerics.Vector2.Lerp(_world!.Player.PrevPosition, _world.Player.Position, alpha);
        return new Vector3(p.X, LevelMap.SwimBand - _drop, p.Y);
    }

    /// <summary>
    /// Where she aims: at the pointer, or with the controller (or the keys) at the item in focus — the point of her plane
    /// under it on the screen, from her.
    /// </summary>
    System.Numerics.Vector2 AimNow()
    {
        if (_world is null) return -System.Numerics.Vector2.UnitY;
        // Diving in, she keeps her aim.
        if (_launching) return _world.Player.Aim;
        Vector2? screen = null;
        if (_byPad)
        {
            if (GetViewport().GuiGetFocusOwner() is Button b && _lettering.ContainsKey(b)) screen = MenuTarget(b);
        }
        else screen = _hovered is { } over ? MenuTarget(over) : GetViewport().GetMousePosition();
        // (Choosing, her beam stays on the item it dissolves.)
        if (Dissolving && _chosen is { } chosen) screen = MenuTarget(chosen.Button);
        if (screen is not { } at) return _world.Player.Aim;
        var cam = _camera.Camera;
        Vector3 origin = cam.ProjectRayOrigin(at), dir = cam.ProjectRayNormal(at);
        if (Mathf.Abs(dir.Y) < 1e-4f) return _world.Player.Aim;
        var hit = origin + dir * ((LevelMap.SwimBand - origin.Y) / dir.Y);
        var to = new System.Numerics.Vector2(hit.X, hit.Z) - _world.Player.Position;
        return to.LengthSquared() > 1e-4f ? System.Numerics.Vector2.Normalize(to) : _world.Player.Aim;
    }

    /// <summary>Where she is on the screen (in the page's units).</summary>
    Vector2 HerOnPage()
    {
        if (_world is null) return RingCentre;
        var p = _world.Player.Position;
        return _camera.Camera.UnprojectPosition(new Vector3(p.X, LevelMap.SwimBand, p.Y)) / UiScale;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        FitUi();
        if (_world is null && _backdrop is { IsCompleted: true } task)
        {
            _backdrop = null;
            if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
            else ShowBackdrop(task.Result);
            // The sea is made: the loader opens out onto the menu.
            SetPhase(Phase.Revealing);
            Intro();
        }
        // (Review, --title-slow=N: the title's own motions N times slower; a long first frame never skips them.)
        _phaseTime += Mathf.Min(dt, 1f / 30f) / _slow;
        if (_world is not null)
        {
            _accumulator += delta;
            int steps = 0;
            while (_accumulator >= PlaneWorld.Dt && steps < 4)
            {
                _world.Step(new PlaneInput { Move = SwimInputNow(), Aim = AimNow(), Beam = Lit() is not null || Dissolving, Fire = _shotQueued });
                _shotQueued = false;
                StepMenuShot(_world);
                // (Her light is never spent here.)
                _world.Player.Hp = PlaneCombatTuning.PlayerMaxHp;
                _accumulator -= PlaneWorld.Dt;
                steps++;
            }
            if (steps == 4) _accumulator = 0;
            float alpha = (float)(_accumulator / PlaneWorld.Dt);
            // Her slots open, the jellies of the save float in her place instead.
            _bell.Visible = !Dressing;
            if (_bell.Visible) _bell.Sync(_world, alpha, dt);
            else RenderingServer.GlobalShaderParameterSet(OctoShoots.Game.Fx.SN.Of("her_glow_strength"), 0f);
            _beam.Visible = _bell.Visible;
            _beam.Sync(_world, _bell.LightPosition, dt);
            SyncSlots(dt);
            _puffers.Sync(_world, dt);
            _fish.Sync(_world, dt);
            // Diving in, the camera comes back onto her.
            if (_launching) _lead = Mathf.Lerp(_lead, 0f, 1f - Mathf.Exp(-4f * dt));
            _dress = Dressing ? Mathf.Min(1f, _dress + dt / DressIn) : Mathf.Max(0f, _dress - dt / DressOut);
            float framing = Reduced ? (Dressing ? 1f : 0f) : _dress * _dress * (3f - 2f * _dress);
            _camera.Zoom = Mathf.Lerp(1f, DressZoom, framing) * DiveZoom();
            _camera.Track(Focus(alpha), dt, look: new Vector3(_lead, 0f, 0f));
            _level.UpdateCanopy(_world.Player.Position, dt, _camera.Camera.GlobalPosition);
        }
        StepPhase();
        LayoutRing();
        if (_world is not null)
        {
            SyncMenuLight(_world);
            _combat.Sync(_world, dt);
            _camera.SetBubbleLights(_combat.Lights, _combat.LightCount);
        }
        PadPoint(dt);
        StepLaunch(dt);
        Capture();
    }

    // ───────────────────────── the menu ─────────────────────────

    void BuildUi()
    {
        var layer = new CanvasLayer { Layer = 3 };
        AddChild(layer);
        _ui = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_ui);
        FitUi();

        // A light dimming of the whole sea, deeper toward the edges, so the ring's words read anywhere on it.
        var shade = new Gradient();
        shade.SetColor(0, new Color(0.01f, 0.05f, 0.07f, 0f));
        shade.SetColor(1, new Color(0.01f, 0.05f, 0.07f, 0.3f));
        var dim = new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = shade, Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1.05f, 0.5f) },
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _ui.AddChild(dim);

        _ring = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _ring.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _ui.AddChild(_ring);

        // The logo, top left, clear of the ring.
        var logo = new VBoxContainer { Position = new Vector2(56f, 34f) };
        logo.AddThemeConstantOverride("separation", -6);
        var name = TitleStyle.Text("INK DEEP", 72, TitleStyle.Pearl, VisualStudy.Active ? TitleStyle.Mono : TitleStyle.Display);
        name.AddThemeColorOverride("font_shadow_color", (VisualStudy.Active ? VisualStudy.Accent : new Color(1f, 0.478f, 0.42f)) with { A = 0.55f });
        name.AddThemeConstantOverride("shadow_offset_x", 0);
        name.AddThemeConstantOverride("shadow_offset_y", 5);
        logo.AddChild(name);
        var sub = TitleStyle.Text("the absorbent jellyfish", 20, TitleStyle.WaterSoft, VisualStudy.Active ? TitleStyle.Mono : TitleStyle.Italic);
        logo.AddChild(sub);
        _logo = logo;
        _ui.AddChild(logo);

        _pushWave = new MenuPushWave();
        _pushWave.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Play opens her save slots (pick a jelly to wake, or make a new one).
        AddItem("reef", "Play", () => OpenCard("jellies"));
        AddItem("pedia", "Sea-pedia", () => OpenCard("pedia"));
        AddItem("stats", "Statistics", () => OpenCard("stats"));
        AddItem("settings", "Settings", () => OpenCard("settings"));
        AddItem("quit", "Quit", () => GetTree().Quit());
        Refresh();

        var footer = TitleStyle.Text($"Ink Deep {GameVersion.Label} · prototype · one profile", 14, new Color(0.78f, 0.88f, 0.88f, 0.7f), TitleStyle.Body, HorizontalAlignment.Right);
        footer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        footer.Position -= new Vector2(24f, 30f);
        footer.GrowHorizontal = Control.GrowDirection.Begin;
        _ui.AddChild(footer);
        _footer = footer;

        _ui.AddChild(_pushWave);

        _fade = new ColorRect { Color = new Color(0f, 0f, 0f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _ui.AddChild(_fade);

        // The loading page over the sea, and the loader before there is a sea: neither scaled with the menu.
        var pageLayer = new CanvasLayer { Layer = 4 };
        AddChild(pageLayer);
        _caption = new DiveCaption();
        pageLayer.AddChild(_caption);
        // The opening: black but for what the loader opens (StepReveal), the loader turning in its middle.
        _reveal = new ColorRect { MouseFilter = Control.MouseFilterEnum.Stop };
        _reveal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var reveal = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/title_reveal.gdshader") };
        reveal.SetShaderParameter("gonad", OctoShoots.Game.Fx.GonadCursor.Texture());
        _reveal.Material = reveal;
        pageLayer.AddChild(_reveal);
        _bootLoader = new GonadLoader { Centered = true };
        _loaderLook = new ShaderMaterial { Shader = WhitenShader() };
        _bootLoader.Material = _loaderLook;
        pageLayer.AddChild(_bootLoader);
        // The left stick's crosshair: her own, standing round her the way the stick is pushed.
        _padCross = new TextureRect
        {
            Texture = OctoShoots.Game.Fx.GonadCursor.Texture(),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0f),
        };
        pageLayer.AddChild(_padCross);

    }

    /// <summary>The loader whitening (white: 0 its own colours → 1 white, and brighter).</summary>
    static Shader WhitenShader() => new()
    {
        Code = "shader_type canvas_item;\nuniform float white = 0.0;\nvoid fragment() {\n\tvec4 c = texture(TEXTURE, UV) * COLOR;\n\tc.rgb = mix(c.rgb, vec3(1.0), white) * (1.0 + 0.6 * white);\n\tCOLOR = c;\n}\n",
    };

    /// <summary>The logo surfaces, then the items bob up one by one; Play takes the focus.</summary>
    void Intro()
    {
        TitleStyle.Bloom(_logo, 0.35f, Reduced);
        int i = 0;
        foreach (var (button, detail, _) in _items)
        {
            if (!button.GetParent<Control>().Visible) continue;
            TitleStyle.Bloom(button.GetParent<Control>(), 0.55f + 0.06f * i++, Reduced);
        }
        _items.First(it => it.Button.GetParent<Control>().Visible).Button.GrabFocus();
        if (_autoLaunch is not null && GameSave.ReadOnly)
        {
            // Review: a jelly of the sample save (never written) dives.
            if (GameSave.Current.Jellies.Count == 0)
                GameSave.Current.Jellies.Add(new Jelly { Name = "Mira", Seed = SeedCode.NewRandom().ToString(), Look = new JellyLook { Glow = "#7FE7FF" } });
            // (Past the well, if her bank opens it.)
            GetTree().CreateTimer(1.2).Timeout += () =>
            {
                PlayJelly(0);
                if (_card is WellCard) LaunchChosen();
            };
        }
        if (_autoPick is { } pick && _items.Any(it => it.Id == pick))
        {
            _byPad = true;
            Item(pick).Button.GrabFocus();
            _pickPending = true;
        }
        if (_openCard is { } open)
        {
            OpenCard(open);
        }
    }

    void AddItem(string id, string text, Action pressed)
    {
        // Each item a little stack, centred on its place in the ring: its word, and its detail line under it.
        var row = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", -2);
        var button = new Button { Text = text, Flat = true, FocusMode = Control.FocusModeEnum.All, Alignment = HorizontalAlignment.Center, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.AddThemeFontOverride("font", VisualStudy.Active ? TitleStyle.Mono : TitleStyle.BodyBold);
        button.AddThemeFontSizeOverride("font_size", VisualStudy.Active ? 28 : 32);
        // The text remains on the button for sizing and navigation. The lettering takes over its drawing.
        foreach (string state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_focus_color", "font_hover_pressed_color" }) button.AddThemeColorOverride(state, Murk);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeColorOverride("font_outline_color", MurkEdge);
        button.AddThemeConstantOverride("outline_size", 4);
        button.Material = new ShaderMaterial { Shader = DissolveShader };
        button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        row.AddChild(button);
        var detail = TitleStyle.Text("", 16, Murk with { A = 0.85f }, TitleStyle.Body, HorizontalAlignment.Center);
        detail.AddThemeColorOverride("font_outline_color", MurkEdge);
        detail.AddThemeConstantOverride("outline_size", 3);
        detail.Material = new ShaderMaterial { Shader = DissolveShader };
        row.AddChild(detail);
        _ring.AddChild(row);
        // Chosen, its text dissolves along her beam and her push wave throws the rest off (Choose).
        button.Pressed += () => Choose(id, pressed);
        button.MouseEntered += () =>
        {
            _hovered = button;
            button.GrabFocus();
        };
        button.MouseExited += () =>
        {
            if (_hovered == button) _hovered = null;
        };
        button.FocusEntered += () => Focused(button, true);
        button.FocusExited += () => Focused(button, false);
        _items.Add((button, detail, id));
    }

    /// <summary>The item in focus swells a little (it is coral too: the button's focus colour).</summary>
    void Focused(Button button, bool on)
    {
        float seconds = Reduced ? 0.01f : 0.12f;
        button.PivotOffset = button.Size * 0.5f;
        button.CreateTween().TweenProperty(button, "scale", Vector2.One * (on ? 1.12f : 1f), seconds).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
    }

    /// <summary>
    /// The items on their ring round her: evenly spaced, the first at the top, clockwise; the inline card (the seed box,
    /// a confirmation) under its item, kept on the page.
    /// </summary>
    void LayoutRing()
    {
        var visible = _items.Where(it => it.Button.GetParent<Control>().Visible).ToList();
        var centre = RingCentre;
        for (int i = 0; i < visible.Count; i++)
        {
            var row = visible[i].Button.GetParent<Control>();
            float a = -Mathf.Pi * 0.5f + i * Mathf.Tau / visible.Count;
            var at = centre + new Vector2(Mathf.Cos(a) * RingRadii.X, Mathf.Sin(a) * RingRadii.Y);
            row.Size = row.GetCombinedMinimumSize();
            row.Position = at - row.Size * 0.5f + Pushed(row, at);
        }
        PushPart(_logo, new Vector2(56f, 34f));
        if (_inline?.GetParent() is Control holder && holder.HasMeta("under") && holder.GetMeta("under").As<Button>() is { } under)
        {
            var row = under.GetParent<Control>();
            holder.Size = holder.GetCombinedMinimumSize();
            var at = new Vector2(row.Position.X + row.Size.X * 0.5f - holder.Size.X * 0.5f, row.Position.Y + row.Size.Y + 6f);
            var page = PageSize;
            holder.Position = new Vector2(Mathf.Clamp(at.X, 16f, page.X - holder.Size.X - 16f), Mathf.Clamp(at.Y, 16f, page.Y - holder.Size.Y - 16f));
        }
    }

    /// <summary>
    /// The controller's left stick on the ring: pushed, her crosshair stands round her that way and the item whose
    /// direction from her is nearest takes the focus; let go, the crosshair fades. Under a card or a box the stick works
    /// the menus as usual (PadMenus).
    /// </summary>
    void PadPoint(float dt)
    {
        bool ring = _card is null && _inline is null && !_launching && _world is not null;
        PadMenus.StickFree = ring;
        var stick = Vector2.Zero;
        foreach (int pad in Input.GetConnectedJoypads())
        {
            var v = new Vector2(Input.GetJoyAxis(pad, JoyAxis.LeftX), Input.GetJoyAxis(pad, JoyAxis.LeftY));
            if (v.LengthSquared() > stick.LengthSquared()) stick = v;
        }
        if (_dbgStick is { } held) stick = held;
        bool pushed = ring && stick.Length() > PadPush;
        if (pushed)
        {
            _byPad = true;
            InputSetup.UsingPad = true;
            var her = HerOnPage();
            var dir = stick.Normalized();
            _padCross.Position = (her + dir * PadCrossOut) * UiScale - _padCross.Size * 0.5f;
            Button? best = null;
            float bestDot = -2f;
            foreach (var (button, _, _) in _items)
            {
                if (!button.GetParent<Control>().Visible) continue;
                var to = button.GetGlobalRect().GetCenter() / UiScale - her;
                if (to.LengthSquared() < 1f) continue;
                float dot = to.Normalized().Dot(dir);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = button;
                }
            }
            if (best is not null && !best.HasFocus()) best.GrabFocus();
        }
        _padCrossShown = Mathf.MoveToward(_padCrossShown, pushed ? 1f : 0f, dt * (pushed ? 10f : 2.5f));
        _padCross.Modulate = new Color(1f, 1f, 1f, _padCrossShown);
        Input.MouseMode = _launching || InputSetup.UsingPad ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
    }

    (Button Button, Label Detail, string Id) Item(string id) => _items.First(it => it.Id == id);

    /// <summary>Fills in the detail lines from the save.</summary>
    void Refresh()
    {
        var save = GameSave.Current;
        var p = save.Profile;
        Item("reef").Detail.Text = save.Jellies.Count > 0 ? $"{save.Jellies.Count} of {JellyNames.MaxJellies} jellies" : "make your jelly";
        Item("pedia").Detail.Text = $"{SeaPediaCard.PearlsFound(p)} / {PlaneRun.InPlay.Length} pearls · {SeaPediaCard.EntriesFound(p)} / {Codex.All.Count} found";
        Item("stats").Detail.Text = p.Stats.Runs > 0 ? $"best: {StatsCard.Reach(p.Stats)} · {p.Stats.Runs} runs" : "no runs yet";
    }

    // ───────────────────────── runs ─────────────────────────

    /// <summary>The jelly wakes in Lantern Bay (the open reef, docs/archive/RPG-PROPOSAL.md).</summary>
    void PlayJelly(int index)
    {
        var save = GameSave.Current;
        save.Chosen = index;
        GameSave.Write();
        RunLaunch.Jelly = index;
        // She is the jelly in that slot: from her place there she swims off, in her own look.
        if (_card is JellyCard && _world is not null)
        {
            var at = SlotAnchor(index);
            _world.Player.Position = _world.Player.PrevPosition = at;
        }
        OctoShoots.Game.Fx.HerColor.SetLook(save.Jellies[index].Look);
        // A new dive first passes the well (WellCard, 0.256.0): her banked lumens buy a starter pearl or stat levels; it
        // stays hidden while her bank buys nothing (0.260.0).
        if (save.Jellies[index].Dive is null && _card is not WellCard && WellCard.CanBuy(save.Jellies[index]))
        {
            OpenCard("well");
            return;
        }
        LaunchChosen();
    }

    void LaunchChosen()
    {
        if (GameSave.Current.Current is not { } jelly) return;
        SeedCode.TryParse(jelly.Seed, out var seed);
        Launch(seed);
    }

    /// <summary>
    /// The menu fades and Clementine swims off to the right, the camera after her and the loading page over the shot, the
    /// first level being shaped meanwhile.
    /// </summary>
    void Launch(SeedCode seed)
    {
        if (_launching || GameSave.Current.Current is not { } jelly) return;
        _launching = true;
        RunLaunch.Pending = true;
        RunLaunch.Seed = seed;
        // Her dive, shaped behind the page (docs/DIVE.md §1).
        var (diveSeed, id, luck) = TopDownMain.DiveStart(jelly);
        RunLaunch.Shaping = (diveSeed, id, luck, TopDownMain.Shape(diveSeed, id, luck,
            seaArrival: jelly.Dive?.SeaArrival, finiteReef: jelly.Dive?.FiniteReef ?? true,
            biomePlan: jelly.Dive?.BiomePlan));
        TopDownMain.FillDiveCaption(_caption, jelly, id, null);
        // The game scene and its sounds made on workers meanwhile, so the hand-over is quick (TopDownMain boots a piece a frame).
        ResourceLoader.LoadThreadedRequest(RunLaunch.GameScene);
        TopDownMain.Warm();
        _launchFrame = _frame;
        _fromTilt = CameraRig.Tilt;
        _launchFrom = _phase == Phase.Below ? _lookBelow : _look;
        _launchLook = ReefLook.Of(id);

        Input.MouseMode = Input.MouseModeEnum.Hidden;
        CloseInline();
        CloseCard();
        GetViewport().GuiReleaseFocus();
        float fade = Reduced ? 0.15f : MenuFade;
        var menu = CreateTween().SetParallel();
        foreach (var part in new[] { _ring, _logo, _footer })
            menu.TweenProperty(part, "modulate:a", 0f, fade).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);
        menu.Chain().TweenCallback(Callable.From(() => _ring.Visible = false));
        _caption.Shown = 0f;
    }

    /// <summary>Where a slot's jelly floats (on her plane): side by side across Clementine's place, a little up the screen.</summary>
    System.Numerics.Vector2 SlotAnchor(int slot) =>
        _world!.Player.Position + new System.Numerics.Vector2((slot - (_slotBells.Length - 1) * 0.5f) * SlotGap, -SlotUp);

    /// <summary>
    /// Her slots open: each jelly of the save floats in her slot as herself — her look on her own bell, drifting slowly
    /// about her place — the chosen one shining and the others switched off; a new jelly being made wears the form as it
    /// is set. Each slot's card is laid out under her on the page. Closed, they go out and are gone.
    /// </summary>
    void SyncSlots(float dt)
    {
        var slots = _card as JellyCard;
        var save = GameSave.Current;
        float time = Time.GetTicksMsec() / 1000f;
        for (int i = 0; i < _slotBells.Length; i++)
        {
            var bell = _slotBells[i];
            if (_slotWorlds[i] is not { } w) continue;
            JellyLook? look = slots is null ? null : slots.Making == i ? slots.MakingLook : i < save.Jellies.Count ? save.Jellies[i].Look : null;
            var anchor = SlotAnchor(i);
            if (slots is not null) slots.Place(i, _camera.Camera.UnprojectPosition(new Vector3(anchor.X, LevelMap.SwimBand, anchor.Y)) / UiScale);
            bell.Visible = look is not null;
            if (look is null) continue;
            string worn = $"{look.Glow}{look.Arms}{look.Tips}{look.Gonads}";
            if (worn != _slotWorn[i])
            {
                bell.Wear(look);
                _slotWorn[i] = worn;
            }
            // Floating freely: a slow wander about her place, each her own.
            var drift = new System.Numerics.Vector2(Mathf.Sin(time * 0.37f + i * 2.1f), Mathf.Cos(time * 0.29f + i * 1.3f) * 0.7f) * SlotDrift;
            var p = w.Player;
            p.PrevPosition = p.Position;
            p.Position = anchor + drift;
            p.Velocity = dt > 0f ? (p.Position - p.PrevPosition) / dt : System.Numerics.Vector2.Zero;
            p.Aim = new System.Numerics.Vector2(Mathf.Sin(time * 0.21f + i) * 0.4f, 1f);
            bell.Lit = Mathf.MoveToward(bell.Lit, slots is not null && i == slots.Selected ? 1f : 0f, dt * SlotLight);
            bell.Sync(w, 1f, dt);
        }
        if (slots is null)
            foreach (var bell in _slotBells) bell.Visible = false;
    }

    /// <summary>
    /// Diving in (docs/TITLE-MENU.md): the camera settles into the game's view of her — tilted as the game is, at its
    /// distance, then orthographic once it frames her alike — and she turns head-down and sinks, the motes going up past
    /// her and the water deepening to the dive's look. Once she is under way and the game scene is loaded, the game takes
    /// over (TopDownMain.Boot), her sinking going on through its loading.
    /// </summary>
    void StepLaunch(float dt)
    {
        if (!_launching || _leaving) return;
        _launchTime += dt;
        // Its level's own title on the caption, once it is shaped.
        if (!_captioned && RunLaunch.Shaping is { Shape.IsCompletedSuccessfully: true } made && GameSave.Current.Current is { } jelly)
        {
            TopDownMain.FillDiveCaption(_caption, jelly, made.Id, made.Shape.Result.Map);
            _captioned = true;
        }
        // (Shown once it names its level, after the menu has gone.)
        if (_captioned && _launchTime > PageWait) _caption.Shown = Mathf.Min(1f, _caption.Shown + dt / (Reduced ? 0.15f : PageFade));
        float settle = Ease(_launchTime / SettleSeconds);
        _camera.Tilted = Mathf.Lerp(_fromTilt, CameraRig.GameTilt, settle);
        if (settle >= 1f && !_flat)
        {
            _flat = true;
            _camera.SetFlat(true);
        }
        float sinking = _launchTime - SinkFrom * SettleSeconds;
        if (sinking > 0f)
        {
            _sink = Mathf.MoveToward(_sink, Cruise, SinkAcceleration * dt);
            _fish.Visible = _puffers.Visible = false;
            // (She leaves the shelf: its sand falls away into the deep, so the water is open, as the game's is, when it takes over.)
            _level.Position += Vector3.Down * _sink * 2f * dt;
            _bell.DiveTurn = TopDownMain.Plunge(sinking);
            _bell.DiveDepth = TopDownMain.BootDip * Ease(sinking / 0.6f);
            ApplyGameLook(ReefLook.Blend(_launchFrom!, _launchLook!, Ease(sinking / 0.9f)));
        }
        if (!_flat || _sink < Cruise || ResourceLoader.LoadThreadedGetStatus(RunLaunch.GameScene) != ResourceLoader.ThreadLoadStatus.Loaded
            || !TopDownMain.Warm().IsCompleted) return;
        _leaving = true;
        RunLaunch.Diving = _world;
        RunLaunch.Sink = _sink;
        RunLaunch.Sunk = _launchTime - SinkFrom * SettleSeconds;
        RunLaunch.Captioned = _caption.Shown >= 1f;
        if (OS.GetCmdlineUserArgs().Contains("--dbg-perf")) GD.Print($"SCENE leaving the title at {Time.GetTicksMsec()} ms, frame {_frame} (dive in began at frame {_launchFrame})");
        GetTree().ChangeSceneToPacked((PackedScene)ResourceLoader.LoadThreadedGet(RunLaunch.GameScene));
    }

    /// <summary>The water's look as the game sets it (TopDownMain.ApplyLook), so the hand-over shows the same water.</summary>
    void ApplyGameLook(ReefLook look)
    {
        look.Apply();
        look.ApplyTo(_env.Environment);
        TopDownMain.ApplyPassageEnvironment(_env.Environment);
        _sun.Configure(look.Sun, VisualStudy.Active ? look.SunEnergy * 0.24f : look.SunEnergy);
        _bell.Lantern = look.Lantern;
    }

    /// <summary>Shows a small card right under a menu item (the seed box, a confirmation).</summary>
    void ShowInline(Control content, Button under)
    {
        CloseInline();
        var holder = new MarginContainer();
        holder.SetMeta("under", under);
        holder.AddChild(content);
        _ring.AddChild(holder);
        _inline = content;
        LayoutRing();
        TitleStyle.Bloom(holder, 0f, Reduced);
    }

    void CloseInline()
    {
        if (_inline is null) return;
        _inline.GetParent().QueueFree();
        _inline = null;
    }

    // ───────────────────────── cards ─────────────────────────

    void OpenCard(string which)
    {
        CloseInline();
        CloseCard(instant: true);
        Action close = () => CloseCard();
        Control card = which switch
        {
            "stats" => new StatsCard(GameSave.Current.Profile, id => _catalog is not null && _catalog.TryGet(id, out var it) ? it.Name : id, close),
            "pedia" or "creatures" => new SeaPediaCard(GameSave.Current.Profile, _catalog, close),
            "jellies" => new JellyCard(PlayJelly, close),
            "well" => new WellCard(GameSave.Current.Current!, _catalog, GameSave.Current.Profile.Achievements, LaunchChosen, () => OpenCard("jellies")),
            _ => new SettingsCard(_view, ApplyView, close),
        };
        var size = PageSize;
        _ui.AddChild(card);
        _ui.MoveChild(card, _fade.GetIndex());
        _card = card;
        if (card is JellyCard)
        {
            // Her slots are no drawer: the jellies float in the sea, their cards under them, all over the page
            // (its own full-rect anchors fill the page; a size set here would only be overridden).
            card.Modulate = new Color(1f, 1f, 1f, 0f);
            card.CreateTween().TweenProperty(card, "modulate:a", 1f, Reduced ? 0.01f : 0.35f).SetDelay(Reduced ? 0f : 0.15f);
            // (The menu's words go while they are open: the slots and their cards stand where the words were.)
            _ring.CreateTween().TweenProperty(_ring, "modulate:a", 0f, Reduced ? 0.01f : 0.25f);
        }
        else
        {
            // A drawer as the game's pause menu is (DrawerStyle): the screen's height, against its right edge, sliding in.
            var cardSize = new Vector2(Mathf.Min(1060f, size.X - 120f), size.Y);
            card.CustomMinimumSize = cardSize;
            card.Size = cardSize;
            card.Position = new Vector2(size.X, 0f);
            card.CreateTween().TweenProperty(card, "position:x", size.X - cardSize.X, Reduced ? 0.01f : OctoShoots.Game.Ui.DrawerStyle.SlideSeconds)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        if (which == "creatures" && card is SeaPediaCard pedia) pedia.CallDeferred(SeaPediaCard.MethodName.ShowCreatures);
        // Focus the card's first control, so the keyboard works there.
        CallDeferred(MethodName.FocusCard);
    }

    void FocusCard()
    {
        if (_card is null) return;
        // (The well focuses its own Dive button.)
        if (_card is WellCard) return;
        if (_card is JellyCard jellies)
        {
            jellies.FocusFirst();
            return;
        }
        var first = FindFocusable(_card);
        first?.GrabFocus();
    }

    static Control? FindFocusable(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Control { FocusMode: Control.FocusModeEnum.All } c && c.IsVisibleInTree() && c is not ScrollContainer) return c;
            if (FindFocusable(child) is { } found) return found;
        }
        return null;
    }

    void CloseCard(bool instant = false)
    {
        if (_card is null) return;
        var card = _card;
        _card = null;
        if (instant) card.QueueFree();
        else if (card is JellyCard)
        {
            if (!_launching) _ring.CreateTween().TweenProperty(_ring, "modulate:a", 1f, Reduced ? 0.01f : 0.35f);
            var fade = card.CreateTween();
            fade.TweenProperty(card, "modulate:a", 0f, Reduced ? 0.01f : 0.25f);
            fade.TweenCallback(Callable.From(card.QueueFree));
        }
        else
        {
            // Back out to the right, as it came.
            var slide = card.CreateTween();
            slide.TweenProperty(card, "position:x", PageSize.X, Reduced ? 0.01f : OctoShoots.Game.Ui.DrawerStyle.SlideSeconds)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            slide.TweenCallback(Callable.From(card.QueueFree));
        }
        Refresh();
        // The menu comes back: from below, she climbs first.
        if (_launching) return;
        SetPhase(_drop > 0f || _phase == Phase.Below && _chosen?.Id == "reef" ? Phase.Climbing : Phase.Returning);
    }

    void ApplyView(ViewOptions view)
    {
        _view = view;
        Engine.MaxFps = _captureDir is null ? view.MaxFps : 0;
        _sun.SetStrength(view.SunLight);
        _camera.SetReducedMotion(view.ReducedMotion);
    }

    public override void _Input(InputEvent e)
    {
        // The mouse moving: she follows it; the controller or the keys: she follows the item in focus.
        if (e is InputEventMouseMotion) _byPad = false;
        else if (e is InputEventJoypadButton or InputEventKey || e is InputEventJoypadMotion m && Mathf.Abs(m.AxisValue) > 0.3f) _byPad = true;
        // The key hints (a card's close button, the game's prompts after) follow the device in use.
        if (e is InputEventJoypadButton || e is InputEventJoypadMotion jm && Mathf.Abs(jm.AxisValue) > 0.3f) InputSetup.UsingPad = true;
        else if (e is InputEventKey or InputEventMouseButton || e is InputEventMouseMotion mm && mm.Relative.LengthSquared() >= 9f) InputSetup.UsingPad = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // (Skipping straight to a run, the title's bindings were never set up.)
        if (!InputMap.HasAction(InputSetup.MenuBack)) return;
        // X on a controller dives from any menu (0.260.0): from the well straight away, elsewhere as Dive on her card
        // does (by the well, if her bank buys anything there).
        if (e is InputEventJoypadButton { ButtonIndex: JoyButton.X, Pressed: true } && !_launching)
        {
            var save = GameSave.Current;
            if (_card is WellCard) LaunchChosen();
            else if (save.Current is not null) PlayJelly(save.Chosen);
            else if (save.Jellies.Count > 0) PlayJelly(0);
            else OpenCard("jellies");
            GetViewport().SetInputAsHandled();
            return;
        }
        // B on a controller goes back like Esc: closes a card or the seed box.
        bool padBack = e is (InputEventJoypadButton or InputEventJoypadMotion) && e.IsActionPressed(InputSetup.MenuBack);
        if (e is not InputEventKey { Pressed: true, Echo: false } key)
        {
            if (padBack) GoBack();
            return;
        }
        if (key.PhysicalKeycode == Key.Escape)
        {
            GoBack();
            return;
        }
        // W/S move through the menu like the arrow keys.
        if (_card is null && !_launching && key.PhysicalKeycode is Key.W or Key.S or Key.A or Key.D && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            // Round the ring: S and D on clockwise, W and A back.
            var visible = _items.Where(it => it.Button.GetParent<Control>().Visible).Select(it => it.Button).ToList();
            int at = visible.FindIndex(b => b.HasFocus());
            int next = ((at < 0 ? 0 : at) + (key.PhysicalKeycode is Key.S or Key.D ? 1 : -1) + visible.Count) % visible.Count;
            visible[next].GrabFocus();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Esc or B: close the open card, or the seed box / prompt under a menu item.</summary>
    void GoBack()
    {
        // In the jelly drawer's form, back to its slots first.
        if (_card is JellyCard jellies && jellies.Back()) { }
        else if (_card is not null) CloseCard();
        else if (_inline is not null)
        {
            CloseInline();
            _items.FirstOrDefault(it => it.Button.GetParent<Control>().Visible).Button?.GrabFocus();
        }
        GetViewport().SetInputAsHandled();
    }

    // ───────────────────────── review ─────────────────────────

    void Capture()
    {
        _frame++;
        // When it launches a run, the game scene takes the captures (the title's own only as --title-frames lists them).
        var frames = _autoLaunch is not null ? _titleFrames : _captureFrames;
        if (_captureDir is null || frames.Count == 0 || _frame < frames.Peek()) return;
        int frame = frames.Dequeue();
        string path = $"{_captureDir}/title_{frame:0000}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Captured {path}");
        if (_autoLaunch is null && _captureFrames.Count == 0) GetTree().Quit();
    }

    /// <summary>An example profile for reviewing the screens (never written to disk).</summary>
    static SaveFile SampleSave()
    {
        var p = new Profile
        {
            Achievements = new HashSet<string> { "untouchable" },
            SeenItems = new HashSet<string> { "triple_tentacle", "hammerhead", "mirror_scale", "swordfish_bill", "double_helix" },
            SeenCreatures = new HashSet<string> { PlaneProfileRecorder.MobId },
            Discovered = new HashSet<string> { "murk:basic", "trait:ChitinMirror", "place:Shop", "biome:SunlitReef", "flora:SunAnemone", "fish:Chromis" },
            SeenBosses = new HashSet<string> { PlaneProfileRecorder.QueenClamId },
            RecentSeeds = new List<string> { "KELP 7Q2Z", "REEF 2SEA", "MANT 4RAY" },
            Stats = new ProfileStats
            {
                Runs = 37, SeededRuns = 6, Deaths = 33, Abandoned = 3, Kills = 1284, RoomsCleared = 112, BossesFreed = 18,
                BubblesThrown = 48210, FullBubbles = 31, BiggestVolley = 8, DamageDealt = 412880, DamageTaken = 9940,
                ShellsCollected = 3904, ShellsSpent = 2610, PearlsAbsorbed = 166, UntouchableRooms = 4, PlaySeconds = 33120,
                LongestRunSeconds = 2467, FastestRoomSeconds = 112, MostShellsInRoom = 74, BestDepth = 6,
                DeathsByCause = new Dictionary<string, int> { ["mob_shot"] = 21, ["boss_pearl"] = 7, ["boss_snap"] = 3, ["royal_pearl"] = 2 },
            },
            Pearls = new Dictionary<string, PearlRecord>
            {
                ["triple_tentacle"] = new() { Absorbed = 29, Runs = 24, RunsLost = 21, RoomsCleared = 71 },
                ["hammerhead"] = new() { Absorbed = 12, Runs = 11, RunsLost = 9, RoomsCleared = 33 },
                ["mirror_scale"] = new() { Absorbed = 9, Runs = 9, RunsLost = 8, RoomsCleared = 20 },
                ["swordfish_bill"] = new() { Absorbed = 0, Runs = 0, RunsLost = 0, RoomsCleared = 0 },
            },
            Creatures = new Dictionary<string, CreatureRecord>
            {
                [PlaneProfileRecorder.MobId] = new() { Encounters = 1402, Defeated = 1240, DefeatedYou = 21 },
                [PlaneProfileRecorder.QueenClamId] = new() { Encounters = 24, Defeated = 18, DefeatedYou = 12, BestSeconds = 21.4 },
            },
        };
        return new SaveFile
        {
            Profile = p,
            Run = new SuspendedRun
            {
                Seed = "KELP 7Q2Z", Depth = 1, Level = 3, Items = new List<string> { "triple_tentacle", "mirror_scale" },
                Hp = 74, Shells = 31, Elapsed = 761, Foes = 41, ShellsCollected = 88,
                SavedAt = DateTime.Now.AddMinutes(-42).ToString("s", CultureInfo.InvariantCulture),
            },
            // Two jellies in their slots, the first played last; the third slot empty.
            Jellies = new List<Jelly>
            {
                new()
                {
                    Name = "Mira", Seed = "KELP 7Q2Z", Level = 4, Shells = 63, Passives = new List<string> { "triple_tentacle", "mitosis" },
                    Lumens = 4.35f, Levels = new Dictionary<string, int> { ["damage"] = 2, ["speed"] = 1, ["light"] = 3 },
                    Dives = 3, Dive = new SuspendedRun { Seed = "KELP 7Q2Z", Depth = 3, Level = 2, Hp = 80f }, Look = new JellyLook { Glow = "#7FE7FF", Arms = "#B86BFF", Tips = "#7FFFB0", Gonads = "clover" },
                    Played = DateTime.Now.AddMinutes(-42).ToString("s", CultureInfo.InvariantCulture),
                },
                new()
                {
                    Name = "Clementine", Seed = "REEF 2SEA", Level = 2, Shells = 12, Dives = 1,
                    Played = DateTime.Now.AddDays(-2).ToString("s", CultureInfo.InvariantCulture),
                },
            },
            Chosen = 0,
        };
    }
}
