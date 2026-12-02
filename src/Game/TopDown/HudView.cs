using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The plane HUD, bottom left: her shells (the pearls she carries circle her bell: PearlOrbitView), counted beside a
/// shell of their own — the same silver nautilus that lies in the reef (NautilusShell), still, its coil to the eye. Each shell she
/// picks up flies itself from where she took it to the counter — the very shell, turned as it lay: it first floats up a
/// little and swells, hangs there a moment, then flies on a slight arc, shrinking and righting itself as it goes, leaving
/// nothing behind it — and counts in there with a pulse, so a pickup is never missed. The shells are drawn in 3D over the HUD's own drawing (a transparent view of their own). (The pearl she is
/// absorbing shows on its own card, PearlBanner.) Over the shaft, a prompt: the dive's key (or button) to dive, or why
/// she cannot yet.
/// The top of the screen stays clear at rest: a level's title shows there for a moment as she arrives (ShowTitle), the
/// boss's bar while its fight runs, and messages (<see cref="Say"/>) as a banner that slides down from the top edge,
/// floats there (under the title or the boss's bar when one shows) for a while, then eases away up; a queued one
/// follows. The run's clock shows only with its setting on (ShowClock), small and faint at the top left.
/// Everything is laid out on a 1080-line screen and scaled with the window (TopDownMain's HUD root).
/// Her health and her active pearl's charge are not here: they are on her bell (BellView, DESIGN-TOPDOWN §2.5).
/// <para>
/// The adventure (docs/ADVENTURE.md §6) puts her on it, top left: Clementine seen from above — her bell a disc of glass
/// with her four gonads and her glowing rim (hud_bell.gdshader), the active pearl's colours and pattern filling it when
/// she holds one — and her four oral arms hanging under it, one stat each, left to right by urgency: health, inner
/// light, the active pearl's charge, experience. Each arm is as long as its stat is full, over a faint track of its
/// whole length, with a small sign at its foot; a hit frays the lost piece off health's arm. Her shells beside the
/// bell (once she has any; the counter moves there). Top centre, a dot per leak: dark while it pours, gold once sealed.
/// </para>
/// </summary>
public partial class HudView : Control
{
    const float Margin = 18f;

    PlaneRun? _run;
    int _shells;
    /// <summary>1 when a shell has just reached the counter, easing back to 0: the counter brightens and swells.</summary>
    float _pulse;
    /// <summary>1 as a shell lands, easing to 0: a ring of light spreading from the counter.</summary>
    float _ring;
    /// <summary>
    /// Shells on their way to the counter: where each set off (on screen), which way its arc bows, and how long since it
    /// was taken (s: its rise, its pause, its flight). The counter shows them only once they land.
    /// </summary>
    readonly List<Flight> _flights = new();

    sealed class Flight
    {
        public Vector2 From;
        public float Side, Age;
        /// <summary>Its size on the screen as it set off (pixels across), and how it was turned (seen from the camera).</summary>
        public float Size;
        /// <summary>What it is worth: it counts in when it lands.</summary>
        public int Worth = 1;
        public Quaternion Lie;
        public MeshInstance3D Mesh = null!;
    }

    /// <summary>The shells' own view over the HUD: transparent, its camera orthographic at one unit a pixel.</summary>
    SubViewport _shellView = null!;
    Camera3D _shellCamera = null!;
    MeshInstance3D _counterShell = null!;
    /// <summary>The counter's shell: its size (pixels across), and how it is turned (its coil to the eye, tipped a little).</summary>
    const float CounterSize = 40f;
    static readonly Quaternion CounterLie = new Basis(Vector3.Right, Mathf.Pi * 0.5f - 0.35f).GetRotationQuaternion();
    /// <summary>
    /// A taken shell's rise (s), how far up it floats (px) and how much it swells; how long it then hangs there (s); its
    /// flight to the counter (s): brief, so it does not get in the way, quick enough to read as a flick.
    /// </summary>
    const float RiseTime = 0.22f, Rise = 26f, Swell = 1.3f, HangTime = 0.14f, FlightTime = 0.55f;
    int _side = 1;

    // ───────────────────────── the adventure's gonad gauge ─────────────────────────

    bool _adventure;
    float _health = 1f, _healthShown = 1f, _xpShare, _charge = 1f, _hurt;
    /// <summary>Her light in pips (PlaneRun.Pips): her half pips, the most she holds, and a flash as one is lost.</summary>
    bool _pips;
    int _halves = 12, _maxHalves = 12;
    float _pipLost;
    bool _xpFull, _shellsSeen;
    int _xpLevel = 1;
    ItemDef? _active;
    /// <summary>The level's leaks: sealed or not, in order.</summary>
    float _time;
    /// <summary>Her bell on the HUD (hud_bell.gdshader): its middle and radius; her arms' roots under it, their spacing,
    /// length and width (root → tip); the shell counter's size beside the bell.</summary>
    static readonly Vector2 BellAt = new(Margin + 64f, Margin + 50f);
    const float BellRadius = 42f, ArmTop = 30f, ArmGap = 17f, ArmLength = 150f, ArmRoot = 10f, ArmTip = 6.5f, GaugeShell = 22f;
    ColorRect _bell = null!;
    ShaderMaterial _bellLook = null!;
    float _lastCharge = 1f, _used;
    /// <summary>
    /// The open reef's second and third slots (docs/archive/RPG-PROPOSAL.md §5.2): small pearls right of her bell, their charge
    /// round each, their key under; an empty slot a faint ring.
    /// </summary>

    /// <summary>Health's arm frayed by a hit: the lost piece (as shares of its length) and how long it has been drifting off.</summary>
    readonly List<(float From, float To, float Age)> _frays = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // The shells' own 3D view, over the HUD's drawing: lit by a bright key from above and a cool fill, so the silver
        // shines the same in every depth.
        var holder = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        holder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(holder);
        _shellView = new SubViewport { TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        holder.AddChild(_shellView);
        _shellCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Position = new Vector3(0f, 0f, 200f), Near = 1f, Far = 400f, Size = 720f };
        _shellView.AddChild(_shellCamera);
        _shellView.AddChild(new DirectionalLight3D { Rotation = new Vector3(-0.9f, 0.4f, 0f), LightEnergy = 1.4f });
        _shellView.AddChild(new DirectionalLight3D { Rotation = new Vector3(0.5f, -2.4f, 0f), LightEnergy = 0.45f, LightColor = new Color(0.75f, 0.85f, 1f) });
        _shellView.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.8f, 0.85f, 0.9f),
                AmbientLightEnergy = 0.6f,
            },
        });
        _counterShell = ShellMesh();
        _bellLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/hud_bell.gdshader") };
        _bell = new ColorRect { Material = _bellLook, MouseFilter = MouseFilterEnum.Ignore, Visible = false, Position = BellAt - Vector2.One * BellRadius, Size = Vector2.One * BellRadius * 2f };
        AddChild(_bell);
    }

    MeshInstance3D ShellMesh()
    {
        var m = new MeshInstance3D { Mesh = OctoShoots.Game.Fx.NautilusShell.Mesh, MaterialOverride = OctoShoots.Game.Fx.NautilusShell.Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _shellView.AddChild(m);
        return m;
    }

    /// <summary>A shell in the shells' view: at this point of the screen, this many pixels across, turned so.</summary>
    void PlaceShell(MeshInstance3D m, Vector2 at, float size, Quaternion lie) =>
        m.Transform = new Transform3D(new Basis(lie).Scaled(Vector3.One * size), new Vector3(at.X - Size.X * 0.5f, Size.Y * 0.5f - at.Y, 0f));

    // ───────────────────────── the message banner ─────────────────────────

    /// <summary>The banner's sliding in, its stay (shorter while another waits) and its easing away (seconds).</summary>
    const float BannerIn = 0.35f, BannerStay = 2.6f, BannerStayQueued = 1.2f, BannerOut = 0.45f;
    readonly Queue<string> _banners = new();
    string? _banner;
    float _bannerAge;

    /// <summary>A message for her: a banner under the clock (queued after the one showing; repeats of it are dropped).</summary>
    public void Say(string text)
    {
        if (text.Length == 0 || text == _banner || _banners.Contains(text)) return;
        if (_banners.Count >= 3) _banners.Dequeue();
        _banners.Enqueue(text);
    }

    public override void _Process(double delta)
    {
        if (_banner is null && _banners.Count > 0)
        {
            _banner = _banners.Dequeue();
            _bannerAge = 0f;
        }
        if (_banner is null) return;
        _bannerAge += (float)delta;
        float stay = _banners.Count > 0 ? BannerStayQueued : BannerStay;
        if (_bannerAge >= BannerIn + stay + BannerOut) _banner = null;
        QueueRedraw();
    }

    /// <summary>The banner: a dark band with a warm line under it, its text centred; it slides from behind the header to under the clock and away up.</summary>
    void DrawBanner(Font font)
    {
        if (_banner is null) return;
        const int fs = 18;
        var ts = font.GetStringSize(_banner, HorizontalAlignment.Left, -1, fs);
        var size = new Vector2(ts.X + 56f, 36f);
        // It drops in a short way to its place (never across the title or the boss's bar).
        float rest = Margin + (_bossShown > 0.01f ? 50f : _titleShown > 0.01f ? 76f : 6f), hidden = rest - 22f;
        float stay = _banners.Count > 0 ? BannerStayQueued : BannerStay;
        float y, a;
        if (_bannerAge < BannerIn)
        {
            float t = _bannerAge / BannerIn, e = 1f - Mathf.Pow(1f - t, 3f);
            y = Mathf.Lerp(hidden, rest, e);
            a = Mathf.Clamp(t * 2.5f, 0f, 1f);
        }
        else if (_bannerAge < BannerIn + stay)
        {
            // Floating: a slow bob.
            y = rest + 1.5f * Mathf.Sin((_bannerAge - BannerIn) * 2.4f);
            a = 1f;
        }
        else
        {
            float t = Mathf.Clamp((_bannerAge - BannerIn - stay) / BannerOut, 0f, 1f), e = t * t * t;
            y = Mathf.Lerp(rest, hidden, e);
            a = 1f - t * t;
        }
        if (VisualStudy.Active)
        {
            var at = new Vector2(Size.X - ts.X - 28f, Size.Y - 24f + (1f - a) * 6f);
            Outlined(font, at, _banner, fs, VisualStudy.Paper with { A = a * 0.72f }, a);
            return;
        }
        var p = new Vector2((Size.X - size.X) * 0.5f, y);
        DrawRect(new Rect2(p + new Vector2(0f, 3f), size), new Color(0f, 0f, 0f, 0.25f * a));
        DrawRect(new Rect2(p, size), new Color(0.03f, 0.05f, 0.08f, 0.78f * a));
        DrawRect(new Rect2(p + new Vector2(0f, size.Y - 2f), new Vector2(size.X, 2f)), new Color(1f, 0.85f, 0.55f, 0.85f * a));
        DrawString(font, p + new Vector2((size.X - ts.X) * 0.5f, size.Y * 0.5f + ts.Y * 0.32f), _banner, HorizontalAlignment.Left, -1, fs, new Color(1f, 0.95f, 0.86f, a));
    }

    /// <summary>The run's elapsed play time (it stands still while paused).</summary>
    public float Elapsed;
    /// <summary>The clock's setting: shown small at the top left (else only in the pause menu and on the Tab map).</summary>
    public bool ShowClock;

    /// <summary>The run's clock as text (m:ss, or h:mm:ss past an hour).</summary>
    public static string Clock(float seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    // ───────────────────────── the level's title ─────────────────────────

    /// <summary>The title card: its fading in, its stay and its fading out (seconds).</summary>
    const float TitleIn = 0.4f, TitleStay = 2.6f, TitleOut = 0.7f;
    string _title = "", _subtitle = "";
    float _titleAge = 99f, _titleShown;

    /// <summary>She has arrived on a level: its name (the big line) and where it is (the small one) show for a moment.</summary>
    public void ShowTitle(string title, string subtitle)
    {
        _title = title;
        _subtitle = subtitle;
        _titleAge = 0f;
    }

    /// <summary>The title card, top centre: the name large, where it is small above it, both outlined; no box.</summary>
    void DrawTitle(Font font)
    {
        if (_titleShown <= 0.01f) return;
        float a = _titleShown;
        if (VisualStudy.Active)
        {
            DrawPassageTitle(font, a);
            return;
        }
        float drift = (1f - a) * -6f;
        var ss = font.GetStringSize(_subtitle, HorizontalAlignment.Left, -1, 17);
        Outlined(font, new Vector2((Size.X - ss.X) * 0.5f, Margin + 20f + drift), _subtitle, 17, new Color(1f, 0.9f, 0.75f, 0.85f * a), a);
        var ts = font.GetStringSize(_title, HorizontalAlignment.Left, -1, 34);
        Outlined(font, new Vector2((Size.X - ts.X) * 0.5f, Margin + 58f + drift), _title, 34, new Color(1f, 0.96f, 0.9f, a), a);
    }

    void DrawPassageTitle(Font font, float alpha)
    {
        string prefix = _title + " · ";
        string subtitle = _subtitle.StartsWith(prefix, StringComparison.Ordinal) ? _subtitle[prefix.Length..] : _subtitle;
        var p = new Vector2(29f, Size.Y - 35f + (1f - alpha) * 8f);
        Outlined(TitleStyle.Mono, p + new Vector2(1f, -40f), subtitle.ToUpperInvariant(), 13, VisualStudy.Rule with { A = alpha }, alpha);
        Outlined(font, p, _title, 34, VisualStudy.Paper with { A = alpha }, alpha);
    }

    /// <summary>The HUD's one text style: light text with a soft dark outline, readable on bright sand and in the deeps.</summary>
    void Outlined(Font font, Vector2 at, string text, int size, Color color, float alpha = 1f)
    {
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, Mathf.Max(4, size / 4), new Color(0f, 0f, 0f, 0.7f * alpha));
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }

    float _bossHp, _bossTrail, _bossShown, _bossFlash, _bossHold;
    string _bossName = "";
    int _bossCrust;
    bool _bossFight;
    string _prompt = "";
    string _promptThreat = "", _promptCaution = "";
    public (string Destination, string Threat, string Caution)? Forecast { get; set; }
    bool _promptReady;
    float _promptShown;

    public void Track(PlaneWorld world, ItemCatalog? catalog, float dt)
    {
        // Queen Clam's bar: shown while the fight runs, fading out once she is freed.
        var boss = world.Boss;
        if (boss is not null) _bossName = boss.Spec.Name.ToUpperInvariant();
        _bossFight = boss is { Stage: BossStage.Fight };
        _bossShown = Mathf.MoveToward(_bossShown, _bossFight ? 1f : 0f, dt * 2f);
        if (boss is not null)
        {
            float hp = boss.Hp / Mathf.Max(boss.MaxHp, 1f);
            // A hit flashes the bar; what it took stays pale for a moment (chip damage adds up where it can be seen),
            // then drains away.
            if (hp < _bossHp - 1e-5f)
            {
                _bossFlash = 1f;
                _bossHold = 0.7f;
            }
            _bossHp = hp;
            _bossHold -= dt;
            _bossTrail = _bossTrail < _bossHp ? _bossHp : _bossHold > 0f ? _bossTrail : Mathf.MoveToward(_bossTrail, _bossHp, dt * 0.25f);
            _bossFlash = Mathf.MoveToward(_bossFlash, 0f, dt * 5f);
            _bossCrust = boss.Crust;
        }
        _run = world.Run;
        _shells = world.Run.Shells;
        // (Her light's energy, the specks she has gathered: PlaneSpecks.cs.)
        _lampMode = world.Options.SwitchableLight ? world.Lamp : null;
        if (world.Options.Specks || _lampMode.HasValue)
        {
            if (world.Run.Energy > _energy + 1e-3f) _energyPulse = 1f;
            _energy = world.Run.Energy;
        }
        _energyShown = world.Options.Specks || _lampMode.HasValue;
        _energyPulse = Mathf.Max(0f, _energyPulse - dt * 2.5f);
        _time += dt;
        _adventure = world.Options.Adventure;
        // (The crossover's plain bars, in place of her bell's arms.)
        _plain = OctoShoots.Core.Run.Crossover.On;
        Danger = world.Danger;
        if (_adventure)
        {
            float max = Mathf.Max(world.Run.MaxHp, 1f);
            _maxShare = Mathf.MoveToward(_maxShare, AdventureTuning.ArmLength(max) / AdventureTuning.ArmBase, dt);
            float health = Mathf.Clamp(world.Player.Hp / max, 0f, 1f);
            if (health < _health - 1e-4f)
            {
                _hurt = 1f;
                // The lost piece frays off her arm.
                _frays.Add((health, _healthShown, 0f));
                _healthShown = health;
            }
            _health = health;
            _healthShown = Mathf.MoveToward(_healthShown, _health, dt * 0.8f);
            // Her light in pips (docs/proposals/CROSSOVER.md §6): beads of light down her first arm.
            _pips = world.Run.Pips;
            int halves = OctoShoots.Core.Plane.LightPips.Halves(world.Player.Hp);
            if (halves < _halves) _pipLost = 1f;
            _halves = halves;
            _maxHalves = OctoShoots.Core.Plane.LightPips.MaxHalves(world.Run.MaxHp);
            _pipLost = Mathf.MoveToward(_pipLost, 0f, dt * 2f);
            _hurt = Mathf.MoveToward(_hurt, 0f, dt * 2.5f);
            _xpFull = world.Run.Points > 0 && !OctoShoots.Core.Run.Crossover.On;
            _xpShare = _xpFull ? 1f : Mathf.Clamp(world.Run.Xp / (float)Mathf.Max(world.Run.XpNeeded, 1), 0f, 1f);
            _xpLevel = world.Run.XpLevel;
            _active = world.Run.Active?.Active is not null ? world.Run.Active : null;
            _charge = _active is null ? 0f : world.Run.ActiveCharge;
            if (_active is not null && _lastCharge >= 1f && _charge < 1f) _used = 1f;
            _lastCharge = _active is null ? 1f : _charge;
            _used = Mathf.MoveToward(_used, 0f, dt * 2.5f);
            for (int i = _frays.Count - 1; i >= 0; i--)
            {
                var f = _frays[i];
                f.Age += dt;
                if (f.Age > FrayTime) _frays.RemoveAt(i);
                else _frays[i] = f;
            }
            SyncBell();
            if (_shells > 0) _shellsSeen = true;
        }
        _titleAge += dt;
        _titleShown = _titleAge < TitleIn ? _titleAge / TitleIn : _titleAge < TitleIn + TitleStay ? 1f : Mathf.Max(0f, 1f - (_titleAge - TitleIn - TitleStay) / TitleOut);
        _pulse = Mathf.MoveToward(_pulse, 0f, dt * 2.5f);
        _ring = Mathf.MoveToward(_ring, 0f, dt * 3f);
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            var f = _flights[i];
            f.Age += dt;
            if (f.Age >= RiseTime + HangTime + FlightTime)
            {
                // Landed: it counts in, with a pulse.
                f.Mesh.QueueFree();
                _flights.RemoveAt(i);
                _pulse = 1f;
                _ring = 1f;
            }
        }
        SyncShells(dt);
        // Over a hole: how to dive, or why not yet (a template level's holes are open at any time: docs/proposals/CROSSOVER.md §3).
        bool anywhere = world.Map.DiveAnywhere;
        // (On an open level, anywhere the reef below is open to a dive: OpenBelow.)
        bool over = (world.OverShaft || anywhere && world.OpenBelow) && !world.Defeated && !Diving;
        _promptThreat = _promptCaution = "";
        if (anywhere && Forecast is { } forecast && !world.Defeated && !Diving)
        {
            over = true;
            _promptReady = world.CanDive;
            _prompt = _promptReady ? $"Dive · {forecast.Destination}" : $"Rock below · {forecast.Destination}";
            _promptThreat = forecast.Threat;
            _promptCaution = forecast.Caution;
        }
        else if (over && anywhere)
        {
            _promptReady = true;
            _prompt = world.Map.SilentApproach ? "dive · Depth 11" : "dive";
        }
        else if (over)
        {
            _promptReady = world.CanDive;
            // (Where the hole leads: its rim's kind, said.)
            int hole = world.HoleUnder;
            string below = ReefKinds.Branching(world.Map, hole) ? $" · the {Biomes.Name(Biomes.Of(world.Map.Holes[hole].To))} below"
                : hole >= 0 && hole < world.Map.Holes.Count && world.Map.Holes[hole].To != default ? $" · {ReefKinds.Below(world.Map.Holes[hole].Kind)}" : "";
            _prompt = world.CanDive ? $"dive{below}" : !world.HoleOpen(hole) ? (world.IsCrack(hole) ? "The Crack is sealed" : "Seal the leak over it to open the way") : "Not while fighting";
        }
        _promptShown = Mathf.MoveToward(_promptShown, over ? 1f : 0f, dt * 4f);
        QueueRedraw();
    }

    /// <summary>What the shells still in flight are worth (not counted yet).</summary>
    int InFlight
    {
        get
        {
            int n = 0;
            foreach (var f in _flights) n += f.Worth;
            return n;
        }
    }

    /// <summary>The level's danger step (PlaneWorld.Danger: 0 none, up to DangerTuning.Steps − 1): that many exclamation marks.</summary>
    public int Danger { get; set; }

    /// <summary>
    /// The danger, right of her gauge's bell: an exclamation mark for each step past the first, in a warning red, each
    /// trembling on its own, the more of them the harder.
    /// </summary>
    void DrawDanger(Font font)
    {
        if (Danger <= 0) return;
        const int fs = 26;
        var start = _plain ? ShellIcon + new Vector2(70f, 9f) : BellAt + new Vector2(BellRadius + 16f, 40f);
        float shake = 0.7f + 0.9f * Danger;
        var col = new Color(1f, 0.38f, 0.26f);
        for (int i = 0; i < Danger; i++)
        {
            var jitter = new Vector2(Mathf.Sin(_time * 53f + i * 2.1f) + 0.5f * Mathf.Sin(_time * 87f + i * 5.3f),
                Mathf.Sin(_time * 61f + i * 3.7f) + 0.5f * Mathf.Sin(_time * 79f + i * 1.3f)) * shake * 0.67f;
            Outlined(font, start + new Vector2(i * 13f, 0f) + jitter, "!", fs, col);
        }
    }

    /// <summary>She is diving: no prompt.</summary>
    public bool Diving { get; set; }

    /// <summary>
    /// A shell was just collected at that point of the screen, this many pixels across, turned so (as the camera sees it;
    /// null: any way): it flies itself to the counter.
    /// </summary>
    public void CollectShell(Vector2 from, float size, Quaternion? lie, int worth = 1)
    {
        // Alternate the arcs' bow, so a handful taken at once fans out instead of stacking up.
        var start = lie ?? new Basis(new Vector3(GD.Randf(), GD.Randf(), GD.Randf()).Normalized() + Vector3.Up * 0.01f, GD.Randf() * Mathf.Tau).GetRotationQuaternion();
        _flights.Add(new Flight { From = from, Side = _side * (0.7f + 0.3f * GD.Randf()), Size = Mathf.Max(size, 8f), Lie = start, Mesh = ShellMesh(), Worth = Mathf.Max(worth, 1) });
        _side = -_side;
    }

    /// <summary>
    /// The shells' view this frame: the counter's shell, still (swelling with each that lands); each taken shell
    /// rising and swelling where it was, then on its arc, from its size where it lay to the counter's, righting itself from how it lay to the counter's turn
    /// with a tumble on the way.
    /// </summary>
    void SyncShells(float dt)
    {
        if (_shellView is null) return;
        _shellCamera.Size = Mathf.Max(Size.Y, 1f);
        float k2 = _pulse * _pulse;
        float counter = _adventure ? GaugeShell : CounterSize;
        // The adventure's counter shows only once she has a shell (or one is on its way).
        _counterShell.Visible = !_adventure || _shellsSeen || _flights.Count > 0;
        PlaceShell(_counterShell, ShellIcon, counter * (1f + 0.3f * k2), CounterLie);
        foreach (var f in _flights)
        {
            // Up first, easing out, swelling as it goes; then still a moment (a slow turn); then off on its arc.
            float r = Mathf.Clamp(f.Age / RiseTime, 0f, 1f);
            r = 1f - (1f - r) * (1f - r);
            float e = FlightEase(Mathf.Clamp((f.Age - RiseTime - HangTime) / FlightTime, 0f, 1f));
            var from = f.From + Vector2.Up * Rise * r;
            float lifted = f.Size * Mathf.Lerp(1f, Swell, r);
            float size = Mathf.Lerp(lifted, (_adventure ? GaugeShell : CounterSize) * 0.85f, e);
            float drift = Mathf.Min(f.Age, RiseTime + HangTime) * 0.8f * f.Side;
            var tumble = new Quaternion(new Vector3(0.3f, 1f, 0.2f).Normalized(), Mathf.Tau * e * f.Side + drift);
            var lie = f.Lie.Slerp(CounterLie, e * e * (3f - 2f * e)) * tumble;
            PlaceShell(f.Mesh, FlightAt(from, f.Side, e), size, lie.Normalized());
        }
    }

    /// <summary>The middle of the counter's shell icon (in the adventure, beside her bell).</summary>
    float _energy, _energyPulse;
    LampMode? _lampMode;
    bool _energyShown;

    /// <summary>
    /// Her light's energy, its lumens (the specks gathered, PlaneSpecks.cs): the last bead of her health's row (the plain
    /// HUD's; else under her shells), a mote of light, and its count beside it at the shells' size.
    /// </summary>
    void DrawEnergy(Font font)
    {
        if (_lampMode is { } mode)
        {
            string status = $"{mode.ToString().ToUpperInvariant()}  ·  {_energy:0.#} LUMENS";
            var ink = VisualStudy.Paper.Lerp(new Color(1f, 0.89f, 0.65f), _energyPulse);
            Outlined(TitleStyle.Mono, new Vector2(Margin + 6f, HudBell.Y + 54f), status, 14, ink);
            return;
        }
        var c = _plain ? HpDot(Mathf.Max(1, (_maxHalves + 1) / 2)) + new Vector2(6f, 0f) : ShellIcon + new Vector2(0f, 40f);
        float k = _energyPulse * _energyPulse;
        float tw = 0.75f + 0.25f * Mathf.Sin(_time * 3.1f);
        DrawCircle(c, 13f * (1f + 0.4f * k), new Color(1f, 0.85f, 0.5f, (0.18f + 0.3f * k) * tw));
        DrawCircle(c, 5.5f * (1f + 0.3f * k), new Color(1f, 0.96f, 0.85f, 0.95f));
        Outlined(font, c + new Vector2(16f, 7f), $"{_energy:0.#}", (int)(19f * (1f + 0.3f * k)), new Color(1f, 0.93f, 0.78f));
    }

    Vector2 ShellIcon => _adventure ? _plain ? HpDot(0) + new Vector2(GaugeShell * 0.5f - 9f, 30f) : BellAt + new Vector2(BellRadius + 26f, -4f)
        : new(Margin + 12f, Size.Y - Margin - 22f);

    // ───────────────────────── the plain bars (the crossover) ─────────────────────────

    /// <summary>The crossover's HUD: plain bars, top left, in place of her bell and its arms.</summary>
    bool _plain;
    /// <summary>The HUD bell (its middle, its radius), her health's beads (their spacing), the pearl (pixels across).</summary>
    static readonly float HudBellRadius = VisualStudy.Active ? 20f : 40f;
    static readonly float DotStep = VisualStudy.Active ? 14f : 24f;
    static readonly float PearlSize = VisualStudy.Active ? 14f : 24f;
    static readonly Vector2 HudBell = new(Margin + HudBellRadius + 6f, Margin + HudBellRadius + 6f);
    /// <summary>Health bead k, to the right of the bell, along its upper half.</summary>
    static Vector2 HpDot(int k) => HudBell + new Vector2(HudBellRadius + (VisualStudy.Active ? 13f : 22f) + k * DotStep, VisualStudy.Active ? -3f : -12f);
    /// <summary>The active pearl beside its bar, in the shells' 3D view (none: hidden).</summary>
    MeshInstance3D? _pearl;
    ItemDef? _pearlShown;

    /// <summary>The middle of the active pearl, at the bell's lower left.</summary>
    static Vector2 PearlIcon => HudBell + new Vector2(-0.72f, 0.72f) * HudBellRadius;

    /// <summary>The active pearl beside its bar: its own look, turning slowly, swelling a beat as it is used.</summary>
    void SyncPearl()
    {
        if (_shellView is null) return;
        if (_pearl is null)
        {
            _pearl = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 32, Rings = 16 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            _shellView.AddChild(_pearl);
        }
        _pearl.Visible = _adventure && _plain && _active is not null;
        if (!_pearl.Visible) return;
        if (_pearlShown != _active)
        {
            _pearlShown = _active;
            _pearl.MaterialOverride = OctoShoots.Game.Fx.PearlMaterials.Get(_active!);
        }
        var spin = new Quaternion(Vector3.Up, _time * 0.6f) * new Quaternion(Vector3.Right, 0.35f);
        PlaceShell(_pearl, PearlIcon, PearlSize * (1f + 0.25f * _used), spin.Normalized());
    }

    /// <summary>
    /// The crossover's HUD, top left: her bell seen from above (a scalloped rim, the four horseshoe gonads of a moon
    /// jelly in its middle), filling from the bottom with her active pearl's charge in the pearl's colour; charged, its
    /// gonads light up and breathe, and it flashes as the pearl is used. The pearl itself sits at the bell's lower left
    /// (in 3D: SyncPearl). Her health is a row of beads of her warm light to the right of the bell (a half bead a lit
    /// half; the empty ones dark glass; a flash as one is lost, the last breathes), her shells under the row.
    /// </summary>
    void DrawBars(Font font)
    {
        int pips = Mathf.Max(1, (_maxHalves + 1) / 2);
        float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 5f);
        var c = HudBell;
        float r = HudBellRadius;
        bool ready = _active is not null && _charge >= 1f;
        var pearl = _active is not null ? OctoShoots.Game.Fx.PearlMaterials.GlowColor(_active) : new Color(0.6f, 0.62f, 0.66f);
        var rim = BellRim(c, r);
        var outline = new Vector2[rim.Length + 1];
        rim.CopyTo(outline, 0);
        outline[^1] = rim[0];
        // Its glass, the charge filling it from the bottom up, and the rim over them.
        DrawColoredPolygon(rim, new Color(0.04f, 0.05f, 0.09f, 0.7f));
        float fill = _active is null ? 0f : Mathf.Clamp(_charge, 0f, 1f);
        if (fill > 0.001f)
        {
            var cut = Below(rim, c.Y + r - 2f * r * fill);
            if (cut.Length >= 3) DrawColoredPolygon(cut, (ready ? pearl.Lerp(Colors.White, 0.25f * pulse) : pearl * 0.75f) with { A = ready ? 0.85f : 0.6f });
        }
        if (ready) DrawCircle(c, r * (1.1f + 0.06f * pulse), pearl with { A = 0.12f + 0.08f * pulse });
        DrawPolyline(outline, new Color(0f, 0f, 0f, 0.5f), 5f, true);
        DrawPolyline(outline, VisualStudy.Active ? VisualStudy.Rule with { A = 0.60f } : new Color(0.93f, 0.95f, 1f, 0.9f), VisualStudy.Active ? 1.15f : 2.2f, true);
        // Its gonads: four horseshoes round the middle, dim until the pearl is charged, then lit and breathing.
        var dim = new Color(0.72f, 0.6f, 0.82f, 0.55f);
        var lit = new Color(1f, 0.9f, 0.66f).Lerp(pearl, 0.3f);
        for (int k = 0; k < 4; k++)
        {
            float a = Mathf.Pi * 0.25f + k * Mathf.Pi * 0.5f;
            var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.36f;
            // A horseshoe opening inward, toward the bell's middle (a moon jelly's gonads).
            float from = a + Mathf.Pi * 1.35f, to = a + Mathf.Pi * 2.65f;
            if (ready) DrawArc(at, r * 0.2f, from, to, 20, lit with { A = 0.3f + 0.2f * pulse }, VisualStudy.Active ? 4.5f : 9f, true);
            DrawArc(at, r * 0.2f, from, to, 20, ready ? lit : dim, VisualStudy.Active ? 2f : 4f, true);
        }
        if (_used > 0.01f) DrawColoredPolygon(rim, new Color(1f, 1f, 1f, 0.5f * _used));
        SyncPearl();

        // Her health: a bead of her light for each pip.
        var light = new Color(1f, 0.88f, 0.62f);
        float breath = _halves <= 2 ? 0.5f + 0.5f * Mathf.Sin(_time * 5f) : 0f;
        for (int k = 0; k < pips; k++)
        {
            var at = HpDot(k);
            float dr = VisualStudy.Active ? 5f : 9f;
            int left = _halves - 2 * k;
            DrawCircle(at, dr + 2f, new Color(0f, 0f, 0f, 0.55f));
            DrawCircle(at, dr, new Color(0.08f, 0.09f, 0.13f, 0.9f));
            DrawArc(at, dr, 0f, Mathf.Tau, 24, new Color(0.6f, 0.62f, 0.7f, 0.5f), 1.2f, true);
            if (left <= 0) continue;
            var col = light.Lerp(Colors.White, 0.35f * breath);
            if (left >= 2) DrawCircle(at, dr - 1.5f, col);
            else DrawColoredPolygon(HalfDisc(at, dr - 1.5f), col);
            if (!VisualStudy.Active) DrawCircle(at + new Vector2(-2.5f, -3f), 2.4f, new Color(1f, 1f, 0.95f, 0.8f));
            DrawCircle(at, dr + 3f, light with { A = 0.1f + 0.2f * breath });
        }
        if (_pipLost > 0.01f) DrawCircle(HpDot(Mathf.Clamp(_halves / 2, 0, pips - 1)), 14f * (1f + _pipLost), new Color(1f, 0.95f, 0.85f, 0.4f * _pipLost));

        // Her shells under the beads (the shell itself is drawn in 3D over this).
        if (_shellsSeen || _flights.Count > 0)
        {
            float k2 = _pulse * _pulse;
            var at = ShellIcon;
            if (k2 > 0.01f) DrawCircle(at, 14f * (1f + 0.35f * k2), new Color(1f, 0.8f, 0.55f, 0.4f * k2));
            if (_ring > 0.01f) DrawArc(at, 12f * (1.3f + 2.2f * (1f - _ring)), 0f, Mathf.Tau, 40, new Color(1f, 0.92f, 0.7f, 0.8f * _ring * _ring), 2.5f * _ring + 0.5f, true);
            string count = Mathf.Max(_shells - InFlight, 0).ToString();
            int fs = (int)(19f * (1f + 0.3f * k2));
            Outlined(font, at + new Vector2(16f, 7f + 2f * k2), count, fs, new Color(1f, 0.9f, 0.8f).Lerp(new Color(1f, 1f, 0.75f), k2));
        }
    }

    /// <summary>A bell seen from above: its rim, scalloped into sixteen lobes.</summary>
    static Vector2[] BellRim(Vector2 c, float r)
    {
        const int n = 96;
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            float lobe = Mathf.Abs(Mathf.Sin(a * 8f));
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (0.94f + 0.06f * lobe);
        }
        return pts;
    }

    /// <summary>The part of a polygon below a line (y at least cut), clipped to it.</summary>
    static Vector2[] Below(Vector2[] poly, float cut)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Length];
            bool pin = p.Y >= cut, qin = q.Y >= cut;
            if (pin) o.Add(p);
            if (pin != qin) o.Add(p.Lerp(q, (cut - p.Y) / (q.Y - p.Y)));
        }
        return o.ToArray();
    }

    /// <summary>The left half of a disc (a half bead).</summary>
    static Vector2[] HalfDisc(Vector2 c, float r)
    {
        var pts = new Vector2[17];
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Pi * 0.5f + i * Mathf.Pi / 16f;
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        return pts;
    }

    /// <summary>Where a flight is at progress e (0 → 1): a quadratic arc from its start to the counter, bowed to one side.</summary>
    Vector2 FlightAt(Vector2 from, float side, float e)
    {
        var to = ShellIcon;
        var d = to - from;
        var bow = new Vector2(-d.Y, d.X) * 0.22f * side;
        var mid = (from + to) * 0.5f + bow;
        float u = 1f - e;
        return u * u * from + 2f * u * e * mid + e * e * to;
    }

    /// <summary>A flight's progress along its arc: it leaps off, then speeds in to the counter.</summary>
    static float FlightEase(float t) => t * t * (3f - 2f * t) * 0.6f + t * t * 0.4f;

    /// <summary>Her bell on the HUD: the active pearl's colours and pattern filling it (none: clear glass).</summary>
    void SyncBell()
    {
        _bell.Visible = _adventure && !_plain;
        var look = _active?.Pearl;
        _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("has_pearl"), look is not null);
        if (look is { Colors.Count: > 0 })
        {
            Color C(int i) => Color.FromHtml(look.Colors[Mathf.Min(i, look.Colors.Count - 1)]);
            _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("c0"), C(0));
            _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("c1"), C(1));
            _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("c2"), C(2));
            _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("icon"), (int)look.Icon);
        }
        _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("ready"), _active is not null && _charge >= 1f ? 1f : 0f);
        _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("flash"), _used);
        _bellLook.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("points"), _xpFull ? 1f : 0f);
    }

    /// <summary>
    /// Her light pips (docs/proposals/CROSSOVER.md §6): beads of her warm light strung down her first arm, a half
    /// pip a lit half bead; the empty ones dark glass. The last pip breathes when it is all she has; the arm flashes as
    /// one is lost.
    /// </summary>
    void DrawPips()
    {
        int pips = Mathf.Max(1, (_maxHalves + 1) / 2);
        const int N = 30;
        for (int k = 0; k < N; k++)
        {
            float f0 = k / (float)N, f1 = (k + 1f) / N;
            DrawLine(ArmAt(0, f0), ArmAt(0, f1), new Color(0f, 0f, 0f, 0.42f), 4f, true);
            DrawLine(ArmAt(0, f0), ArmAt(0, f1), new Color(0.3f, 0.26f, 0.2f, 0.5f), 2f, true);
        }
        var light = new Color(1f, 0.88f, 0.62f);
        bool last = _halves <= 2;
        float breath = last ? 0.5f + 0.5f * Mathf.Sin(_time * 5f) : 0f;
        for (int k = 0; k < pips; k++)
        {
            var c = ArmAt(0, (k + 0.9f) / (pips + 0.4f));
            float r = 7.5f;
            DrawCircle(c, r + 2f, new Color(0f, 0f, 0f, 0.5f));
            DrawCircle(c, r, new Color(0.06f, 0.06f, 0.08f, 0.85f));
            int lit = Mathf.Clamp(_halves - 2 * k, 0, 2);
            var fill = light.Lerp(Colors.White, 0.35f * breath);
            if (lit == 2) DrawCircle(c, r - 1f, fill);
            else if (lit == 1)
            {
                // The half bead: lit on the side toward her bell.
                var half = new Vector2[17];
                for (int j = 0; j <= 16; j++)
                {
                    float a = Mathf.Pi + Mathf.Pi * j / 16f;
                    half[j] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r - 1f);
                }
                DrawColoredPolygon(half, fill);
            }
            if (lit > 0) DrawCircle(c + new Vector2(-2f, -2.5f), 1.6f, new Color(1f, 1f, 1f, 0.75f));
            DrawArc(c, r, 0f, Mathf.Tau, 20, new Color(1f, 0.9f, 0.7f, 0.35f + 0.5f * _pipLost), 1.2f, true);
        }
    }

    /// <summary>How long a frayed piece of health's arm takes to drift off and fade.</summary>
    const float FrayTime = 0.7f;

    /// <summary>
    /// Her arms under her bell: health (warm white-gold, ragged and pulsing when low, a hit fraying the lost piece off),
    /// the active pearl's charge (its own colour, breathing when ready; curled up and dim without one), experience (amber,
    /// growing, pulsing with a point to spend; her level at its foot). Her shells beside the bell.
    /// </summary>
    void DrawGauge(Font font)
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 4f);
        bool low = _healthShown < 0.25f;
        var health = low ? new Color(1f, 0.88f, 0.62f).Lerp(new Color(1f, 0.42f, 0.58f), 0.4f + 0.4f * pulse) : new Color(1f, 0.88f, 0.62f);
        if (_pips) DrawPips();
        else
        {
            Arm(0, _healthShown, health, _hurt, low ? 1f : 0f);
            foreach (var (from, to, age) in _frays) Fray(0, from, to, age / FrayTime, health);
        }
        if (_active is not null)
        {
            var pearl = OctoShoots.Game.Fx.PearlMaterials.GlowColor(_active);
            bool ready = _charge >= 1f;
            Arm(1, _charge, ready ? pearl.Lerp(Colors.White, 0.3f * pulse) : pearl * 0.85f, ready ? 0.25f * pulse : 0f, 0f);
        }
        else Curled(1);
        var xp = _xpFull ? new Color(1f, 0.85f, 0.45f).Lerp(Colors.White, 0.4f * pulse) : new Color(1f, 0.72f, 0.3f);
        Arm(2, _xpShare, xp, _xpFull ? 0.3f * pulse : 0f, 0f);

        // The signs at the arms' feet: a heart, a pearl, her level.
        SignHeart(Foot(0), health);
        SignPearl(Foot(1), _active is not null ? OctoShoots.Game.Fx.PearlMaterials.GlowColor(_active) : new Color(0.6f, 0.62f, 0.66f, 0.6f));
        var lv = _xpLevel.ToString();
        var ls = font.GetStringSize(lv, HorizontalAlignment.Left, -1, 15);
        Outlined(font, Foot(2) + new Vector2(-ls.X * 0.5f, 5f), lv, 15, xp);

        // Her shells beside the bell (the shell itself is drawn in 3D over this).
        if (_shellsSeen || _flights.Count > 0)
        {
            float k2 = _pulse * _pulse;
            var at = ShellIcon;
            if (k2 > 0.01f) DrawCircle(at, 14f * (1f + 0.35f * k2), new Color(1f, 0.8f, 0.55f, 0.4f * k2));
            if (_ring > 0.01f) DrawArc(at, 12f * (1.3f + 2.2f * (1f - _ring)), 0f, Mathf.Tau, 40, new Color(1f, 0.92f, 0.7f, 0.8f * _ring * _ring), 2.5f * _ring + 0.5f, true);
            string count = Mathf.Max(_shells - InFlight, 0).ToString();
            int fs = (int)(19f * (1f + 0.3f * k2));
            Outlined(font, at + new Vector2(16f, 7f + 2f * k2), count, fs, new Color(1f, 0.9f, 0.8f).Lerp(new Color(1f, 1f, 0.75f), k2));
        }
    }

    /// <summary>Where arm i hangs from (under the bell), and the point of it f (0 root → 1 its full length), swaying a little.</summary>
    static Vector2 ArmRootOf(int i) => BellAt + new Vector2((i - 1f) * ArmGap, ArmTop);

    Vector2 ArmAt(int i, float f) =>
        ArmRootOf(i) + new Vector2(Mathf.Sin(_time * 1.3f + i * 1.9f + f * 3.2f) * 3.2f * f, f * ArmSpan(i));

    Vector2 Foot(int i) => ArmRootOf(i) + new Vector2(0f, ArmSpan(i) + 14f);

    /// <summary>An arm's length on the gauge: the health arm's is her max HP, the way her arms' are in the water.</summary>
    float ArmSpan(int i) => i == 0 ? ArmLength * _maxShare : ArmLength;
    float _maxShare = 1f;

    static float ArmWidth(float f) => Mathf.Lerp(ArmRoot, ArmTip, f);

    /// <summary>
    /// One arm: its faint track the whole length, then its fill as long as the stat, a lighter core line down it, a
    /// rounded tip; a flash over it (a hit, a stat ready), ragged edges when it is low.
    /// </summary>
    void Arm(int i, float share, Color fill, float flash, float ragged)
    {
        const int N = 30;
        for (int k = 0; k < N; k++)
        {
            float f0 = k / (float)N, f1 = (k + 1f) / N;
            DrawLine(ArmAt(i, f0), ArmAt(i, f1), new Color(0f, 0f, 0f, 0.42f), ArmWidth(f0) + 3f, true);
            DrawLine(ArmAt(i, f0), ArmAt(i, f1), new Color(fill.R * 0.3f, fill.G * 0.3f, fill.B * 0.35f, 0.45f), ArmWidth(f0), true);
        }
        share = Mathf.Clamp(share, 0f, 1f);
        if (share > 0.004f)
        {
            int n = Mathf.Max(2, (int)(N * share));
            for (int k = 0; k < n; k++)
            {
                float f0 = share * k / n, f1 = share * (k + 1f) / n;
                float jag = ragged > 0f ? 1f + 0.35f * Mathf.Sin(f0 * 90f + _time * 20f) * ragged : 1f;
                DrawLine(ArmAt(i, f0), ArmAt(i, f1), fill, ArmWidth(f0) * jag, true);
                DrawLine(ArmAt(i, f0), ArmAt(i, f1), fill.Lerp(Colors.White, 0.55f) with { A = fill.A * 0.8f }, 2f, true);
            }
            DrawCircle(ArmAt(i, share), ArmWidth(share) * 0.5f, fill);
        }
        if (flash > 0.01f)
            for (int k = 0; k < N; k++)
            {
                float f0 = k / (float)N, f1 = (k + 1f) / N;
                DrawLine(ArmAt(i, f0), ArmAt(i, f1), new Color(1f, 0.85f, 1f, 0.55f * flash), ArmWidth(f0) + 4f, true);
            }
    }

    /// <summary>A piece of an arm frayed off by a hit: it drifts out sideways, breaking into flecks, and fades.</summary>
    void Fray(int i, float from, float to, float k, Color fill)
    {
        if (to <= from) return;
        float fade = 1f - k;
        var off = new Vector2(10f + 26f * k, 6f * k);
        const int n = 8;
        for (int j = 0; j < n; j++)
        {
            float f0 = Mathf.Lerp(from, to, j / (float)n), f1 = Mathf.Lerp(from, to, (j + 0.7f) / n);
            float scatter = (j % 2 == 0 ? 1f : -0.6f) * 10f * k;
            var a = ArmAt(i, f0) + off + new Vector2(scatter, 0f);
            var b = ArmAt(i, f1) + off + new Vector2(scatter, 0f);
            DrawLine(a, b, fill with { A = 0.85f * fade }, ArmWidth(f0) * (1f - 0.6f * k), true);
        }
    }

    /// <summary>No active pearl: its arm curled up short under the bell, dim.</summary>
    void Curled(int i)
    {
        var root = ArmRootOf(i);
        var col = new Color(0.6f, 0.62f, 0.66f, 0.45f);
        DrawLine(root, root + new Vector2(0f, 12f), col, ArmRoot * 0.8f, true);
        DrawArc(root + new Vector2(5f, 14f), 5f, Mathf.Pi * 0.2f, Mathf.Pi * 1.4f, 12, col, ArmTip * 0.8f, true);
        // Its track, very faint, so the place reads.
        for (int k = 0; k < 20; k++)
            DrawLine(ArmAt(i, k / 20f), ArmAt(i, (k + 1f) / 20f), new Color(0f, 0f, 0f, 0.18f), ArmWidth(k / 20f), true);
    }

    void SignHeart(Vector2 c, Color col)
    {
        DrawCircle(c + new Vector2(-2.6f, -1.5f), 3.2f, new Color(0f, 0f, 0f, 0.5f));
        DrawCircle(c + new Vector2(2.6f, -1.5f), 3.2f, new Color(0f, 0f, 0f, 0.5f));
        DrawCircle(c + new Vector2(-2.6f, -1.5f), 2.5f, col);
        DrawCircle(c + new Vector2(2.6f, -1.5f), 2.5f, col);
        DrawColoredPolygon(new[] { c + new Vector2(-5f, -0.5f), c + new Vector2(5f, -0.5f), c + new Vector2(0f, 5.5f) }, col);
    }

    void SignPearl(Vector2 c, Color col)
    {
        DrawCircle(c, 5.5f, new Color(0f, 0f, 0f, 0.5f));
        DrawCircle(c, 4.5f, col);
        DrawCircle(c + new Vector2(-1.4f, -1.4f), 1.4f, new Color(1f, 1f, 1f, 0.8f));
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        // The message banner first: it slides in from the top edge.
        DrawBanner(font);
        // The bottom-left corner the pearls and shells stack up from.
        var at = new Vector2(Margin, Size.Y - Margin - 4f);

        DrawTitle(font);
        // The run's clock, with its setting on: small and faint, top left.
        if (ShowClock) Outlined(font, _adventure ? new Vector2(Margin, BellAt.Y + ArmTop + ArmLength + 46f) : new Vector2(Margin, Margin + 16f), Clock(Elapsed), 16, new Color(1f, 1f, 1f, 0.7f));

        // The boss's health, top centre.
        if (_bossShown > 0.01f)
        {
            bool passage = VisualStudy.Active;
            float bw = passage ? 264f : 380f, bh = passage ? 4f : 12f;
            int labelSize = passage ? 13 : 16;
            var b = new Vector2((Size.X - bw) * 0.5f, Margin + 26f);
            float a = _bossShown;
            string name = _bossName;
            var ns = font.GetStringSize(name, HorizontalAlignment.Left, -1, labelSize);
            var label = passage ? new Color(0.68f, 0.76f, 0.81f, a) : new Color(1f, 0.93f, 0.85f, a);
            Outlined(font, new Vector2((Size.X - ns.X) * 0.5f, b.Y - 6f), name, labelSize, label, a);
            DrawRect(new Rect2(b - Vector2.One * 3f, new Vector2(bw + 6f, bh + 6f)), new Color(0f, 0f, 0f, 0.55f * a));
            DrawRect(new Rect2(b, new Vector2(bw, bh)), new Color(0.08f, 0.1f, 0.14f, 0.9f * a));
            var trail = passage ? new Color(0.47f, 0.38f, 0.47f, a) : new Color(1f, 0.9f, 0.7f, 0.8f * a);
            var health = passage ? VisualStudy.Ice with { A = 0.72f * a } : new Color(0.35f, 0.8f, 0.78f, a);
            DrawRect(new Rect2(b, new Vector2(bw * Mathf.Clamp(_bossTrail, 0f, 1f), bh)), trail);
            DrawRect(new Rect2(b, new Vector2(bw * Mathf.Clamp(_bossHp, 0f, 1f), bh)), health);
            // Her crust (each layer soaks up a sixth of every hit until the arena is cleansed): an ink film over the bar,
            // and a pip per layer inside its right end.
            if (_bossCrust > 0)
            {
                DrawRect(new Rect2(b, new Vector2(bw * Mathf.Clamp(_bossHp, 0f, 1f), bh)), new Color(0.3f, 0.12f, 0.5f, 0.09f * _bossCrust * a));
                for (int i = 0; i < _bossCrust; i++)
                {
                    var pip = b + new Vector2(bw - 9f - i * 12f, bh * 0.5f);
                    DrawCircle(pip, passage ? 3f : 5f, new Color(0.05f, 0.02f, 0.09f, 0.95f * a));
                    DrawCircle(pip, passage ? 1.7f : 3.2f, new Color(0.55f, 0.3f, 0.85f, a));
                }
            }
            DrawRect(new Rect2(b, new Vector2(bw * Mathf.Clamp(_bossHp, 0f, 1f), bh)), new Color(1f, 1f, 1f, 0.55f * _bossFlash * a));
            DrawRect(new Rect2(b, new Vector2(bw, bh * 0.35f)), new Color(1f, 1f, 1f, 0.12f * a));
            // The phase mark at half.
            DrawRect(new Rect2(b + new Vector2(bw * 0.5f - 1f, -2f), new Vector2(2f, bh + 4f)), new Color(0f, 0f, 0f, 0.7f * a));
        }

        if (_adventure)
        {
            if (_plain) DrawBars(font);
            else DrawGauge(font);
            DrawDanger(font);
        }
        if (_energyShown && !Diving) DrawEnergy(font);
        // Shells, bottom left (her pearls circle her bell instead: PearlOrbitView): brightens and swells with each one
        // collected.
        else
        {
            float k2 = _pulse * _pulse;
            var c = ShellIcon;
            float size = 14f * (1f + 0.35f * k2);
            // (The shell itself is drawn over this, in 3D: SyncShells.)
            if (k2 > 0.01f) DrawCircle(c, size * 1.5f, new Color(1f, 0.8f, 0.55f, 0.4f * k2));
            int fontSize = (int)(26f * (1f + 0.3f * k2));
            var col = new Color(1f, 0.9f, 0.8f).Lerp(new Color(1f, 1f, 0.75f), k2);
            if (_ring > 0.01f) DrawArc(c, size * (1.3f + 2.2f * (1f - _ring)), 0f, Mathf.Tau, 40, new Color(1f, 0.92f, 0.7f, 0.8f * _ring * _ring), 2.5f * _ring + 0.5f, true);
            // Shells still in flight are not counted yet.
            int shown = Mathf.Max(_shells - InFlight, 0);
            Outlined(font, c + new Vector2(26f, 8f + 3f * k2), shown.ToString(), fontSize, col);
        }

        // The dive prompt, low in the middle: a key cap and a word.
        if (_promptShown > 0.01f)
        {
            float a = _promptShown;
            const int fs = 18;
            // The key cap: whatever dive is bound to on the device in use (RB on a controller, SHIFT on the keyboard…).
            string key = OctoShoots.Game.Controls.InputSetup.Hint(OctoShoots.Game.Controls.InputSetup.Dive);
            var ks = font.GetStringSize(key, HorizontalAlignment.Left, -1, 14);
            var ws = font.GetStringSize(_prompt, HorizontalAlignment.Left, -1, fs);
            bool forecast = _promptThreat.Length > 0;
            float w = (_promptReady ? ks.X + 22f : 0f) + ws.X + 28f;
            if (forecast) w = MathF.Max(w, MathF.Max(font.GetStringSize(_promptThreat, fontSize: 14).X, font.GetStringSize(_promptCaution, fontSize: 14).X) + 28f);
            w = Mathf.Min(w, Size.X - 30f);
            float h = forecast ? (_promptCaution.Length > 0 ? 75f : 56f) : 34f;
            var p = new Vector2((Size.X - w) * 0.5f, Size.Y * (forecast ? 0.8f : 0.7f));
            DrawRect(new Rect2(p, new Vector2(w, h)), new Color(0.02f, 0.05f, 0.08f, 0.8f * a));
            float x = p.X + 14f;
            if (_promptReady)
            {
                var cap = new Rect2(new Vector2(x - 4f, p.Y + 7f), new Vector2(ks.X + 8f, 20f));
                DrawRect(cap, new Color(1f, 0.93f, 0.82f, 0.9f * a));
                DrawString(font, new Vector2(x, p.Y + 22f), key, HorizontalAlignment.Left, -1, 14, new Color(0.15f, 0.1f, 0.08f, a));
                x += ks.X + 22f;
            }
            var col = _promptReady ? new Color(1f, 0.93f, 0.8f, a) : new Color(0.85f, 0.85f, 0.9f, 0.75f * a);
            DrawString(font, new Vector2(x, p.Y + 24f), _prompt, HorizontalAlignment.Left, Mathf.Max(0f, p.X + w - x - 12f), fs, col);
            if (forecast)
            {
                DrawString(font, new Vector2(p.X + 14f, p.Y + 44f), _promptThreat, HorizontalAlignment.Left, w - 28f, 14, new Color(0.79f, 0.88f, 0.9f, a));
                if (_promptCaution.Length > 0) DrawString(font, new Vector2(p.X + 14f, p.Y + 63f), _promptCaution, HorizontalAlignment.Left, w - 28f, 14, new Color(1f, 0.76f, 0.48f, a));
            }
        }
    }
}
