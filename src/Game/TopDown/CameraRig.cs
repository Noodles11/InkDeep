using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// The reef camera (DESIGN-TOPDOWN §3): north up, smoothed follow (Lantern Passage keeps the crossover's camera: its
/// tilt and its zoom, no yaw). In the crossover (docs/proposals/
/// CROSSOVER.md §13) the game's camera is Flat: straight down and orthographic, framing as much ground as the
/// perspective one did at the followed point.
/// </summary>
public partial class CameraRig : Node3D
{
    /// <summary>
    /// The crossover's view: straight down, orthographic (the game sets it; the title's sea keeps the tilted
    /// perspective). Set before the rig is added to the tree.
    /// </summary>
    public static bool Flat { get; set; }

    /// <summary>Downward tilt from the horizontal: the game's overhead view (Flat), the title's sea 60°.</summary>
    public static float Tilt => Flat ? FlatTilt : 60f;
    /// <summary>The game's tilt (overhead), whatever the scene's: the title's dive settles onto it.</summary>
    public const float GameTilt = FlatTilt;

    /// <summary>
    /// The render layer of what shows as she dives in from the title (TopDownMain.Boot): her bell, the water's motes, the
    /// sun, this rig's own pass and the reef's tiles. Till she lands the camera draws it alone. (Not layer 20, DeathVeil's:
    /// there its camera drew the whole reef into her silhouette.)
    /// </summary>
    public const uint DiveLayer = 1u << 18;

    /// <summary>Puts a node's drawn parts (its children's too) on DiveLayer as well as their own.</summary>
    public static void OnDiveLayer(Node node)
    {
        if (node is VisualInstance3D drawn) drawn.Layers |= DiveLayer;
        foreach (var child in node.GetChildren()) OnDiveLayer(child);
    }

    /// <summary>This rig's own tilt for now (degrees), in place of Tilt: the title's dive eases it to the game's.</summary>
    public float? Tilted { get; set; }

    /// <summary>Orthographic or perspective from now on (the title's dive turns flat once it frames as the game does).</summary>
    public void SetFlat(bool flat)
    {
        Camera.Projection = flat ? Camera3D.ProjectionType.Orthogonal : Camera3D.ProjectionType.Perspective;
        // (Framed at once as it was: drawn before its next Track, an unsized flat camera showed her bell filling the screen.)
        if (flat) Camera.Size = 2f * Camera.GlobalPosition.DistanceTo(_focus) * Mathf.Tan(Mathf.DegToRad(Fov) * 0.5f);
    }

    const float Yaw = 0f;
    static Basis ViewBasis => Basis.FromEuler(new Vector3(-Mathf.DegToRad(Tilt), Yaw, 0f));
    public static Vector3 ScreenRight => ViewBasis.X;
    public static Vector3 ViewOffset(float distance) => ViewBasis.Z * distance;

    /// <summary>Projects directional controls onto the swim plane while preserving analog magnitude.</summary>
    public static System.Numerics.Vector2 SwimDirection(Vector2 screen)
    {
        // (North up, no yaw: the screen's directions are the swim plane's.)
        return new System.Numerics.Vector2(screen.X, screen.Y);
    }
    public const float FlatTilt = 90f;
    /// <summary>A wide lens draws the reef's layers apart by their parallax.</summary>
    public const float Fov = 50f;

    /// <summary>How much ground (metres, top to bottom) a camera shows at this distance from it, by either projection.</summary>
    public static float ViewHeight(Camera3D camera, float distance) =>
        camera.Projection == Camera3D.ProjectionType.Orthogonal ? camera.Size : 2f * distance * Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f);
    /// <summary>Base follow distance. At normal body scale this frames about 21 m vertically and 37 m across at 16:9.</summary>
    public const float Distance = 22.32f;
    /// <summary>
    /// At a regular boss battle the camera draws in to this share of its distance.
    /// It eases in at ZoomIn and back out at ZoomOut.
    /// </summary>
    public const float BossZoom = 0.85f, ZoomIn = 0.5f, ZoomOut = 0.18f;
    const float Follow = 6f;
    /// <summary>The debug zoom ranges from 0.5 (farther) to 2 (closer). The default is 1.</summary>
    public const float DefaultZoom = 1f, MinZoom = 0.5f, MaxZoom = 2f;
    /// <summary>Verification: `--dbg-zoom=metres` brings the camera closer (to inspect Clementine); it overrides the setting.</summary>
    readonly float? _dbgDistance = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--dbg-zoom=")) is { } zoom
        && float.TryParse(zoom["--dbg-zoom=".Length..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) ? d : null;
    static float CalmDistance => Distance;
    float _distance = CalmDistance / DefaultZoom;

    /// <summary>Zoom relative to the base follow distance. The dive's Zoom multiplies it.</summary>
    public float ZoomSetting
    {
        set => _distance = _dbgDistance ?? CalmDistance / Mathf.Clamp(value, MinZoom, MaxZoom);
    }

    public Camera3D Camera { get; private set; } = null!;
    public float TrackedBodyScale { get; private set; } = 1f;
    /// <summary>The dive pulls the camera in (1 is the usual distance).</summary>
    public float Zoom { get; set; } = 1f;
    /// <summary>The boss battle's draw-in (1 otherwise, BossZoom in it), eased by Tense.</summary>
    public float Close { get; private set; } = 1f;

    /// <summary>Eases the boss battle's draw-in toward its mark: in quickly as it begins, out slowly once it is over.</summary>
    public void Tense(bool boss, float dt)
    {
        float to = boss ? BossZoom : 1f;
        Close = Mathf.MoveToward(Close, to, dt * (to < Close ? ZoomIn : ZoomOut));
    }
    Vector3 _focus;
    ShaderMaterial _post = null!;
    internal ShaderMaterial? PaperWaterInk { get; private set; }
    PaperWaterCanvas? _paperWater;
    PaperWaterResolve? _paperResolve;
    float _paperPlane = InkDeep.Core.Gen.TopDown.LevelMap.SwimBand;
    bool _paperResolved;
    PaperActorCanvas? _paperActors;

    internal void PresentActorSheets() => _paperActors?.UseSheetsThisFrame();

    internal void SetReefPlane(float height)
    {
        _paperPlane = height;
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_plane_y"), height);
    }

    void SetWaterParameter(StringName name, Variant value)
    {
        _post.SetShaderParameter(name, value);
        PaperWaterInk?.SetShaderParameter(name, value);
    }

    internal void PresentPaperWater(PaperWaterCanvas pass)
    {
        if (_paperWater != pass)
        {
            _paperWater = pass;
            _post.SetShaderParameter(SN.Of("paper_water_screen"), pass.GetTexture());
            _post.SetShaderParameter(SN.Of("paper_water_active"), true);
        }
        if (_paperResolve is { } resolve)
        {
            bool ready = resolve.Present(pass.GetTexture(), pass.Size, Camera, _paperPlane, ReefStreamer.ViewBelow, out float marker);
            if (ready) _post.SetShaderParameter(SN.Of("paper_post_marker"), marker);
            SetPaperResolved(ready);
        }
    }

    internal void HidePaperWater(PaperWaterCanvas pass)
    {
        if (_paperWater != pass) return;
        _paperWater = null;
        _paperResolve?.Stop();
        SetPaperResolved(false);
        _post.SetShaderParameter(SN.Of("paper_water_active"), false);
        _post.SetShaderParameter(SN.Of("paper_water_screen"), default(Variant));
    }

    void SetPaperResolved(bool ready)
    {
        if (_paperResolved == ready) return;
        _paperResolved = ready;
        _post.SetShaderParameter(SN.Of("paper_post_native"), ready);
        _post.SetShaderParameter(SN.Of("paper_post_ownership"), ready ? Variant.From(_paperResolve!.Mask) : default);
        if (ready && OS.GetCmdlineUserArgs().Contains("--dbg-perf")) GD.Print("Paper post: native HDR water resolve");
    }
    bool _snapped;
    float _shake, _shakeTime;
    /// <summary>A jolt's share of what it asks for, and the most the view shakes (its sway is the square: 0.09 m).</summary>
    public const float ShakeGain = 0.6f, ShakeMost = 0.3f;

    /// <summary>A jolt (a boss landing, a slam): the view shakes, easing out over about half a second.</summary>
    public void Shake(float amount)
    {
        // (0.281.0) Toned down and capped: hits in a row no longer pile into a long hard shake; a jolt while one still runs
        // only tops it up to the cap.
        if (ShakeEnabled) _shake = Mathf.Max(_shake, Mathf.Min(amount * ShakeGain, ShakeMost));
    }

    /// <summary>
    /// She was shoved (m/s, on the swim plane: her recoil, a hit's knock): the view leans after her that way and eases back,
    /// further the harder the shove (by its LurchPower, so a shot's small kick still shows).
    /// </summary>
    public void Lurch(System.Numerics.Vector2 push)
    {
        float speed = push.Length();
        if (speed < 1e-4f) return;
        var dir = push / speed;
        _lurchSpeed += new Vector3(dir.X, 0f, dir.Y) * (LurchGain * Mathf.Pow(speed, LurchPower));
        // (0.281.0) Shoves in a row do not pile up: the lean's speed is capped at what one strong shove gives.
        if (_lurchSpeed.Length() > LurchMost * LurchSpring) _lurchSpeed = _lurchSpeed.Normalized() * (LurchMost * LurchSpring);
    }

    /// <summary>The lean's spring (1/s, critically damped), its gain and power on the shove, and the most it leans (m).</summary>
    public const float LurchSpring = 7f, LurchGain = 4f, LurchPower = 0.6f, LurchMost = 1.2f;
    Vector3 _lurch, _lurchSpeed;

    void TickLurch(float dt)
    {
        // (Critically damped: out the way she went and back, no wobble.)
        _lurchSpeed -= (_lurch * (LurchSpring * LurchSpring) + _lurchSpeed * (2f * LurchSpring)) * dt;
        _lurch += _lurchSpeed * dt;
        if (_lurch.Length() > LurchMost) _lurch = _lurch.Normalized() * LurchMost;
    }

    /// <summary>The swim level the depth focus is sharp at (the dive slides it down to the level below).</summary>
    public void SetSwimLevel(float y) => SetWaterParameter(InkDeep.Game.Fx.SN.Of("swim_level"), y);

    /// <summary>The absolute position of the world's origin (the god rays follow it).</summary>
    public void SetWorldOrigin(Vector2 origin) => _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("world_origin"), origin);

    /// <summary>Moves the camera with the world, keeping the view exactly as it was (her halo in the water too).</summary>
    public void Shift(Vector3 by)
    {
        _focus += by;
        Camera.GlobalPosition += by;
        _player += by;
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("player_pos"), _player);
    }

    /// <summary>The point her halo in the water is centred on (the last followed point).</summary>
    Vector3 _player;

    /// <summary>The reduced-motion setting: no refraction wobble in the water.</summary>
    /// <summary>Debug: the floor's fog and depth blur on (the game's look) or off (the floor seen clear).</summary>
    public void SetFloorFog(bool on) => _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("floor_fog"), on);
    public void SetDarkArena(bool dark) => SetWaterParameter(SN.Of("dark_arena"), dark);
    public void SetBeamInOpenWater(bool enabled) => SetWaterParameter(SN.Of("beam_in_open_water"), enabled);

    /// <summary>
    /// The showcase reef (docs/VISUAL-SHOWCASE.md): crisp, as the references are — the deeps barely blurred, a thin
    /// veil of water over them; else the painted look's own soft depths.
    /// </summary>
    /// <summary>
    /// The game's look: how much fog lies under her plane (thickening over 5 m down), and what is left outside her light
    /// of the reef's colour and of its brightness.
    /// </summary>
    public const float BelowFog = 0.8f, UnlitSaturation = 0.15f, UnlitDim = 0.05f;
    /// <summary>
    /// Readability (docs/GAME.md §11): how far the unlit reef's values are drawn together, the brightness the reef's
    /// highlights are rolled off from, and how much darker the reef right under her is held (her seat).
    /// </summary>
    public const float UnlitFlatten = 0.35f, HighlightKnee = 0.5f, HerSeat = 0.5f;

    public void SetShowcase(bool on)
    {
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("below_blur"), on ? 1.4f : 5.2f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("above_blur"), on ? 1.6f : 3.4f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("deep_fog"), on ? 0.025f : 0.06f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("reef_water"), on ? 1.2f : 3.0f);
        // The game's look: thick fog under her plane, and the colour hers to bring (topdown_post's below_fog, unlit_*).
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("below_fog"), on ? BelowFog : 0f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("unlit_saturation"), on ? UnlitSaturation : 1f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("unlit_dim"), on ? UnlitDim : 1f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("unlit_flatten"), on ? UnlitFlatten : 0f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("highlight_knee"), on ? HighlightKnee : 0f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("her_seat"), on ? HerSeat : 0f);
    }

    /// <summary>
    /// The crossover's ink look (docs/proposals/CROSSOVER.md §12, topdown_post's ink_look): flat washes of ash and ink
    /// with halftone edges, brush lines, near-black water, her light a sunset, what she shows traced in coral and magenta.
    /// </summary>
    public void SetInk(bool on)
    {
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("ink_look"), on ? 1f : 0f);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("ink_unlit_rock"), UnlitRock);
    }

    /// <summary>What the rock keeps of its wash out of all light (topdown_post's ink_unlit_rock): its walls all but dark.</summary>
    public const float UnlitRock = 0.15f;

    /// <summary>The world dithered where she does not light it (topdown_post's dither): an ordered dither fixed to the world.</summary>
    public void SetDither(bool on, int scope = 2)
    {
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("dither"), on ? 1f : 0f);
        // (0 the rock and what stands on it; 1 the water too; 2 everything, her light included.)
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("dither_scope"), scope);
    }

    /// <summary>
    /// The ink look's biome (topdown_post's ink_tint): the colour its muted reef is washed in, dark (the Sunlit Reef blue,
    /// the Kelp Forest green, the Shipwreck red, the Ruins yellow, the Alien Wreckage cyan, the Drowned Temple orange,
    /// Atlantis violet). Its pattern is the reef's in every biome.
    /// </summary>
    /// <summary>Her shots' light on the reef: how wide it shows (its halo's reach squared × spread) and how strongly.</summary>
    public void SetShotLight(float spread, float gain)
    {
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("shot_spread"), spread);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("shot_gain"), gain);
    }

    public void SetInkBiome(InkDeep.Core.Run.Biome biome)
    {
        var tint = biome switch
        {
            InkDeep.Core.Run.Biome.KelpForest => new Vector3(0.3f, 0.72f, 0.38f),
            InkDeep.Core.Run.Biome.Shipwreck => new Vector3(0.82f, 0.28f, 0.22f),
            InkDeep.Core.Run.Biome.SunkenRuins => new Vector3(0.86f, 0.72f, 0.32f),
            InkDeep.Core.Run.Biome.AlienWreckage => new Vector3(0.22f, 0.78f, 0.86f),
            InkDeep.Core.Run.Biome.DrownedTemple => new Vector3(0.9f, 0.48f, 0.22f),
            InkDeep.Core.Run.Biome.Atlantis => new Vector3(0.6f, 0.42f, 0.92f),
            _ => new Vector3(0.32f, 0.5f, 0.85f),
        };
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("ink_tint"), tint);
    }

    public void SetReducedMotion(bool reduced)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("wobble"), reduced ? 0f : 1f);
        // (The shoreline's share of the pulls' waves: wobble times the post's study_bend_gain.)
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("water_pull_gain"), reduced ? 0f : 1.6f);
    }

    /// <summary>Light bubbles: the halos her bubbles and their pop blooms cast on the swim layer (x, z, radius, strength).</summary>
    /// <summary>The most pearl glows the water takes (clam rooms' and loose pearls').</summary>
    public const int MostPearlGlows = 12;

    /// <summary>The pearls' glows on the water (xz, radius, strength): the clam rooms' and each loose pearl's, at most MostPearlGlows.</summary>
    public void SetClamGlows(IReadOnlyList<Vector4> glows, IReadOnlyList<Color> colors)
    {
        int n = Mathf.Min(glows.Count, MostPearlGlows);
        // Sent flattened, as the bubble lights are; each glow in its pearl's colour.
        var flat = new float[MostPearlGlows * 4];
        var tint = new float[MostPearlGlows * 3];
        for (int i = 0; i < n && i < colors.Count; i++)
        {
            var l = colors[i].SrgbToLinear();
            tint[i * 3] = l.R;
            tint[i * 3 + 1] = l.G;
            tint[i * 3 + 2] = l.B;
        }
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("clam_colors"), tint);
        for (int i = 0; i < n; i++)
        {
            flat[i * 4] = glows[i].X;
            flat[i * 4 + 1] = glows[i].Y;
            flat[i * 4 + 2] = glows[i].Z;
            flat[i * 4 + 3] = glows[i].W;
        }
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("clam_glows"), flat);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("clam_count"), n);
    }

    public void SetBubbleLights(Vector4[] lights, int count)
    {
        // A vec4 array uniform, sent flattened (the form every renderer accepts).
        for (int i = 0; i < count && i < lights.Length; i++)
        {
            _lights[i * 4] = lights[i].X;
            _lights[i * 4 + 1] = lights[i].Y;
            _lights[i * 4 + 2] = lights[i].Z;
            _lights[i * 4 + 3] = lights[i].W;
        }
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("bubble_lights"), _lights);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("bubble_count"), Mathf.Min(count, lights.Length));
    }

    readonly float[] _lights = new float[CombatView.MaxLights * 4];

    /// <summary>The ways down's openings (up to four), where the ground gives way to water (strength 0: none).</summary>
    public void SetHoles(IReadOnlyList<(System.Numerics.Vector2 At, float Radius)> holes, float strength, float shade = 1f)
    {
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("hole_shade"), shade);
        int n = Mathf.Min(holes.Count, _holes.Length);
        for (int i = 0; i < n; i++) _holes[i] = new Vector4(holes[i].At.X, holes[i].At.Y, holes[i].Radius, strength);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("holes"), _holes);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("hole_count"), n);
    }

    readonly Vector4[] _holes = new Vector4[4];

    public void SetDiveCurrents(HoleView holes)
    {
        int count = holes.Visible ? holes.CurrentCount : 0;
        SetWaterParameter(SN.Of("dive_current_count"), count);
        if (count == 0) return;
        SetWaterParameter(SN.Of("dive_currents"), holes.Currents);
    }

    float _whirlTurned;
    bool _whirlShown;

    /// <summary>The water she turns as she whirls (PlaneWhirl.cs): a spiral like the dive funnels', thrown outward.</summary>
    public void SetWhirl(InkDeep.Core.Plane.PlaneWorld world, Vector2 at, float dt)
    {
        float power = world.WhirlPower;
        if (power <= 0f && !_whirlShown) return;
        _whirlShown = power > 0f;
        // (Its arms go round slower than she does: as fast, they would only flicker.)
        _whirlTurned = Mathf.PosMod(_whirlTurned + 14f * power * dt, Mathf.Tau);
        SetWaterParameter(SN.Of("her_whirl"), new Vector4(at.X, at.Y, world.WhirlReach, power));
        SetWaterParameter(SN.Of("her_whirl_turn"), new Vector2(_whirlTurned, world.Player.WhirlTurn));
    }

    /// <summary>The leaks' hot air (AdventureView): where each is and how open.</summary>
    public void SetLeaks(Vector3[] leaks, int count)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("leak_count"), count);
        if (count > 0) SetWaterParameter(SN.Of("leaks"), leaks);
    }

    /// <summary>The elite murklings' pulls (BlightView.Pulls): hot air drawn in to each.</summary>
    static readonly StringName[] PullNames = { "water_pull_0", "water_pull_1", "water_pull_2", "water_pull_3" };

    public void SetPulls(Vector4[] pulls, Vector2[] directions, int count)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("pull_count"), count);
        if (count > 0)
        {
            SetWaterParameter(SN.Of("pulls"), pulls);
            SetWaterParameter(SN.Of("pull_directions"), directions);
        }
        // (0.285.0) The same pulls for the shoreline (reef_plane_line), which bends with the water they draw in.
        for (int i = 0; i < 4; i++)
            RenderingServer.GlobalShaderParameterSet(PullNames[i], i < count ? pulls[i] : Vector4.Zero);
        Vector2 Dir(int i) => i < count ? directions[i] : Vector2.Zero;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("water_pull_dirs_a"), new Vector4(Dir(0).X, Dir(0).Y, Dir(1).X, Dir(1).Y));
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("water_pull_dirs_b"), new Vector4(Dir(2).X, Dir(2).Y, Dir(3).X, Dir(3).Y));
    }

    /// <summary>(0.169.0) The bubble vaults dissolving (VaultView.Heats): a breath of hot air over each.</summary>
    public void SetHeats(Vector4[] heats, int count)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("heat_count"), count);
        if (count > 0) SetWaterParameter(SN.Of("heats"), heats);
    }

    public void SetOralArmHeat(Vector4 heat, Vector2 direction)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("oral_arm_heat"), heat);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("oral_arm_heading"), direction);
    }

    /// <summary>The currents' shimmer (CurrentView): the map of them over her plane, and each one's roll and strength.</summary>
    public void SetCurrents(Texture2D? map, Vector2[] flows, int count, float span = InkDeep.Core.Gen.TopDown.LevelMap.Seeded)
    {
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("current_span"), span);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("current_map"), map);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("current_ids"), map);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("current_flows"), flows);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("current_count"), count);
    }

    /// <summary>The displacement field of nearby movement (WakeField).</summary>
    public void SetWakes(InkDeep.Game.Fx.WakeField wakes, bool reducedMotion)
    {
        bool active = wakes.Active && wakes.Texture is not null;
        float gain = reducedMotion ? 0.32f : 1f;
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("wake_gain"), active ? gain : 0f);
        if (!active) return;
        var map = wakes.Texture!;
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("wake_map"), map);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("wake_origin"), wakes.Origin);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("wake_span"), wakes.Span);
    }

    /// <summary>The swells in the water round her (WaterSwells): where, how old and strong, and the way she was going.</summary>
    public void SetSwells(InkDeep.Game.Fx.WaterSwells swells)
    {
        SetWaterParameter(SN.Of("swell_count"), swells.Count);
        if (swells.Count == 0) return;
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("swells"), swells.Rings);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("swell_dirs"), swells.Dirs);
        SetWaterParameter(SN.Of("swell_shapes"), swells.Shapes);
        SetWaterParameter(SN.Of("swell_bases"), swells.Bases);
    }


    /// <summary>
    /// A blast's mark (topdown_post's blurs): a small round smear of the picture on her plane at this point, this wide,
    /// fading over BlurSeconds. At most four at once (the oldest gives way).
    /// </summary>
    public void AddBlur(System.Numerics.Vector2 at, float radius)
    {
        int i = _blurCount < MaxBlurs ? _blurCount++ : OldestBlur();
        _blurSpots[i] = new Vector4(at.X, at.Y, 0f, radius);
    }

    int OldestBlur()
    {
        int o = 0;
        for (int i = 1; i < _blurCount; i++)
            if (_blurSpots[i].Z > _blurSpots[o].Z) o = i;
        return o;
    }

    void TickBlurs(float dt)
    {
        for (int i = _blurCount - 1; i >= 0; i--)
        {
            _blurSpots[i].Z += dt / BlurSeconds;
            if (_blurSpots[i].Z >= 1f) _blurSpots[i] = _blurSpots[--_blurCount];
        }
        for (int i = 0; i < _blurCount; i++)
            for (int c = 0; c < 4; c++) _blurFlat[i * 4 + c] = _blurSpots[i][c];
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("blurs"), _blurFlat);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("blur_count"), _blurCount);
    }

    const int MaxBlurs = 4;
    const float BlurSeconds = 0.9f;
    readonly Vector4[] _blurSpots = new Vector4[MaxBlurs];
    readonly float[] _blurFlat = new float[MaxBlurs * 4];
    int _blurCount;

    /// <summary>A big-merge kill: the screen's edges lift toward white for 60 ms.</summary>
    public void EdgeFlash() => _edgeFlash = 1f;
    float _edgeFlash;

    /// <summary>Prism Pearl: the picture's colours pulled apart for a moment (chromatic aberration), easing back over AberrationSeconds.</summary>
    public void Aberrate(float strength = 1f) => _aberration = Mathf.Max(_aberration, strength);
    float _aberration;
    const float AberrationSeconds = 0.6f;
    const float EdgeFlashSeconds = 0.06f;

    /// <summary>The camera-shake setting.</summary>
    public bool ShakeEnabled { get; set; } = true;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = Fov, Near = 0.5f, Far = 200f, Current = true };
        // (--dbg-zoom from the start, not only once the debug menu's zoom moves.)
        if (_dbgDistance is { } dbg) _distance = dbg;
        if (Flat)
        {
            Camera.Projection = Camera3D.ProjectionType.Orthogonal;
            Camera.Size = 2f * _distance * Mathf.Tan(Mathf.DegToRad(Fov) * 0.5f);
        }
        AddChild(Camera);
        if (PaperActorCanvas.Requested)
            AddChild(_paperActors = new PaperActorCanvas { Camera = Camera, ProjectTitle = GetParent() is Title.TitleMain });
        if (PaperOpaqueCanvas.Requested && RenderingServer.GetRenderingDevice() is not null && GetParent() is TopDownMain)
            AddChild(new PaperOpaqueCanvas { Camera = Camera, Actors = _paperActors });
        // The depth focus: the swim level sharp, the deeps blurred into fog, high rock blurred into silhouette (Below's look).
        var args = OS.GetCmdlineUserArgs();
        bool paintedPost = !args.Any(arg => arg is "--dbg-lightview" or "--dbg-inkview");
        var postPath = paintedPost ? "res://assets/shaders/topdown_painted_post.gdshader" : "res://assets/shaders/topdown_post.gdshader";
        _post = new ShaderMaterial { Shader = GD.Load<Shader>(postPath), RenderPriority = -100 };
        if (PaperWaterCanvas.Requested && GetParent() is TopDownMain &&
            !args.Any(arg => arg is "--no-focus" or "--dbg-lightview" or "--dbg-inkview"))
        {
            PaperWaterInk = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/paper_water.gdshader") };
            if (PaperWaterResolve.Requested)
            {
                _paperResolve = new PaperWaterResolve();
                var compositor = Camera.Compositor ?? new Compositor();
                var effects = compositor.CompositorEffects;
                effects.Add(_paperResolve);
                compositor.CompositorEffects = effects;
                Camera.Compositor = compositor;
            }
        }
        RenderingServer.GlobalShaderParameterSet(SN.Of("passage_ink"), true);
        _post.SetShaderParameter(SN.Of("painted_study"), true);
        if (System.Array.IndexOf(args, "--dbg-lightview") >= 0) _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("debug_view"), 1);
        // (--dbg-inkview: the felt tip's lines alone, white on black.)
        if (System.Array.IndexOf(args, "--dbg-inkview") >= 0) _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("debug_view"), 7);
        Camera.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f) },
            MaterialOverride = _post,
            ExtraCullMargin = 16384f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Verification: `--no-focus` shows the plain render.
            Visible = !args.Contains("--no-focus"),
        });
    }

    public override void _ExitTree() => _paperResolve?.Release();

    /// <summary>
    /// Follow a point on the swim band; snap jumps straight there (level start, teleports). The camera centres look
    /// metres past it (the level-up frames her at the screen's left); her halo stays on the point itself.
    /// </summary>
    public void Track(Vector3 focus, float dt, bool snap = false, Vector3 look = default, float bodyScale = 1f)
    {
        TrackedBodyScale = bodyScale;
        TickBlurs(dt);
        var aim = focus + look;
        if (snap || !_snapped)
        {
            _focus = aim;
            _snapped = true;
        }
        else
        {
            _focus = _focus.Lerp(aim, 1f - Mathf.Exp(-Follow * dt));
        }
        float tilt = Mathf.DegToRad(Tilted ?? Tilt);
        var basis = Tilted is not null ? Basis.FromEuler(new Vector3(-tilt, Yaw, 0f)) : ViewBasis;
        float away = _distance * Zoom * Close * bodyScale;
        if (Camera.Projection == Camera3D.ProjectionType.Perspective)
            away += (bodyScale - 1f) * basis.Z.Dot(_focus - focus);
        Vector3 offset = basis.Z * away;
        // (Flat: the same ground framed as the perspective camera frames at the followed point; drawing in narrows it.)
        if (Camera.Projection == Camera3D.ProjectionType.Orthogonal) Camera.Size = 2f * away * Mathf.Tan(Mathf.DegToRad(Fov) * 0.5f);
        _shakeTime += dt;
        _shake = Mathf.MoveToward(_shake, 0f, dt * 1.6f);
        Vector3 jolt = _shake > 0f ? new Vector3(Mathf.Sin(_shakeTime * 53f), Mathf.Sin(_shakeTime * 61f + 1f), Mathf.Sin(_shakeTime * 47f + 2f)) * _shake * _shake : Vector3.Zero;
        TickLurch(dt);
        Camera.GlobalTransform = new Transform3D(basis, _focus + offset + jolt + _lurch * bodyScale);
        _player = focus;
        // (How the tilt shows on the screen, for what the water pass lays on the floor and on her plane.)
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("look_slant"), Mathf.Cos(tilt) / Mathf.Sin(tilt));
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("look_squash"), Mathf.Sin(tilt));
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("player_pos"), focus);
        _edgeFlash = Mathf.MoveToward(_edgeFlash, 0f, dt / EdgeFlashSeconds);
        SetWaterParameter(InkDeep.Game.Fx.SN.Of("edge_flash"), _edgeFlash);
        _aberration = Mathf.MoveToward(_aberration, 0f, dt / AberrationSeconds);
        _post.SetShaderParameter(InkDeep.Game.Fx.SN.Of("aberration"), _aberration * _aberration);
    }
}
