using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Murklings as liquid (murkling.gdshader): each one's body a soft drop of ink, like mercury in no gravity.
/// <para>
/// Twelve points round it (the icosahedron's corners) each stand out of round or in, on a spring back to round (its
/// surface tension) lightly damped, so it rings; each is pulled toward its neighbours (so a dent spreads and smooths);
/// and the whole is kept at its volume (what one lobe takes in, the rest push out). Its inertia shapes it: when it
/// speeds up the ink lags, its trailing side bulging and its leading side flattening; when it stops, it sloshes on;
/// moving fast, it draws out along its way. Her hit dents it where the light struck (the deeper, the more of its meter
/// the hit took), and it rebounds past round.
/// </para>
/// <para>
/// Its throw: drawing the slingshot back, its body sloshes back with the strain; at the snap the front is flung out and
/// the body recoils, ringing as the piece leaves it.
/// </para>
/// </summary>
public partial class BlightView
{
    sealed class MurkBody
    {
        public readonly float[] R = new float[Lobes], V = new float[Lobes];
        public readonly ShaderMaterial Material;
        public System.Numerics.Vector2 LastVelocity;
        public bool Seen, WasWinding;
        /// <summary>How much light on its core shows the whole of it (eased).</summary>
        public float Core;
        /// <summary>Whether it showed at all this frame (her light, a charge stone's, the wave): its health bar is drawn only then.</summary>
        public bool Shown;
        /// <summary>Her light's colour on it as drawn (eased), and the colour it was last.</summary>
        public float Colour;
        /// <summary>How hard her light's current presses it now (eased, 0..1).</summary>
        public float Pressed;
        /// <summary>Unseen but near her: till its next ripple on the water (s), and whether its coming has been heard.</summary>
        public float Ripple;
        public bool Heard;
        /// <summary>A second material drawing it over her (a Blightroot's head: murkling_over), kept in step with Material.</summary>
        public ShaderMaterial? Over;
        public MurkBody(ShaderMaterial material) { Material = material; }
        /// <summary>A small black hole: how hard her light is burning it now (eased) and how much the water round it shows (eased).</summary>
        public float Burn, Lens;
        /// <summary>How drawn out along its dash it is shown (eased), and how hard it is shown drawing her in (eased).</summary>
        public float Stretch, Suck;
    }

    // ───────────────────────── a small black hole ─────────────────────────


    /// <summary>How big a freed murkling is as it implodes (m: its core's size, all it has left), and how long it takes.</summary>
    const float ImplodeFrom = 0.3f, ImplodeTime = 0.25f;

    sealed class Implosion
    {
        /// <summary>A lit shell's collapsing ruby body; none for an unlit one (0.281.0: its flat black ball read as a hole).</summary>
        public MeshInstance3D? Node;
        public Vector3 At;
        public float Age, Size;
        public bool Lit, Teleport;
    }

    readonly List<Implosion> _implosions = new();

    public void Shift(Vector3 by)
    {
        foreach (var implosion in _implosions)
        {
            implosion.At += by;
            if (implosion.Node is { } node) node.Position += by;
        }
        foreach (var shell in _murks) shell.Position += by;
        foreach (var core in _rubyCores) core.Position += by;
        foreach (var pole in _indigoCores)
            if (pole is not null) pole.Position += by;
        foreach (var division in _divisionViews)
            if (division is { } view)
            {
                view.Shell.Position += by;
                view.Core.Position += by;
            }
    }

    /// <summary>
    /// The shell collapses into a point and sends a ring through the water (a lit one seen collapsing, an unlit one only
    /// in the water's pull).
    /// </summary>
    void Implode(Vector3 at, float size, bool lit = false, bool teleport = false)
    {
        MeshInstance3D? node = null;
        if (lit)
        {
            node = new MeshInstance3D { Mesh = _sphere, MaterialOverride = RubyMaterial(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = at, Scale = Vector3.One * size };
            node.SetInstanceShaderParameter("hit", 1f);
            AddChild(node);
        }
        _implosions.Add(new Implosion { Node = node, At = at, Size = size, Lit = lit, Teleport = teleport });
        Swells?.AddInward(new Vector2(at.X, at.Z), 1.3f, Mathf.Max(size * 5f, 1.5f) / 2.6f,
            teleport ? TeleporterTuning.VanishSeconds : ImplodeTime, spring: teleport);
    }

    void StepImplosions(float dt)
    {
        for (int k = _implosions.Count - 1; k >= 0; k--)
        {
            var im = _implosions[k];
            im.Age += dt;
            float t = Mathf.Clamp(im.Age / (im.Teleport ? TeleporterTuning.VanishSeconds : ImplodeTime), 0f, 1f);
            if (im.Node is { } node)
            {
                node.SetInstanceShaderParameter("hit", 1f - Mathf.SmoothStep(0f, 0.32f, t));
                node.Scale = Vector3.One * Mathf.Max(im.Size * (1f - t * t * t), 0.001f);
            }
            if (t < 1f) continue;
            var at = im.At;
            if (im.Teleport)
            {
                var c = LightColour.Beam(LightHue.None, false);
                _motes.Emit(at, Vector3.Zero, 0.18f, 0.9f, 0.1f, new Color(c.R * 2f, c.G * 2f, c.B * 2f, 1f), new Color(c.R, c.G, c.B, 0f), drag: 0f);
            }
            Swells?.AddRing(new Vector2(at.X, at.Z), 1.1f, 0.8f, 0.55f, snap: 3f);
            im.Node?.QueueFree();
            _implosions.RemoveAt(k);
        }
    }

    internal const int Lobes = 12;
    /// <summary>Its surface tension (spring), its damping (low: it rings), its neighbours' pull, how hard its inertia shapes it, how far it may stand out.</summary>
    const float Tension = 170f, Damping = 5f, Coupling = 40f, Inertia = 0.03f, LobeMax = 0.45f;
    /// <summary>A hit: how deep it dents (per its share of the meter).</summary>
    const float HitDent = 8f;

    internal static readonly Vector3[] LobeDirs =
    {
        new(-0.5257f, 0.8507f, 0f), new(0.5257f, 0.8507f, 0f), new(-0.5257f, -0.8507f, 0f), new(0.5257f, -0.8507f, 0f),
        new(0f, -0.5257f, 0.8507f), new(0f, 0.5257f, 0.8507f), new(0f, -0.5257f, -0.8507f), new(0f, 0.5257f, -0.8507f),
        new(0.8507f, 0f, -0.5257f), new(0.8507f, 0f, 0.5257f), new(-0.8507f, 0f, -0.5257f), new(-0.8507f, 0f, 0.5257f),
    };

    /// <summary>Each lobe's five neighbours (the icosahedron's edges).</summary>
    internal static readonly int[][] LobeNear = BuildNear();

    static int[][] BuildNear()
    {
        var near = new int[Lobes][];
        for (int i = 0; i < Lobes; i++)
        {
            var list = new List<int>();
            for (int j = 0; j < Lobes; j++)
                if (j != i && LobeDirs[i].Dot(LobeDirs[j]) > 0.4f) list.Add(j);
            near[i] = list.ToArray();
        }
        return near;
    }

    /// <summary>Liquid bodies by what they belong to: a murkling, or a Blightroot's head.</summary>
    readonly Dictionary<object, MurkBody> _bodies = new();

    /// <summary>Whether a murkling showed this frame (her light, a charge stone's, a sealed leak's wave): its health bar is drawn only then.</summary>
    public bool Shown(Murkling m) => !m.Budding && RubyVisible(m);

    // (0.402.0) Woken, it stays seen out of her light too.
    static bool RubyVisible(Murkling m) => m.Present && (m.Illuminated || m.Activated);

    ShaderMaterial? _rubyMurkling;
    ShaderMaterial RubyMaterial() => _rubyMurkling ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://assets/shaders/murkling_ruby.gdshader"),
        RenderPriority = 1,
    };
    enum RubyShell { Liquid, Comma, Tetrahedron, Magnet, Sphere, Backwake }

    static RubyShell ShellFor(Murkling m) => m.Kind == MurkKind.Teleporter ? RubyShell.Sphere
        : m.Kind == MurkKind.Backwake ? RubyShell.Backwake : !m.Sized ? RubyShell.Liquid : m.Grade switch
        {
            MurkGrade.Lesser => RubyShell.Comma,
            MurkGrade.Big => RubyShell.Magnet,
            _ => RubyShell.Tetrahedron,
        };

    Mesh MeshFor(RubyShell shell, bool flat) => (shell, flat) switch
    {
        (RubyShell.Comma, true) => MurklingShell.PaperComma,
        (RubyShell.Comma, false) => MurklingShell.Comma,
        (RubyShell.Tetrahedron, true) => MurklingShell.PaperTriangle,
        (RubyShell.Tetrahedron, false) => MurklingShell.Tetrahedron,
        (RubyShell.Magnet, true) => MurklingShell.PaperMagnet,
        (RubyShell.Magnet, false) => MurklingShell.Magnet,
        (RubyShell.Backwake, true) => MurklingShell.PaperBackwake,
        (RubyShell.Sphere or RubyShell.Liquid, true) => MurklingShell.PaperCircle,
        _ => _sphere,
    };

    /// <summary>
    /// A ruby murkling's look kept between frames: its tear, its bend, its core color,
    /// the way it was last swimming, how long its ripples have run, and how hard it is drawing her in.
    /// </summary>
    sealed class RubyLook
    {
        public float Tear, Pull, Red, Ripple = -1f, Suck, Hit, CoreFill, Wake;
        /// <summary>Struck by her (BlightView.Hit): its shell shown this long whatever the light, and its recoil (1 → 0) from the shot's way.</summary>
        public float Glimpse, Squash;
        public Vector3 SquashDir = Vector3.Forward;
        /// <summary>(0.310.0) Its core as an eye: how far it has turned toward her (m, world), how shut it is in her light
        /// (0 → 1), and its knock from a shot: where the push began (m), its way, its progress (−1 none) and whether it is
        /// on its way back to the middle.</summary>
        public Vector3 Gaze, Kick, KickFrom, KickDir;
        public float Shut, KickT = -1f, Lid, Lean, Smoke;
        public bool KickBack;
        public bool WasTriggered;
        /// <summary>A prime's piece still waiting to surface (Murkling.Surfacing): its ripple goes out as it starts to.</summary>
        public bool Waiting;
        public int LastRipple;
        public float? Heading;
        public Vector3 Swim = Vector3.Back;
        public Quaternion? RamRotation;
        public float? PaperRamHeading;
        public bool PaperRam;
        public float HopTravel;
        public int RamCorner = -1;
    }
    readonly List<MeshInstance3D> _rubyCores = new();
    readonly List<MeshInstance3D?> _indigoCores = new();
    /// <summary>Each slot's tube to her while it clings (murk_tube.gdshader, 0.155.0; made when first wanted).</summary>
    readonly List<MeshInstance3D?> _rubyTubes = new();
    ShaderMaterial? _tubeMat;
    readonly PlaneMesh _tubeQuad = new() { Size = Vector2.One };
    /// <summary>The tube's width (m), how its core wiggles as it drinks, and the length of its hit flash (s).</summary>
    const float TubeWidth = 0.5f, WiggleRate = 11f, Wiggle = 0.09f, HitFlash = 0.3f;
    /// <summary>Each slot's three ripples of its outline (made when first wanted).</summary>
    readonly List<MeshInstance3D[]?> _rubyRipples = new();
    ShaderMaterial? _rippleMat;
    /// <summary>Red outlines thrown out for three beats as the Murkling turns alert (0.242.0; none while her light rouses it).</summary>
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Murkling, RubyLook> _rubyLooks = new();
    /// <summary>This frame's faceted shells to outline (where, its shape, how strongly, red as it turns alert or else gold while aware): drawn by DrawWakeLines.</summary>
    readonly List<(Vector3 At, Basis Shape, float Alpha, bool Alert)> _wakeOutlines = new();
    MeshInstance3D? _wakeLines;
    /// <summary>The outline's width on the screen (px at 900 tall), as the ripples' own line.</summary>

    /// <summary>
    /// The faceted shells' gold outlines (0.229.0): each one's silhouette, the convex hull of its four tips on the screen,
    /// as a narrow band centred on it, so every edge of it shows whichever way the shell is turned.
    /// </summary>
    void DrawWakeLines()
    {
        var cam = GetViewport().GetCamera3D();
        if (_wakeLines is null)
        {
            _wakeLines = new MeshInstance3D
            {
                Mesh = new ImmediateMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16384f,
                MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/murkling_wake_line.gdshader"), RenderPriority = 1 },
            };
            AddChild(_wakeLines);
        }
        var im = (ImmediateMesh)_wakeLines.Mesh;
        im.ClearSurfaces();
        if (cam is null || _wakeOutlines.Count == 0)
        {
            _wakeOutlines.Clear();
            return;
        }
        var viewport = GetViewport().GetVisibleRect().Size;
        float w = MurklingWake.LinePixels * viewport.Y / 900f;
        var projection = cam.GetCameraProjection();
        var toView = cam.GlobalTransform.AffineInverse();
        var tips = new Vector2[4];
        im.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var (at, shape, alpha, alert) in _wakeOutlines)
        {
            float depth = -(toView * at).Z;
            if (depth <= 0.01f) continue;
            for (int k = 0; k < 4; k++) tips[k] = cam.UnprojectPosition(at + shape * (MurklingShell.TetrahedronTips[k] * 0.96f));
            var hull = Hull(tips);
            if (hull.Count < 3) continue;
            var clip = projection * new Vector4(0f, 0f, -depth, 1f);
            float z = clip.Z / clip.W;
            var mid = Vector2.Zero;
            foreach (var p in hull) mid += p;
            mid /= hull.Count;
            im.SurfaceSetColor(new Color(alert ? 1f : 0f, 1f, 1f, Mathf.Clamp(alpha, 0f, 1f)));
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                var d = (b - a).Normalized();
                var n = new Vector2(-d.Y, d.X);
                if (n.Dot((a + b) * 0.5f - mid) < 0f) n = -n;
                Vector3 P(Vector2 s) => new(2f * s.X / viewport.X - 1f, 1f - 2f * s.Y / viewport.Y, z);
                Vector3 a0 = P(a - d * w * 0.5f - n * w * 0.5f), a1 = P(a - d * w * 0.5f + n * w * 0.5f);
                Vector3 b0 = P(b + d * w * 0.5f - n * w * 0.5f), b1 = P(b + d * w * 0.5f + n * w * 0.5f);
                im.SurfaceAddVertex(a0); im.SurfaceAddVertex(b0); im.SurfaceAddVertex(b1);
                im.SurfaceAddVertex(a0); im.SurfaceAddVertex(b1); im.SurfaceAddVertex(a1);
            }
        }
        im.SurfaceEnd();
        _wakeOutlines.Clear();
    }

    /// <summary>(0.358.0) An elite's outlines (its battle cry's ripple held still, violet), each this much farther out (m) than the last.</summary>
    readonly List<MeshInstance3D[]?> _eliteOutlines = new();
    const float EliteOutlineStep = 0.13f;
    static readonly Color EliteViolet = new(0.6f, 0.19f, 1.25f, 1f);

    ShaderMaterial RippleMaterial() =>
        _rippleMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/murkling_ripple.gdshader"), RenderPriority = 1 };

    MeshInstance3D[] EliteOutlines(int slot)
    {
        while (_eliteOutlines.Count <= slot) _eliteOutlines.Add(null);
        if (_eliteOutlines[slot] is { } have) return have;
        var made = new MeshInstance3D[EliteTuning.MaxTiers];
        for (int i = 0; i < made.Length; i++)
        {
            made[i] = new MeshInstance3D { Mesh = _sphere, MaterialOverride = RippleMaterial(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            AddChild(made[i]);
            PaperActorCanvas.Track(made[i]);
        }
        return _eliteOutlines[slot] = made;
    }

    void HideEliteOutlines(int slot)
    {
        if (slot < _eliteOutlines.Count && _eliteOutlines[slot] is { } outlines)
            foreach (var o in outlines) o.Visible = false;
    }

    /// <summary>The convex hull of a few points (monotone chain), in order round it.</summary>
    static List<Vector2> Hull(Vector2[] points)
    {
        var p = points.OrderBy(q => q.X).ThenBy(q => q.Y).ToArray();
        var hull = new List<Vector2>();
        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            foreach (var q in pass == 0 ? p : p.Reverse())
            {
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], q) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(q);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return hull;
    }

    /// <summary>The elite murklings drawing her in this frame (x, z, reach, how hard): the post pass's hot air (CameraRig.SetPulls).</summary>
    public Vector4[] Pulls { get; } = new Vector4[4];
    public Vector2[] PullDirections { get; } = new Vector2[4];
    public int PullCount { get; private set; }

    void DrawPull(Murkling m, float strength, Vector3 direction)
    {
        if (strength <= 0.01f || PullCount >= Pulls.Length) return;
        Pulls[PullCount] = new Vector4(m.Position.X, m.Position.Y, MurkStrikeTuning.PullReach(m.Full), strength * MurkStrikeTuning.PullScale(m.Full));
        PullDirections[PullCount++] = new Vector2(direction.X, direction.Z);
    }

    /// <summary>A threat band's colour (0.259.0): easy green, normal red, hard burgundy-purple.</summary>
    public static Color ThreatColour(MurkThreat threat) => threat switch
    {
        MurkThreat.Easy => new Color(0.32f, 0.92f, 0.42f),
        MurkThreat.Normal => new Color(1f, 0.2f, 0.16f),
        _ => new Color(0.52f, 0.05f, 0.3f),
    };

    void DrawRubyMurkling(Murkling m, MeshInstance3D view, MeshInstance3D core, int slot, Vector3 playerAt, long tick, float dt, bool flatView)
    {
        var look = _rubyLooks.GetOrCreateValue(m);
        bool teleporter = m.Kind == MurkKind.Teleporter;
        var shell = ShellFor(m);
        bool magnet = shell == RubyShell.Magnet;
        bool tetrahedron = shell == RubyShell.Tetrahedron;
        look.Red = m.Awareness == MurklingAwareness.Triggered ? 1f : 0f;
        look.Wake = Mathf.MoveToward(look.Wake, m.Awareness == MurklingAwareness.Aware ? 1f : 0f, dt * 8f);
        var motion = magnet ? m.Magnet : null;
        float curl = motion?.Curl ?? 0f;
        look.Suck = m.Sucking ? Mathf.Clamp(curl, 0f, 1f) : Mathf.MoveToward(look.Suck, 0f, dt * 4f);
        // A prime's piece waits unseen, then surfaces out of a ripple in the water, growing to its size (eased out).
        bool waiting = m.Surfacing && m.Bud > m.BudTotal;
        if (look.Waiting && !waiting && m.Budding)
            Swells?.AddRing(new Vector2(m.Position.X, m.Position.Y), 0.9f, Mathf.Max(0.8f, 2.2f * m.ShellRadius), 0.5f, snap: 2.5f);
        look.Waiting = waiting;
        core.Visible = m.Present && !waiting;
        // (0.259.0) Its threat band, rated as it budded: its core and outline in green, red or burgundy-purple. (0.398.0)
        // Woken it is red whatever its band: a green one hunting her read as friendly.
        var rating = m.Activated ? ThreatColour(MurkThreat.Normal) : m.Rated ? ThreatColour(m.Threat) : new Color(0f, 0f, 0f, 0f);
        view.SetInstanceShaderParameter("rating", rating);
        core.SetInstanceShaderParameter("rating", rating);
        // (0.398.0) Woken, its shell's brow comes down over its core.
        look.Lid = Mathf.MoveToward(look.Lid, m.Activated ? 1f : 0f, dt * 5f);
        core.SetInstanceShaderParameter("lid", look.Lid);
        // (0.402.0) Its brow slants down toward her side on the screen: a glare her way.
        if (GetViewport().GetCamera3D() is { } eyeCam)
        {
            var mine = new Vector3(m.Position.X, playerAt.Y, m.Position.Y);
            float side = eyeCam.UnprojectPosition(playerAt).X - eyeCam.UnprojectPosition(mine).X;
            look.Lean = Mathf.MoveToward(look.Lean, Mathf.Clamp(side / 30f, -1f, 1f), dt * 4f);
        }
        core.SetInstanceShaderParameter("lid_lean", look.Lean);
        float appearance = teleporter ? Mathf.SmoothStep(0f, 1f, m.TeleportAppearance(tick)) : 1f;
        float fade = m.Budding ? Mathf.Clamp(1f - m.Bud / m.BudTotal, 0f, 1f) : appearance;
        float heart = Mathf.Lerp(LightMote.LumenHeart, LightMote.HeartWoken, look.Red);
        var coreAt = new Vector3(m.Position.X, LevelMap.SwimBand + LightMote.Lift, m.Position.Y);
        look.Glimpse = Mathf.Max(0f, look.Glimpse - dt);
        look.Squash = Mathf.Max(0f, look.Squash - dt / SquashTime);
        view.Visible = !waiting && (RubyVisible(m) || m.Present && look.Glimpse > 0f);
        var ripples = slot < _rubyRipples.Count ? _rubyRipples[slot] : null;
        HideEliteOutlines(slot);
        var indigo = slot < _indigoCores.Count ? _indigoCores[slot] : null;
        if (indigo is not null) indigo.Visible = false;
        DrawBackwakeTrail(slot, view.Visible ? m.Backwake : null, flatView);
        float struck = _flashes.TryGetValue(view, out var fl) ? fl.Flash : 0f;
        look.Hit = Mathf.Max(struck, look.Hit - dt / HitFlash);
        float coreRed = look.Red;
        // (0.359.0) Asleep it is a lumen cloud; its core fades in as her light gathers the cloud into it (LumenClouds).
        float coreBright = (1f + 0.6f * look.Hit) * LumenClouds.GatherOf(m);
        float corePulse = m.Activated ? LightMote.Twinkle(_time, m.Seed) : LightMote.Steady;
        if (m.Dividing)
        {
            Tube(m, slot, false, default, playerAt);
            if (ripples is not null) foreach (var r in ripples) r.Visible = false;
            DrawMurklingDivision(m, view, core, slot, look, coreAt, heart, corePulse * coreBright, dt, flatView);
            return;
        }
        HideMurklingDivision(slot);
        if (!view.Visible)
        {
            look.WasTriggered = m.Activated;
            look.Ripple = -1f;
            look.HopTravel = m.HopTravel;
            Tube(m, slot, false, default, playerAt);
            look.Smoke = 0f;
            Smoke(m, slot, 0f, default, 0f, default, default);
            if (ripples is not null) foreach (var r in ripples) r.Visible = false;
            if ((teleporter || tetrahedron) && m.Windup is > 0f and <= BlightTuning.SnapSeconds)
                coreBright *= 1f + Mathf.Sin(Mathf.Pi * m.Windup / BlightTuning.SnapSeconds);
            // (Its shell unseen, its core still looks as it does inside the shell, as every lumen does: 0.238.0.)
            if (core.Visible) LightMote.Set(core, coreAt, coreRed, heart, corePulse * fade * coreBright, LightMote.LumenClip);
            return;
        }

        view.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        float grown = Mathf.Clamp(1f - m.Bud / m.BudTotal, 0f, 1f);
        float scale = m.Budding ? m.ShellRadius * Mathf.Max(0.05f, m.Surfacing ? 1f - (1f - grown) * (1f - grown) * (1f - grown) : BlobGrowth(grown)) : m.ShellRadius;
        var at = new Vector3(m.Position.X, LevelMap.SwimBand, m.Position.Y);
        // The wind-up compresses the contoured shells and drives the slingshot bend of the liquid shell.
        var axis = new Vector3(m.Aim.X, 0f, m.Aim.Y);
        if (m.Windup > 0f && m.WindupTotal > 0f)
        {
            float draw = Mathf.Max(m.WindupTotal - BlightTuning.SnapSeconds, 1e-3f);
            if (m.Windup > BlightTuning.SnapSeconds)
            {
                float k = Mathf.Clamp((m.WindupTotal - m.Windup) / draw, 0f, 1f);
                look.Pull = -(1f - (1f - k) * (1f - k));
            }
            else
            {
                float s = 1f - m.Windup / BlightTuning.SnapSeconds;
                look.Pull = Mathf.Lerp(-1f, 1f, s * s);
            }
        }
        else look.Pull = Mathf.MoveToward(look.Pull, 0f, dt * 5f);
        if (look.Pull < 0f && !tetrahedron && !teleporter) at += new Vector3(-axis.Z, 0f, axis.X) * Mathf.Sin(_time * 55f + m.Seed) * 0.05f * scale * -look.Pull;
        bool backwake = shell == RubyShell.Backwake;
        float tear = backwake ? Mathf.SmoothStep(0.35f, 5f, m.Velocity.Length()) : m.Dash > 0f ? 1f : 0f;
        if (tear > 0f && m.Velocity.LengthSquared() > 0.12f)
        {
            var swim = new Vector3(m.Velocity.X, 0f, m.Velocity.Y).Normalized();
            if (backwake && look.Tear > 0.03f)
            {
                float heading = Mathf.LerpAngle(Mathf.Atan2(look.Swim.Z, look.Swim.X), Mathf.Atan2(swim.Z, swim.X), 1f - Mathf.Exp(-24f * dt));
                swim = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
            }
            look.Swim = swim;
        }
        look.Tear = Mathf.MoveToward(look.Tear, tear, dt * (tear > look.Tear ? 10f : backwake ? 9f : 4f));
        bool flat = flatView && (shell != RubyShell.Liquid || look.Pull == 0f && look.Tear == 0f);
        view.MaterialOverride = flat ? PaperMurklingMaterial() : RubyMaterial();
        var mesh = MeshFor(shell, flat);
        if (view.Mesh != mesh) view.Mesh = mesh;
        if (tetrahedron && flat != look.PaperRam)
        {
            look.RamCorner = -1;
            look.PaperRam = flat;
        }
        var rotation = shell switch
        {
            RubyShell.Backwake when flat => new Basis(Vector3.Up, Mathf.Atan2(look.Swim.X, look.Swim.Z)),
            RubyShell.Liquid or RubyShell.Sphere or RubyShell.Backwake => Basis.Identity,
            RubyShell.Tetrahedron => flat ? PaperRamRotation(m, look, axis, dt) : RamRotation(m, look, axis, dt),
            RubyShell.Magnet => new Basis(Vector3.Up, motion?.Heading ?? m.Seed * 0.061f),
            _ => ShellRotation(m, look, axis, playerAt - at, dt),
        };
        var stretch = shell == RubyShell.Comma
            ? new Vector3(1f - 0.07f * look.Pull, 1f, 1f + 0.16f * look.Pull + 0.08f * look.Tear)
            : Vector3.One;
        var basis = rotation * Basis.FromScale(stretch * scale);
        view.Basis = look.Squash > 0f ? Recoil(look) * basis : basis;
        view.Position = at;
        view.SetInstanceShaderParameter("fade", appearance);
        var fins = motion is null ? System.Numerics.Vector2.Zero : motion.FinOffset / m.Full;
        if (magnet)
        {
            MurklingShell.SetMagnetCurl(view, curl);
            DrawPull(m, look.Suck, rotation.Z);
        }
        else if (flat && backwake) view.SetBlendShapeValue(0, Mathf.SmoothStep(0f, 1f, look.Tear));
        Shape(view, m, look, axis, shell);
        if (magnet) view.SetInstanceShaderParameter("swim", new Vector3(fins.X, fins.Y, 0f));
        // (A faceted shell's bevels miss some of its silhouette's edges: its gold outline is traced on the screen.)
        if (tetrahedron && !flat && look.Wake > 0.01f) _wakeOutlines.Add((at, basis, look.Wake, false));
        float blink = (teleporter || tetrahedron && look.RamCorner >= 0) && m.Windup is > 0f and <= BlightTuning.SnapSeconds
            ? Mathf.Sin(Mathf.Pi * m.Windup / BlightTuning.SnapSeconds)
            : 0f;
        var cue = Vector3.Zero;
        if (blink > 0f)
            cue = teleporter ? (flat ? axis.Normalized() : (axis + Vector3.Up * 0.75f).Normalized())
                : (flat ? MurklingShell.PaperTriangleTips : MurklingShell.TetrahedronTips)[look.RamCorner];
        view.SetInstanceShaderParameter("dash_cue", new Vector4(cue.X, cue.Y, cue.Z, blink));
        var hook = shell == RubyShell.Comma ? basis * MurklingShell.CommaHook : Vector3.Zero;
        Tube(m, slot, m.Clinging, at + hook + Vector3.Up * 0.05f, playerAt + Vector3.Up * 0.05f);
        look.Smoke = Mathf.MoveToward(look.Smoke, m.Illuminated && !m.Clinging && !m.Budding ? 1f : 0f, dt * 4f);
        Smoke(m, slot, look.Smoke, at, scale, playerAt, rating.A > 0f ? rating : ThreatColour(MurkThreat.Normal));
        UpdateMurklingRipples(m, look, dt);
        int newest = look.Ripple < 0f ? -1 : Mathf.Min(look.LastRipple, Mathf.FloorToInt(look.Ripple / MurklingWake.Gap));
        if (newest >= 0 && ripples is null)
        {
            while (_rubyRipples.Count <= slot) _rubyRipples.Add(null);
            RippleMaterial();
            ripples = _rubyRipples[slot] = new MeshInstance3D[MurklingWake.RingCount];
            for (int r = 0; r < ripples.Length; r++)
            {
                ripples[r] = new MeshInstance3D { Mesh = _sphere, MaterialOverride = _rippleMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(ripples[r]);
                PaperActorCanvas.Track(ripples[r]);
            }
        }
        if (ripples is not null)
            for (int r = 0; r < ripples.Length; r++)
            {
                var ripple = ripples[r];
                int beat = newest - r;
                float t = MurklingWake.Progress(look.Ripple, beat);
                ripple.Visible = beat >= 0 && t is >= 0f and < 1f;
                if (!ripple.Visible) continue;
                float scaleOut = 1f + MurklingWake.Expansion(t);
                float alpha = MurklingWake.Opacity(t);
                if (tetrahedron && !flat)
                {
                    ripple.Visible = false;
                    _wakeOutlines.Add((at, basis * Basis.FromScale(Vector3.One * scaleOut), alpha, true));
                    continue;
                }
                ripple.MaterialOverride = flat ? PaperRippleMaterial() : _rippleMat;
                if (ripple.Mesh != mesh) ripple.Mesh = mesh;
                ripple.Basis = basis * Basis.FromScale(Vector3.One * scaleOut);
                ripple.Position = at;
                Shape(ripple, m, look, axis, shell);
                ripple.SetInstanceShaderParameter("core_look", new Vector3(0f, magnet ? 1f : 0f, 1f));
                if (magnet)
                {
                    MurklingShell.SetMagnetCurl(ripple, curl);
                    ripple.SetInstanceShaderParameter("swim", new Vector3(fins.X, fins.Y, 0f));
                }
                else if (flat && backwake) ripple.SetBlendShapeValue(0, view.GetBlendShapeValue(0));
                ripple.SetInstanceShaderParameter("fade", alpha);
            }
        // (0.358.0) An elite's outlines: its battle cry's ripple held still and violet, one a step farther out a modifier.
        if (m.Elite != EliteMod.None && !(tetrahedron && !flat))
        {
            var outlines = EliteOutlines(slot);
            for (int k = 0; k < Mathf.Min(m.EliteTier, outlines.Length); k++)
            {
                var o = outlines[k];
                o.Visible = true;
                o.MaterialOverride = flat ? PaperRippleMaterial() : RippleMaterial();
                if (o.Mesh != mesh) o.Mesh = mesh;
                o.Basis = basis * Basis.FromScale(Vector3.One * (1f + EliteOutlineStep * (k + 1) / Mathf.Max(scale, 0.05f)));
                o.Position = at;
                Shape(o, m, look, axis, shell);
                o.SetInstanceShaderParameter("core_look", new Vector3(0f, magnet ? 1f : 0f, 1f));
                if (magnet)
                {
                    MurklingShell.SetMagnetCurl(o, curl);
                    o.SetInstanceShaderParameter("swim", new Vector3(fins.X, fins.Y, 0f));
                }
                else if (flat && backwake) o.SetBlendShapeValue(0, view.GetBlendShapeValue(0));
                o.SetInstanceShaderParameter("rating", EliteViolet);
                o.SetInstanceShaderParameter("fade", appearance);
            }
        }
        coreAt = at + Vector3.Up * LightMote.Lift;
        float edge = scale;
        Vector3 coreSpot = Vector3.Zero, otherSpot = Vector3.Zero;
        if (magnet)
        {
            if (indigo is null)
            {
                while (_indigoCores.Count <= slot) _indigoCores.Add(null);
                indigo = _indigoCores[slot] = LightMote.Make();
                indigo.SetInstanceShaderParameter("indigo", 1f);
                AddChild(indigo);
            }
            indigo.Visible = true;
            edge = scale * Mathf.Lerp(0.29f, 0.23f, curl);
            coreSpot = flat ? MurklingShell.PaperMagnetCore(-1f, curl, fins.X) : MurklingShell.MagnetCore(-1f, curl, fins.X);
            otherSpot = flat ? MurklingShell.PaperMagnetCore(1f, curl, fins.Y) : MurklingShell.MagnetCore(1f, curl, fins.Y);
            var otherPole = at + basis * otherSpot + Vector3.Up * LightMote.Lift;
            LightMote.Set(indigo, otherPole, coreRed, heart, LightMote.Twinkle(_time, m.Seed + 2f) * fade * coreBright, edge);
        }
        else if (shell == RubyShell.Comma)
        {
            coreSpot = MurklingShell.CommaCore;
            otherSpot = MurklingShell.CommaHook;
            edge = m.Full * MurkSizeTuning.BodyShare * 0.44f;
        }
        else if (shell is RubyShell.Liquid or RubyShell.Backwake)
        {
            coreSpot = axis * look.Pull * 1.1f;
            edge *= Mathf.Lerp(0.95f, 0.2f, Mathf.Abs(look.Pull));
        }
        // (0.310.0) The core as an eye: turned toward her while her light is on, knocked back by her shots. The shell stays.
        float coreScale = shell == RubyShell.Comma ? Mathf.Min(1f, m.Full * MurkSizeTuning.BodyShare / scale) : 1f;
        var eye = Eye(look, at, playerAt, scale, EyeRoom(shell, look, coreScale), _lastWorld?.BeamOn == true, m.Illuminated, dt);
        if (eye != Vector3.Zero) coreSpot += basis.Inverse() * eye;
        heart *= 1f - EyeShut * look.Shut;
        coreAt += basis * coreSpot;
        look.CoreFill = Mathf.MoveToward(look.CoreFill, m.CoreFill, dt * 5f);
        float coreLayout = magnet ? 1f : m.IsSucker && m.Clinging ? -1f : 0f;
        view.SetInstanceShaderParameter("core_look", new Vector3(look.CoreFill, coreLayout, coreScale * (1f - EyeShut * look.Shut)));
        view.SetInstanceShaderParameter("core_spots", new Vector4(coreSpot.X, coreSpot.Z, otherSpot.X, otherSpot.Z));
        // Drinking her light through its tube, its core wiggles inside it (0.155.0).
        if (m.Clinging)
            coreAt += new Vector3(Mathf.Sin(_time * WiggleRate + m.Seed), 0f, Mathf.Sin(_time * WiggleRate * 0.73f + m.Seed * 2.1f)) * Wiggle * (m.IsSucker ? m.Full * MurkSizeTuning.BodyShare : scale);
        LightMote.Set(core, coreAt, coreRed, heart, corePulse * fade * coreBright, Mathf.Max(edge, 0.01f));
    }

    /// <summary>How long a struck shell takes to spring back (s), and how far it is pressed along the shot at first.</summary>
    const float SquashTime = 0.15f, SquashDepth = 0.12f;

    /// <summary>A struck shell pressed in along the shot's way and bulging across it, springing back (0.242.0).</summary>
    /// <summary>How far the core looks toward her (a share of the shell's radius), the gap it keeps from the shell's edge
    /// (0.354.0, a share of the radius), how much it shuts in her light, and how long a knock takes to reach the back and
    /// to come back to the middle (s).</summary>
    const float EyeLook = 0.35f, EyeGap = 0.12f, EyeShut = 0.3f, KickOut = 0.22f, KickHome = 0.45f;

    /// <summary>
    /// (0.354.0) How far the core's middle may go from its rest (a share of the shell's radius): the room its shell leaves
    /// round the core's rest (a round one's radius, a triangle's inner circle, a bar's or a comma's half width) less the
    /// core's own radius (as murkling_ruby draws it) and EyeGap, so it stops a little short of the edge.
    /// </summary>
    static float EyeRoom(RubyShell shell, RubyLook look, float coreScale)
    {
        float room = shell switch { RubyShell.Tetrahedron => 0.525f, RubyShell.Magnet => 0.3f, RubyShell.Comma => 0.45f, _ => 1f };
        float core = Mathf.Lerp(0.12f, 1.06f, Mathf.Pow(look.CoreFill, 1.45f)) * coreScale * (1f - EyeShut * look.Shut);
        return Mathf.Max(0f, room - core - EyeGap);
    }

    /// <summary>
    /// (0.310.0) Where the core sits off its rest (m, world): it eases toward her while her light is on (0.354.0: asleep or
    /// awake) and back when it is off, and a shot knocks it along the shot's way toward the shell's back edge, eased out
    /// (fast, then slow), and at once back to the middle with the same ease; a shot meanwhile pushes on from wherever it
    /// is, along the new way. Never past <paramref name="room"/> (EyeRoom) of the shell's radius.
    /// </summary>
    static Vector3 Eye(RubyLook look, Vector3 at, Vector3 playerAt, float scale, float room, bool lightOn, bool lit, float dt)
    {
        var toHer = new Vector3(playerAt.X - at.X, 0f, playerAt.Z - at.Z);
        float reach = room * scale;
        bool watching = lightOn && toHer.LengthSquared() > 1e-4f;
        look.Gaze = look.Gaze.Lerp(watching ? toHer.Normalized() * Mathf.Min(EyeLook * scale, reach) : Vector3.Zero, 1f - Mathf.Exp(-6f * dt));
        look.Shut = Mathf.MoveToward(look.Shut, lit ? 1f : 0f, dt * 6f);
        if (look.KickT >= 0f)
        {
            look.KickT += dt / (look.KickBack ? KickHome : KickOut);
            if (look.KickT >= 1f && !look.KickBack)
            {
                look.KickBack = true;
                look.KickT = 0f;
                look.KickFrom = look.KickDir * reach;
            }
            else if (look.KickT >= 1f)
            {
                // Home in the middle: its look toward her starts over from there.
                look.KickT = -1f;
                look.Gaze = Vector3.Zero;
            }
        }
        float t = Mathf.Clamp(look.KickT, 0f, 1f);
        float eased = 1f - (1f - t) * (1f - t) * (1f - t);
        look.Kick = look.KickT < 0f ? Vector3.Zero : look.KickFrom.Lerp(look.KickBack ? Vector3.Zero : look.KickDir * reach, eased);
        // (Knocked, the core's look toward her gives way to the knock: it lands on the back edge.)
        var eye = look.KickT < 0f ? look.Gaze : look.Kick;
        return eye.LimitLength(reach);
    }

    static Basis Recoil(RubyLook look)
    {
        float k = look.Squash * look.Squash;
        var d = look.SquashDir;
        var side = new Vector3(-d.Z, 0f, d.X);
        var frame = new Basis(d, Vector3.Up, side);
        return frame * Basis.FromScale(new Vector3(1f - SquashDepth * k, 1f, 1f + 0.5f * SquashDepth * k)) * frame.Inverse();
    }

    static void UpdateMurklingRipples(Murkling m, RubyLook look, float dt)
    {
        // (No rings while her light rouses it, only the red burst as it turns alert: 0.242.0.)
        if (!m.Activated)
            look.Ripple = -1f;
        else if (!look.WasTriggered)
        {
            // Continue the moving outlines through the wake-up. A hit can start the burst on its own.
            if (look.Ripple < 0f)
            {
                look.Ripple = 0f;
                look.LastRipple = MurklingWake.RingCount - 1;
            }
            else look.LastRipple = Mathf.FloorToInt(look.Ripple / MurklingWake.Gap) + MurklingWake.RingCount;
        }
        else if (look.Ripple >= 0f)
        {
            look.Ripple += dt;
            if (look.Ripple >= look.LastRipple * MurklingWake.Gap + MurklingWake.Life) look.Ripple = -1f;
        }
        look.WasTriggered = m.Activated;
    }

    static Basis ShellRotation(Murkling m, RubyLook look, Vector3 aim, Vector3 towardPlayer, float dt)
    {
        float heading = look.Heading ?? (m.DivisionAxis == System.Numerics.Vector2.Zero ? m.Seed * 0.061f
            : MurklingShell.DivisionHeading(new Vector3(m.DivisionAxis.X, 0f, m.DivisionAxis.Y)));
        var target = m.Clinging ? towardPlayer
            : m.Windup > 0f || m.Dash > 0f ? aim : Vector3.Zero;
        if (target.LengthSquared() > 0.001f)
        {
            float delta = Mathf.AngleDifference(heading, Mathf.Atan2(target.X, target.Z));
            heading += delta * (1f - Mathf.Exp(-15f * dt));
        }
        look.Heading = heading;
        return new Basis(Vector3.Up, heading);
    }

    static Basis RamRotation(Murkling m, RubyLook look, Vector3 aim, float dt)
    {
        var pose = look.RamRotation ?? new Quaternion(Vector3.Up, m.Seed * 0.061f) * new Quaternion(Vector3.Back, 0.35f);
        float travel = m.HopTravel - look.HopTravel;
        look.HopTravel = m.HopTravel;
        if (travel > 0f)
        {
            var course = new Vector3(m.HopDirection.X, 0f, m.HopDirection.Y);
            float angle = travel * Mathf.Tau / (3.3f * MurkStrikeTuning.TetrahedronEdge(m.Full));
            pose = new Quaternion(course, angle) * pose;
        }

        if ((m.Windup > 0f || m.Dash > 0f) && aim.LengthSquared() > 0.001f)
        {
            if (look.RamCorner < 0)
            {
                var tips = MurklingShell.TetrahedronTips;
                look.RamCorner = 0;
                for (int i = 1; i < tips.Length; i++)
                    if ((pose * tips[i]).Dot(aim) > (pose * tips[look.RamCorner]).Dot(aim))
                        look.RamCorner = i;
            }
            var forward = (pose * MurklingShell.TetrahedronTips[look.RamCorner]).Normalized();
            var pointed = new Quaternion(forward, aim) * pose;
            pose = m.Dash > 0f ? pointed : pose.Slerp(pointed, 1f - Mathf.Exp(-25f * dt));
        }
        else look.RamCorner = -1;

        look.RamRotation = pose.Normalized();
        return new Basis(look.RamRotation.Value);
    }

    /// <summary>Each slot's smoke (made when first wanted), its material, and its reach and width (shares of its shell's radius).</summary>
    readonly List<MeshInstance3D?> _smokes = new();
    ShaderMaterial? _smokeMat;
    const float SmokeReach = 3.4f, SmokeSpan = 2.6f;

    /// <summary>
    /// (0.398.0) A lit murkling's smoke (murk_smoke.gdshader): specks of its colour streaming from the side of its shell
    /// her light does not reach, the way her light runs (from her through it), under its shell.
    /// </summary>
    void Smoke(Murkling m, int slot, float shown, Vector3 at, float radius, Vector3 light, Color tint)
    {
        var smoke = slot < _smokes.Count ? _smokes[slot] : null;
        var way = new Vector3(at.X - light.X, 0f, at.Z - light.Z);
        if (shown <= 0.01f || way.LengthSquared() < 1e-4f)
        {
            if (smoke is not null) smoke.Visible = false;
            return;
        }
        if (smoke is null)
        {
            while (_smokes.Count <= slot) _smokes.Add(null);
            _smokeMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/murk_smoke.gdshader"), RenderPriority = 0 };
            smoke = _smokes[slot] = new MeshInstance3D { Mesh = _tubeQuad, MaterialOverride = _smokeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(smoke);
            PaperActorCanvas.Track(smoke);
        }
        var dir = way.Normalized();
        float len = radius * SmokeReach, span = radius * SmokeSpan;
        smoke.Visible = true;
        smoke.Basis = new Basis(dir * len, Vector3.Up, new Vector3(-dir.Z, 0f, dir.X) * span);
        smoke.Position = at - Vector3.Up * 0.02f + dir * (len * 0.5f);
        smoke.SetInstanceShaderParameter("len", len);
        smoke.SetInstanceShaderParameter("span", span);
        smoke.SetInstanceShaderParameter("body", radius);
        smoke.SetInstanceShaderParameter("seed", m.Seed);
        smoke.SetInstanceShaderParameter("tint", tint with { A = shown });
    }

    /// <summary>
    /// A clinging murkling's tube to her (0.155.0): a flat ribbon on her plane from its middle to hers, under its shell
    /// and under her, black ink streaming down it to her and her light streaming back up its middle (murk_tube.gdshader).
    /// </summary>
    void Tube(Murkling m, int slot, bool shown, Vector3 from, Vector3 to)
    {
        var tube = slot < _rubyTubes.Count ? _rubyTubes[slot] : null;
        if (!shown)
        {
            if (tube is not null) tube.Visible = false;
            return;
        }
        if (tube is null)
        {
            while (_rubyTubes.Count <= slot) _rubyTubes.Add(null);
            _tubeMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/murk_tube.gdshader"), RenderPriority = 0 };
            _tubeMat.SetShaderParameter("width", TubeWidth);
            tube = _rubyTubes[slot] = new MeshInstance3D { Mesh = _tubeQuad, MaterialOverride = _tubeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(tube);
            PaperActorCanvas.Track(tube);
        }
        var along = to - from;
        float len = along.Length();
        tube.Visible = len > 0.05f;
        if (!tube.Visible) return;
        var dir = along / len;
        var across = new Vector3(-dir.Z, 0f, dir.X);
        tube.Basis = new Basis(dir * len, Vector3.Up, across * TubeWidth);
        tube.Position = (from + to) * 0.5f;
        tube.SetInstanceShaderParameter("len", len);
        tube.SetInstanceShaderParameter("seed", m.Seed);
    }

    /// <summary>A ruby murkling's bend, tear and red on its shell (or a ripple of it).</summary>
    static void Shape(MeshInstance3D view, Murkling m, RubyLook look, Vector3 axis, RubyShell shell)
    {
        view.SetInstanceShaderParameter("aim", axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Back);
        view.SetInstanceShaderParameter("pull", look.Pull);
        view.SetInstanceShaderParameter("swim", look.Swim);
        view.SetInstanceShaderParameter("tear", look.Tear);
        view.SetInstanceShaderParameter("seed", m.Seed);
        view.SetInstanceShaderParameter("red", look.Red);
        view.SetInstanceShaderParameter("wake", look.Wake);
        view.SetInstanceShaderParameter("suck", look.Suck);
        view.SetInstanceShaderParameter("form", shell is RubyShell.Liquid or RubyShell.Backwake ? 0f : shell == RubyShell.Tetrahedron ? 2f : 1f);
        view.SetInstanceShaderParameter("backwake", m.Kind == MurkKind.Backwake ? 1f : 0f);
    }
    Shader? _murkShader;

    MurkBody BodyOf(object m)
    {
        if (_bodies.TryGetValue(m, out var b)) return b;
        _murkShader ??= GD.Load<Shader>("res://assets/shaders/murkling.gdshader");
        b = new MurkBody(new ShaderMaterial { Shader = _murkShader });
        _bodies[m] = b;
        return b;
    }

    /// <summary>
    /// One frame of a liquid body (a murkling's, a Blightroot's head): its inertia, any strain (drawn back from aim) and
    /// snap, its springs and volume; sent to its material. stir: how restless the water round it keeps it.
    /// </summary>
    void SoftStep(MurkBody b, System.Numerics.Vector2 velocity, Vector3 aim, bool winding, bool snapped, float seed, float dt, float stirAmount = 0.06f)
    {
        b.Seen = true;
        dt = Mathf.Min(dt, 1f / 30f);
        // Its acceleration (map axes: x east, y south = world z): the ink lags it.
        var acc = (velocity - b.LastVelocity) / Mathf.Max(dt, 1e-4f);
        b.LastVelocity = velocity;
        var a = new Vector3(acc.X, 0f, acc.Y);
        var v = new Vector3(velocity.X, 0f, velocity.Y);
        float speed = v.Length();
        var along = speed > 1e-3f ? v / speed : Vector3.Zero;
        const int Steps = 3;
        float h = dt / Steps;
        for (int step = 0; step < Steps; step++)
        {
            float mean = 0f;
            for (int i = 0; i < Lobes; i++)
            {
                var d = LobeDirs[i];
                float near = 0f;
                foreach (int j in LobeNear[i]) near += b.R[j];
                near /= LobeNear[i].Length;
                // Moving fast it draws out along its way; speeding up, the ink lags behind.
                float stretch = speed * 0.035f * (d.Dot(along) * d.Dot(along) - 0.33f);
                float lag = Mathf.Clamp(-d.Dot(a) * Inertia, -0.3f, 0.3f);
                float strain = winding ? -d.Dot(aim) * 0.12f : 0f;
                // The water round it never quite still: a slow stir on each lobe, out of step.
                float stir = Mathf.Sin(_time * (2.1f + 0.37f * i) + seed * 3f + i * 1.7f) * stirAmount;
                float f = -Tension * (b.R[i] - stretch - strain - stir - lag) - Damping * b.V[i] + Coupling * (near - b.R[i]);
                b.V[i] += f * h;
            }
            for (int i = 0; i < Lobes; i++)
            {
                b.R[i] = Mathf.Clamp(b.R[i] + b.V[i] * h, -LobeMax, LobeMax);
                mean += b.R[i];
            }
            // Its volume kept: what one lobe takes in, the rest push out.
            mean /= Lobes;
            for (int i = 0; i < Lobes; i++) b.R[i] -= mean;
        }
        if (snapped)
            // The snap: the front flung out, the back pulled in (it rings as the piece leaves it).
            for (int i = 0; i < Lobes; i++) b.V[i] += LobeDirs[i].Dot(aim) * 3.2f;
        b.WasWinding = winding;
        var lobes = new float[Lobes];
        for (int i = 0; i < Lobes; i++) lobes[i] = b.R[i];
        b.Material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("lobes"), lobes);
        b.Over?.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("lobes"), lobes);
    }

    /// <summary>A liquid body struck (a murkling, a Blightroot's head; from Struck): dented where it struck, ringing back.</summary>
    void Dent(MurkBody b, Vector3 back, float hitShare)
    {
        // Where it struck, on the body (the side facing the shot, a little up toward the camera).
        var dir = (back + Vector3.Up * 0.35f).Normalized();
        for (int i = 0; i < Lobes; i++)
        {
            float k = Mathf.Max(0f, LobeDirs[i].Dot(dir));
            b.V[i] -= HitDent * (0.5f + hitShare * 2f) * k * k;
        }
    }

    // ───────────────────────── ripped chunks ─────────────────────────

    sealed class Chunk
    {
        public MeshInstance3D View = null!;
        public Vector3 Position, Velocity;
        public float Size, Age, Life, Seed;
    }

    readonly List<Chunk> _chunks = new();
    const int MaxChunks = 40;

    void AddChunk(Vector3 at, Vector3 velocity, float size, float seed)
    {
        if (_chunks.Count >= MaxChunks)
        {
            _chunks[0].View.QueueFree();
            _chunks.RemoveAt(0);
        }
        var view = new MeshInstance3D { Mesh = _sphere, MaterialOverride = _orb, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
        view.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("ember"), 0.15f);
        view.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("wobble"), 1.6f);
        view.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("seed"), seed);
        AddChild(view);
        _chunks.Add(new Chunk { View = view, Position = at, Velocity = velocity, Size = size, Life = _droplets.RandRange(0.55f, 0.9f), Seed = seed });
    }

    /// <summary>
    /// The chunks fly on, dragged by the water, sinking (ink is heavier); each wobbles as a drop does (stretched along
    /// its flight, ringing back), shrinks, sheds a drop now and then, and at its end breaks into a few.
    /// </summary>
    void StepChunks(float dt)
    {
        for (int i = _chunks.Count - 1; i >= 0; i--)
        {
            var c = _chunks[i];
            c.Age += dt;
            if (c.Age >= c.Life)
            {
                for (int k = 0; k < 3; k++)
                    _droplets.Emit(c.Position, c.Velocity * 0.4f + _droplets.RandDir() * 0.5f, _droplets.RandRange(0.3f, 0.5f), c.Size * 0.7f, c.Size * 0.2f, InkDrop, InkDropFade, drag: 3f, buoyancy: -2f);
                c.View.QueueFree();
                _chunks.RemoveAt(i);
                continue;
            }
            c.Velocity *= Mathf.Exp(-3.2f * dt);
            c.Velocity += Vector3.Down * 2.2f * dt;
            c.Position += c.Velocity * dt;
            float k01 = c.Age / c.Life;
            float speed = c.Velocity.Length();
            float ring = 1f + 0.35f * Mathf.Exp(-6f * c.Age) * Mathf.Sin(28f * c.Age + c.Seed);
            float stretch = (1f + Mathf.Min(speed * 0.12f, 0.6f)) * ring;
            float s = c.Size * (1f - 0.6f * k01);
            c.View.Position = c.Position;
            c.View.Basis = speed > 1e-3f ? Basis.LookingAt(c.Velocity / speed, Vector3.Up).Scaled(new Vector3(s / Mathf.Sqrt(stretch), s / Mathf.Sqrt(stretch), s * stretch)) : Basis.Identity.Scaled(Vector3.One * s);
            c.View.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("fade"), 1f - Mathf.SmoothStep(0.7f, 1f, k01));
            if (_droplets.RandRange(0f, 1f) < dt * 6f)
                _droplets.Emit(c.Position, c.Velocity * 0.3f, 0.35f, s * 0.5f, s * 0.15f, InkDrop, InkDropFade, drag: 3f, buoyancy: -2f);
        }
    }

    /// <summary>Bodies of murklings no longer here are let go.</summary>
    void ForgetBodies()
    {
        var gone = new List<object>();
        foreach (var (m, b) in _bodies)
        {
            if (!b.Seen) gone.Add(m);
            b.Seen = false;
        }
        foreach (var m in gone) _bodies.Remove(m);
    }

    void ClearMurkBodies()
    {
        _bodies.Clear();
        foreach (var c in _chunks) c.View.QueueFree();
        _chunks.Clear();
    }

    // ───────────────────────── every creature: a flinch when struck ─────────────────────────

    /// <summary>Views scaled for a flinch this frame (put back before the next frame's views are drawn).</summary>
    readonly List<(Node3D Node, Vector3 Scale)> _flinched = new();

    /// <summary>Puts back what last frame's flinches scaled (before this frame's views set their own).</summary>
    void UnFlinch()
    {
        foreach (var (node, scale) in _flinched)
            if (GodotObject.IsInstanceValid(node)) node.Scale = scale;
        _flinched.Clear();
    }

    /// <summary>
    /// A creature her light has just struck contracts for a moment, then rebounds past its size and settles — a sharp
    /// flinch, harder for a harder hit (CorruptionMeter.LastHit, Since).
    /// </summary>
    void Flinch(Node3D? node, CorruptionMeter meter)
    {
        if (node is null || meter.LastHit <= 0f || meter.Since > 0.3f || meter.Empty) return;
        float share = Mathf.Clamp(meter.LastHit / Mathf.Max(meter.Max, 1f), 0.05f, 1f);
        float t = meter.Since;
        float k = 1f - (0.1f + 0.2f * share) * Mathf.Exp(-14f * t) * Mathf.Cos(26f * t);
        _flinched.Add((node, node.Scale));
        node.Scale *= k;
    }

    void FlinchAll(PlaneWorld world)
    {
        for (int i = 0; i < _roots.Count && i < world.Blightroots.Count; i++) Flinch(_roots[i].Node as Node3D, world.Blightroots[i].Corruption);
        foreach (var (b, h) in _hermits) Flinch(h.Node as Node3D, b.Corruption);
        foreach (var (t, tube) in _tubes) Flinch(tube.Node as Node3D, t.Corruption);
        foreach (var (w, view) in _wardens) Flinch(view.Node as Node3D, w.Corruption);
        foreach (var (l, jaw) in _jaws) Flinch(jaw.Node as Node3D, l.Corruption);
    }
}
