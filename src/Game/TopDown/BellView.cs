using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// Clementine (THEME-BIBLE §5.1, DESIGN-TOPDOWN §2.1), presentation only: the sim's position, nothing more.
/// A bell of living glass (clementine_bell.gdshader), nearly clear, only her gonads and her rim bioluminescent, with
/// eight long hair-thin fibre tentacles (since 0.279.0 no fringe of fine hairs: too small to be seen), and three oral
/// arms — long ribbons of thin cloth twisting freely, their ruffled margins glowing steadily,
/// growing with her skills (PlaneWorld.ArmLength) — on verlet chains (clementine_trail.gdshader). Swimming, she tips
/// almost onto her side, apex first; her bell always beats a little. Every stroke is a contraction beat — quick squeeze, slow relax,
/// a little recoil — paced by her speed; a jet or dash starts one at once. The bell leans into the swim on a soft
/// spring, the strands trail behind and swing through turns, and when she stops they float out around her while she
/// bobs. A hit flushes her magenta and whips the tentacles out; the ink dash turns her into a dark ghost.
/// Ink clouds left by dashes are drawn here too.
/// </summary>
public partial class BellView : Node3D
{
    const float BellRadius = 0.546f, BellHeight = 0.39f;
    /// <summary>Her long fibre tentacles (her oral arms: SetArm).</summary>
    const int Fibers = 8;
    /// <summary>The strands' fixed step: steady motion at any frame rate.</summary>
    const float Step = 1f / 120f;
    const int MostStrandSteps = 2;
    /// <summary>Her glow in the water (HerColor: derived from her body colour).</summary>
    static Color Glow => InkDeep.Game.Fx.HerColor.Glow;

    sealed class Strand
    {
        public Vector3[] Pos = null!, Prev = null!;
        public float Angle, Length, RootWidth, TipWidth, Stiffness;
        public bool Arm, Fiber;
        /// <summary>Its own seed (0..1), for its shader's beat.</summary>
        public float Seed;
        /// <summary>Which way the strand floats when nothing moves it, in the bell's frame.</summary>
        public Vector3 Rest;
        public Vector3 Anchor, LastAnchor;
        public float Seg => Length / (Pos.Length - 1);
    }

    Node3D _body = null!;
    ShaderMaterial _bellMaterial = null!, _strandMaterial = null!, _outlineMaterial = null!;
    /// <summary>Whether something is drawn over her now (kelp in front of her): a thin outline then shows round her bell.</summary>
    public bool Covered { get; set; }
    float _outline;
    /// <summary>Her strands' ribbons, laid out afresh each frame in plain arrays and handed over at once (one call, not one a vertex).</summary>
    ArrayMesh _strandMesh = null!;
    Vector3[] _strandAt = System.Array.Empty<Vector3>();
    Color[] _strandColour = System.Array.Empty<Color>();
    Vector2[] _strandUv = System.Array.Empty<Vector2>(), _strandUv2 = System.Array.Empty<Vector2>();
    readonly Godot.Collections.Array _strandArrays = new();
    Vector2[] _ribbonPlane = System.Array.Empty<Vector2>();
    float[] _ribbonDepth = System.Array.Empty<float>();
    bool _paperRibbons;
    /// <summary>
    /// Her light is a lamp in her bell (_light): one sphere of it all round her, smooth as a bulb's, from her bell's heart.
    /// It burns nothing (her shots' light does: PlaneHerLight.cs). A faint glow round the bell itself.
    /// </summary>
    OmniLight3D _light = null!;
    OmniLight3D _halo = null!;
    /// <summary>How far her light reaches and how strong it is (before Lantern, glow, her breath and pulse).</summary>
    const float BulbRange = 11f, BulbEnergy = 1.3f;
    /// <summary>How sharply her light dims with distance (OmniAttenuation), in the Shallows and in the deepest dark.</summary>
    const float Falloff = 1.7f, FalloffDeep = 1.15f;
    /// <summary>How much of her light gets through (1 all; the curse den's dark fades it).</summary>
    public float Dim = 1f;
    /// <summary>The depth's lantern (ReefLook.Lantern): her light's strength and reach against the dark.</summary>
    public float Lantern = 1f;
    /// <summary>Her light as her HP leaves it (1 full; 0 out), eased.</summary>
    float _life = 1f;

    /// <summary>How brightly she shines at this share of her HP: barely dimmer while she is well, fading fast near the end.</summary>
    static float LifeGlow(float life) => life <= 0f ? 0f : 0.3f + 0.7f * Mathf.Sqrt(life);
    /// <summary>(0.410.0) 1 while her beam is off: only her gonads, a faint line round her bell and her tentacles' tips shine.</summary>
    float _dark;
    const float TipBead = 0.05f;
    float _dbgEnergy = 1f;
    bool _dbgFalloff;
    /// <summary>Her light: where it is (world), how far it reaches and how strong it is now.</summary>
    public Vector3 LightPosition => _light.GlobalPosition;
    public float LightRange => _light.OmniRange;
    public float LightEnergy => _light.Visible ? _light.LightEnergy : 0f;
    /// <summary>Her light's heart, over the bell's origin (inside the dome).</summary>
    public const float LightHeight = 1.2f;
    StandardMaterial3D _inkMaterial = null!;
    /// <summary>
    /// The corruption a hit knocks out of her (Splatter): dark ink drops, violet-edged motes and a puff of ink mist off
    /// her bell where she was struck, as many as the hit took of her max health (SplatterPerHealth for all of it).
    /// </summary>
    InkDeep.Game.Fx.FxParticles _splatter = null!, _splatterGlow = null!;
    const float SplatterPerHealth = 250f;
    readonly RandomNumberGenerator _splatRng = new();
    readonly List<MeshInstance3D> _ink = new();
    readonly List<Strand> _strands = new();
    bool _strandsReady;
    Vector3 _lastCentre;
    float _accum, _strandTime;

    /// <summary>1 at rest, low at speed: how much the strands hold their floating shape rather than stream behind.</summary>
    float _calm = 1f;
    /// <summary>Across her course (horizontal): the way trailing strands ripple.</summary>
    Vector3 _across = Vector3.Right;
    float _time, _phase = 0.5f, _amp = 0.3f, _pulse, _hurt, _inkGhost, _idle = 1f, _spin;
    /// <summary>How fast she turns to face her aim (an easing rate, per second).</summary>
    const float AimTurn = 14f;
    float _lastJet, _lastDash, _lastHurt;
    /// <summary>How far her bell draws in when she is hurt (a share of its size).</summary>
    const float HurtShrink = 0.2f;
    Vector2 _lean, _leanVel;

    /// <summary>Bubble Shield: a big iridescent bubble round her (how far it has grown in, and a ripple when it turns a hit).</summary>
    MeshInstance3D _shield = null!;
    BubbleFilm _shieldFilm = null!;
    float _shieldShown, _ripple;

    /// <summary>
    /// The absorbing ritual (docs/PEARLS.md): how far she wears the pearl's look (0..1), the burst of light as she
    /// returns to her own (1 → 0), and where her strands are drawn (toward a pearl, the nearer the stronger).
    /// </summary>
    float _mimic, _burst, _pull;
    Vector3 _pullAt;
    string? _wearing;

    /// <summary>Where a pearl being absorbed hovers: circling her slowly, a little above her bell.</summary>
    public static Vector3 RitualAt(Vector3 her, float ritual)
    {
        float a = ritual * 2.2f + 0.6f;
        float reach = 1.05f - 0.25f * Mathf.Clamp(ritual / PearlRitual.ShatterAt, 0f, 1f);
        return her + new Vector3(Mathf.Cos(a) * reach, 0.45f + 0.1f * Mathf.Sin(ritual * 5f), Mathf.Sin(a) * reach);
    }

    /// <summary>The ritual's climax: the pearl is hers. A strong pulse of light, and her own colours flood back.</summary>
    public void Burst()
    {
        _burst = 1f;
        _wearing = null;
    }

    /// <summary>Pearl Diver: the pearl swelling in front of her while she charges it.</summary>
    MeshInstance3D _chargeOrb = null!;
    ShaderMaterial _chargeMaterial = null!;
    /// <summary>
    /// Light bubbles: the light she has to spend, 0..1, presentation only. Each volley spends a little (the bell dims to
    /// 0.85 when it is gone, never dark) and it rekindles while she holds her fire.
    /// </summary>
    float _reserve = 1f, _breath = 1f, _points;
    const float SpendPerBubble = 0.07f, Rekindle = 0.45f;

    /// <summary>
    /// Her afterimages as she dashes: a copy of her bell left every GhostSpacing metres along her way (however few
    /// frames the dash takes), in her light's colour (bell_ghost.gdshader), fading away over GhostSeconds, so a dash
    /// reads fast.
    /// </summary>
    const float GhostSpacing = 0.55f, GhostSeconds = 0.32f;
    Transform3D? _lastGhost;
    ArrayMesh _bellMesh = null!;
    PaperBellView? _paperBell;

    public void UsePaperBell(bool enabled)
    {
        if (_paperBell is null) return;
        if (enabled) _paperBell.Enabled = true;
        else _paperBell.RestoreSource();
    }

    void PaintBell(StringName name, Variant value)
    {
        _bellMaterial.SetShaderParameter(name, value);
        _paperBell?.Ink.SetShaderParameter(name, value);
    }
    ShaderMaterial _ghostMaterial = null!;
    readonly List<(MeshInstance3D Node, float Life)> _ghosts = new();
    readonly List<(Transform3D Pose, float Life)> _paperGhosts = new();
    readonly List<PlanarEffectBatch.Mark> _ghostMarks = new();
    static ArrayMesh? _paperGhostMesh;
    PlanarEffectBatch? _ghostBatch;

    void SyncGhosts(bool dashing, float dt)
    {
        StepPaperGhosts(dt);
        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            var (node, life) = _ghosts[i];
            life -= dt;
            if (life <= 0f)
            {
                node.QueueFree();
                _ghosts.RemoveAt(i);
                continue;
            }
            float k = life / GhostSeconds;
            node.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), k * k);
            _ghosts[i] = (node, life);
        }
        if (!dashing || !Visible)
        {
            _lastGhost = null;
            DrawPaperGhosts();
            return;
        }
        var now = _body.GlobalTransform;
        if (_lastGhost is not { } last)
        {
            Ghost(now);
            _lastGhost = now;
            DrawPaperGhosts();
            return;
        }
        // Copies along her way since the last, GhostSpacing apart.
        float gap = last.Origin.DistanceTo(now.Origin);
        int n = Mathf.Min((int)(gap / GhostSpacing), 12);
        for (int k = 1; k <= n; k++)
        {
            float t = k * GhostSpacing / gap;
            Ghost(last.InterpolateWith(now, t));
        }
        if (n > 0) _lastGhost = last.InterpolateWith(now, n * GhostSpacing / gap);
        DrawPaperGhosts();
    }

    void StepPaperGhosts(float dt)
    {
        for (int i = _paperGhosts.Count - 1; i >= 0; i--)
        {
            var (pose, life) = _paperGhosts[i];
            life -= dt;
            if (life <= 0f) _paperGhosts.RemoveAt(i);
            else _paperGhosts[i] = (pose, life);
        }
    }

    void DrawPaperGhosts()
    {
        if (_ghostBatch is null) return;
        _ghostMarks.Clear();
        foreach (var (pose, life) in _paperGhosts)
        {
            float fade = life / GhostSeconds;
            _ghostMarks.Add(new PlanarEffectBatch.Mark(pose, new Vector4(fade * fade, 0f, 0f, 0f), Colors.White));
        }
        if (PaperActorCanvas.DrawBatch(this, PaperActorCanvas.BatchKind.Dash, _ghostMarks))
            _ghostBatch.Hide();
        else _ghostBatch.Draw(_ghostMarks);
    }

    void Ghost(Transform3D at)
    {
        if (PlanarEffects.Active(GetViewport().GetCamera3D()))
        {
            if (_ghostBatch is null)
            {
                if (_paperGhostMesh is null)
                {
                    using var guide = BakeBell(10, 48);
                    using var arrays = guide.SurfaceGetArrays(0);
                    _paperGhostMesh = PlanarEffects.Sheet(arrays);
                }
                var material = (ShaderMaterial)_ghostMaterial.Duplicate();
                material.SetShaderParameter("paper_ghost", true);
                _ghostBatch = new PlanarEffectBatch(this, _paperGhostMesh, material, worldSpace: true);
            }
            _paperGhosts.Add((at, GhostSeconds));
            return;
        }
        var ghost = new MeshInstance3D { Mesh = _bellMesh, MaterialOverride = _ghostMaterial, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(ghost);
        ghost.GlobalTransform = at;
        ghost.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), 1f);
        _ghosts.Add((ghost, GhostSeconds));
    }

    public override void _Ready()
    {
        _body = new Node3D();
        AddChild(_body);
        string bellShader = HollowMoon ? "hollow_moon_bell" : "clementine_bell";
        _bellMaterial = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{bellShader}.gdshader"), RenderPriority = 2 };
        var bell = _bellMesh = BakeBell();
        _ghostMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/bell_ghost.gdshader") };
        var dome = new MeshInstance3D { Mesh = bell, MaterialOverride = _bellMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _body.AddChild(dome);
        if (HollowMoon)
        {
            _moonSurface.Add(dome);
            PaperActorCanvas.Track(dome);
        }
        if (!HollowMoon && !Puppet)
        {
            _paperBell = new PaperBellView { Source = dome, AllowProjectedView = PaperActorCanvas.Requested };
            AddChild(_paperBell);
        }
        // Her outline when something covers her: over everything, the kelp over her included (it draws at 3).
        _outlineMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/clementine_outline.gdshader"), RenderPriority = 5 };
        if (!HollowMoon)
            _body.AddChild(new MeshInstance3D { Mesh = bell, MaterialOverride = _outlineMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        string strandShader = HollowMoon ? "hollow_moon_strands" : "clementine_trail";
        _strandMaterial = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{strandShader}.gdshader"), RenderPriority = 1 };
        _paperRibbons = _paperBell is not null;
        if (_paperRibbons) _strandMaterial.SetShaderParameter("paper_ribbon", true);
        _strandMesh = new ArrayMesh();
        _strandArrays.Resize((int)Mesh.ArrayType.Max);
        // The strands live in world space: they trail where she has been, not where she is.
        var ribbons = new MeshInstance3D { Mesh = _strandMesh, MaterialOverride = _strandMaterial, TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 8f };
        AddChild(ribbons);
        PaperActorCanvas.Track(ribbons);
        SetArm(AdventureTuning.ArmBase);
        for (int k = 0; k < Fibers; k++)
        {
            // Long hair-thin tentacles from the margin, between the arms: optical fibres trailing far behind her.
            float a = (k + 0.5f) * Mathf.Tau / Fibers + 0.2f * Hash(k + 500);
            _strands.Add(new Strand
            {
                Fiber = true,
                Angle = a,
                Seed = Hash(k + 520),
                Length = 1.8f + 0.8f * Hash(k + 540),
                RootWidth = 0.014f,
                TipWidth = 0.008f,
                Stiffness = 1.4f,
                Rest = new Vector3(Mathf.Cos(a) * 0.3f, -1f, Mathf.Sin(a) * 0.3f).Normalized(),
                Pos = new Vector3[32],
                Prev = new Vector3[32],
            });
        }
        if (HollowMoon)
        {
            foreach (var strand in _strands)
            {
                strand.Length *= HollowMoonScale;
                if (strand.Arm) strand.Rest = new Vector3(Mathf.Cos(strand.Angle), -0.46f, Mathf.Sin(strand.Angle)).Normalized();
            }
            return;
        }

        // Her light: smooth all round her, as a bulb's, from her bell's heart. It casts shadows (soft, from a light the size
        // of her heart), so the reef's walls, rocks, kelp and creatures stand out against it and what lies behind them stays
        // dark; her own bell and strands cast none. A faint glow round the bell keeps what swims right beside her from going
        // black.
        _light = new OmniLight3D
        {
            LightColor = Glow, LightEnergy = BulbEnergy, OmniRange = BulbRange, OmniAttenuation = Falloff, OmniShadowMode = OmniLight3D.ShadowMode.DualParaboloid,
            ShadowEnabled = InkDeep.Game.Settings.ViewOptions.Shadows, ShadowBias = 0.06f, ShadowNormalBias = 1.2f,
            LightSize = 0.3f, ShadowBlur = 1f, LightSpecular = 0.1f, Position = new Vector3(0f, LightHeight, 0f),
        };
        _halo = new OmniLight3D { LightColor = Glow, LightEnergy = 0.5f, OmniRange = 3f, OmniAttenuation = 1.6f, ShadowEnabled = false, Position = new Vector3(0f, LightHeight, 0f) };
        AddChild(_halo);
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--dbg-lantern="))
            {
                // Verification: her light's strength factor and falloff ("6,0.8").
                var parts = arg["--dbg-lantern=".Length..].Split(',');
                _dbgEnergy = float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                if (parts.Length > 1)
                {
                    _light.OmniAttenuation = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                    _dbgFalloff = true;
                }
            }
        AddChild(_light);
        var sphere = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 };
        var shieldMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/plane_bubble.gdshader"), RenderPriority = 3 };
        shieldMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("tint"), new Color(0.75f, 0.92f, 1f));
        _shieldFilm = new BubbleFilm(sphere, shieldMaterial);
        _shield = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_shield);
        // Pearl Diver's charge: the light she gathers to throw, the same lantern as her bubbles (one substance).
        _chargeMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_shot.gdshader"), RenderPriority = 3 };
        _chargeOrb = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _chargeMaterial, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_chargeOrb);
        PaperActorCanvas.Track(_chargeOrb);
        _splatter = new InkDeep.Game.Fx.FxParticles(640, additive: false) { TopLevel = true, CanvasCombat = true };
        AddChild(_splatter);
        _splatterGlow = new InkDeep.Game.Fx.FxParticles(256, additive: true) { TopLevel = true, CanvasCombat = true };
        AddChild(_splatterGlow);
        _inkMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.06f, 0.04f, 0.12f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    /// <summary>The dive (DESIGN-TOPDOWN §4.6): how far below her swim plane she has sunk, and how far she has turned
    /// apex-down (0 upright, 1 head-first).</summary>
    public float DiveDepth { get; set; }
    public float DiveTurn { get; set; }

    /// <summary>
    /// A hit on her (the way it travelled; how much of her max health it took): the corruption it drove into her splatters
    /// off her bell on the side it struck, like blood — dark ink drops flung back out toward what hit her and spreading,
    /// sinking a little as they slow, a few violet-edged motes among them and a puff of ink mist.
    /// </summary>
    public void Splatter(System.Numerics.Vector2 hit, float share)
    {
        var way = new Vector3(-hit.X, 0f, -hit.Y);
        if (way.LengthSquared() < 1e-6f)
        {
            float a = _splatRng.RandfRange(0f, Mathf.Tau);
            way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
        way = way.Normalized();
        int n = Mathf.Clamp(Mathf.RoundToInt(SplatterPerHealth * share), 3, 120);
        Spray(way, n, Mathf.Clamp(share * 4f, 0.4f, 1.6f), mist: true);
    }

    /// <summary>Drops of ink off her bell on one side (out that way), this many, this hard.</summary>
    void Spray(Vector3 way, int n, float force, bool mist)
    {
        var at = _body.GlobalPosition + Vector3.Up * 0.12f + way * BellRadius * Scale.X;
        var across = new Vector3(-way.Z, 0f, way.X);
        var ink = new Color(0.12f, 0.03f, 0.2f, 1f);
        var inkFade = new Color(0.36f, 0.12f, 0.6f, 0f);
        var violet = new Color(0.9f, 0.5f, 1.5f, 1f);
        for (int i = 0; i < n; i++)
        {
            // Out from the wound, fanning wide across it and up a little; the first drops the fastest.
            var dir = (way + across * _splatRng.RandfRange(-0.9f, 0.9f) + Vector3.Up * _splatRng.RandfRange(-0.2f, 0.6f)).Normalized();
            float speed = _splatRng.RandfRange(1.5f, 5f) * force * (i < n / 4 ? 1.3f : 1f);
            float size = _splatRng.RandfRange(0.08f, 0.2f) * (0.8f + 0.3f * force);
            _splatter.Emit(at + dir * 0.05f, dir * speed, _splatRng.RandfRange(0.55f, 1.05f), size, size * 0.3f, ink, inkFade, drag: 3.2f, buoyancy: -0.7f);
            // A smaller drop just behind it on the same way: the splash's streak.
            _splatter.Emit(at, dir * speed * 0.75f, _splatRng.RandfRange(0.4f, 0.7f), size * 0.55f, size * 0.15f, ink, inkFade, drag: 3.2f, buoyancy: -0.7f);
            if (i % 2 == 0)
                _splatterGlow.Emit(at, dir * speed * 0.8f, _splatRng.RandfRange(0.25f, 0.5f), size * 0.6f, 0.01f, violet, inkFade, drag: 4f);
        }
        if (!mist) return;
        for (int i = 0; i < 2 + n / 12; i++)
            _splatter.Emit(at, way * _splatRng.RandfRange(0.3f, 0.8f) * force + Vector3.Up * 0.2f, _splatRng.RandfRange(0.7f, 1.1f), 0.2f, 0.5f * force,
                new Color(0.12f, 0.05f, 0.2f, 0.35f), new Color(0.3f, 0.12f, 0.5f, 0f), drag: 2f, buoyancy: 0.2f);
    }

    /// <summary>Murklings clinging to her drink her light: ink oozes off her bell where each one clings, as fast as it drains her.</summary>
    void SyncDrains(PlaneWorld world, float h)
    {
        float maxHp = Mathf.Max(world.Run.MaxHp, 1f);
        foreach (var m in world.Murklings)
        {
            if (!m.Alive || !m.Clinging) continue;
            float rate = SplatterPerHealth * world.MurklingDrainRate(m) / maxHp;
            if (_splatRng.Randf() >= rate * h) continue;
            var way = new Vector3(m.ClingOffset.X, 0f, m.ClingOffset.Y);
            Spray(way.LengthSquared() > 1e-6f ? way.Normalized() : Vector3.Right, 1, 0.35f, mist: false);
        }
    }

    /// <summary>The shield turned a hit away: it wobbles.</summary>
    public void ShieldRipple() => _ripple = 1f;

    /// <summary>She threw a volley of light bubbles (how many): her bell gives up a little of its light.</summary>
    public void Spend(float bubbles) => _reserve = Mathf.Max(0f, _reserve - SpendPerBubble * Mathf.Max(bubbles, 1f));

    /// <summary>A hard stroke now (the dive's first contraction).</summary>
    public void Kick()
    {
        _phase = 0f;
        _amp = 1f;
    }

    /// <summary>
    /// Moves her with the world (the dive moves the new level back to the origin): the bell and her trailing strands,
    /// redrawn at once, so the frame that moves the world shows her where she is (no frame drawn at the old place).
    /// </summary>
    public void Shift(Vector3 by)
    {
        Position += by;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_glow"), new Vector4(GlobalPosition.X, GlobalPosition.Y, GlobalPosition.Z, GlowRadius));
        foreach (var s in _strands)
        {
            for (int i = 0; i < s.Pos.Length; i++)
            {
                s.Pos[i] += by;
                s.Prev[i] += by;
            }
            s.Anchor += by;
            s.LastAnchor += by;
        }
        _lastCentre += by;
        // Her dash's afterimages (top level: the world's own place) move with it, and the next is laid on from where the
        // last now lies, not strewn back across the jump.
        foreach (var (ghost, _) in _ghosts) ghost.GlobalPosition += by;
        for (int i = 0; i < _paperGhosts.Count; i++)
        {
            var (pose, life) = _paperGhosts[i];
            pose.Origin += by;
            _paperGhosts[i] = (pose, life);
        }
        DrawPaperGhosts();
        if (_lastGhost is { } last) _lastGhost = last with { Origin = last.Origin + by };
        var camera = GetViewport().GetCamera3D();
        if (camera != null) DrawStrands(camera.GlobalPosition);
    }

    /// <summary>The player she was last drawn for: a new level brings a new one, and its timers start afresh.</summary>
    PlaneBody? _drawnFor;

    /// <summary>
    /// Prism Pearl (PlanePrism.cs): which of the deep and the pale one beside her this view draws (0 the deep, 1 the pale;
    /// −1: herself). Those are shown only while her light is split, smaller, in their colour, their light unshadowed
    /// and the floor's glow left to her.
    /// </summary>
    public int Part { get; init; } = -1;
    /// <summary>The Part that is her double (Cast-Off Light, PlaneDouble.cs): shown while she has one, still, in her own light.</summary>
    public const int Double = 2;
    /// <summary>
    /// The title's save slots: a jelly of the save drawn as herself, wearing her own look on this bell alone (Wear), her
    /// light unshadowed and no warm pool cast on the floor (that is the game's own Clementine's). Lit 1 shines; 0 is
    /// switched off like a lamp: her light out, her bell and strands dim.
    /// </summary>
    public bool Puppet { get; init; }
    public float Lit = 1f;
    /// <summary>
    /// Whether her bell casts its light round her (her glow: the bulb, its halo, the warm pool under her). False in the
    /// crossover (PlaneOptions.Glow): her bell still shines, but her beam is her light.
    /// </summary>
    public bool CastsLight = true;
    /// <summary>Her glow's strength (PlaneWorld.AuraPower): her light's brightness and, less, its reach.</summary>
    public float Aura = 1f;
    Color? _ownGlow;

    /// <summary>A jelly's look on this bell and its strands only (not the shared colours every other view follows).</summary>
    public void Wear(InkDeep.Core.Saves.JellyLook look)
    {
        // (Its colours its light's, as every jelly's: HerColor.Of; only its gonads' shape is its own.)
        var (body, light, glow, tips) = InkDeep.Game.Fx.HerColor.Of(look);
        _ownGlow = glow;
        var b = new Vector4(body.R, body.G, body.B, 1f);
        var l = new Vector4(light.R, light.G, light.B, 1f);
        bool tipsSet = true;
        int gonads = Mathf.Max(0, System.Array.IndexOf(InkDeep.Core.Saves.JellyNames.Symbols, look.Gonads));
        PaintBell("own_body", b);
        PaintBell("own_light", l);
        _strandMaterial.SetShaderParameter("own_body", b);
        _strandMaterial.SetShaderParameter("own_light", l);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("own_tips"), new Vector4(tips.R, tips.G, tips.B, tipsSet ? 1f : 0f));
        PaintBell(InkDeep.Game.Fx.SN.Of("own_gonads"), gonads);
    }

    Color GlowNow => _ownGlow ?? Glow;

    /// <summary>How far she is split now (0 whole → 1), and the shade this one wears (herself: the gold).</summary>
    float _prism;
    public float LumenScale { get; private set; } = 1f;
    Color PrismColour => Part switch { 0 => CombatView.LightOf(PrismHue.Deep), 1 => CombatView.LightOf(PrismHue.Pale), _ => CombatView.LightOf(PrismHue.Gold) };

    public void Sync(PlaneWorld world, float alpha, float dt)
    {
        _time += dt;
        float h = Mathf.Min(dt, 0.05f);
        var p = world.Player;
        SyncGhosts(p.IsDashing && !Puppet && Part != Double, dt);
        SetArm(world.Options.Adventure ? world.ArmLength : AdventureTuning.ArmBase);
        // A new level's body: its jet, dash and hurt timers start from zero, which must not read as a stroke or a hit.
        if (!ReferenceEquals(p, _drawnFor))
        {
            _drawnFor = p;
            LumenScale = world.BodyScale;
            _lastJet = p.JetTimer;
            _lastDash = p.DashTimer;
            _lastHurt = p.HurtTimer;
        }
        LumenScale = Mathf.Lerp(LumenScale, world.BodyScale, 1f - Mathf.Exp(-10f * dt));
        var at = System.Numerics.Vector2.Lerp(p.PrevPosition, p.Position, alpha);
        _prism = world.PrismOpen;
        if (Part == Double)
        {
            Visible = world.Double is not null;
            if (world.Double is not { } left)
            {
                _strandsReady = false;
                return;
            }
            at = left.Position;
        }
        else if (Part >= 0)
        {
            // The deep or the pale one: only while her light is split, where it swims, growing out of her as she splits.
            Visible = world.Prism;
            if (!Visible)
            {
                _strandsReady = false;
                return;
            }
            var part = world.PrismParts[Part];
            at = System.Numerics.Vector2.Lerp(part.PrevPosition, part.Position, alpha);
        }
        else if (world.Prism)
        {
            // Herself, split: the gold one, at the triangle's front corner.
            at = System.Numerics.Vector2.Lerp(world.PrismLead.PrevPosition, world.PrismLead.Position, alpha);
        }
        // Split, all three are smaller; the deep and the pale come out of her (from nothing to their size).
        float size = Mathf.Lerp(1f, PrismTuning.Size, _prism);
        Scale = Vector3.One * LumenScale * (Part == Double ? Mathf.Max(world.Double!.Shown, 0.02f) : Part >= 0 ? PrismTuning.Size * Mathf.Clamp(_prism * 1.6f, 0.05f, 1f) : size);
        var vel = Part == Double ? Vector2.Zero : new Vector2(p.Velocity.X, p.Velocity.Y);
        float speed = vel.Length();
        float pace = Mathf.Clamp(speed / Mathf.Max(world.CruiseSpeed, 0.1f), 0f, 1.6f);

        // The beat. A jet or a dash starts a contraction at once (input overrides pulse timing); otherwise the pulse
        // runs slow and shallow at rest (breathing) and quicker and deeper with speed.
        bool jet = p.JetTimer > _lastJet + 0.05f, dash = p.DashTimer > _lastDash + 0.05f, hit = p.HurtTimer > _lastHurt + 0.05f;
        _lastJet = p.JetTimer;
        _lastDash = p.DashTimer;
        _lastHurt = p.HurtTimer;
        float beatBefore = _phase;
        if ((jet || dash) && _phase > 0.3f) _phase = 0f;
        bool burst = p.JetTimer > 0f || p.IsDashing || DiveDepth > 0f;
        float ampTarget = burst ? 1f : 0.42f + 0.45f * Mathf.Min(pace, 1f);
        _amp = Mathf.Lerp(_amp, ampTarget, 1f - Mathf.Exp(-4f * h));
        _phase = Mathf.PosMod(_phase + h * (burst ? 1.8f : 0.6f + 0.8f * Mathf.Min(pace, 1.3f)), 1f);
        if (_phase < beatBefore) Beats++;
        float before = _pulse;
        _pulse = Mathf.Lerp(_pulse, Contraction(_phase) * _amp, 1f - Mathf.Exp(-25f * h));
        // Tide Pulse: her bell draws in hard before each of its waves and snaps open as the wave leaves.
        _pulse = Mathf.Max(_pulse, InkDeep.Core.Plane.PushTuning.Contraction(p.PushTime, p.PushLength));
        float pulseRate = h > 0f ? (_pulse - before) / h : 0f;
        _hurt = hit ? 1f : Mathf.MoveToward(_hurt, 0f, h * 2.2f);
        _inkGhost = Mathf.MoveToward(_inkGhost, p.DashInvulnerableTimer > 0f ? 1f : 0f, h * 10f);

        // The lean: the apex leads into the swim on a critically damped spring; at rest she tips a little toward where
        // she aims (curiosity).
        // Swimming she tips almost onto her side (about 70° at her cruise), apex first, as a jelly swims.
        Vector2 leanTarget = speed > 0.05f ? vel / speed * Mathf.Min(Mathf.Sqrt(pace) * 1.22f, 1.38f) : new Vector2(p.Aim.X, p.Aim.Y) * 0.07f;
        const float w = 6f;
        _leanVel += ((leanTarget - _lean) * w * w - _leanVel * 2f * w) * h;
        _lean += _leanVel * h;

        // Idle drift: once she settles she bobs gently (~1 m) on the swim plane; each stroke lifts her a touch.
        _idle = Mathf.MoveToward(_idle, speed < 0.6f ? 1f : 0f, h * 1.2f);
        float ease = _idle * _idle * (3f - 2f * _idle);
        float bob = 0.5f * Mathf.Sin(_time * 1.1f) * ease + 0.06f * _pulse;
        Position = new Vector3(at.X, LevelMap.SwimBand + bob * (1f - DiveTurn) - DiveDepth, at.Y);
        // She turns to face her aim, her first gonad toward it (a turn about her axis: gonad 0 sits at 45° in the bell's
        // own frame), quickly but not in a snap.
        if (p.Aim.LengthSquared() > 1e-6f)
        {
            float target = Mathf.Pi * 0.25f - Mathf.Atan2(p.Aim.Y, p.Aim.X);
            // (Whirling, she is wherever her turning has her: eased, she would trail behind it.)
            _spin = p.WhirlPhase != WhirlPhase.None ? target : Mathf.LerpAngle(_spin, target, 1f - Mathf.Exp(-AimTurn * h));
        }
        float lean = _lean.Length();
        var tilt = lean > 1e-4f ? new Basis(new Vector3(_lean.Y, 0f, -_lean.X) / lean, lean) : Basis.Identity;
        _body.Basis = tilt * new Basis(Vector3.Up, _spin);
        // Bounced off Drippus Prime: squashed flat against it for a moment, then stretched along her flight, she flips
        // once as she tumbles away.
        if (p.TumbleTimer > 0f)
        {
            float k = 1f - p.TumbleTimer / DrippusTuning.Tumble;
            var along = new Vector3(p.TumbleDir.X, 0f, p.TumbleDir.Y);
            var across = new Vector3(-along.Z, 0f, along.X);
            float stretch = k < 0.15f ? 1f - 0.4f * Mathf.Sin(k / 0.15f * Mathf.Pi) : 1f + 0.3f * Mathf.Sin((k - 0.15f) / 0.85f * Mathf.Pi);
            var frame = new Basis(along, Vector3.Up, across);
            var squash = frame * Basis.FromScale(new Vector3(stretch, 1f / Mathf.Sqrt(stretch), 1f / Mathf.Sqrt(stretch))) * frame.Transposed();
            _body.Basis = new Basis(across, Mathf.Tau * Mathf.SmoothStep(0f, 1f, k)) * squash * _body.Basis;
        }
        // Diving, she turns head-first (apex down), leaning south so the camera sees her turn.
        if (DiveTurn > 0f) _body.Basis = new Basis(Vector3.Right, -DiveTurn * Mathf.Pi * 0.85f) * _body.Basis;
        // (0.334.0) Hurt, her bell flinches: it draws in at once (most at about a tenth of a second) and opens again
        // as the hurt fades (_hurt 1 → 0 over ~0.45 s).
        if (_hurt > 0f) _body.Basis = _body.Basis.Scaled(Vector3.One * (1f - HurtShrink * Mathf.Sin(Mathf.Pi * Mathf.Sqrt(1f - _hurt))));

        PaintBell(InkDeep.Game.Fx.SN.Of("pulse"), _pulse);
        // Covered, the outline comes quickly; uncovered, it lingers a moment.
        _outline = Mathf.MoveToward(_outline, Covered ? 1f : 0f, h * (Covered ? 8f : 3f));
        _outlineMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("pulse"), _pulse);
        float shown = _outline * _outline * (3f - 2f * _outline);
        _outlineMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("shown"), shown);
        if (_paperBell is not null) _paperBell.Outline = shown;
        PaintBell(InkDeep.Game.Fx.SN.Of("wave"), _phase < 0.55f ? _phase / 0.55f : 1.3f);
        PaintBell(InkDeep.Game.Fx.SN.Of("hurt"), _hurt);
        PaintBell(InkDeep.Game.Fx.SN.Of("ink"), _inkGhost);
        _reserve = Mathf.Min(1f, _reserve + Rekindle * h);
        // Clinging murklings drink her glow (each a little); never dark.
        float drunk = 1f - 0.1f * world.Clingers - 0.03f * world.LesserClingers;
        _breath = Mathf.Lerp(_breath, (0.85f + 0.15f * _reserve) * Mathf.Max(drunk, 0.65f), 1f - Mathf.Exp(-8f * h));
        PaintBell(InkDeep.Game.Fx.SN.Of("breath"), _breath * (0.35f + 0.65f * _life));
        SyncVitals(world, h);
        // (Going out for good at the end, her light has its own way: _life.)
        if (!Puppet && !world.Defeated) _dark = Mathf.MoveToward(_dark, world.Options.BeamOnly && !world.BeamOn && Part != Double ? 1f : 0f, h * 5f);
        PaintBell(InkDeep.Game.Fx.SN.Of("dark"), _dark);
        PaintBell(InkDeep.Game.Fx.SN.Of("lamp"), world.Options.BeamOnly ? 1f - _dark : 0f);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("dark"), _dark);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("hurt"), _hurt);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("ink"), _inkGhost);
        // Farther and brighter in the dark depths (the lantern): in the Shallows a supplement to the sun, in the Trench and
        // the Abyss about three times as strong, reaching the floor of the canyons she swims over. It always falls off as a
        // lamp's does, bright round her and dimming steadily with distance, never an even disc: what lies deeper or farther
        // is darker, so the reef keeps its depth in her light.
        float deep = Mathf.Clamp((Lantern - 1f) / 0.85f, 0f, 1f);
        _light.OmniRange = BulbRange * Mathf.Sqrt(Lantern);
        if (!_dbgFalloff) _light.OmniAttenuation = Mathf.Lerp(Falloff, FalloffDeep, deep);
        // Her light is her life (docs/LIGHT-AND-GRAPH.md §2.1): it dims as her HP falls, and goes out with it.
        float life = world.Defeated ? 0f : Mathf.Clamp(world.Player.Hp / Mathf.Max(world.Run.MaxHp, 1f), 0f, 1f);
        float lampLife = world.Options.SwitchableLight && !world.Defeated ? 1f : LifeGlow(life);
        _life = Mathf.Lerp(_life, lampLife, 1f - Mathf.Exp(-(world.Defeated ? 1.5f : 6f) * h));
        _light.OmniRange = world.Options.SwitchableLight ? world.Aura.Range : _light.OmniRange * (0.7f + 0.3f * _life);
        _light.LightEnergy = BulbEnergy * _dbgEnergy * Mathf.Pow(Lantern, 1.8f) * (0.94f + 0.12f * _pulse) * (0.7f + 0.3f * _breath) * _life;
        if (world.Options.SwitchableLight) _light.LightEnergy *= world.LampPower * LightTuning.GlowShare;
        _light.LightColor = GlowNow.Lerp(PrismColour, _prism).Lerp(new Color(1f, 0.3f, 0.55f), _hurt * 0.5f);
        // The other two of a split, and the title's save slots: lighter lanterns, unshadowed (her own casts the reef's shadows).
        if (Part >= 0 || Puppet)
        {
            _light.ShadowEnabled = false;
            _light.LightEnergy *= 0.5f;
        }
        _halo.LightColor = _light.LightColor;

        if (speed > 0.3f) _across = new Vector3(-vel.Y, 0f, vel.X) / speed;
        _calm = Mathf.Lerp(_calm, 1f - 0.85f * Mathf.Min(pace, 1f), 1f - Mathf.Exp(-3f * h));
        SyncRitual(world, h);
        StepStrands(h, pulseRate, hit);
        var camera = GetViewport().GetCamera3D();
        if (camera != null) DrawStrands(camera.GlobalPosition);
        SyncInk(world);
        if (Part < 0) SyncDrains(world, h);
        if (camera != null)
        {
            _splatter.Tick(dt, camera.GlobalBasis);
            _splatterGlow.Tick(dt, camera.GlobalBasis);
        }
        SyncShield(p, h, camera);
        SyncCharge(p, world.ChargeTime);
        if (Part < 0 && !Puppet) SyncGlowPool(world);
    }

    /// <summary>
    /// Her glow on the reef beneath her (reef_surface.gdshaderinc, rs_her_glow): where the bell is, how wide the warm pool
    /// is (3 m), and how strong; the pool fades as she turns head-down into a dive.
    /// </summary>
    void SyncGlowPool(PlaneWorld world)
    {
        var at = GlobalPosition;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_glow"), new Vector4(at.X, at.Y, at.Z, GlowRadius));
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_glow_strength"), CastsLight ? (1f - 0.5f * DiveTurn) * (0.9f + 0.1f * _pulse) : 0f);
    }

    const float GlowRadius = 3f;

    /// <summary>
    /// The ritual on her: she takes on the touched pearl's colours, pattern and glow like a chameleon, holds them, and
    /// lets them go in the burst. Her strands reach for any pearl near her (the nearer the harder) and, through the
    /// ritual, for the pearl circling her, until it shatters.
    /// </summary>
    void SyncRitual(PlaneWorld world, float h)
    {
        PlanePearl? ritual = null;
        PlanePearl? nearest = null;
        float best = 6f;
        var her = new System.Numerics.Vector2(GlobalPosition.X, GlobalPosition.Z);
        foreach (var q in world.Pearls)
        {
            if (q.Taken) continue;
            if (q.Absorbing) ritual = q;
            else
            {
                float d = System.Numerics.Vector2.Distance(q.Position, her);
                if (d < best)
                {
                    best = d;
                    nearest = q;
                }
            }
        }
        float pull = 0f;
        if (ritual is not null)
        {
            if (_wearing != ritual.ItemId && world.Run.Catalog is { } catalog && catalog.TryGet(ritual.ItemId, out var item) && item.Pearl is { } look)
            {
                _wearing = ritual.ItemId;
                foreach (var (name, i) in new[] { ("mimic_c0", 0), ("mimic_c1", 1), ("mimic_c2", 2) })
                {
                    var c = Color.FromHtml(look.Colors[Mathf.Min(i, look.Colors.Count - 1)]);
                    PaintBell(name, c);
                    if (i < 2) _strandMaterial.SetShaderParameter(name, c);
                }
                PaintBell(InkDeep.Game.Fx.SN.Of("mimic_icon"), (int)look.Icon);
            }
            float k = Mathf.Clamp(ritual.Ritual / PearlRitual.Mimic, 0f, 1f);
            _mimic = k * k * (3f - 2f * k);
            if (ritual.Ritual < PearlRitual.ShatterAt)
            {
                pull = 1f;
                _pullAt = RitualAt(GlobalPosition, ritual.Ritual);
            }
        }
        else
        {
            if (_wearing is null) _mimic = Mathf.MoveToward(_mimic, 0f, h / 0.35f);
            if (nearest is not null)
            {
                float k = 1f - best / 6f;
                pull = 0.7f * k * k;
                _pullAt = new Vector3(nearest.Position.X, LevelMap.SwimBand + 0.25f, nearest.Position.Y);
            }
        }
        _pull = Mathf.MoveToward(_pull, pull, h * (pull > _pull ? 3f : 6f));
        _burst = Mathf.MoveToward(_burst, 0f, h / 0.45f);
        // Prism Pearl: split, each wears its own shade of her light (the pearl's look, worn as in the ritual).
        float mimic = _mimic;
        if (_prism > 0f)
        {
            var c = PrismColour;
            PaintBell(InkDeep.Game.Fx.SN.Of("mimic_c0"), c.Darkened(0.35f));
            PaintBell(InkDeep.Game.Fx.SN.Of("mimic_c1"), c);
            PaintBell(InkDeep.Game.Fx.SN.Of("mimic_c2"), c.Lightened(0.45f));
            PaintBell(InkDeep.Game.Fx.SN.Of("mimic_pattern"), 7);
            _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("mimic_c0"), c.Darkened(0.2f));
            _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("mimic_c1"), c.Lightened(0.3f));
            mimic = Mathf.Max(mimic, _prism);
            // The ritual's colours are put back when it next wears a pearl.
            _wearing = null;
        }
        PaintBell(InkDeep.Game.Fx.SN.Of("mimic"), mimic);
        PaintBell(InkDeep.Game.Fx.SN.Of("burst"), _burst);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("mimic"), mimic);
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("burst"), _burst);
        // The pulse of light: her glow flares far out and falls back.
        _light.LightEnergy *= (1f + 4f * _burst + 0.4f * _mimic) * Dim;
        _light.OmniRange *= (1f + 0.8f * _burst) * (0.4f + 0.6f * Dim);
        _halo.LightEnergy = 0.5f * Mathf.Pow(Lantern, 1.2f) * (1f + 2f * _burst) * Dim;
        // Switched off like a lamp (the title's save slots): her light all but out, her bell and strands dim.
        // (A puppet lit shines a little brighter than she swims, so the one chosen stands out from those switched off.)
        float lit = Mathf.Clamp(Lit, 0f, 1f), on = Puppet ? 1.35f : 1f;
        _light.LightEnergy *= Mathf.Lerp(0.03f, Puppet ? 1.6f * on : 1f, lit);
        _halo.LightEnergy *= lit * on * on;
        _light.LightEnergy *= Aura;
        _light.OmniRange *= 0.55f + 0.45f * Aura;
        _halo.LightEnergy *= Mathf.Min(Aura, 1f);
        _light.Visible = _halo.Visible = CastsLight || Puppet;
        PaintBell(InkDeep.Game.Fx.SN.Of("glow"), Mathf.Lerp(0.28f, on, lit));
        _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("glow"), Mathf.Lerp(0.2f, on, lit));
    }

    public override void _ExitTree()
    {
        if (!Puppet) RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("her_glow_strength"), 0f);
    }

    /// <summary>
    /// Her gonads and her rim are only hers, always whole, never a gauge: her health and her pearl's charge are on the
    /// HUD (0.228.0: the title's and the loading screens' worlds, not adventures, showed her health on them).
    /// </summary>
    void SyncVitals(PlaneWorld world, float h)
    {
        _points = Mathf.MoveToward(_points, 0f, h * 3f);
        PaintBell(InkDeep.Game.Fx.SN.Of("points"), _points);
        PaintBell(InkDeep.Game.Fx.SN.Of("health"), 1f);
        PaintBell(InkDeep.Game.Fx.SN.Of("charge"), -1f);
        PaintBell(InkDeep.Game.Fx.SN.Of("snuff"), 0f);
    }

    /// <summary>Bubble Shield: it swells round her, shimmers, wobbles when it turns a hit, and flickers before it goes.</summary>
    void SyncShield(PlaneBody p, float h, Camera3D? camera)
    {
        _shieldShown = Mathf.MoveToward(_shieldShown, p.ShieldTimer > 0f ? 1f : 0f, h * 7f);
        _ripple = Mathf.MoveToward(_ripple, 0f, h * 4f);
        _shield.Visible = _shieldShown > 0.01f;
        if (!_shield.Visible) return;
        _shieldFilm.Show(_shield, PlanarEffects.PickupsActive(camera));
        float flicker = p.ShieldTimer is > 0f and < 0.7f ? 0.55f + 0.45f * Mathf.Sin(_time * 38f) : 1f;
        float wobble = 0.1f * _ripple * Mathf.Sin(_time * 30f);
        float r = 1.05f * (0.55f + 0.45f * _shieldShown);
        _shield.Scale = new Vector3(r * (1f + wobble), r * (1f - wobble), r * (1f + wobble)) * (1f + 0.025f * Mathf.Sin(_time * 4f));
        _shield.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), _shieldShown * flicker);
        _shield.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("rainbow"), 0.35f + 0.4f * _ripple);
    }

    /// <summary>Pearl Diver: the pearl grows in front of her as she charges it, and shimmers once it is full.</summary>
    void SyncCharge(PlaneBody p, float fullTime)
    {
        _chargeOrb.Visible = p.Charge > 0f;
        if (!_chargeOrb.Visible) return;
        float k = Mathf.Clamp(p.Charge / fullTime, 0f, 1f);
        bool full = k >= 1f;
        float size = PlaneCombatTuning.ShotRadius * (1f + (PlaneCombatTuning.ChargeSize - 1f) * k) * 1.3f * (full ? 1f + 0.07f * Mathf.Sin(_time * 14f) : 1f);
        var aim = new Vector3(p.Aim.X, 0f, p.Aim.Y);
        _chargeOrb.Position = aim * (BellRadius + 0.25f + size) + Vector3.Down * 0.1f;
        // The mote's glow reaches well past its core: a quad several times the throw's size.
        _chargeOrb.Scale = Vector3.One * size * 4f;
        _chargeOrb.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("lantern"), 0.3f + 0.6f * k * k + (full ? 0.15f * Mathf.Sin(_time * 14f) : 0f));
        _chargeOrb.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("warmth"), full ? 0.6f : 0.3f * k);
        _chargeOrb.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("seed"), 1.7f);
    }

    /// <summary>How many times her bell has begun to close (LostSwarmView: one of her family answers in her rhythm).</summary>
    public int Beats { get; private set; }

    /// <summary>The contraction over one beat: a quick squeeze, then a slow relax that overshoots into a slight flare.</summary>
    static float Contraction(float phase)
    {
        if (phase < 0.3f)
        {
            float k = phase / 0.3f;
            return k * k * (3f - 2f * k);
        }
        float r = (phase - 0.3f) / 0.7f;
        return Mathf.Exp(-3.5f * r) * Mathf.Cos(1.25f * Mathf.Pi * r);
    }

    static float Hash(int k) => Mathf.PosMod(Mathf.Sin(k * 78.233f + 1.7f) * 43758.547f, 1f);

    // ───────────────────────── the bell ─────────────────────────

    /// <summary>How far the margin reaches at an angle: sixteen lappets with notches between.</summary>
    static float Scallop(float a, float u) => 1f + 0.05f * (Mathf.Pow(Mathf.Abs(Mathf.Cos(8f * a)), 0.6f) - 0.6f) * Mathf.Pow(u, 6f);

    /// <summary>A point of the resting bell: u from the apex (0) to the margin (1), which drops vertically like a skirt.</summary>
    static Vector3 BellPoint(float u, float a)
    {
        float rho = BellRadius * (1f - Mathf.Pow(1f - u, 1.6f)) * Scallop(a, u);
        float y = BellHeight * Mathf.Pow(Mathf.Max(Mathf.Cos(u * Mathf.Pi / 2f), 0f), 0.8f);
        return new Vector3(rho * Mathf.Cos(a), y, rho * Mathf.Sin(a));
    }

    /// <summary>The margin at an angle under a contraction, matching the bell shader's vertex().</summary>
    static Vector3 MarginAt(float a, float pulse)
    {
        float rho = BellRadius * Scallop(a, 1f) * (1f - 0.25f * pulse);
        return new Vector3(rho * Mathf.Cos(a), -0.04f * pulse, rho * Mathf.Sin(a));
    }

    internal static ArrayMesh BakeBell(int rings = 26, int segments = 112)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= rings; i++)
        for (int j = 0; j <= segments; j++)
        {
            float u = (float)i / rings, a = (float)j / segments * Mathf.Tau;
            Vector3 point = BellPoint(u, a);
            float us = Mathf.Max(u, 0.02f);
            Vector3 du = BellPoint(Mathf.Min(us + 0.01f, 1f), a) - BellPoint(us - 0.01f, a);
            Vector3 da = BellPoint(us, a + 0.01f) - BellPoint(us, a - 0.01f);
            st.SetNormal(i == 0 ? Vector3.Up : da.Cross(du).Normalized());
            st.SetUV(new Vector2(u, (float)j / segments));
            st.SetUV2(new Vector2(point.X, point.Z) / BellRadius);
            st.AddVertex(point);
        }
        for (int i = 0; i < rings; i++)
        for (int j = 0; j < segments; j++)
        {
            int a = i * (segments + 1) + j, b = a + segments + 1;
            st.AddIndex(a);
            st.AddIndex(b);
            st.AddIndex(b + 1);
            st.AddIndex(a);
            st.AddIndex(b + 1);
            st.AddIndex(a + 1);
        }
        return st.Commit();
    }

    // ───────────────────────── the strands ─────────────────────────

    /// <summary>Each oral arm's length, as a share of the sim's arm.</summary>
    static readonly float[] ArmShares = { 1f, 0.82f, 0.94f };

    /// <summary>
    /// Her oral arms: three long ribbons of thin cloth from round her mouth, a little different in length about the sim's
    /// arm (it grows with every skill point she spends). A new length is taken up over a few strokes, the chains easing
    /// out to it.
    /// </summary>
    void SetArm(float length)
    {
        if (!_strands.Exists(s => s.Arm))
        {
            for (int k = 0; k < ArmShares.Length; k++)
            {
                float a = k * Mathf.Tau / ArmShares.Length;
                _strands.Insert(k, new Strand
                {
                    Arm = true,
                    Angle = a,
                    Seed = Hash(k + 60),
                    RootWidth = 0.34f,
                    TipWidth = 0.12f,
                    Stiffness = 2.2f,
                    Rest = new Vector3(Mathf.Cos(a) * 0.35f, -1f, Mathf.Sin(a) * 0.35f).Normalized(),
                    Pos = new Vector3[40],
                    Prev = new Vector3[40],
                });
            }
            _strandsReady = false;
        }
        int i = 0;
        foreach (var s in _strands)
            if (s.Arm) s.Length = length * ArmShares[i++];
    }

    Vector3 AnchorOf(Strand s, Transform3D body) => body * (s.Arm
        ? new Vector3(Mathf.Cos(s.Angle) * 0.08f, 0.12f + 0.05f * _pulse, Mathf.Sin(s.Angle) * 0.08f)
        : MarginAt(s.Angle, _pulse));

    void StepStrands(float dt, float pulseRate, bool hit)
    {
        var body = _body.GlobalTransform;
        Vector3 axis = body.Basis.Y.Normalized();
        foreach (var s in _strands)
        {
            s.LastAnchor = s.Anchor;
            s.Anchor = AnchorOf(s, body);
        }
        // First frame, or a jump (a new room): lay the strands out at rest.
        if (!_strandsReady || body.Origin.DistanceTo(_lastCentre) > 3f)
        {
            foreach (var s in _strands)
            {
                Vector3 dir = (body.Basis * s.Rest).Normalized();
                for (int i = 0; i < s.Pos.Length; i++) s.Pos[i] = s.Prev[i] = s.Anchor + dir * s.Seg * i;
                s.LastAnchor = s.Anchor;
            }
            _strandsReady = true;
        }
        _lastCentre = body.Origin;
        if (hit)
        {
            // Hurt: the tentacles whip outward.
            foreach (var s in _strands)
            {
                Vector3 out_ = (s.Anchor - body.Origin).Normalized();
                for (int i = 1; i < s.Pos.Length; i++) s.Prev[i] -= out_ * 0.05f * i / (s.Pos.Length - 1);
            }
        }

        _accum += dt;
        // (At most MostStrandSteps a frame: a slow frame drops the rest rather than piling up more work.)
        int steps = Mathf.Min((int)(_accum / Step), MostStrandSteps);
        _accum = steps == MostStrandSteps ? 0f : _accum - steps * Step;
        float drag = Mathf.Exp(-5f * Step);
        for (int n = 0; n < steps; n++)
        {
            _strandTime += Step;
            float k = (n + 1f) / steps;
            for (int si = 0; si < _strands.Count; si++)
            {
                var s = _strands[si];
                Vector3 anchor = s.LastAnchor.Lerp(s.Anchor, k);
                Vector3 rest = (body.Basis * s.Rest).Normalized();
                int count = s.Pos.Length;
                float seg = s.Seg;
                s.Pos[0] = s.Prev[0] = anchor;
                for (int i = 1; i < count; i++)
                {
                    float f = (float)i / (count - 1);
                    // Each strand relaxes toward its resting curve (out, then drooping toward the tip)...
                    Vector3 shape = (rest - axis * f * 0.6f).Normalized();
                    Vector3 acc = (anchor + shape * seg * i - s.Pos[i]) * s.Stiffness * _calm;
                    // ...sways in a slow current, more toward the tip...
                    float t = _strandTime;
                    acc += new Vector3(
                        Mathf.Sin(t * 0.7f + i * 0.4f + si * 1.7f),
                        0.35f * Mathf.Sin(t * 1.1f + si * 2.3f + i * 0.2f),
                        Mathf.Cos(t * 0.55f + i * 0.33f + si * 0.9f)) * 0.7f * f * (0.4f + 0.6f * _calm);
                    // ...resists kinking (a strand bends in long curves, never folds)...
                    if (i >= 2) acc += (s.Pos[i - 1] * 2f - s.Pos[i - 2] - s.Pos[i]) * 20f;
                    // ...and each stroke pushes water out behind the bell, carrying the strands with it.
                    acc -= axis * pulseRate * 0.6f * f;
                    // A pearl near her draws her strands toward it, like a magnet, the nearer the harder.
                    if (_pull > 0.001f)
                    {
                        Vector3 to = _pullAt - s.Pos[i];
                        float d = to.Length();
                        if (d > 0.05f) acc += to / d * _pull * 16f * f * Mathf.Min(d, 1.5f);
                    }
                    // Streaming behind her, each strand ripples in a travelling S-wave of its own.
                    acc += _across * Mathf.Sin(t * 3.2f - i * 0.55f + si * 0.8f) * 2.4f * f * (1f - _calm);
                    Vector3 v = (s.Pos[i] - s.Prev[i]) * drag;
                    s.Prev[i] = s.Pos[i];
                    s.Pos[i] += v + acc * Step * Step;
                }
                // Keep the length: each node follows the one before. Some of the correction's speed is kept, so the
                // strands swing through turns instead of snapping.
                for (int i = 1; i < count; i++)
                {
                    Vector3 d = s.Pos[i] - s.Pos[i - 1];
                    float len = d.Length();
                    Vector3 want = s.Pos[i - 1] + (len > 1e-6f ? d / len : rest) * seg;
                    s.Prev[i] += (want - s.Pos[i]) * 0.9f;
                    s.Pos[i] = want;
                }
            }
        }
    }

    /// <summary>Each strand as a ribbon turned to face the camera, oral arms first so the tentacles lie over them.</summary>
    void DrawStrands(Vector3 eye)
    {
        // Under her bell the strands are hidden (only where they come out past its rim do they show).
        var bell = _body.GlobalTransform;
        if (!HollowMoon)
        {
            _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("bell_centre"), bell.Origin);
            _strandMaterial.SetShaderParameter(InkDeep.Game.Fx.SN.Of("bell_radius"), BellRadius * bell.Basis.Scale.X);
        }
        // The Moon reads one colour per ribbon. Share each pair of vertices across its neighbouring segments.
        bool indexed = HollowMoon && _paperRibbons;
        int need = 0, indexCount = 0;
        foreach (var st in _strands)
        {
            int faces = (st.Pos.Length - 1) * 6;
            need += indexed ? st.Pos.Length * 2 : faces;
            if (indexed) indexCount += faces;
        }
        if (_strandAt.Length != need)
        {
            _strandAt = new Vector3[need];
            _strandColour = new Color[need];
            _strandUv = new Vector2[need];
            _strandUv2 = new Vector2[need];
        }
        if (_paperRibbons && _ribbonPlane.Length != need)
        {
            _ribbonPlane = new Vector2[need];
            _ribbonDepth = new float[need * (PaperActorCanvas.Requested ? 3 : 1)];
        }
        if (indexed && _moonRibbonIndices.Length != indexCount)
        {
            _moonRibbonIndices = new int[indexCount];
            int first = 0, index = 0;
            foreach (var strand in _strands)
            {
                for (int i = 0; i + 1 < strand.Pos.Length; i++)
                {
                    int left = first + i * 2;
                    _moonRibbonIndices[index++] = left;
                    _moonRibbonIndices[index++] = left + 1;
                    _moonRibbonIndices[index++] = left + 3;
                    _moonRibbonIndices[index++] = left;
                    _moonRibbonIndices[index++] = left + 3;
                    _moonRibbonIndices[index++] = left + 2;
                }
                first += strand.Pos.Length * 2;
            }
        }
        int v = 0;
        for (int strand = 0; strand < _strands.Count; strand++)
        {
            var s = _strands[strand];
            var points = s.Pos;
            int count = points.Length;
            // The fringe barely there (an accent), the arm as its shader has it.
            var color = new Color(1f, 1f, 1f, s.Arm || s.Fiber ? 1f : 0.16f);
            var kind = new Vector2(s.Arm ? 1f : s.Fiber ? 2f : 0f, s.Seed);
            Vector3 lastL = default, lastR = default;
            float turn = 0f;
            for (int i = 0; i < count; i++)
            {
                float f = (float)i / (count - 1);
                float width = RibbonWidth(s, f, out turn) * (HollowMoon ? HollowMoonScale : 1f);
                Vector3 tangent = points[Mathf.Min(i + 1, count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector3 side = tangent.Cross(eye - points[i]);
                side = side.LengthSquared() > 1e-10f ? side.Normalized() : Vector3.Right;
                Vector3 l = points[i] - side * width * 0.5f, r = points[i] + side * width * 0.5f;
                if (indexed)
                {
                    Vertex(l, f, 0f);
                    Vertex(r, f, 1f);
                }
                else if (i > 0)
                {
                    float f0 = (float)(i - 1) / (count - 1);
                    Vertex(lastL, f0, 0f);
                    Vertex(lastR, f0, 1f);
                    Vertex(r, f, 1f);
                    Vertex(lastL, f0, 0f);
                    Vertex(r, f, 1f);
                    Vertex(l, f, 0f);
                }
                lastL = l;
                lastR = r;
            }

            void Vertex(Vector3 at, float along, float across)
            {
                // (Red carries how face-on the twist is there: the shader shades the turned-away part.)
                _strandColour[v] = new Color(turn, color.G, color.B, color.A);
                _strandUv[v] = new Vector2(along, across);
                _strandUv2[v] = kind;
                if (_paperRibbons)
                {
                    _ribbonPlane[v] = new Vector2(at.X, at.Z);
                    if (PaperActorCanvas.Requested)
                    {
                        _ribbonDepth[v * 3] = at.Y;
                        _ribbonDepth[v * 3 + 1] = kind.X;
                        _ribbonDepth[v * 3 + 2] = kind.Y;
                    }
                    else _ribbonDepth[v] = at.Y;
                }
                _strandAt[v++] = at;
            }
        }
        _strandMesh.ClearSurfaces();
        if (need == 0) return;
        Mesh.ArrayFormat ribbonFormat = 0;
        if (_paperRibbons)
        {
            _strandArrays[(int)Mesh.ArrayType.Vertex] = _ribbonPlane;
            _strandArrays[(int)Mesh.ArrayType.Custom0] = _ribbonDepth;
            ribbonFormat = PaperActorCanvas.Requested
                ? PaperActorCanvas.HeightAndStyle
                : PlanarEffects.HeightChannelFormat;
            Vector3 low = _strandAt[0], high = low;
            foreach (var point in _strandAt)
            {
                low = low.Min(point);
                high = high.Max(point);
            }
            var bounds = new Aabb(low, high - low).Grow(0.01f);
            if (PaperActorCanvas.Requested)
                bounds = bounds.Expand(new Vector3(low.X, low.Z, 0f)).Expand(new Vector3(high.X, high.Z, 0f));
            _strandMesh.CustomAabb = bounds;
        }
        else
        {
            _strandArrays[(int)Mesh.ArrayType.Vertex] = _strandAt;
            _strandArrays[(int)Mesh.ArrayType.Custom0] = default(Variant);
        }
        _strandArrays[(int)Mesh.ArrayType.Index] = indexed ? Variant.From(_moonRibbonIndices) : default;
        _strandArrays[(int)Mesh.ArrayType.Color] = _strandColour;
        _strandArrays[(int)Mesh.ArrayType.TexUV] = _strandUv;
        _strandArrays[(int)Mesh.ArrayType.TexUV2] = _strandUv2;
        _strandMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _strandArrays, flags: ribbonFormat);
    }

    float RibbonWidth(Strand strand, float along, out float twist)
    {
        // The same frilled ribbon pinches edge-on in swimming, reaching, and its afterimage.
        twist = 1f;
        if (strand.Arm)
        {
            float drift = 0.9f * Mathf.Sin(along * 5f + _time * 0.7f + strand.Seed * 6f);
            float angle = along * Mathf.Pi * 4f + drift + _time * 0.6f + strand.Angle * 2f;
            twist = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle)), 0.6f);
        }
        // (Her beam off, a tentacle's tip is all of it that shines: it swells enough to be seen.)
        float bead = strand.Fiber ? TipBead * _dark * Mathf.SmoothStep(0.88f, 0.97f, along) : 0f;
        return Mathf.Lerp(strand.RootWidth, strand.TipWidth, along) * (0.15f + 0.85f * twist) + bead;
    }

    // ───────────────────────── ink ─────────────────────────

    void SyncInk(PlaneWorld world)
    {
        while (_ink.Count < world.Clouds.Count)
        {
            var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1f, Height = 1.2f }, MaterialOverride = _inkMaterial };
            GetParent().AddChild(m);
            _ink.Add(m);
        }
        for (int i = 0; i < _ink.Count; i++)
        {
            // The dash leaves no ink now: her light bursts instead (CombatView.DashBurst). The cloud stays in the sim.
            bool used = false;
            _ink[i].Visible = used;
            if (!used) continue;
            var c = world.Clouds[i];
            float k = c.Life / c.MaxLife;
            _ink[i].GlobalPosition = new Vector3(c.Position.X, LevelMap.SwimBand, c.Position.Y);
            _ink[i].Scale = Vector3.One * c.Radius * (1.3f - 0.3f * k);
        }
    }
}
