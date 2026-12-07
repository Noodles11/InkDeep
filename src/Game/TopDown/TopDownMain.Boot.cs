using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Diving in from the title (docs/TITLE-MENU.md, "Diving in"). The title hands over with her sinking in the game's own
/// view; the game boots a piece a frame (Breathe) while she goes on sinking — her bell drawn from the title's little world
/// (RunLaunch.Diving), the water's motes going up past her, the camera drawing only DiveLayer, her caption at the bottom.
/// The first level is put in the same way; then its reef rises round her (as a dive between levels sweeps, the other way
/// up), she rights herself and lands, and the HUD comes in from beyond the screen's edges.
/// </summary>
public partial class TopDownMain
{
    /// <summary>Booting (StepBoot runs in place of the game), the first frames shown (Breathe may give frames back), the level being put in, landing (StepLanding).</summary>
    bool _booting, _bootLive, _bootShowing, _landing;
    PlaneWorld? _bootWorld;
    /// <summary>How fast she sinks (m/s), how long she has been landing, the HUD's arrival (0 off → 1 in place).</summary>
    float _bootSink, _landTime, _hudArrive = 1f;
    ReefLook? _bootLook;
    DiveCaption? _caption;
    bool _captionExact;
    readonly List<CanvasLayer> _bootUi = new();
    long _breath, _piece;

    /// <summary>How long the boot works in a frame before giving it back (ms).</summary>
    const double BootSlice = 8.0;
    /// <summary>How far her bell dips under her plane as she sinks (m; the dive between levels dips as far).</summary>
    public const float BootDip = 1.2f;
    /// <summary>
    /// Landing: how far below her plane her level's reef is as it starts to rise (m: her plane in the band above), how hard
    /// she brakes (m/s²), the longest she waits for its tiles (s), and how long the HUD takes to come in (s).
    /// </summary>
    const float BootRise = 14f, LandBrake = 12f, BootHold = 5f, HudArriveSeconds = 0.9f;

    /// <summary>The water's motes: as many in the title's sea as in the game's (the title hands its own over).</summary>
    public static int SnowCount => VisualStudy.Active ? 240 : 900;

    static Task? _warmed;
    static readonly List<Resource> Warmed = new();

    /// <summary>The game's sounds and shaders, loaded on workers (Sfx then finds its files cached) as she dives in (the title starts it), so the boot's pieces stay short.</summary>
    public static Task Warm() => _warmed ??= Task.WhenAll(Sfx.Warm(), Task.Run(() =>
    {
        foreach (var (folder, kinds) in new[] { ("res://assets/shaders/", new[] { ".gdshader" }), ("res://audio/sfx/", new[] { ".wav", ".ogg", ".mp3" }) })
            foreach (string listed in DirAccess.GetFilesAt(folder))
            {
                // An exported game lists its imported files by their .import/.remap names.
                string file = listed.TrimSuffix(".import").TrimSuffix(".remap");
                if (System.Array.Exists(kinds, kind => file.EndsWith(kind, System.StringComparison.Ordinal)) && ResourceLoader.Load(folder + file) is { } loaded)
                    lock (Warmed) Warmed.Add(loaded);
            }
    }));

    /// <summary>
    /// Booting, the game's shaders are compiled one a piece before its views are made (a shader's first material costs tens
    /// of milliseconds, and a view makes several at once): the views then come quickly.
    /// </summary>
    async Task CompileShaders()
    {
        if (!_bootLive) return;
        var watch = Stopwatch.StartNew();
        int count = 0;
        foreach (var resource in Warmed.ToArray())
        {
            if (resource is not Shader shader || shader.GetMode() != Shader.Mode.Spatial && shader.GetMode() != Shader.Mode.CanvasItem) continue;
            _compiled.Add(new ShaderMaterial { Shader = shader });
            count++;
            await Breathe();
        }
        if (_perf) GD.Print($"BOOT {count} shaders compiled in {watch.ElapsedMilliseconds} ms");
    }
    readonly List<Material> _compiled = new();

    /// <summary>A task that ran through at once (it gives frames back only while booting): its error thrown here.</summary>
    static void Done(Task task)
    {
        if (task.IsCompleted) task.GetAwaiter().GetResult();
        else _ = task.ContinueWith(t => GD.PushError(t.Exception?.ToString()), TaskContinuationOptions.OnlyOnFaulted);
    }

    /// <summary>Booting, the frame is given back once this one has had BootSlice ms of work: she keeps sinking smoothly.</summary>
    async Task Breathe([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (!_bootLive) return;
        // (Verification, --dbg-perf: a piece of the boot too long for one frame, by the line it ends at.)
        double piece = Stopwatch.GetElapsedTime(_piece).TotalMilliseconds;
        _piece = Stopwatch.GetTimestamp();
        if (_perf && piece > 16.0) GD.Print($"BOOT piece {piece:0.0} ms, up to line {line}");
        if (Stopwatch.GetElapsedTime(_breath).TotalMilliseconds < BootSlice) return;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _breath = _piece = Stopwatch.GetTimestamp();
    }

    /// <summary>What the first frame shows, as the title left it: her bell sinking, the motes, her caption, the dive's water.</summary>
    void BeginBoot()
    {
        if (!_booting) return;
        _bootWorld = RunLaunch.Diving;
        _bootSink = RunLaunch.Sink;
        _sunk = RunLaunch.Sunk;
        RunLaunch.Diving = null;
        if (RunLaunch.Snow is { } snow) _snow.Adopt(snow);
        RunLaunch.Snow = null;
        var layer = new CanvasLayer { Layer = 2 };
        AddChild(layer);
        _caption = new DiveCaption();
        layer.AddChild(_caption);
        // (Its level's own title, once shaped: the title's caption, if it showed, carries on as it was.)
        if (_jelly is not null && RunLaunch.Shaping is { Shape.IsCompletedSuccessfully: true } made)
        {
            FillDiveCaption(_caption, _jelly, _id, made.Shape.Result.Map);
            _caption.Shown = RunLaunch.Captioned ? 1f : 0f;
            _captionExact = true;
        }
        // (With no reef under her yet the view is all open deep, which the painted look draws about twice as bright as
        // the title's water: its menace raised darkens it to match, eased back as the reef rises.)
        var look = ReefLook.Of(_id);
        _bootLook = look with { Menace = Mathf.Min(1f, look.Menace + 0.16f) };
        ApplyLook(_bootLook);
        foreach (Node drawn in new Node[] { _bell, _camera, _snow, _plankton, _sunLight }) CameraRig.OnDiveLayer(drawn);
        _camera.Camera.CullMask = CameraRig.DiveLayer;
        _bell.DiveTurn = Plunge(_sunk);
        _bell.DiveDepth = BootDip;
        Sinking(0f);
        _bootLive = true;
        _breath = _piece = Stopwatch.GetTimestamp();
    }

    /// <summary>A frame while booting: she sinks; the first level, once shaped and the game made, is put in.</summary>
    void StepBoot(float dt)
    {
        if (!_bootLive) return;
        if (_perf && dt > 1f / 30f) GD.Print($"HITCH {1000f * dt:0.0} ms (booting)");
        BootCapture();
        if (!_captionExact && _caption is not null && _jelly is not null && _firstMap is { IsCompletedSuccessfully: true } shaped)
        {
            FillDiveCaption(_caption, _jelly, _id, shaped.Result.Map);
            _captionExact = true;
        }
        if (_captionExact && _caption is not null && _caption.Shown < 1f) _caption.Shown = Mathf.Min(1f, _caption.Shown + dt / 0.45f);
        if (!_bootShowing && _firstMap is { IsCompleted: true } first)
        {
            _firstMap = null;
            _bootShowing = true;
            if (first.IsFaulted) GD.PushError(first.Exception?.ToString());
            else Done(ShowFirstLevel(first.Result));
        }
        Sinking(dt);
    }

    /// <summary>She sinks where the title left her: the camera on her, the motes going up past her.</summary>
    /// <summary>
    /// Her turn as she dives in, by how long she has been sinking (s): head down in a plunge, then upright again and
    /// glowing while she keeps sinking, as in the dive between levels (StepDive).
    /// </summary>
    public static float Plunge(float sinking) => Ease(sinking / 0.5f) * (1f - Ease((sinking - 0.9f) / 0.4f));
    float _sunk;

    void Sinking(float dt)
    {
        var world = _bootWorld!;
        _sunk += dt;
        _bell.DiveTurn = Plunge(_sunk);
        _bell.Sync(world, 1f, dt);
        var her = world.Player.Position;
        var focus = new Vector3(her.X, LevelMap.SwimBand, her.Y);
        _camera.Track(focus, dt, snap: dt == 0f);
        _snow.Shift(Vector3.Up * _bootSink * dt);
        _snow.Tick(dt, focus + Vector3.Up * 6f, _camera.Camera.GlobalBasis);
    }

    /// <summary>The first level put in a piece a frame; then she lands in it, its reef rising round her.</summary>
    async Task ShowFirstLevel(LevelShape shape)
    {
        var from = _bootWorld!.Player.Position;
        await ShowLevelAsync(shape, keepRun: false, 0);
        // The camera is on her where the level put her now: the motes moved with it, so nothing jumps.
        var her = _world.Player.Position;
        _snow.Shift(new Vector3(her.X - from.X, 0f, her.Y - from.Y));
        _bootWorld = null;
        _booting = false;
        _landing = true;
        _landTime = 0f;
        // (She waits for her reef herself, sinking on: StepLanding.)
        _waitingForReef = false;
        _transition = Transition.None;
        _splash.Visible = false;
        if (Sea is not null && _level.Reef is { } reef) reef.Depth = -BootRise;
    }

    /// <summary>
    /// Landing (a frame of the game's, the sim held): she sinks on till her band is in, then its reef rises round her with
    /// the dive's own motion, braking to stop at her plane, the water going to the level's look; she rights herself over the
    /// last of it. A level with no streamed reef: she just slows and rights herself.
    /// </summary>
    void StepLanding(float dt)
    {
        _landTime += dt;
        float t;
        if (Sea is not null && _level.Reef is { } reef)
        {
            bool held = reef.Depth <= -BootRise && !reef.BandReady(Sea.Slice) && _landTime < BootHold;
            float remaining = -reef.Depth;
            float speed = held ? _bootSink
                : Mathf.MoveToward(_bootSink, Mathf.Min(TitleMain.Cruise, Mathf.Sqrt(2f * LandBrake * remaining)), LandBrake * dt);
            float step = (_bootSink + speed) * 0.5f * dt;
            if (!held) reef.Depth = step >= remaining - 1e-3f ? 0f : reef.Depth + step;
            _bootSink = reef.Depth == 0f ? 0f : speed;
            t = 1f + reef.Depth / BootRise;
        }
        else
        {
            t = Mathf.Clamp(_landTime / 1.2f, 0f, 1f);
            _bootSink = TitleMain.Cruise * (1f - Ease(t));
        }
        float up = Ease((t - 0.55f) / 0.45f);
        _bell.DiveDepth = BootDip * (1f - up);
        _sunk += dt;
        _bell.DiveTurn = Plunge(_sunk);
        _bell.Sync(_world, 1f, dt);
        SyncLantern();
        var her = _world.Player.Position;
        var focus = new Vector3(her.X, LevelMap.SwimBand, her.Y);
        TrackCamera(focus, dt);
        if (_bootLook is not null) ApplyLook(ReefLook.Blend(_bootLook, Look, Ease(t)));
        _snow.Shift(Vector3.Up * _bootSink * dt);
        _snow.Tick(dt, focus + Vector3.Up * 6f, _camera.Camera.GlobalBasis);
        _plankton.Tick(dt, focus + Vector3.Up * 2f, _camera.Camera.GlobalBasis);
        if (t >= 1f && _bootSink <= 0f) Landed();
    }

    /// <summary>She has landed: the level's life shows, the HUD comes in, her caption's title is the HUD's now.</summary>
    void Landed()
    {
        _landing = false;
        _bell.DiveDepth = _bell.DiveTurn = 0f;
        _camera.Camera.CullMask = uint.MaxValue;
        _bootLook = null;
        ApplyLook();
        foreach (var layer in _bootUi) layer.Visible = true;
        _hudArrive = 0f;
        StepHudIn(0f);
        var (title, where) = PlaceTitle();
        _hud.ShowTitle(title, where, shown: true);
        if (_caption is { } caption)
        {
            caption.Handed = true;
            var fade = CreateTween();
            fade.TweenProperty(caption, "Shown", 0f, 0.5f);
            fade.TweenCallback(Callable.From(caption.QueueFree));
            _caption = null;
        }
    }

    /// <summary>The HUD coming in after she lands (from beyond the screen's edges, each part from its own side).</summary>
    void StepHudIn(float dt)
    {
        if (_hudArrive >= 1f && dt > 0f) return;
        _hudArrive = Mathf.Min(1f, _hudArrive + dt / HudArriveSeconds);
        _hud.Arrive = _arrows.Coming = _hudArrive;
        _seaMini.Arrive(_hudArrive);
    }

    /// <summary>Verification (--capture): booting, a frame saved when its number comes up (the game's frames, counted from the scene's start).</summary>
    void BootCapture()
    {
        _frame++;
        if (_captureDir is null || _captureFrames.Count == 0 || _frame < _captureFrames.Peek()) return;
        int frame = _captureFrames.Dequeue();
        GetViewport().GetTexture().GetImage().SavePng($"{_captureDir}/td_{frame:0000}.png");
        GD.Print($"Captured td_{frame:0000} (diving in) {Engine.GetFramesPerSecond():0} FPS");
        if (_captureFrames.Count == 0) GetTree().Quit();
    }
}
