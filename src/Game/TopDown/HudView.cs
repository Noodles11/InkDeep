using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using InkDeep.Game.Controls;
using InkDeep.Game.Fx;
using InkDeep.Game.Title;

namespace InkDeep.Game.TopDown;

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
/// Her active pearl hangs from the lumens bar (ActivePearlView). Her health is not here: it is on her bell (BellView).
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
    /// <summary>
    /// Her light bombs (0.247.0): how many she has, the counter's pulse as one lands, and those bought on their way to it
    /// (where each set off, its arc's bow, its age: the shells' rise, pause and flight).
    /// </summary>
    int _bombs;
    float _bombPulse;
    readonly List<(Vector2 From, float Side, float Age)> _bombFlights = new();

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
    /// <summary>Her lumens (PlaneLumens.cs), her max, and the flash when she gains light.</summary>
    float _lumens = LumenTuning.Start, _lumenPulse;
    /// <summary>(0.315.0) What she had before she was hurt, shown red past her lumens till LossHold has gone by since
    /// her last hit, then drained away (LossDrain, per s); hits close together add to one red part. (0.318.0) What she
    /// banks shows the same way in gold, held the whole time she banks.</summary>
    float _lossFrom, _lossHold;
    bool _lossGold;
    const float LossHold = 0.8f, LossDrain = 9f;

    /// <summary>She was hurt: what she loses shows red on the lumens bar a moment (called before this frame's Track).</summary>
    /// <summary>(0.317.0) She tried to bank no more than her own half lumen: the bar swells a little and eases back.</summary>
    public void Refuse() => _refuse = 0f;
    float _refuse = 1f;
    const float RefuseTime = 0.35f, RefuseSwell = 0.06f;

    public void Hurt()
    {
        _lossFrom = Mathf.Max(_lossFrom, _lumens);
        _lossHold = LossHold;
        _lossGold = false;
    }
    /// <summary>The level's leaks: sealed or not, in order.</summary>
    float _time;
    /// <summary>The shell counter's size (pixels across).</summary>
    const float GaugeShell = 22f;
    ColorRect _lumenGauge = null!;
    ShaderMaterial _lumenMaterial = null!;
    readonly ActivePearlView _activePearl = new();
    /// <summary>The close look at her active pearl, eased (0 on the bar → 1 in full: TopDownMain.StepPearlLook).</summary>
    public float PearlLook { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildLumenGauge();
        AddChild(_activePearl);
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
    }

    MeshInstance3D ShellMesh()
    {
        var m = new MeshInstance3D { Mesh = InkDeep.Game.Fx.NautilusShell.Mesh, MaterialOverride = InkDeep.Game.Fx.NautilusShell.Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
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
        float rest = Margin + Top + (_bossShown > 0.01f ? 50f : 6f), hidden = rest - 22f;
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
        float right = Minimap is { } map ? map.Position.X - 12f : Size.X - 28f;
        var at = new Vector2(right - ts.X, Size.Y - 24f + (1f - a) * 6f);
        Outlined(font, at, _banner, fs, VisualStudy.Paper with { A = a * 0.72f }, a);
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
    /// <summary>The ink overlay's flood (0..1, TopDownMain.StepMenu): the level's name fades in with it (0.282.0).</summary>
    public float Overlay { get; set; }

    /// <summary>She has arrived on a level: its name (the big line) and where it is (the small one) show for a moment
    /// (in the Lantern look, bottom left, they stay: KeepTitle).</summary>
    public void ShowTitle(string title, string subtitle, bool shown = false)
    {
        _title = title;
        _subtitle = subtitle;
        // (Shown: already in place, handed over from the dive's caption, so it stays without fading in.)
        _titleAge = shown ? TitleIn : 0f;
    }

    /// <summary>The title kept up to date where she is (her habitat's name, her depth), without fading it in again.</summary>
    public void KeepTitle(string title, string subtitle)
    {
        _title = title;
        _subtitle = subtitle;
    }

    /// <summary>(0.433.0) A line under her biome's name as she first comes into it: what it asks of her (null: nothing).</summary>
    public void Tell(string? line)
    {
        _told = line ?? "";
        _toldAge = 0f;
    }

    const float ToldStay = 8f, ToldOut = 1.2f;
    string _told = "";
    float _toldAge = 99f;

    void DrawTold(Font font)
    {
        float a = Mathf.Min(_toldAge / TitleIn, 1f) * Mathf.Clamp(1f - (_toldAge - ToldStay) / ToldOut, 0f, 1f);
        if (a > 0.01f && _told.Length != 0) Outlined(font, new Vector2(30f, Size.Y - 10f), _told, 17, VisualStudy.Paper with { A = 0.92f * a }, a);
    }

    /// <summary>The title card, top centre: the name large, where it is small above it, both outlined; no box.</summary>
    void DrawTitle(Font font)
    {
        float a = Mathf.Max(_titleShown, Overlay * Overlay * (3f - 2f * Overlay));
        if (a <= 0.01f) return;
        DrawPassageTitle(font, a);
    }

    void DrawPassageTitle(Font font, float alpha) => DrawPassageTitle(this, font, Size, _title, _subtitle, alpha);

    /// <summary>
    /// The level's title, bottom left (the Lantern Passage look): where it is small over its name. Drawn here as she
    /// arrives, and in the same place by the dive's loading caption (DiveCaption) before it.
    /// </summary>
    public static void DrawPassageTitle(CanvasItem on, Font font, Vector2 size, string title, string where, float alpha)
    {
        string prefix = title + " · ";
        string subtitle = where.StartsWith(prefix, StringComparison.Ordinal) ? where[prefix.Length..] : where;
        var p = new Vector2(29f, size.Y - 35f + (1f - alpha) * 8f);
        Outlined(on, TitleStyle.Mono, p + new Vector2(1f, -40f), subtitle.ToUpperInvariant(), 13, VisualStudy.Rule with { A = alpha }, alpha);
        Outlined(on, font, p, title, 34, VisualStudy.Paper with { A = alpha }, alpha);
    }

    /// <summary>The HUD's one text style: light text with a soft dark outline, readable on bright sand and in the deeps.</summary>
    void Outlined(Font font, Vector2 at, string text, int size, Color color, float alpha = 1f) => Outlined(this, font, at, text, size, color, alpha);

    public static void Outlined(CanvasItem on, Font font, Vector2 at, string text, int size, Color color, float alpha = 1f,
        HorizontalAlignment align = HorizontalAlignment.Left, float width = -1f)
    {
        on.DrawStringOutline(font, at, text, align, width, size, Mathf.Max(4, size / 4), new Color(0f, 0f, 0f, 0.7f * alpha));
        on.DrawString(font, at, text, align, width, size, color);
    }

    /// <summary>The HUD's scale: it is laid out on a 1080-line screen and scaled with the window, so it keeps its share of it.</summary>
    public static float ScaleFor(Vector2 screen) => Mathf.Clamp(Mathf.Pow(screen.Y / 1080f, 0.6f), 0.7f, 2f);

    float _bossHp, _bossTrail, _bossShown, _bossFlash, _bossHold;
    string _bossName = "";
    int _bossCrust;
    bool _bossFight;
    string _prompt = "";
    float _promptShown;

    public void Track(PlaneWorld world, ItemCatalog? catalog, float dt)
    {
        // Queen Clam's bar: shown while the fight runs, fading out once she is freed.
        var boss = world.Boss;
        if (boss is not null) _bossName = boss.Spec.Name.ToUpperInvariant();
        _bossFight = boss is { Stage: BossStage.Fight, HollowMoon: null };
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
        _bombs = world.Run.LightBombs;
        _bombPulse = Mathf.MoveToward(_bombPulse, 0f, dt * 2.5f);
        for (int i = _bombFlights.Count - 1; i >= 0; i--)
        {
            var f = _bombFlights[i];
            _bombFlights[i] = f with { Age = f.Age + dt };
            if (f.Age + dt < RiseTime + HangTime + FlightTime) continue;
            _bombFlights.RemoveAt(i);
            _bombPulse = 1f;
        }
        _time += dt;
        _adventure = world.Options.Adventure;
        _lumenGauge.Visible = _adventure;
        Danger = world.Danger;
        if (_adventure)
        {
            // A gain in lumens pulses the bar.
            float lumens = world.Lumens;
            if (lumens > _lumens + 0.004f) _lumenPulse = 1f;
            if (world.Banking)
            {
                if (_lossFrom <= _lumens) _lossGold = true;
                _lossFrom = Mathf.Max(_lossFrom, _lumens);
                _lossHold = LossHold;
            }
            _lumens = lumens;
            _lumenPulse = Mathf.MoveToward(_lumenPulse, 0f, dt * 2.5f);
            _lossHold -= dt;
            if (_lossHold <= 0f) _lossFrom = Mathf.Lerp(_lossFrom, _lumens, 1f - Mathf.Exp(-LossDrain * dt));
            if (_lossFrom - _lumens < 0.002f) _lossFrom = _lumens;
            _refuse = Mathf.Min(1f, _refuse + dt / RefuseTime);
            // Up quickly, back easing out: a sine over an eased-out time.
            float e = 1f - (1f - _refuse) * (1f - _refuse);
            _lumenGauge.PivotOffset = _lumenGauge.Size * 0.5f;
            _lumenGauge.Scale = Vector2.One * (1f + RefuseSwell * Mathf.Sin(Mathf.Pi * e));
            float cost = world.ActiveCost;
            // (Looked at closely, it slides clear of the bar: a gap a little wider than the bar's own from the screen's top.)
            _activePearl.Step(world.Run.Active, world.ActiveAffordable, PearlLook, _lumenGauge.OffsetTop, _lumenGauge.OffsetBottom + 1.2f * LumenBarTop, dt);
            SyncLumenGauge(cost, world.Run.Carry);
        }
        else _activePearl.Visible = false;
        _titleAge += dt;
        _toldAge += dt;
        // (In the Lantern look the level's title shows bottom left for a while after she arrives, then fades, 0.282.0; it
        // comes back under the ink overlay, DrawTitle.)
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
        // The finite reef supplies shaft eligibility through OpenBelow. On older levels use the marked shaft itself.
        bool over = !world.Defeated && !Diving && !world.Map.FinalArena
            && (world.Map.FiniteReef ? world.OpenBelow : world.OverShaft);
        if (over)
        {
            int hole = world.HoleUnder;
            // (With what she would leave behind: 0.256.0.)
            int left = world.TrappedLumens;
            if (world.CanDive) _prompt = $"{InputSetup.Hint(InputSetup.Dive)}  Dive" + (world.PlannedLumens == 0 ? "" : left == 0 ? " · all lumens freed"
                : $" · {left} {(left == 1 ? "lumen" : "lumens")} still trapped");
            else if (!world.HoleOpen(hole)) _prompt = world.IsCrack(hole) ? "The Crack is sealed" : "Seal the leak over it to open the way";
            else _prompt = "Not while fighting";
        }
        if (!world.Defeated && !Diving)
        {
            foreach (var site in world.BiomeLandmarks)
            {
                if (!site.Found || site.Opened || (site.Position - world.Player.Position).LengthSquared() >= 36f
                    || !world.LineOfSight(site.Position, world.Player.Position)) continue;
                over = true;
                _prompt = site.Kind switch
                {
                    BiomeLandmarkKind.SporeNursery => site.Active ? "Swim clear of the spores" :
                        site.Warning ? "Spores stirring · dim your lamp" : "Bright blue light wakes spores",
                    BiomeLandmarkKind.DrownedOrrery => "Reflected light charges the orrery faster",
                    _ => site.Band switch
                    {
                        LightHue.Red => "Hold red light on the receiver",
                        LightHue.Green => "Hold green light on the receiver",
                        _ => "Hold blue light on the receiver",
                    },
                };
                break;
            }
        }
        // (In a light spring with energy to lay: its button, first.)
        if (GrowPrompt is { } grow && !Diving)
        {
            over = true;
            _prompt = grow;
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
        // (0.382.0) Top right, under the clock, the last mark ending at the screen's margin (was under the minimap).
        var start = new Vector2(Size.X - Margin - 8f - (Danger - 1) * 13f, Margin + 50f);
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
    /// <summary>In a light spring with energy to lay: the button that opens its drawer (null elsewhere).</summary>
    public string? GrowPrompt { get; set; }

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
        // (0.383.0) Always shown, 0 before her first shell (was hidden till then).
        _counterShell.Visible = true;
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

    /// <summary>Her light bombs' counter: (0.382.0) in the adventure a row under her shells' (top left), else right of it.</summary>
    /// (0.383.0: 1.5 px right, so its icon and its number line up with the shell's, drawn in 3D, above it.)
    Vector2 BombIcon => _adventure ? ShellIcon + new Vector2(1.5f, RowStep) : ShellIcon + new Vector2(76f, 0f);
    const float RowStep = 28f;

    /// <summary>Light bombs bought at that point of the screen (HUD units): each flies to the counter as a shell does, one after another.</summary>
    public void CollectBombs(Vector2 from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _bombFlights.Add((from, _side * (0.7f + 0.3f * GD.Randf()), -0.09f * i));
            _side = -_side;
        }
    }

    /// <summary>A light bomb as the HUD draws it: a violet glow round a pale violet heart, a small gold-white X on it.</summary>
    void DrawBombIcon(Vector2 c, float r, float alpha = 1f)
    {
        var violet = new Color(0.66f, 0.36f, 1f);
        DrawCircle(c, r * 1.7f, violet with { A = 0.22f * alpha });
        DrawCircle(c, r, violet with { A = alpha });
        DrawCircle(c, r * 0.62f, new Color(0.86f, 0.72f, 1f, alpha));
        float s = r * 0.42f;
        var x = new Color(1f, 0.94f, 0.72f, alpha);
        DrawLine(c + new Vector2(-s, -s), c + new Vector2(s, s), x, Mathf.Max(1.5f, r * 0.2f), true);
        DrawLine(c + new Vector2(-s, s), c + new Vector2(s, -s), x, Mathf.Max(1.5f, r * 0.2f), true);
    }

    /// <summary>Her light bombs: the counter (swelling as one lands; those in flight not counted yet), and those flying to it.</summary>
    void DrawBombs(Font font, float iconRadius, int fontSize)
    {
        float k2 = _bombPulse * _bombPulse;
        var at = BombIcon;
        if (k2 > 0.01f) DrawCircle(at, iconRadius * 1.6f * (1f + 0.35f * k2), new Color(0.8f, 0.6f, 1f, 0.35f * k2));
        DrawBombIcon(at, iconRadius * (1f + 0.3f * k2));
        int shown = Mathf.Max(_bombs - _bombFlights.Count, 0);
        var bombColour = new Color(1f, 0.9f, 0.8f).Lerp(new Color(1f, 1f, 0.75f), k2);
        Outlined(font, at + new Vector2(iconRadius + (_adventure ? 6.5f : 6f), fontSize * 0.36f + 2f * k2), shown.ToString(), (int)(fontSize * (1f + 0.3f * k2)), bombColour);
        foreach (var f in _bombFlights)
        {
            if (f.Age < 0f) continue;
            float r = Mathf.Clamp(f.Age / RiseTime, 0f, 1f);
            r = 1f - (1f - r) * (1f - r);
            float e = FlightEase(Mathf.Clamp((f.Age - RiseTime - HangTime) / FlightTime, 0f, 1f));
            var from = f.From + Vector2.Up * Rise * r;
            DrawBombIcon(FlightAt(from, f.Side, e, at), iconRadius * Mathf.Lerp(Swell, 1f, e));
        }
    }

    /// <summary>The minimap's box (the HUD's own coordinates), when there is one: (0.382.0) bottom right, the banner keeps left of it.</summary>
    public Rect2? Minimap { get; set; }

    /// <summary>The middle of the counter's shell icon: (0.382.0) in the adventure top left (was under the minimap), else bottom left.</summary>
    Vector2 ShellIcon => _adventure ? new Vector2(Margin + 12f, Margin + 14f) : new(Margin + 12f, Size.Y - Margin - 22f);

    // ───────────────────────── her lumens (the crossover) ─────────────────────────

    const float LumenBarHeight = 8f, LumenBarRim = 2f, LumenBarInset = 0.15f;
    const float LumenBarTop = Margin + 4f;
    /// <summary>The lumens bar: top centre, 70% of the screen across, slim (0.193.0); its fill centred on the screen's middle.</summary>
    Rect2 LumenBar => new(Size.X * LumenBarInset, LumenBarTop, Size.X * (1f - 2f * LumenBarInset), LumenBarHeight);
    /// <summary>How far down what sits at the top (the title, the boss's bar, a banner) goes to clear the bar and the pearl hanging from it.</summary>
    float Top => _adventure ? LumenBarHeight + 48f : 0f;

    void BuildLumenGauge()
    {
        _lumenMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/lumen_gauge.gdshader") };
        _lumenGauge = new ColorRect
        {
            MouseFilter = MouseFilterEnum.Ignore, Material = _lumenMaterial, Visible = false,
            AnchorLeft = LumenBarInset, AnchorRight = 1f - LumenBarInset,
            OffsetLeft = -LumenBarRim, OffsetRight = LumenBarRim,
            OffsetTop = LumenBarTop - LumenBarRim, OffsetBottom = LumenBarTop + LumenBarHeight + LumenBarRim,
        };
        _lumenGauge.Resized += () => _lumenMaterial.SetShaderParameter(SN.Of("gauge_size"), _lumenGauge.Size);
        AddChild(_lumenGauge);
        _lumenMaterial.SetShaderParameter(SN.Of("gauge_size"), _lumenGauge.Size);
    }

    void SyncLumenGauge(float activeCost, float carry)
    {
        // (0.263.0) The bar is full at her lumen carry (she gathers no more past it), its fill her lumens: white (0.317.0).
        float range = Mathf.Max(carry, 0.01f);
        float fill = Mathf.Clamp(_lumens / range, 0f, 1f);
        float cost = Mathf.Clamp(activeCost / range, 0f, 1f);
        // The active pearl's cost hatched in the middle, where the centred fill is (0.193.0).
        var span = new Vector2(0.5f - cost * 0.5f, 0.5f + cost * 0.5f);
        _lumenMaterial.SetShaderParameter(SN.Of("fill"), fill);
        _lumenMaterial.SetShaderParameter(SN.Of("loss_fill"), Mathf.Clamp(_lossFrom / range, fill, 1f));
        _lumenMaterial.SetShaderParameter(SN.Of("loss_gold"), _lossGold);
        _lumenMaterial.SetShaderParameter(SN.Of("gain_pulse"), 0.45f * _lumenPulse * _lumenPulse);
        _lumenMaterial.SetShaderParameter(SN.Of("cost_span"), span);
        _lumenMaterial.SetShaderParameter(SN.Of("hatch_colour"), _activePearl.Hatch);
        _lumenMaterial.SetShaderParameter(SN.Of("cost_ready"), _activePearl.Colour);
    }

    /// <summary>The shell counter (no lumen count under the gauge since 0.204.0: the bar alone shows her lumens).</summary>
    void DrawLumens(Font font)
    {
        // Her shells (ShellIcon; the shell itself is drawn in 3D over this), (0.383.0) always, 0 before her first.
        {
            float k2 = _pulse * _pulse;
            var at = ShellIcon;
            if (k2 > 0.01f) DrawCircle(at, 14f * (1f + 0.35f * k2), new Color(1f, 0.8f, 0.55f, 0.4f * k2));
            if (_ring > 0.01f) DrawArc(at, 12f * (1.3f + 2.2f * (1f - _ring)), 0f, Mathf.Tau, 40, new Color(1f, 0.92f, 0.7f, 0.8f * _ring * _ring), 2.5f * _ring + 0.5f, true);
            string shells = Mathf.Max(_shells - InFlight, 0).ToString();
            int sfs = (int)(19f * (1f + 0.3f * k2));
            var shellColour = new Color(1f, 0.9f, 0.8f).Lerp(new Color(1f, 1f, 0.75f), k2);
            Outlined(font, at + new Vector2(16f, 7f + 2f * k2), shells, sfs, shellColour);
        }
    }

    /// <summary>Where a flight is at progress e (0 → 1): a quadratic arc from its start to the counter (the shells' unless given), bowed to one side.</summary>
    Vector2 FlightAt(Vector2 from, float side, float e, Vector2? counter = null)
    {
        var to = counter ?? ShellIcon;
        var d = to - from;
        var bow = new Vector2(-d.Y, d.X) * 0.22f * side;
        var mid = (from + to) * 0.5f + bow;
        float u = 1f - e;
        return u * u * from + 2f * u * e * mid + e * e * to;
    }

    /// <summary>A flight's progress along its arc: it leaps off, then speeds in to the counter.</summary>
    static float FlightEase(float t) => t * t * (3f - 2f * t) * 0.6f + t * t * 0.4f;

    /// <summary>
    /// Diving in, the HUD comes in from beyond the screen's edges once she lands (0 off → 1 in place, TopDownMain.Boot),
    /// each part along the line from the screen's middle through it.
    /// </summary>
    public float Arrive
    {
        get => _arrive;
        set
        {
            _arrive = value;
            if (_lumenGauge is not null)
            {
                float lift = Arriving(LumenBar.GetCenter(), Size, value).Y;
                _lumenGauge.OffsetTop = LumenBarTop - LumenBarRim + lift;
                _lumenGauge.OffsetBottom = LumenBarTop + LumenBarHeight + LumenBarRim + lift;
            }
            QueueRedraw();
        }
    }
    float _arrive = 1f;

    /// <summary>How far a part at <paramref name="at"/> stands off its place as the HUD arrives: out from the screen's middle, past the edge.</summary>
    public static Vector2 Arriving(Vector2 at, Vector2 size, float arrive)
    {
        if (arrive >= 1f) return Vector2.Zero;
        var from = at - size * 0.5f;
        var way = from.LengthSquared() > 1f ? from.Normalized() : Vector2.Up;
        float left = 1f - Mathf.Clamp(arrive, 0f, 1f);
        return way * left * left * left * size.Length() * 0.6f;
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        // The message banner first: it slides in from the top edge.
        DrawBanner(font);
        // The bottom-left corner the pearls and shells stack up from.
        var at = new Vector2(Margin, Size.Y - Margin - 4f);

        DrawTitle(font);
        DrawTold(font);
        // (What sits at the top comes in from above as the HUD arrives.)
        DrawSetTransform(Arriving(LumenBar.GetCenter(), Size, _arrive));
        // The run's clock, with its setting on: small and faint, top left.
        // (0.382.0) In the adventure top right, the danger's marks under it.
        if (ShowClock) Outlined(font, _adventure ? new Vector2(Size.X - Margin - 48f, Margin + 18f) : new Vector2(Margin, Margin + 16f), Clock(Elapsed), 16, new Color(1f, 1f, 1f, 0.7f));
        // (No line under the lumen bar for her light's tier since 0.281.0: the bar stands alone.)

        // The boss's health, top centre.
        if (_bossShown > 0.01f)
        {
            const bool passage = true;
            float bw = passage ? 264f : 380f, bh = passage ? 4f : 12f;
            int labelSize = passage ? 13 : 16;
            var b = new Vector2((Size.X - bw) * 0.5f, Margin + 26f + Top);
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
            DrawLumens(font);
            DrawBombs(font, 8f, 19);
            DrawDanger(font);
            DrawSetTransform(Vector2.Zero);
        }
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
            DrawBombs(font, 11f, 26);
        }

        // The contextual action prompt, low in the middle.
        if (_promptShown > 0.01f)
        {
            float a = _promptShown;
            const int fs = 18;
            var ws = font.GetStringSize(_prompt, HorizontalAlignment.Left, -1, fs);
            float w = Mathf.Min(ws.X + 28f, Size.X - 30f);
            var p = new Vector2((Size.X - w) * 0.5f, Size.Y * 0.7f);
            DrawRect(new Rect2(p, new Vector2(w, 34f)), new Color(0.02f, 0.05f, 0.08f, 0.8f * a));
            DrawString(font, new Vector2(p.X + 14f, p.Y + 24f), _prompt, HorizontalAlignment.Left, w - 26f, fs, new Color(0.85f, 0.85f, 0.9f, 0.75f * a));
        }
    }
}
