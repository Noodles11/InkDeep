using System.Linq;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Combat on screen: everyone's shots (her bubbles, Queen Clam's pearls, the pufferlings' needles), pearls and the shop's
/// stands. (The pufferlings themselves are PufferlingView; the way on is the level's shaft, drawn by the level.)
/// </summary>
public partial class CombatView : Node3D
{
    readonly List<MeshInstance3D> _shots = new();
    readonly List<PlanarEffectBatch.Mark> _paperTracers = new();
    PlanarEffectBatch? _tracerBatch;
    ArrayMesh? _paperNeedle, _paperOrb;
    ShaderMaterial? _paperNeedleMaterial, _paperEnemyBolt;
    readonly Dictionary<ShaderMaterial, ShaderMaterial> _paperOrbs = new();

    ShaderMaterial PaperOrb(ShaderMaterial source)
    {
        if (_paperOrbs.TryGetValue(source, out var material)) return material;
        material = (ShaderMaterial)source.Duplicate();
        material.SetShaderParameter("paper_vertices", true);
        _paperOrbs.Add(source, material);
        return material;
    }

    static ArrayMesh NeedleSheet()
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector2(0f, 0.6f), new Vector2(0.15f, -0.6f), new Vector2(-0.15f, -0.6f) };
        arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(0.5f, 0f), Vector2.One, Vector2.Down };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUse2DVertices);
        return mesh;
    }
    readonly List<Node3D> _pearls = new();
    /// <summary>The shells lying in the reef: each a silver nautilus (NautilusShell), lying as it fell — turned at random
    /// in every axis — turning slowly about its own tilt, bobbing a little on the swim band.</summary>
    readonly Dictionary<PlaneShell, (MeshInstance3D Mesh, Basis Lie, Vector3 Spin, float Phase, MeshInstance3D Halo)> _shells = new();
    /// <summary>(0.372.0) The shells in her beam: one flashes as a lumen does when her beam finds it, and again only once it has
    /// been out of it.</summary>
    readonly HashSet<PlaneShell> _shellsInBeam = new();
    static readonly Color ShellFlash = new(0.9f, 0.93f, 1f);
    /// <summary>A shell's size on the plane (across, metres).</summary>
    public const float ShellSize = 0.62f;
    /// <summary>
    /// A shell's size by its worth (docs/proposals/CROSSOVER.md §5.1): a cowrie small, a nautilus large and brighter.
    /// (One shell model for all four for now; each kind its own model comes with the ink look.)
    /// </summary>
    public static float ShellScale(ShellKind kind) => kind switch
    {
        ShellKind.Cowrie => 0.75f,
        ShellKind.Scallop => 1f,
        ShellKind.Conch => 1.3f,
        _ => 1.65f,
    };
    /// <summary>The soft glow round a shell lying in the reef (its radius).</summary>
    const float ShellHalo = 0.75f;
    readonly List<Node3D> _stands = new();
    /// <summary>The stands' price tags: shown only while Clementine is inside the shop.</summary>
    readonly List<Node3D> _prices = new();
    StandardMaterial3D? _heart;
    static ImageTexture? _tagTexture;
    readonly List<Poi> _shops = new();
    StandardMaterial3D _herShot = null!, _theirShot = null!;
    Mesh _needleMesh = null!;
    ShaderMaterial _needle = null!;
    /// <summary>Queen Clam's pearls are corruption (art rules in CLAUDE.md): glossy ink orbs, the royal one bigger with a violet ember.</summary>
    ShaderMaterial _clamPearl = null!, _royalPearl = null!, _inkDrop = null!;
    float _time;

    // Light bubbles (docs/archive/LIGHT-BUBBLES.md): every bubble of hers carries a lantern, glows in the water and lights the
    // swim layer round it; where one pops it leaves a bloom of light; merges pulse and chime; kills flare by merge count.
    /// <summary>A bubble's core brightness: dim and warm alone, ×1.35 per bubble merged in, capped below her bell's.</summary>
    public static float CoreLight(int bubbles) => Mathf.Min(BaseLight * Mathf.Pow(MergeGain, bubbles - 1), MaxLight);
    /// <summary>From her gold (one bubble) to white-gold (a full one).</summary>
    public static float Warmth(int bubbles) => Mathf.Clamp((bubbles - 1) / (float)(PlaneCombatTuning.BubbleCap - 1), 0f, 1f);
    const float BaseLight = 0.32f, MergeGain = 1.35f, MaxLight = 1f;
    /// <summary>The glow round a bubble: a fixed 0.8 m disc whose strength grows with merging, ≤ 0.4 of her halo.</summary>
    const float HaloRadius = 0.8f, HaloMin = 0.16f, HaloMax = 0.4f;
    /// <summary>Their light on the swim layer: radius in metres (never past 3, merged or not), strength as a share of hers.</summary>
    const float GroundRadius = 2.1f, GroundStrength = 0.45f;
    /// <summary>A light's strongest on the water (its share of her halo): high enough that a harder shot shines more.</summary>
    const float LightMax = 0.7f;
    /// <summary>A blast's flash on the water, against a bubble's (held under LightMax like every light).</summary>
    const float FlashGlow = 2.2f;
    /// <summary>Halos past this distance from her are off screen and not sent.</summary>
    const float LightReach = 25f;
    public const int MaxLights = 16;
    /// <summary>The pop: the lantern flares (×1.5) for 150 ms; the bloom it leaves fades over a second.</summary>
    const float FlareSeconds = 0.15f, FlareGain = 1.5f, BloomSeconds = 1f, BloomRadius = 1.5f;
    /// <summary>A merge pulses for 200 ms; a kill by a bubble of at least BigKill flashes the screen's edges.</summary>
    const float MergePulseSeconds = 0.2f;
    public const int BigKill = 6;

    /// <summary>A bubble merged here, into one of this many: the view pulses; the listener chimes (pitch climbing).</summary>
    public event System.Action<Vector3, int>? Merged;

    /// <summary>The swim-layer lights this frame, brightest first, for the post pass.</summary>
    public Vector4[] Lights { get; } = new Vector4[MaxLights];
    public int LightCount { get; private set; }
    sealed class Bloom
    {
        public System.Numerics.Vector2 At;
        public float Age, Life, Strength, Radius;
    }

    readonly List<Bloom> _blooms = new();
    readonly List<MeshInstance3D> _halos = new();
    /// <summary>
    /// Each shot of hers is a small lantern (docs/ADVENTURE.md §8): a real light on the reef round it, reaching farther and
    /// shining stronger the more damage the shot carries (LampReach and LampEnergy for a plain shot, × the square root of
    /// its share of one), breathing as it floats, gone when it pops.
    /// </summary>
    readonly List<OmniLight3D> _lamps = new();
    const float LampReach = 3.4f, LampEnergy = 1.1f, LampAbove = 0.35f;
    ShaderMaterial _halo = null!;
    readonly QuadMesh _haloQuad = new() { Size = new Vector2(2f, 2f) };
    /// <summary>Her bubbles as last drawn: where each was and how many it held (pops and kills look the bubble up).</summary>
    Dictionary<PlaneShot, (System.Numerics.Vector2 At, int Bubbles)> _seen = new(), _seenNext = new();
    readonly List<(System.Numerics.Vector2 At, float Strength, float Radius, Color? Colour)> _candidates = new();
    internal IReadOnlyList<(System.Numerics.Vector2 At, float Strength, float Radius, Color? Colour)> SurfaceLights => _candidates;

    public override void _Ready()
    {
        _halo = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/bubble_halo.gdshader"), RenderPriority = -1 };
        _needleMesh = PufferlingView.NeedleMesh();
        _needle = PufferlingView.NeedleMaterial();
        _herShot = Glow(new Color(1f, 0.85f, 0.65f));
        _bubble = new BubbleFilm(_unitSphere, new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/plane_bubble.gdshader") });
        _sparkMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_shot.gdshader"), RenderPriority = 2 };
        _tracerMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/passage_tracer.gdshader"), RenderPriority = 2 };
        _trails = new LightTrails();
        AddChild(_trails);
        _fireworks = new FxParticles(1024, additive: true) { CanvasCombat = true };
        AddChild(_fireworks);
        _dust = new MagicParticles(1536);
        AddChild(_dust);
        _ink = new MagicParticles(1536);
        AddChild(_ink);
        _afterimages = new FxParticles(1536, additive: true) { CanvasCombat = true };
        AddChild(_afterimages);
        _wake = new FxParticles(400, additive: false, FxParticles.Bubble()) { CanvasCombat = true };
        AddChild(_wake);
        _steam = new FxParticles(1536, additive: false) { CanvasCombat = true };
        AddChild(_steam);
        _steamBubbles = new FxParticles(768, additive: false, FxParticles.Bubble()) { CanvasCombat = true };
        AddChild(_steamBubbles);
        _theirShot = Glow(new Color(1f, 0.25f, 0.3f));
        var orb = GD.Load<Shader>("res://assets/shaders/corruption_orb.gdshader");
        _clamPearl = new ShaderMaterial { Shader = orb };
        _clamPearl.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("ember_color"), new Color(0.4f, 0.2f, 0.6f));
        _royalPearl = new ShaderMaterial { Shader = orb };
        _royalPearl.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("ember_color"), new Color(0.7f, 0.35f, 1f));
        // Drippus Prime's drops: pieces of its ink, glowing with its magenta ember.
        _inkDrop = new ShaderMaterial { Shader = orb };
        _inkDrop.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("ember_color"), BlightView.Kin.PrimeCore);

    }

    static StandardMaterial3D Glow(Color c) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = c,
        EmissionEnabled = true,
        Emission = c,
        EmissionEnergyMultiplier = 3f,
    };

    /// <summary>
    /// A light orb (a pickup that washes some of her corruption away): a bubble with a lantern of her light inside, like
    /// her old bubble shots, a soft halo round it and a little warm light on the world. size scales it (1 on the floor,
    /// larger on a shop stand).
    /// </summary>
    Node3D LightOrb(float size)
    {
        var node = new Node3D();
        var shell = new MeshInstance3D { Scale = Vector3.One * 0.34f * size, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _bubble.Show(shell, PlanarEffects.PickupsActive(GetViewport().GetCamera3D()));
        _standFilms.Add(shell);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lantern"), 0.85f);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("warmth"), 0.35f);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("rainbow"), 0.4f);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("wobble"), 0.35f);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("seed"), (float)GD.RandRange(0.0, 10.0));
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("hole"), new Vector4(0f, 1f, 0f, 0f));
        node.AddChild(shell);
        var halo = new MeshInstance3D { Mesh = _haloQuad, MaterialOverride = _halo, Scale = Vector3.One * 0.8f * size, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("strength"), 0.35f);
        var her = HerColor.Light;
        halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("color"), new Vector3(her.R, her.G, her.B));
        node.AddChild(halo);
        node.AddChild(new OmniLight3D { LightColor = her, LightEnergy = 0.9f * size, OmniRange = 2.8f * size, ShadowEnabled = false });
        return node;
    }

    /// <summary>A heart, flat, always facing the camera (billboard material).</summary>
    static ArrayMesh HeartMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 48;
        const float k = 0.026f;
        var centre = new Vector3(0f, 0.05f, 0f);
        Vector3 At(float t) => new(k * 16f * Mathf.Pow(Mathf.Sin(t), 3), k * (13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)), 0f);
        for (int i = 0; i < steps; i++)
        {
            float t0 = Mathf.Tau * i / steps, t1 = Mathf.Tau * (i + 1) / steps;
            st.SetNormal(Vector3.Back);
            st.AddVertex(centre);
            st.AddVertex(At(t1));
            st.AddVertex(At(t0));
        }
        return st.Commit();
    }

    static StandardMaterial3D HeartMaterial() => new()
    {
        AlbedoColor = new Color(0.95f, 0.15f, 0.25f),
        EmissionEnabled = true,
        Emission = new Color(1f, 0.25f, 0.3f),
        EmissionEnergyMultiplier = 1.3f,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>A pearl as drawn, on a stand or lying in the world (half again the old 0.42 m since 0.119.0).</summary>
    public const float PearlRadius = 0.63f;
    /// <summary>A price tag's size against its first (twice since 0.119.0, its price read at a glance).</summary>
    const float TagScale = 2f;

    /// <summary>A small price tag hanging on a string below the item.</summary>
    static Node3D PriceTag(string price)
    {
        var tag = new Node3D { Visible = false, Scale = Vector3.One * TagScale };
        var at = new Vector3(0.95f, -0.55f, 0.65f);
        // The string: from just under the item to the tag's hole.
        var hole = at + new Vector3(-0.42f, 0.03f, 0f);
        var from = new Vector3(0.2f, -0.3f, 0.15f);
        var line = new ImmediateMesh();
        line.SurfaceBegin(Mesh.PrimitiveType.Lines);
        line.SurfaceAddVertex(from);
        line.SurfaceAddVertex(hole);
        line.SurfaceEnd();
        tag.AddChild(new MeshInstance3D
        {
            Mesh = line,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.9f, 0.85f, 0.75f), NoDepthTest = true },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        tag.AddChild(new Sprite3D
        {
            Texture = _tagTexture ??= TagTexture(),
            PixelSize = 0.0125f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            Position = at,
        });
        tag.AddChild(new Label3D
        {
            Text = price,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            PixelSize = 0.0085f,
            FontSize = 40,
            OutlineSize = 0,
            Modulate = new Color(0.25f, 0.13f, 0.1f),
            NoDepthTest = true,
            RenderPriority = 2,
            Position = at + new Vector3(-0.05f, 0.01f, 0f),
        });
        return tag;
    }

    /// <summary>The tag card: rounded, cream, with a punched hole on the left and a scallop shell on the right.</summary>
    static ImageTexture TagTexture()
    {
        const int w = 96, h = 44;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0f, 0f, 0f, 0f));
        var card = new Color(0.98f, 0.93f, 0.82f);
        var edge = new Color(0.45f, 0.3f, 0.22f);
        var shell = new Color(1f, 0.72f, 0.6f);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            // Rounded rectangle with a 9 px radius, and a 1.5 px rim.
            float dx = Mathf.Max(Mathf.Max(9f - x, x - (w - 10f)), 0f), dy = Mathf.Max(Mathf.Max(9f - y, y - (h - 10f)), 0f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d > 9f) continue;
            float hole = new Vector2(x - 12f, y - h / 2f).Length();
            if (hole < 4f) continue;
            Color c = d > 7.5f || hole < 5.5f ? edge : card;
            // The shell: a fan of ribs, hinge at the bottom.
            var rel = new Vector2(x - 75f, y - 32f);
            float r = rel.Length(), ang = Mathf.Atan2(rel.X, -rel.Y);
            if (r < 16f && Mathf.Abs(ang) < 1.15f && rel.Y < 1f)
            {
                bool rib = Mathf.Abs(Mathf.Sin(ang * 4.5f)) < 0.18f || r > 14f;
                c = rib ? edge : shell;
            }
            if (new Rect2(70f, 31f, 10f, 4f).HasPoint(new Vector2(x, y))) c = shell;
            img.SetPixel(x, y, c);
        }
        return ImageTexture.CreateFromImage(img);
    }

    ISet<string>? _fresh;
    int _shopsOf;
    ItemCatalog? _standCatalog;

    /// <summary>A stand's goods, built when the stand appears.</summary>
    void AddStand(ShopStand stand)
    {
        var catalog = _standCatalog;
        var fresh = _fresh;
        var node = new Node3D { Position = new Vector3(stand.Position.X, LevelMap.SwimBand, stand.Position.Y) };
        if (stand.Kind is StandKind.Pearl or StandKind.Deal or StandKind.Shrine)
        {
            Color a = new(1f, 0.95f, 0.85f), b = new(0.8f, 0.85f, 1f);
            if (catalog is not null && catalog.TryGet(stand.ItemId, out var item) && item.Pearl is { } look)
            {
                a = new Color(look.Colors[0]);
                b = new Color(look.Colors[^1]);
            }
            node.AddChild(PaperScenery.Surface(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = PearlRadius, Height = 2f * PearlRadius, RadialSegments = 24, Rings = 12 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = a, EmissionEnabled = true, Emission = b, EmissionEnergyMultiplier = 1.4f, Roughness = 0.15f, Metallic = 0.3f, RimEnabled = true, Rim = 1f },
            }));
            node.AddChild(new OmniLight3D { LightColor = b.Lerp(Colors.White, 0.3f), LightEnergy = WorldPearlLight, OmniRange = WorldPearlReach, ShadowEnabled = false });
        }
        else if (stand.Kind == StandKind.LightBombs)
        {
            // A pack of light bombs: one bomb on its stand, as she drops them, still.
            var bomb = LightMote.Make();
            node.AddChild(bomb);
            LightMote.SetBomb(bomb, Vector3.Up * LightMote.Lift, 0f);
        }
        else
        {
            // The top-up: the very light orb the creatures leave, a little larger on its stand.
            node.AddChild(LightOrb(1.5f));
        }
        if (stand.Kind == StandKind.Pearl && fresh?.Contains(stand.ItemId) == true) node.AddChild(NewChip());
        var tag = PriceTag(stand.Kind == StandKind.Deal ? $"-{Mathf.RoundToInt(CrabTuning.Cut * 100f)}% HP" : stand.Price.ToString());
        node.AddChild(tag);
        _prices.Add(tag);
        AddChild(node);
        _stands.Add(node);
    }

    /// <param name="fresh">Pearls offered for the first time since an achievement unlocked them: they wear a NEW chip.</param>
    public void Show(PlaneWorld world, ItemCatalog? catalog, ISet<string>? fresh = null)
    {
        foreach (var sh in _shells.Values)
        {
            sh.Mesh.QueueFree();
            sh.Halo.QueueFree();
        }
        foreach (var st in _stands) st.QueueFree();
        _shells.Clear();
        _shellsInBeam.Clear();
        _stands.Clear();
        _standFilms.Clear();
        _prices.Clear();
        _shops.Clear();
        _shops.AddRange(world.Map.Pois.Where(p => p.Kind is PoiKind.Shop or PoiKind.CrabDeal or PoiKind.Shrine));
        _shopsOf = world.Map.Pois.Count;
        // The shop's goods float on their own (a clam room's pearl hangs still instead): pearls in their colours, the top-up a light
        // orb (as the creatures leave). Each hangs a little price tag on a string (its price and a shell), shown only while she is inside the shop.
        _fresh = fresh;
        _standCatalog = catalog;
        foreach (var stand in world.Stands) AddStand(stand);
        foreach (var s in _shots) s.QueueFree();
        foreach (var h in _halos) h.QueueFree();
        foreach (var l in _lamps) l.QueueFree();
        _trails.Clear();
        _fireworks.Clear();
        _dust.Clear();
        _ink.Clear();
        _steam.Clear();
        _steamBubbles.Clear();
        foreach (var q in _pearls) q.QueueFree();
        _shots.Clear();
        _halos.Clear();
        _lamps.Clear();
        _merges.Clear();
        ClearLights();
        _pearls.Clear();
        _catalog = catalog;
        _pearlBorn.Clear();
        _pearlLooks.Clear();
        foreach (var sh in _shards) sh.Mesh.QueueFree();
        _shards.Clear();
        foreach (var pearl in world.Pearls)
        {
            AddPearl(pearl, -10f);
            if (fresh?.Contains(pearl.ItemId) == true) _pearls[^1].AddChild(NewChip());
        }
    }

    /// <summary>A small mint "NEW" chip floating above a pearl newly unlocked by an achievement.</summary>
    static Label3D NewChip() => new()
    {
        Text = "NEW",
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        PixelSize = 0.012f,
        FontSize = 40,
        OutlineSize = 10,
        Modulate = new Color(0.44f, 0.89f, 0.76f),
        OutlineModulate = new Color(0.05f, 0.2f, 0.18f, 0.9f),
        NoDepthTest = true,
        Position = new Vector3(0f, 1f, 0f),
    };

    ItemCatalog? _catalog;
    /// <summary>When each pearl appeared (a boss's reward floats down from above).</summary>
    readonly List<float> _pearlBorn = new();
    /// <summary>Each world pearl's own material (its look, and how pale its ritual has left it) and its light.</summary>
    readonly List<(ShaderMaterial? Look, OmniLight3D Light)> _pearlLooks = new();
    /// <summary>Shells and pearls take on a purple outline where her light falls on them (lit_outline, 0.204.0).</summary>
    static ShaderMaterial? _litOutline;
    static ShaderMaterial LitOutline => _litOutline ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/lit_outline.gdshader") };
    static void Outline(GeometryInstance3D mesh, float light) => mesh.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lit"), Mathf.Clamp(light, 0f, 1f));

    /// <summary>Where her bell is now (the absorbing ritual circles it).</summary>
    public Vector3 HerAt;

    sealed class Shard
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Material = null!;
        public Vector3 Velocity, Spin;
        public float Age;
    }

    readonly List<Shard> _shards = new();
    const float ShardSeconds = 0.4f;

    /// <summary>
    /// The ritual's end: the pale, emptied pearl shatters into pieces that tumble outward and dissolve, with a few
    /// glints of what light was left in it. Tinted (0.255.0): a crystal shattering, its shards and glints its colour.
    /// </summary>
    public void ShatterPearl(Vector3 at, Color? tint = null)
    {
        var prism = new PrismMesh { Size = new Vector3(0.16f, 0.2f, 0.1f) };
        for (int i = 0; i < 11; i++)
        {
            var dir = _fireworks.RandDir();
            var material = new StandardMaterial3D
            {
                AlbedoColor = tint is { } t ? t.Darkened(0.4f) with { A = 0.95f } : new Color(0.9f, 0.9f, 0.92f, 0.95f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                EmissionEnabled = true,
                Emission = tint ?? new Color(1f, 0.95f, 0.88f),
                EmissionEnergyMultiplier = tint is null ? 0.5f : 2f,
                Roughness = 0.15f,
                Metallic = 0.3f,
                RimEnabled = true,
            };
            var mesh = new MeshInstance3D { Mesh = prism, MaterialOverride = material, Position = at + dir * 0.15f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            mesh.Scale = Vector3.One * _fireworks.RandRange(0.6f, 1.3f);
            AddChild(mesh);
            _shards.Add(new Shard { Mesh = mesh, Material = material, Velocity = dir * _fireworks.RandRange(1.8f, 3.6f), Spin = _fireworks.RandDir() * 12f });
        }
        var glint = tint is { } c ? c.Lerp(Colors.White, 0.3f) * 1.3f : new Color(1.3f, 1.25f, 1.15f);
        for (int i = 0; i < 18; i++)
            _fireworks.Emit(at, _fireworks.RandDir() * _fireworks.RandRange(1f, 3f), _fireworks.RandRange(0.25f, 0.5f), 0.06f, 0.01f, glint, glint with { A = 0f }, drag: 3f);
    }

    /// <summary>The ritual's climax round her: a strong pulse of light, like an explosion, and a bloom on the water.</summary>
    public void RitualBurst(Vector3 at)
    {
        var flat = new System.Numerics.Vector2(at.X, at.Z);
        AddBloom(flat, 2.2f, 1.1f, 3f);
        LightBurst(flat, 3.2f);
    }
    const float PearlFall = 1.4f, PearlFallHeight = 7f;
    /// <summary>A pearl lying in the world: its glow from within (pearl_common's glow) and the light it sheds round it.</summary>
    const float WorldPearlGlow = 0.55f, WorldPearlLight = 2.6f, WorldPearlReach = 8f;

    /// <summary>
    /// Every pearl floats slowly up and down (loose, on a stand, or over its clam's valve): how far above its rest it is
    /// now (m), Bob at most, once every 2π/BobRate seconds, each at its own phase.
    /// </summary>
    public static float PearlBob(float time, float phase) => PearlBobHeight * (0.5f + 0.5f * Mathf.Sin(time * PearlBobRate + phase));
    public const float PearlBobHeight = 0.3f, PearlBobRate = 0.9f;

    public IEnumerable<(PlanePearl Pearl, Vector3 At)> VisiblePearls(PlaneWorld world)
    {
        int count = System.Math.Min(_pearls.Count, world.Pearls.Count);
        for (int i = 0; i < count; i++)
            if (_pearls[i].IsVisibleInTree()) yield return (world.Pearls[i], _pearls[i].GlobalPosition);
    }

    /// <summary>How a shell lying near this point is turned right now (for its flight to the counter), if one is.</summary>
    public Basis? ShellLie(System.Numerics.Vector2 at)
    {
        Basis? best = null;
        float near = 1.5f;
        foreach (var (sh, view) in _shells)
        {
            float d = System.Numerics.Vector2.Distance(sh.Position, at);
            if (d >= near) continue;
            near = d;
            best = view.Mesh.GlobalBasis.Orthonormalized();
        }
        return best;
    }

    /// <summary>A pearl: glowing in its own colours, turning slowly.</summary>
    void AddPearl(PlanePearl pearl, float born)
    {
        var catalog = _catalog;
        {
            Color a = new(1f, 0.95f, 0.85f), b = new(0.8f, 0.85f, 1f);
            if (catalog is not null && catalog.TryGet(pearl.ItemId, out var item) && item.Pearl is { } look)
            {
                a = new Color(look.Colors[0]);
                b = new Color(look.Colors[^1]);
            }
            var node = new Node3D { Position = new Vector3(pearl.Position.X, LevelMap.SwimBand, pearl.Position.Y) };
            // Its own copy of the pearl's look (colours in its pattern), so its ritual can pale it alone.
            ShaderMaterial? look_ = catalog is not null && catalog.TryGet(pearl.ItemId, out var def) ? (ShaderMaterial)OctoShoots.Game.Fx.PearlMaterials.Get(def).Duplicate() : null;
            // Glowing from within, but not so much that it burns white: its colours in their pattern must read.
            look_?.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("glow"), WorldPearlGlow);
            node.AddChild(PaperScenery.Surface(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = PearlRadius, Height = 2f * PearlRadius, RadialSegments = 24, Rings = 12 },
                MaterialOverride = look_ is not null ? look_ : new StandardMaterial3D { AlbedoColor = a, EmissionEnabled = true, Emission = b, EmissionEnergyMultiplier = 1.4f, Roughness = 0.15f, Metallic = 0.3f, RimEnabled = true, Rim = 1f },
                MaterialOverlay = LitOutline,
            }));
            var light = new OmniLight3D { LightColor = b.Lerp(Colors.White, 0.3f), LightEnergy = WorldPearlLight, OmniRange = WorldPearlReach, ShadowEnabled = false };
            node.AddChild(light);
            AddChild(node);
            _pearls.Add(node);
            // A bought pearl begins its ritual at once: no fall.
            _pearlBorn.Add(pearl.Absorbing || pearl.Placed ? -10f : born);
            _pearlLooks.Add((look_, light));
        }
    }

    /// <summary>
    /// A bubble's pop, slowed from the real thing (a few milliseconds) so it reads at play speed: the film tears open at
    /// the struck point and the hole's rim sweeps across it in TearSeconds; as the rim passes, the film breaks off it in
    /// droplets that fling on outward, the chain running from the struck side to the far side, then fade in DropSeconds.
    /// </summary>
    const float TearSeconds = 0.09f, DropSeconds = 0.26f;
    const int Droplets = 22;

    sealed class PopFx
    {
        public Node3D Node = null!;
        public MeshInstance3D Shell = null!;
        public MeshInstance3D[] Drops = null!;
        /// <summary>Each droplet's place on the film (unit), when the rim reaches it, and the way it flies off.</summary>
        public Vector3[] DropAt = null!, DropVel = null!;
        public float[] DropBorn = null!;
        public Vector3 Impact;
        public float Radius, Age, Light;
    }

    /// <summary>The film's droplets: small, bright, fading on their own.</summary>
    static ShaderMaterial? _dropletMaterial;
    static ShaderMaterial DropletMaterial() => _dropletMaterial ??= new ShaderMaterial
    {
        Shader = new Shader
        {
            Code = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
instance uniform float fade = 1.0;
instance uniform float lantern = 0.0;
void fragment() {
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.5);
	ALBEDO = mix(mix(vec3(0.92, 0.98, 1.0), vec3(1.0, 0.86, 0.6), lantern), vec3(1.0, 0.97, 0.9), rim);
	ALPHA = clamp((0.55 + 0.45 * rim) * fade, 0.0, 1.0);
}",
        },
    };

    readonly List<PopFx> _pops = new();
    readonly SphereMesh _unitSphere = new() { Radius = 1f, Height = 2f, RadialSegments = 20, Rings = 10 };
    BubbleFilm _bubble = null!;
    readonly List<MeshInstance3D> _standFilms = new();
    /// <summary>Her shots of light: a camera-facing mote (light_shot.gdshader), their afterlight, and their fireworks.</summary>
    readonly QuadMesh _spark = new() { Size = Vector2.One };
    ShaderMaterial? _tracerMaterial;
    ShaderMaterial _sparkMat = null!;
    LightTrails _trails = null!;
    FxParticles _fireworks = null!;
    /// <summary>The magic particles a light burst throws up (falling back like dust) and a pearl's absorbing bursts out.</summary>
    MagicParticles _dust = null!;
    /// <summary>The corruption a hit knocks out of a creature (HitBurst): violet brackets.</summary>
    MagicParticles _ink = null!;
    /// <summary>The light her shots shed as they fly (afterimage bursts), and Pistol Shrimp's cavitation bubbles in their wake.</summary>
    FxParticles _afterimages = null!, _wake = null!;
    /// <summary>The steam her light boils out of what it strikes (HitBurst): billows, and the bubbles bursting in them.</summary>
    FxParticles _steam = null!, _steamBubbles = null!;
    /// <summary>Per shot: when it next sheds a burst of light, and how many bounces it had left (a bounce glints).</summary>
    Dictionary<PlaneShot, (float Next, int Bounces)> _shed = new(), _shedNext = new();
    readonly RandomNumberGenerator _rng = new();

    /// <summary>
    /// The pearl's absorbing ends (it shatters into her): a burst of magic particles flung out from her all round, up a
    /// little, slowing in the water, twirling, and popping out.
    /// </summary>
    public void MagicBurst(Vector3 at)
    {
        for (int i = 0; i < 44; i++)
        {
            float a = i * Mathf.Tau / 44f + _dust.RandRange(-0.08f, 0.08f);
            var dir = new Vector3(Mathf.Cos(a), _dust.RandRange(-0.15f, 0.45f), Mathf.Sin(a)).Normalized();
            _dust.Emit(at + dir * 0.4f, dir * _dust.RandRange(3f, 6.5f), _dust.RandRange(0.7f, 1.15f), _dust.RandRange(0.12f, 0.22f), drag: 2.2f);
        }
    }

    /// <summary>
    /// Starburst Gland: a burst of her light, painterly rather than a bright disc. A small round smear of the picture on
    /// her plane where it went off (CameraRig.AddBlur, which TopDownMain lays), and a spray of magic particles — "+"
    /// and "*" in white and ecru — thrown up and out from it, twirling, then falling back like dust in the water.
    /// </summary>
    public void LightBurst(System.Numerics.Vector2 at, float radius)
    {
        var from = new Vector3(at.X, LevelMap.SwimBand, at.Y);
        int n = Mathf.Clamp((int)(16f + 8f * radius), 16, 40);
        for (int i = 0; i < n; i++)
        {
            float a = _dust.RandRange(0f, Mathf.Tau);
            var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var v = outward * _dust.RandRange(1.5f, 3.5f) * (0.6f + 0.25f * radius) + Vector3.Up * _dust.RandRange(2.5f, 5f);
            _dust.Emit(from + outward * 0.2f, v, _dust.RandRange(0.8f, 1.3f), _dust.RandRange(0.08f, 0.16f), gravity: 7f, drag: 1.4f);
        }
    }


    /// <summary>A shockwave's heart: a hard flash, gone in a blink (the wave itself is a ripple of the water, Swells).</summary>
    sealed class Shock
    {
        public Node3D Node = null!;
        public StandardMaterial3D Flash = null!;
        public MeshInstance3D Core = null!;
        public MeshInstance3D? Ring;
        public StandardMaterial3D? RingMaterial;
        public float Age, Reach, Life;
    }

    readonly List<Shock> _shocks = new();
    readonly TorusMesh _shockRing = new() { InnerRadius = 0.96f, OuterRadius = 1f, Rings = 48, RingSegments = 6 };

    /// <summary>
    /// Pistol Shrimp Claw: the bubble collapses with a bang. The water is shoved out in a ripple of hot air (the currents'
    /// and the dash's shimmer) racing to the blast's reach, with a hard flash at its heart and a bloom of light on the
    /// water. (Pearl Necklace's burst is the same, smaller.)
    /// </summary>
    public void Shockwave(System.Numerics.Vector2 at, float reach, float life = 0.38f, bool visibleRing = false)
    {
        AddBloom(at, 1.4f, 0.5f, Mathf.Min(reach, 4f));
        Swells?.AddRing(new Vector2(at.X, at.Y), 1.6f, reach / 2.6f, life + 0.2f, snap: 5f);
        var node = new Node3D { Position = new Vector3(at.X, LevelMap.SwimBand, at.Y) };
        AddChild(node);
        var flash = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = Colors.White,
        };
        var core = new MeshInstance3D { Mesh = _unitSphere, MaterialOverride = flash, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.AddChild(core);
        var shock = new Shock { Node = node, Flash = flash, Core = core, Reach = reach, Life = life };
        if (visibleRing)
        {
            shock.RingMaterial = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(1f, 0.8f, 0.43f, 0f),
            };
            shock.Ring = new MeshInstance3D
            {
                Mesh = _shockRing, MaterialOverride = shock.RingMaterial,
                Scale = Vector3.One * 0.15f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            node.AddChild(shock.Ring);
        }
        _shocks.Add(shock);
    }

    readonly Dictionary<PlaneShot, float> _merges = new();
    // The creatures' throws as corrupted lumens (0.254.0), and where each was last seen (for its impact when it goes).
    readonly List<MeshInstance3D> _corrupt = new();
    Dictionary<MurkShot, (System.Numerics.Vector2 At, System.Numerics.Vector2 Velocity, float Radius, bool Airborne)> _thrown = new(), _thrownNext = new();
    PlaneWorld? _thrownIn;
    static readonly Color CorruptRed = new(1f, 0.19f, 0.27f);

    /// <summary>
    /// The swim-layer lights for the post pass: every bubble of hers and every bloom still glowing, within reach of her,
    /// the brightest MaxLights of them (the rest glow on their own only). Strength never passes 0.4 of her halo.
    /// </summary>
    void SyncLights(PlaneWorld world, float dt)
    {
        for (int i = _blooms.Count - 1; i >= 0; i--)
        {
            var b = _blooms[i];
            b.Age += dt;
            if (b.Age >= b.Life)
            {
                _blooms.RemoveAt(i);
                continue;
            }
            float k = 1f - b.Age / b.Life;
            _candidates.Add((b.At, GroundStrength * b.Strength * k * k, b.Radius, HerColor.WeaponTint ?? HerColor.Light));
        }
        var her = world.Player.Position;
        int count = 0;
        foreach (var (at, strength, radius, _) in _candidates.Where(c => c.Strength > 0.005f && System.Numerics.Vector2.Distance(c.At, her) <= LightReach).OrderByDescending(c => c.Strength))
        {
            if (count == MaxLights) break;
            Lights[count++] = new Vector4(at.X, at.Y, radius, Mathf.Min(strength, LightMax));
        }
        LightCount = count;
    }

    /// <summary>
    /// A bubble popped here (on a mob, on rock, on another bubble, or where it hovered). toward: from its centre to where
    /// the film gave way, on the plane; the tear starts there, tipped a little up toward the camera.
    /// </summary>
    public void Pop(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 toward)
    {
        // Its neon afterimage drawn on to where it ended (a slower shot's: homing, a wave).
        if (toward.LengthSquared() > 1e-6f)
            _trails.Reach(new Vector3(at.X, LevelMap.SwimBand, at.Y), new Vector3(toward.X, 0f, toward.Y).Normalized(), null, HerColor.Light, 0f);
        // Her light, spent: the lantern flares and goes out, and leaves a bloom of light on the water for a second.
        int bubbles = BubblesNear(at, radius + 1.5f);
        if (bubbles > 0)
        {
            AddBloom(at, CoreLight(bubbles), BloomSeconds, BloomRadius);
            Firework(at, bubbles, toward);
            return;
        }
        var node = new Node3D { Position = new Vector3(at.X, LevelMap.SwimBand, at.Y) };
        AddChild(node);
        var impact = new Vector3(toward.X, 0.35f, toward.Y);
        impact = impact.LengthSquared() > 1e-6f ? impact.Normalized() : Vector3.Up;
        var shell = new MeshInstance3D { Scale = Vector3.One * radius, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _bubble.Show(shell, PlanarEffects.PickupsActive(GetViewport().GetCamera3D()));
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("hole"), new Vector4(impact.X, impact.Y, impact.Z, 0f));
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("wobble"), 0.6f);
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("seed"), (float)GD.RandRange(0.0, 10.0));
        shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("warmth"), Warmth(Mathf.Max(bubbles, 1)));
        node.AddChild(shell);
        var drops = new MeshInstance3D[Droplets];
        var place = new Vector3[Droplets];
        var vel = new Vector3[Droplets];
        var born = new float[Droplets];
        for (int i = 0; i < Droplets; i++)
        {
            // Spread over the film (a golden-angle spiral, jittered), each released when the hole's rim reaches it.
            float y = 1f - 2f * (i + 0.5f) / Droplets;
            float a = i * 2.39996f + (float)GD.RandRange(-0.3, 0.3);
            float r = Mathf.Sqrt(1f - y * y);
            var p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            float c = p.Dot(impact);
            born[i] = TearSeconds * (1f - c) * 0.5f;
            // Flung along the rim's sweep (away from the tear) and outward.
            var sweep = p * c - impact;
            sweep = sweep.LengthSquared() > 1e-6f ? sweep.Normalized() : p;
            vel[i] = (sweep * 1.1f + p * 0.7f) * radius * (6f + 3f * (float)GD.Randf());
            place[i] = p;
            drops[i] = new MeshInstance3D { Mesh = _unitSphere, MaterialOverride = DropletMaterial(), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            drops[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lantern"), bubbles > 0 ? 1f : 0f);
            node.AddChild(drops[i]);
        }
        _pops.Add(new PopFx { Node = node, Shell = shell, Drops = drops, DropAt = place, DropVel = vel, DropBorn = born, Impact = impact, Radius = radius, Light = bubbles > 0 ? CoreLight(bubbles) : 0f });
    }

    internal void EndShot(PlaneEvent e, System.Numerics.Vector2 from)
    {
        if (e.Type == PlaneEventType.FastShotImpact) TracerImpact(e.Position, e.Direction, hit: e.Size > 0f, from: from);
        else Pop(e.Position, e.Size * 1.7f, e.Direction);
    }

    /// <summary>
    /// A fast shot goes out: where it struck something (hit: rock, a creature, a pot) it bursts in a spray of sparks of
    /// its light thrown back off what it struck (0.149.0); where it only ran out, two motes of dust.
    /// </summary>
    /// <summary>
    /// The creatures' throws (MurkShots; the Hollow Moon's stay BlightView's ink) as corrupted lumens (0.254.0): a red
    /// lumen as big as the throw, drawn over her beam (light_mote's cut); one that drops at the end of its range dims as it
    /// falls. When one goes, its impact: her shot's, red and sized to it.
    /// </summary>
    void DrawThrows(PlaneWorld world, bool planar)
    {
        if (_thrownIn != world) _thrown.Clear();
        _thrownIn = world;
        _thrownNext.Clear();
        int n = 0;
        foreach (var s in world.MurkShots)
        {
            if (s.Life <= 0f || s.HollowMoon is not null) continue;
            if (n == _corrupt.Count)
            {
                var made = LightMote.Make();
                AddChild(made);
                _corrupt.Add(made);
            }
            var view = _corrupt[n++];
            LightMote.SelectMesh(view, planar);
            view.Visible = true;
            float drop = s.Airborne ? 0f : Mathf.Clamp(s.Fall / BlightTuning.ThrowFallSeconds, 0f, 1f);
            LightMote.SetCorrupt(view, new Vector3(s.Position.X, LevelMap.SwimBand + LightMote.Lift - drop * 0.6f, s.Position.Y),
                Mathf.Max(LightMote.LumenHeart, s.Radius), LightMote.Steady * (1f - 0.6f * drop));
            _thrownNext[s] = (s.Position, s.Velocity, s.Radius, s.Airborne);
        }
        for (int i = n; i < _corrupt.Count; i++) _corrupt[i].Visible = false;
        foreach (var (s, last) in _thrown)
            if (!_thrownNext.ContainsKey(s)) CorruptImpact(last.At, last.Velocity, last.Radius, hit: last.Airborne);
        (_thrown, _thrownNext) = (_thrownNext, _thrown);
    }

    /// <summary>
    /// A corrupted lumen goes out (0.254.0): her shot's impact (TracerImpact) in its red, sized to it. Where it struck
    /// (rock, her, a fish) a flash, a spray thrown back and sparks; where it only dropped to the sand, a few sparks.
    /// </summary>
    void CorruptImpact(System.Numerics.Vector2 at, System.Numerics.Vector2 velocity, float radius, bool hit)
    {
        float k = Mathf.Clamp(radius / PlaneCombatTuning.ShotRadius, 0.4f, 2.5f);
        var toward = velocity.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(velocity) : System.Numerics.Vector2.UnitX;
        var point = new Vector3(at.X, LevelMap.SwimBand + 0.035f, at.Y);
        var back = new Vector3(-toward.X, 0.2f, -toward.Y);
        int sparks = hit ? 6 : 3;
        if (hit)
        {
            _afterimages.Emit(point + Vector3.Up * 0.05f, Vector3.Zero, 0.07f, 0.5f * k, 0.15f * k, new Color(1.5f, 0.45f, 0.5f), CorruptRed with { A = 0f }, drag: 0f);
            Spray(at, -toward, 12, k, CorruptRed);
        }
        for (int i = 0; i < sparks; i++)
        {
            float a = _fireworks.RandRange(0f, Mathf.Tau);
            var dir = (back * 0.9f + new Vector3(Mathf.Cos(a), _fireworks.RandRange(0.1f, 0.6f), Mathf.Sin(a))).Normalized();
            _fireworks.Emit(point, dir * _fireworks.RandRange(2f, 5f) * Mathf.Sqrt(k), _fireworks.RandRange(0.12f, 0.25f), _fireworks.RandRange(0.05f, 0.09f) * k, 0.01f,
                CorruptRed.Lerp(Colors.White, 0.3f), CorruptRed.Darkened(0.4f) with { A = 0f }, drag: 6f);
        }
    }

    public void TracerImpact(System.Numerics.Vector2 at, System.Numerics.Vector2 toward, bool hit = false, System.Numerics.Vector2? from = null)
    {
        var point = new Vector3(at.X, LevelMap.SwimBand + 0.035f, at.Y);
        var back = new Vector3(-toward.X, 0.2f, -toward.Y);
        // Its neon afterimage drawn on to where it ended (0.219.0).
        if (from is { } f)
        {
            var c = HerColor.WeaponTint ?? (_world is { LightSet: true } ? BeamView.HandTint(_world) : HerColor.Light);
            _trails.Reach(point with { Y = LevelMap.SwimBand }, new Vector3(toward.X, 0f, toward.Y).Normalized(),
                new Vector3(f.X, LevelMap.SwimBand, f.Y), c.Lerp(new Color(1f, 0.95f, 0.84f), 0.3f), 0.9f);
        }
        if (hit)
        {
            // A real hit (0.219.0): a white flash where it struck, and neon streaks of its light thrown back toward her
            // in a narrow spray (the harder, the more), a few sparks besides.
            var colour = HerColor.WeaponTint ?? (_world is { LightSet: true } ? BeamView.HandTint(_world) : HerColor.Light);
            _afterimages.Emit(point + Vector3.Up * 0.05f, Vector3.Zero, 0.07f, 0.5f, 0.15f, new Color(1.5f, 1.4f, 1.25f), colour with { A = 0f }, drag: 0f);
            Splash(at, -toward, 1f, colour);
            AddBloom(at, 0.6f, 0.15f, 1f);
            return;
        }
        // (0.334.0) Run out: a small splash of its light, no motes of dust.
        Splash(at, -toward, 0.35f, HerColor.WeaponTint ?? HerColor.Light);
    }

    /// <summary>
    /// (0.334.0) Her shot splashes where it lands, like a drop striking water, in light: glowing streaks flung out in a
    /// wide fan back off what it struck (<paramref name="back"/>, on her plane), the straightest flying furthest, and a
    /// few short fat ones close in (k: the hit's strength, a plain hit's 1).
    /// </summary>
    void Splash(System.Numerics.Vector2 at, System.Numerics.Vector2 back, float k, Color colour)
    {
        if (back.LengthSquared() < 1e-6f) return;
        var dir = System.Numerics.Vector2.Normalize(back);
        var from = new Vector3(at.X, LevelMap.SwimBand + 0.25f, at.Y);
        var hot = colour.Lerp(Colors.White, 0.45f);
        int n = Mathf.Clamp(Mathf.RoundToInt(16f * Mathf.Sqrt(k)), 5, 28);
        for (int i = 0; i < n; i++)
        {
            // Across ±80°, the side ones slower: the fan of a splash, not a jet.
            float side = _rng.RandfRange(-1f, 1f);
            float angle = side * 1.4f;
            var d = new Vector2(dir.X, dir.Y).Rotated(angle);
            // (Flung 1–2.5 m: speed / drag.)
            float speed = _rng.RandfRange(8f, 18f) * (1f - 0.45f * Mathf.Abs(side)) * (0.7f + 0.3f * Mathf.Min(k, 2f));
            _trails.Streak(from, new Vector3(d.X, _rng.RandfRange(0.15f, 0.6f), d.Y) * speed, _rng.RandfRange(0.2f, 0.36f),
                _rng.RandfRange(0.08f, 0.14f) * Mathf.Clamp(Mathf.Sqrt(k), 0.7f, 1.4f), i % 3 == 0 ? hot : colour, drag: _rng.RandfRange(6f, 8f));
        }
        for (int i = 0; i < Mathf.Max(2, Mathf.RoundToInt(4f * k)); i++)
        {
            var d = new Vector2(dir.X, dir.Y).Rotated(_rng.RandfRange(-1.1f, 1.1f));
            _trails.Streak(from, new Vector3(d.X, _rng.RandfRange(0.3f, 0.8f), d.Y) * _rng.RandfRange(3f, 6f), _rng.RandfRange(0.18f, 0.28f),
                _rng.RandfRange(0.14f, 0.2f) * Mathf.Clamp(Mathf.Sqrt(k), 0.7f, 1.4f), hot, drag: 8f);
        }
    }

    /// <summary>
    /// Neon streaks of light thrown off a hit along <paramref name="toward"/> (on her plane) in a narrow spray, like a
    /// splatter: count of them for a plain hit, more for a harder one (k: the hit's strength, a plain shot's 1).
    /// </summary>
    public void Spray(System.Numerics.Vector2 at, System.Numerics.Vector2 toward, int count, float k, Color colour)
    {
        if (toward.LengthSquared() < 1e-6f) return;
        var dir = System.Numerics.Vector2.Normalize(toward);
        var from = new Vector3(at.X, LevelMap.SwimBand + 0.25f, at.Y);
        int n = Mathf.Clamp(Mathf.RoundToInt(count * Mathf.Sqrt(Mathf.Max(k, 0.3f))), 4, 30);
        var hot = colour.Lerp(Colors.White, 0.35f);
        for (int i = 0; i < n; i++)
        {
            // Narrow: most within ±10°, a few to ±22°.
            float spread = _rng.RandfRange(-1f, 1f);
            float angle = spread * spread * spread * 0.38f + _rng.RandfRange(-0.1f, 0.1f);
            var d = new Vector2(dir.X, dir.Y).Rotated(angle);
            SplatterStreak(from, new Vector3(d.X, _rng.RandfRange(0.05f, 0.35f), d.Y), k, i % 3 == 0 ? hot : colour);
        }
    }

    void SplatterStreak(Vector3 from, Vector3 heading, float strength, Color colour)
    {
        float speed = _rng.RandfRange(5f, 15f) * (0.8f + 0.25f * Mathf.Min(strength, 3f));
        float width = _rng.RandfRange(0.04f, 0.09f) * Mathf.Clamp(Mathf.Sqrt(strength), 0.8f, 1.6f);
        _trails.Streak(from, heading * speed, _rng.RandfRange(0.14f, 0.3f), width, colour, drag: _rng.RandfRange(5f, 9f));
    }

    internal void CoreSplatter(Vector3 primary, Vector3? second, float radius, bool triggered)
    {
        var ruby = new Color(1f, 0.19f, 0.27f);
        var gold = new Color(1f, 0.77f, 0.37f);
        int count = Mathf.Clamp(Mathf.RoundToInt(22f + radius * 9f), 24, 46);
        float start = _rng.RandfRange(0f, Mathf.Tau);
        for (int i = 0; i < count; i++)
        {
            float angle = start + (i + _rng.RandfRange(-0.3f, 0.3f)) * Mathf.Tau / count;
            var way = new Vector3(Mathf.Cos(angle), _rng.RandfRange(-0.15f, 0.22f), Mathf.Sin(angle));
            Color colour = (i % 3 == 0) == triggered ? gold : ruby;
            var from = i % 2 == 0 && second is { } pole ? pole : primary;
            SplatterStreak(from + way * radius * 0.12f, way, Mathf.Clamp(radius, 0.65f, 2.4f), colour);
        }
    }

    /// <summary>
    /// Her shot landed on a creature (its middle, its outline's radius, the way the shot flew, the hit's strength, 0.242.0):
    /// a small white-hot spark where it went in, gold at its edge, gone in about SparkLife (a few frames); a little bigger
    /// for a harder hit.
    /// </summary>
    public void Spark(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 dir, float k)
    {
        if (dir.LengthSquared() < 1e-6f) return;
        dir = System.Numerics.Vector2.Normalize(dir);
        // (On its surface where it went in, lifted clear of the shell, or the body hides it.)
        var entry = at - dir * radius;
        var colour = HerColor.WeaponTint ?? HerColor.Light;
        float size = SparkSize * Mathf.Clamp(0.75f + 0.35f * k, 0.75f, 1.5f);
        _afterimages.Emit(new Vector3(entry.X, LevelMap.SwimBand + 0.35f + radius * 0.6f, entry.Y), Vector3.Zero, SparkLife, size, size * 0.3f,
            new Color(1.8f, 1.65f, 1.4f), colour with { A = 0f }, drag: 0f);
    }

    /// <summary>A landed shot's spark: its size (m) and how long it lasts (s).</summary>
    const float SparkSize = 0.8f, SparkLife = 0.09f;

    /// <summary>
    /// Her light reached a new tier (0.226.0): a ring of it spreads from her to her glow's new reach and is gone within
    /// 0.6 s, with a soft bloom where she is. No damage, no words.
    /// </summary>
    public void TierBurst(System.Numerics.Vector2 at, float reach)
    {
        var colour = HerColor.WeaponTint ?? (_world is { LightSet: true } ? BeamView.HandTint(_world) : HerColor.Light);
        _trails.SpreadRing(new Vector3(at.X, LevelMap.SwimBand + 0.2f, at.Y), reach, colour.Lerp(Colors.White, 0.25f));
        AddBloom(at, 0.5f, 0.5f, 1.4f);
    }

    /// <summary>A shot's afterlight, from its pearls (LightTrails.Style).</summary>
    static LightTrails.Style TrailStyle(PlaneShot shot)
    {
        // Light painting (0.219.0): a neon line, straight as the shot flew, its afterimage gone within a fifth of a second.
        float jag = 0f, life = 1f, width = 0.5f;
        // A lance: straight, long, thin. A lure's wisp: softer and lingering. A fuse: crackling wide.
        if (shot.Pierce) { jag *= 0.35f; life *= 1.7f; width *= 0.75f; }
        if (shot.Homing) { jag *= 0.8f; life *= 1.25f; width *= 0.9f; }
        if (shot.Explosive) { jag *= 1.6f; width *= 1.15f; }
        if (shot.Boomerang) life *= 1.3f;
        if (shot.Charged > 0.25f) { width *= 1.4f; life *= 1.2f; }
        // Starfish Arm: as wide as it has grown.
        if (shot.Grow) width *= Mathf.Clamp(shot.Radius / Mathf.Max(shot.BaseRadius, 0.01f), 1f, 2.5f);
        // Her shot size: at this speed the afterlight is most of what is seen of a shot.
        width *= DrawnSize(shot);
        return new LightTrails.Style(jag, life, width, twin: shot.Wave, neon: true);
    }

    /// <summary>
    /// How big a shot is drawn for her shot size (her stat and her pearls; a Pearl Diver charge shows on its own):
    /// past its true share, so that even a small step is seen; 1 for a plain shot.
    /// </summary>
    static float DrawnSize(PlaneShot shot)
    {
        float size = shot.BaseRadius / PlaneCombatTuning.ShotRadius / (1f + (PlaneCombatTuning.ChargeSize - 1f) * shot.Charged);
        return Mathf.Clamp(Mathf.Pow(size, 1.5f), 0.5f, 3.2f);
    }

    /// <summary>Her light's colour in a shot: her own, or (Prism Pearl) the red, green or blue third of it.</summary>
    PlaneWorld? _world;

    /// <summary>
    /// Her shot's colour follows the visual override, then the prism, manual spectrum or pearl colours.
    /// </summary>
    internal Color ShotTint(PlaneShot shot, out bool tinted)
    {
        tinted = true;
        if (HerColor.WeaponTint is { } weaponTint) return weaponTint;
        if (shot.Hue != PrismHue.None) return LightOf(shot.Hue);
        if (_world is { LightSet: true }) return BeamView.HandTint(_world);
        if (shot.Light != LightHue.None) return OctoShoots.Game.Fx.LightColour.Beam(shot.Light, TopDownMain.ShowcaseOn);
        tinted = false;
        return HerColor.Light;
    }

    public static Color LightOf(PrismHue hue) => hue switch
    {
        PrismHue.Red => new Color(1f, 0.28f, 0.3f),
        PrismHue.Green => new Color(0.32f, 1f, 0.45f),
        PrismHue.Blue => new Color(0.3f, 0.52f, 1f),
        _ => HerColor.Light,
    };

    /// <summary>
    /// A shot of her light is only its glowing particle and its neon afterimage (0.219.0): it sheds nothing of its own.
    /// Its pearls add what they shed: a lure's wisps float up (Anglerfish Lure), a fuse fizzes
    /// sparks to the sides (Starburst Gland), cavitation leaves a string of bubbles (Pistol Shrimp), a bounce glints
    /// (Mirror Scale).
    /// </summary>
    void Shed(PlaneShot shot, Vector3 at, Vector3 heading, float speed, float mote, float warmth, float light)
    {
        var back = speed > 1e-3f ? -heading / speed : Vector3.Zero;
        var side = new Vector3(-back.Z, 0f, back.X);
        var hot = new Color(1.6f, 1.45f, 1.1f);
        var gold = ShotTint(shot, out bool tinted).Lerp(new Color(1f, 0.95f, 0.84f), !tinted ? warmth : warmth * 0.3f) * 1.25f;
        var ember = new Color(1f, 0.4f, 0.1f, 0f);
        if (HerColor.WeaponTint is { } tint)
        {
            hot = tint.Lerp(Colors.White, 0.25f) * 1.6f;
            ember = tint.Darkened(0.35f) with { A = 0f };
        }
        float k = Mathf.Clamp(light, 0.3f, 1.3f);
        bool first = !_shed.TryGetValue(shot, out var was);
        float next = first ? _time + _rng.RandfRange(0f, 0.05f) : was.Next;
        // A lure's wisp: a slow curl of warm motes rising off it.
        if (shot.Homing && _rng.Randf() < 0.35f)
            _afterimages.Emit(at, back * 0.4f + Vector3.Up * 0.6f + side * _rng.RandfRange(-0.4f, 0.4f), _rng.RandfRange(0.4f, 0.7f), 0.07f, 0.02f, gold, ember, drag: 1.5f, buoyancy: 0.8f);
        // A fuse: sparks fizzing out to its sides.
        if (shot.Explosive && _rng.Randf() < 0.6f)
            _afterimages.Emit(at, side * (_rng.Randf() < 0.5f ? -1f : 1f) * _rng.RandfRange(2f, 3.5f) + back + Vector3.Up * _rng.RandfRange(0.2f, 1f), _rng.RandfRange(0.12f, 0.22f), 0.05f, 0.01f, hot, ember, drag: 5f);
        // Cavitation: a string of small bubbles torn open behind it.
        if (shot.Cavitation && _rng.Randf() < 0.5f)
            BubbleFx.Rise(_wake, at + back * mote * 0.5f + new Vector3(_rng.RandfRange(-0.1f, 0.1f), 0f, _rng.RandfRange(-0.1f, 0.1f)),
                back * 0.6f + new Vector3(_rng.RandfRange(-0.3f, 0.3f), _rng.RandfRange(0.4f, 1.2f), _rng.RandfRange(-0.3f, 0.3f)), _rng.RandfRange(0.04f, 0.09f), new Color(0.95f, 1f, 1f, 1f));
        // A bounce: a glint off the wall it struck, a flash and a spray of sparks.
        if (!first && shot.BouncesLeft < was.Bounces)
        {
            _afterimages.Emit(at, Vector3.Zero, 0.12f, mote * 2.2f, mote * 0.6f, hot, gold with { A = 0f }, drag: 0f);
            for (int i = 0; i < 8; i++)
            {
                var d = _afterimages.RandDir();
                d.Y = Mathf.Abs(d.Y) * 0.5f;
                _afterimages.Emit(at, d * _rng.RandfRange(2f, 4f), _rng.RandfRange(0.15f, 0.3f), 0.06f, 0.01f, hot, ember, drag: 4f);
            }
            AddBloom(shot.Position, 1.2f, 0.35f, 1.6f);
        }
        _shedNext[shot] = (next, shot.BouncesLeft);
    }

    /// <summary>A dash: a small burst of her light where she pushed off (a small firework and a bloom on the water).</summary>
    public void DashBurst(System.Numerics.Vector2 at)
    {
        AddBloom(at, CoreLight(2), BloomSeconds * 0.6f, BloomRadius);
        Firework(at, 2, System.Numerics.Vector2.Zero);
    }

    public void OralArmCrack(System.Numerics.Vector2 from, System.Numerics.Vector2 at, System.Numerics.Vector2 aim, bool reducedMotion)
    {
        const float height = LevelMap.SwimBand + 0.17f;
        _trails.OralArmStreak(new Vector3(from.X, height, from.Y), new Vector3(at.X, height, at.Y));
        TracerImpact(at, aim, hit: true);
        Shockwave(at, 1.45f, 0.24f, visibleRing: reducedMotion);
    }

    /// <summary>
    /// Her light struck a body (its middle and the radius of its outline; the way the shot flew; the hit's strength, a
    /// plain shot's 1): flares burst round its outline.
    /// </summary>
    public void Flares(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 dir, float strength) =>
        _trails.Flares(new Vector3(at.X, LevelMap.SwimBand + 0.2f, at.Y), radius, new Vector3(dir.X, 0f, dir.Y), strength);

    /// <summary>
    /// Her light struck a creature (its middle and the radius of its outline; the way the light went through it, from her;
    /// the share of its whole health the hit took): steam bursts from where it struck (its ripple the same size for every
    /// shot, whatever the size of what it struck), the light bounces back off it — magic
    /// particles burst from there back toward her — and its corruption is knocked out through the far side, violet brackets
    /// splattering on away from her. The bigger the share, the more of each and the harder thrown; even a graze shows a few.
    /// </summary>
    public void HitBurst(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 through, float share, bool particles = true)
    {
        var dir = new Vector3(through.X, 0f, through.Y).Normalized();
        var side = new Vector3(-dir.Z, 0f, dir.X);
        var mid = new Vector3(at.X, LevelMap.SwimBand + 0.3f, at.Y);
        float k = Mathf.Sqrt(Mathf.Clamp(share, 0f, 1f));
        int count = HitBurstLeast + Mathf.RoundToInt((HitBurstMost - HitBurstLeast) * k);
        float push = 1f + 0.7f * k;
        // The light bouncing back: from the struck side, fanned wide, back toward her.
        var front = mid - dir * radius;
        // (A creature's hit: nothing here; its spark, glimpse and recoil say it: CombatView.Spark, BlightView.Hit. Her
        // light leaves no steam or hot air: 0.242.0.)
        if (!particles) return;
        for (int i = 0; i < count; i++)
        {
            float fan = _dust.RandRange(-0.75f, 0.75f);
            var d = (-dir + side * fan + Vector3.Up * _dust.RandRange(0.05f, 0.45f)).Normalized();
            _dust.Emit(front + side * fan * radius * 0.4f, d * _dust.RandRange(2.5f, 5.5f) * push, _dust.RandRange(0.45f, 0.8f), _dust.RandRange(0.11f, 0.19f), drag: 3f);
        }
        // The corruption shot through: out of the far side, a narrower splatter on away from her, sinking as it slows.
        var exit = mid + dir * radius;
        for (int i = 0; i < count; i++)
        {
            float fan = _ink.RandRange(-0.5f, 0.5f);
            var d = (dir + side * fan + Vector3.Up * _ink.RandRange(0f, 0.35f)).Normalized();
            var tint = _ink.RandRange(0f, 1f) < 0.35f ? MagicParticles.BrightViolet : (Color?)null;
            _ink.EmitBracket(exit + side * fan * radius * 0.4f, d * _ink.RandRange(3f, 7f) * push, _ink.RandRange(0.5f, 0.9f), _ink.RandRange(0.13f, 0.21f),
                gravity: 2.5f, drag: 2.6f, color: tint);
        }
    }

    /// <summary>A hit's burst: so many particles of each kind for a graze, up to so many for a hit that takes a whole creature.</summary>
    const int HitBurstLeast = 6, HitBurstMost = 40;

    /// <summary>The water round her light's bursts shoved outward (TopDownMain's own swells, drawn in topdown_post).</summary>
    public WaterSwells? Swells { get; init; }

    /// <summary>
    /// A hit's ripple: the water heated by her light shoved out from where it struck, a radial shimmer of hot air (the
    /// currents' and the dash's), as wide for every shot whatever it struck: HitRipple metres (a share of 2.6 m), and
    /// HitRippleHard more for a hit that takes a whole creature; its strength and its life in seconds.
    /// </summary>
    const float HitRipple = 0.55f, HitRippleHard = 0.25f, HitRippleStrength = 1f, HitRippleLife = 0.45f;

    /// <summary>
    /// Her light boils the ink where it struck, the hit plain to see: the water round it shoved out in a ripple of hot air
    /// (the same size for every shot), small bubbles flung off, and pale billows rolling out, rising and spreading as they
    /// thin. k: how hard the hit was (0 a graze, 1 a whole creature); the more of it, the more of each.
    /// </summary>
    public void Steam(Vector3 at, Vector3 dir, float k)
    {
        var on = at + Vector3.Up * 0.45f;
        float grow = 1f + 0.6f * k;
        var film = new Color(0.72f, 0.76f, 0.8f, 0.9f);
        Swells?.AddRing(new Vector2(at.X, at.Z), HitRippleStrength * (0.8f + 0.4f * k), HitRipple + HitRippleHard * k, HitRippleLife, snap: 3f);
        // The small bubbles flung off it.
        int small = 8 + Mathf.RoundToInt(12f * k);
        for (int i = 0; i < small; i++)
        {
            var d = _steam.RandDir();
            d.Y = Mathf.Abs(d.Y) * 0.5f + 0.1f;
            float size = _steam.RandRange(0.1f, 0.24f) * grow;
            _steamBubbles.Emit(on + d * 0.15f, d * _steam.RandRange(2f, 5f) * grow, _steam.RandRange(0.3f, 0.55f), size, size * 0.6f, film, film with { A = 0f }, drag: 4f, buoyancy: 0.8f);
        }
        // The billows: rolling out of the burst, back toward her more than on through it, thinning as they rise.
        int billows = 6 + Mathf.RoundToInt(6f * k);
        var pale = new Color(0.4f, 0.44f, 0.48f, 0.34f);
        var thin = new Color(0.3f, 0.33f, 0.38f, 0f);
        for (int i = 0; i < billows; i++)
        {
            var d = (_steam.RandDir() - dir * 0.5f).Normalized();
            d.Y = Mathf.Abs(d.Y) * 0.4f + 0.15f;
            float size = _steam.RandRange(0.22f, 0.36f) * grow;
            _steam.Emit(on + d * 0.3f, d * _steam.RandRange(1.6f, 3.6f) * grow, _steam.RandRange(0.3f, 0.55f), size, size * 2.2f, pale, thin, drag: 3.5f, buoyancy: 0.9f);
        }
    }

    /// <summary>
    /// Her light bursts like a small firework: sparks flung out (more and faster for a bigger, merged shot) that drag to a
    /// stop and cool from white-gold to ember orange, a few slower ones drifting up, and a ring of glints flung back the way
    /// it came.
    /// </summary>
    void Firework(System.Numerics.Vector2 at, int bubbles, System.Numerics.Vector2 toward)
    {
        var p = new Vector3(at.X, LevelMap.SwimBand, at.Y);
        float k = Warmth(bubbles);
        var hot = new Color(1.6f, 1.45f, 1.1f);
        var gold = new Color(1.3f, 0.82f, 0.32f);
        var ember = new Color(1f, 0.35f, 0.08f, 0f);
        int sparks = Mathf.Min(16 + 3 * bubbles, 60);
        float speed = 4.5f + 4f * k;
        var back = new Vector3(-toward.X, 0f, -toward.Y);
        for (int i = 0; i < sparks; i++)
        {
            var dir = _fireworks.RandDir();
            dir.Y = dir.Y * 0.45f + 0.15f;
            // Thrown a little back from what it struck.
            dir = (dir + back * 0.35f).Normalized();
            float life = _fireworks.RandRange(0.35f, 0.7f) * (1f + 0.4f * k);
            _fireworks.Emit(p, dir * speed * _fireworks.RandRange(0.6f, 1.15f), life, _fireworks.RandRange(0.08f, 0.15f) * (1f + 0.5f * k), 0.015f, i % 3 == 0 ? hot : gold, ember, drag: 3.2f);
        }
        for (int i = 0; i < 4 + bubbles / 2; i++)
            _fireworks.Emit(p, new Vector3(_fireworks.RandRange(-0.6f, 0.6f), _fireworks.RandRange(0.8f, 1.8f), _fireworks.RandRange(-0.6f, 0.6f)), _fireworks.RandRange(0.8f, 1.3f), 0.07f, 0.01f, gold, ember, drag: 1.2f, buoyancy: 0.6f);
    }

    /// <summary>
    /// A mob freed (defeated) here: the light that washed it flares, brighter for a bigger bubble. Returns how many
    /// bubbles the one that freed it held (1 when no bubble of hers was near: a dash, an ink cloud).
    /// </summary>
    public int Kill(System.Numerics.Vector2 at)
    {
        int bubbles = Mathf.Max(BubblesNear(at, 3f), 1);
        float k = Warmth(bubbles);
        AddBloom(at, Mathf.Min(0.8f + 1.4f * k, 2.2f), 0.6f + 0.5f * k, Mathf.Min(1.8f + 1.2f * k, 3f));
        return bubbles;
    }

    /// <summary>How many bubbles the bubble of hers last seen nearest this point held (0: none within reach).</summary>
    int BubblesNear(System.Numerics.Vector2 at, float reach)
    {
        int best = 0;
        float nearest = reach * reach;
        foreach (var (_, (pos, bubbles)) in _seen)
        {
            float d = System.Numerics.Vector2.DistanceSquared(pos, at);
            if (d <= nearest)
            {
                nearest = d;
                best = bubbles;
            }
        }
        return best;
    }

    void AddBloom(System.Numerics.Vector2 at, float strength, float life, float radius) =>
        _blooms.Add(new Bloom { At = at, Strength = strength, Life = life, Radius = Mathf.Min(radius, 3f) });

    /// <summary>A new room: no light carries over.</summary>
    public void ClearLights()
    {
        _blooms.Clear();
        _seen.Clear();
        LightCount = 0;
    }

    void DrawTracer(int index, PlaneShot shot, Vector3 position, ShaderMaterial material, bool planar)
    {
        var heading = new Vector3(shot.Velocity.X, 0f, shot.Velocity.Y).Normalized();
        float length = Mathf.Clamp(shot.Traveled, 0.08f, 1.34f);
        float width = Mathf.Clamp(DrawnSize(shot) * 0.16f, 0.11f, 0.25f);
        var colour = ShotTint(shot, out bool tinted);
        var tint = tinted ? colour : new Color("ffb84d");
        if (planar)
        {
            if (_tracerBatch is null)
            {
                var ink = (ShaderMaterial)material.Duplicate();
                ink.SetShaderParameter("paper_batch", true);
                _tracerBatch = new PlanarEffectBatch(this, PlanarEffects.Quad, ink);
            }
            _paperTracers.Add(new PlanarEffectBatch.Mark(new Transform3D(Basis.Identity, position),
                new Vector4(heading.X, heading.Z, length, width), tint.SrgbToLinear() with { A = shot.Dim }));
        }
        else
        {
            var visual = _shots[index];
            visual.Position = position;
            visual.Basis = Basis.Identity;
            visual.Mesh = _spark;
            visual.MaterialOverride = material;
            visual.SetInstanceShaderParameter("tracer_axis", new Vector4(heading.X, 0f, heading.Z, length));
            visual.SetInstanceShaderParameter("tracer_width", width);
            visual.SetInstanceShaderParameter("tracer_tint", tint with { A = shot.Dim });
        }
        _seenNext[shot] = (shot.Position, shot.Bubbles);
        // (0.149.0) Its afterimage: a near-straight line of its light behind it, fading fast (the trails' afterlight).
        _trails.Feed(shot, position, 0.4f, 1f * shot.Dim, new LightTrails.Style(jag: 0.12f, life: 2.5f, width: 0.8f), tint.Lerp(new Color(1f, 0.95f, 0.84f), 0.35f));

        var lamp = _lamps[index];
        lamp.Visible = true;
        lamp.Position = position + Vector3.Up * 0.23f;
        lamp.OmniRange = 2.15f;
        lamp.LightEnergy = 0.6f * shot.Dim;
        lamp.LightColor = tinted ? colour : new Color(1f, 0.29f, 0.16f);
    }

    public void Sync(PlaneWorld world, float dt)
    {
        var camera = GetViewport().GetCamera3D();
        bool planar = PlanarEffects.Active(camera);
        bool batchTracers = planar && !PaperActorCanvas.ProjectsFor(this);
        bool paperPickups = PlanarEffects.PickupsActive(camera);
        _paperTracers.Clear();
        _trails.Tier = world.LightTier;
        _world = world;
        _time += dt;
        while (_shots.Count < world.Shots.Count)
        {
            var s = new MeshInstance3D { Mesh = _unitSphere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(s);
            PaperActorCanvas.Track(s);
            _shots.Add(s);
            var halo = new MeshInstance3D { Mesh = _haloQuad, MaterialOverride = _halo, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Scale = Vector3.One * HaloRadius, Visible = false };
            AddChild(halo);
            _halos.Add(halo);
            var lamp = new OmniLight3D { ShadowEnabled = false, OmniAttenuation = 1.2f, LightSpecular = 0.4f, Visible = false };
            AddChild(lamp);
            _lamps.Add(lamp);
        }
        _candidates.Clear();
        _seenNext.Clear();
        for (int i = 0; i < _shots.Count; i++)
        {
            bool used = i < world.Shots.Count && world.Shots[i].Life > 0f;
            _halos[i].Visible = false;
            _lamps[i].Visible = false;
            if (!used)
            {
                _shots[i].Visible = false;
                continue;
            }
            var shot = world.Shots[i];
            var position = new Vector3(shot.Position.X, LevelMap.SwimBand, shot.Position.Y);
            bool tracer = !shot.Needle && shot.Fast && _tracerMaterial is not null;
            _shots[i].Visible = !batchTracers || !tracer;
            if (tracer)
            {
                DrawTracer(i, shot, position, _tracerMaterial!, batchTracers);
                continue;
            }
            _shots[i].Position = position;
            if (shot.Needle)
            {
                // A pufferling's needle: a spike along its flight.
                var d = new Vector3(shot.Velocity.X, 0f, shot.Velocity.Y);
                _shots[i].Basis = d.LengthSquared() > 1e-6f ? new Basis(new Quaternion(Vector3.Up, d.Normalized())) : Basis.Identity;
                if (planar && d.LengthSquared() > 1e-6f)
                {
                    if (_paperNeedleMaterial is null)
                    {
                        _paperNeedleMaterial = (ShaderMaterial)_needle.Duplicate();
                        _paperNeedleMaterial.SetShaderParameter("paper_needle", true);
                    }
                    _shots[i].Mesh = _paperNeedle ??= NeedleSheet();
                    _shots[i].MaterialOverride = _paperNeedleMaterial;
                }
                else
                {
                    _shots[i].Mesh = _needleMesh;
                    _shots[i].MaterialOverride = _needle;
                }
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("fade"), 1f);
                continue;
            }
            _shots[i].Basis = Basis.Identity;
            if (shot.FromPlayer)
            {
                // A shot of light: a small hot mote, no bubble (it hits where the sim says, with the sim's radius). It
                // grows a little and brightens as it merges, and is drawn as big as her shot size makes it; an Ink Sac one
                // has a violet heart; a Pearl Diver throw is the gathered light, bigger and brighter. Its lightning
                // afterlight is drawn by the trails.
                bool charged = shot.Charged > 0.25f;
                float seed = (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(shot) & 1023) * 0.0137f;
                float drawn = DrawnSize(shot);
                float mote = Mathf.Min(0.58f * (1f + 0.1f * (shot.Bubbles - 1)), 1.5f) * (charged ? 1.5f : 1f) * drawn
                    // Room for its pearls' marks: the dividing cell (Mitosis), the star (Starfish Arm).
                    * (shot.Split || shot.Grow ? 1.6f : 1f);
                if (shot.IsGrenade) mote = 1.25f * drawn;
                _shots[i].Mesh = planar ? PlanarEffects.Quad : _spark;
                _shots[i].Scale = Vector3.One * mote;
                // (A gun's shot is no longer stretched into a bolt, 0.217.0: its tip stays a round hot point, its
                // thin trail behind it the length.)
                _shots[i].MaterialOverride = _sparkMat;

                // Merged since the last frame: a pulse of light and a chime.
                if (_seen.TryGetValue(shot, out var was) && shot.Bubbles > was.Bubbles)
                {
                    _merges[shot] = 0f;
                    AddBloom(shot.Position, CoreLight(shot.Bubbles) * 1.2f, MergePulseSeconds, GroundRadius);
                    Merged?.Invoke(_shots[i].Position, shot.Bubbles);
                }
                _seenNext[shot] = (shot.Position, shot.Bubbles);
                float pulse = 0f;
                if (_merges.TryGetValue(shot, out float since))
                {
                    since += dt;
                    if (since >= MergePulseSeconds) _merges.Remove(shot);
                    else
                    {
                        _merges[shot] = since;
                        pulse = Mathf.Sin(Mathf.Pi * since / MergePulseSeconds);
                    }
                }
                // Hanging at the end of its range: it breathes slowly like an ember, live for a merge or a dash.
                float ember = shot.Rest > 0f ? 0.78f + 0.22f * Mathf.Sin(_time * 2.4f + seed * 9f) : 1f;
                float light = (charged ? Mathf.Max(CoreLight(shot.Bubbles), 0.75f) : CoreLight(shot.Bubbles)) * ember * (1f + 0.5f * pulse) * shot.Dim;
                float warmth = charged ? Mathf.Max(Warmth(shot.Bubbles), 0.5f) : Warmth(shot.Bubbles);
                if (shot.IsGrenade)
                {
                    warmth = 0.8f;
                    if (shot.GrenadeArmed)
                        light *= 1.15f + 0.75f * Mathf.Max(0f, 1f - (shot.Age - GrenadeTuning.ArmTime) * 11f);
                }
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("seed"), seed);
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("ink"), 0f);
                // (In her light's colour, as her beam is: ShotTint.)
                var hue = ShotTint(shot, out bool tinted);
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("prism_hue"), !tinted ? new Color(0f, 0f, 0f, 0f) : hue with { A = 1f });
                // A full one burns white: a small star.
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lantern"), Mathf.Max(light, 0.35f * shot.Dim) * (shot.Bubbles >= PlaneCombatTuning.BubbleCap ? 1.25f : 1f));
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("warmth"), warmth);
                // Its pearls, seen in it: a lance (Swordfish Bill), two cores (Mitosis), a five-point star (Starfish
                // Arm), a whirl (Boomerang Shrimp), a ring of nacre (Pearl Diver's charge).
                var heading = new Vector3(shot.Velocity.X, 0f, shot.Velocity.Y);
                float speed = heading.Length();
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("motion"), new Vector4(speed > 1e-3f ? heading.X / speed : 1f, 0f, speed > 1e-3f ? heading.Z / speed : 0f, shot.Pierce ? 1.6f : 0f));
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("twin"), shot.Split ? 1f : 0f);
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("points"), shot.Grow ? 5f : 4f);
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("spin"), shot.Boomerang ? 9f : 1f);
                _shots[i].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("pearl"), shot.IsGrenade ? 1f : Mathf.Clamp((shot.Charged - 0.25f) / 0.75f, 0f, 1f));
                // Grenade Launcher (0.249.0): the shot itself is one of her light bombs, steady violet (its trail,
                // halo and lamp stay a grenade's).
                if (shot.IsGrenade)
                {
                    LightMote.Dress(_shots[i], planar);
                    _shots[i].Scale = Vector3.One;
                    LightMote.SetBomb(_shots[i], _shots[i].Position, 0f);
                }
                float strength = Mathf.Clamp(light * 1.4f, 0.35f, 1.2f) * (shot.Explosive ? 1.25f : 1f);
                _trails.Feed(shot, _shots[i].Position, warmth, strength, TrailStyle(shot), hue.Lerp(new Color(1f, 0.95f, 0.84f), !tinted ? warmth : warmth * 0.3f));
                Shed(shot, _shots[i].Position, heading, speed, mote, warmth, light);

                // Its glow in the water: a disc as wide as her shot size, stronger (never wider) as it merges.
                float k = Mathf.Clamp(light / MaxLight, 0f, 1.5f);
                var halo = _halos[i];
                halo.Visible = true;
                halo.Position = _shots[i].Position;
                halo.Scale = Vector3.One * HaloRadius * drawn;
                halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("strength"), Mathf.Min(Mathf.Lerp(HaloMin, HaloMax, Warmth(shot.Bubbles)) * (0.6f + 0.4f * k), HaloMax) * (shot.Explosive ? 1.3f : 1f));
                halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("color"), hue.Lerp(new Color(1f, 0.95f, 0.84f), !tinted ? warmth : warmth * 0.3f));
                // Its lantern: the harder it hits, the farther and stronger it shines, on the water round it (the post
                // pass) and as a real light on the reef.
                float share = Mathf.Sqrt(Mathf.Max(shot.Damage, 0f) / PlaneCombatTuning.ShotDamage);
                var lampColour = hue.Lerp(new Color(1f, 0.95f, 0.84f), !tinted ? warmth * 0.6f : warmth * 0.2f);
                _candidates.Add((shot.Position, GroundStrength * Mathf.Min(k, 1f) * Mathf.Clamp(share, 0.6f, 1.8f) * (shot.Explosive ? 1.3f : 1f),
                    GroundRadius * Mathf.Clamp(share, 0.55f, 2.6f), null));
                var lamp = _lamps[i];
                lamp.Visible = true;
                lamp.Position = _shots[i].Position + Vector3.Up * LampAbove;
                lamp.OmniRange = LampReach * Mathf.Clamp(share, 0.55f, 2.6f);
                lamp.LightEnergy = LampEnergy * Mathf.Clamp(share, 0.6f, 1.8f) * ember * shot.Dim * (1f + 0.5f * pulse);
                lamp.LightColor = lampColour;
            }
            else if (shot.BossPearl)
            {
                // Queen Clam's pearls: lustrous, the royal one big and golden. Drippus Prime's: drops of its ink.
                _shots[i].Scale = Vector3.One * shot.Radius * (shot.Royal ? 1f + 0.08f * Mathf.Sin(_time * 9f) : 1f);
                var orb = shot.Royal ? _royalPearl : world.Boss?.Spec.Form == OctoShoots.Core.Bosses.BodyForm.Murkling ? _inkDrop : _clamPearl;
                if (planar)
                {
                    if (_paperOrb is null)
                    {
                        using var arrays = _unitSphere.SurfaceGetArrays(0);
                        _paperOrb = PlanarEffects.Sheet(arrays);
                    }
                    _shots[i].Mesh = _paperOrb;
                    _shots[i].MaterialOverride = PaperOrb(orb);
                }
                else
                {
                    _shots[i].Mesh = _unitSphere;
                    _shots[i].MaterialOverride = orb;
                }
            }
            else
            {
                _shots[i].Mesh = planar ? PlanarEffects.Disc : _unitSphere;
                if (planar) _shots[i].Basis = camera!.GlobalBasis.Orthonormalized();
                _shots[i].Scale = Vector3.One * PlaneCombatTuning.ShotRadius * 1.3f;
                _shots[i].MaterialOverride = planar && PaperActorCanvas.Requested
                    ? _paperEnemyBolt ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/paper_enemy_bolt.gdshader") }
                    : _theirShot;
            }
        }
        if (PaperActorCanvas.DrawBatch(this, PaperActorCanvas.BatchKind.Tracer, _paperTracers))
            _tracerBatch?.Hide();
        else _tracerBatch?.Draw(_paperTracers);
        DrawThrows(world, planar);
        (_seen, _seenNext) = (_seenNext, _seen);
        foreach (var gone in _merges.Keys.Where(key => !_seen.ContainsKey(key)).ToList()) _merges.Remove(gone);
        // Firefly Squid's surge lights the swim layer along its way and brightest at its tip.
        if (world.LightSurge is { } surge)
            for (int r = 0; r < surge.Rays.Count; r += Mathf.Max(1, surge.Rays.Count / 5))
            {
                var ray = surge.Rays[r];
                for (int k = 1; k < ray.Points.Count; k++)
                {
                    var a = ray.Points[k - 1];
                    var b = ray.Points[k];
                    float len = System.Numerics.Vector2.Distance(a, b);
                    for (float d = 2f; d < len; d += 2.5f)
                        _candidates.Add((a + (b - a) * (d / len), GroundStrength * 0.6f * surge.Power, GroundRadius, HerColor.WeaponTint ?? HerColor.Light));
                }
                _candidates.Add((ray.End, GroundStrength * 1.4f * surge.Power, GroundRadius * 1.6f, HerColor.WeaponTint ?? HerColor.Light));
            }
        // Glowing plants' light round them: a sponge's gold, a lily's violet, a coral's green (PlaneFlora.cs).
        foreach (var f in world.Flora)
            if (f.Light is { Shining: true } l)
                _candidates.Add((f.Position, GroundStrength * Mathf.Min(l.Intensity, 1f), GroundRadius * Mathf.Clamp(l.Range / 4f, 0.6f, 1.6f), null));
        // The animals' own light round them: a lantern shoal's, a cuttlefish's, a firefly squid's (PlaneFauna.cs).
        foreach (var f in world.Fauna)
            if (f.Light is { Shining: true } fl)
                _candidates.Add((f.Position, GroundStrength * Mathf.Min(fl.Intensity, 1f), GroundRadius * Mathf.Clamp(fl.Range / 4f, 0.6f, 1.4f), null));
        // A plankton bloom's light round it (PlaneWaterPockets.cs).
        foreach (var w in world.Pockets)
            if (w.Light is { Shining: true } bl)
                _candidates.Add((w.Centre, GroundStrength * Mathf.Min(bl.Intensity, 1f), GroundRadius * Mathf.Clamp(w.Radius / 2f, 0.8f, 2f), null));
        // (0.312.0) No halo on the water under a lumen: its cloud's particles glow on their own.
        // Walls glowing with the light they stored (PlaneOptics.cs): warm, fading, never brighter than her.
        foreach (var g in world.WallGlows)
            _candidates.Add((g.At, GroundStrength * 0.9f * g.Glow, GroundRadius * 1.2f, null));
        // A blast's flash (PlaneBlast.cs) on the water, as wide as its light, cut off with it at the pop.
        foreach (var f in world.Flashes)
            if (f.Emitter is { } flash)
            {
                _candidates.Add((f.At, GroundStrength * FlashGlow, flash.Range, null));
                // Its hot heart, white.
                _candidates.Add((f.At, GroundStrength * FlashGlow * 2f, flash.Range * 0.35f, null));
            }
        SyncLights(world, dt);
        _trails.Step(dt, _time, camera);
        (_shed, _shedNext) = (_shedNext, _shed);
        _shedNext.Clear();
        if (camera is not null)
        {
            _afterimages.Tick(dt, camera.GlobalBasis);
            _wake.Tick(dt, camera.GlobalBasis);
            _fireworks.Tick(dt, camera.GlobalBasis);
            _dust.Tick(dt, camera.GlobalBasis);
            _ink.Tick(dt, camera.GlobalBasis);
            _steam.Tick(dt, camera.GlobalBasis);
            _steamBubbles.Tick(dt, camera.GlobalBasis);
        }

        // Popping bubbles: the tear opens from the struck point and sweeps the film away; droplets break off the rim
        // as it passes and fly on, shrinking and fading.
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var pop = _pops[i];
            pop.Age += dt;
            if (pop.Age >= TearSeconds + DropSeconds)
            {
                pop.Node.QueueFree();
                _pops.RemoveAt(i);
                continue;
            }
            float open = Mathf.Clamp(pop.Age / TearSeconds, 0f, 1f);
            // The rim speeds up as it goes (the film's tension pulls it).
            open = open * open * (1.6f - 0.6f * open);
            pop.Shell.Visible = open < 1f;
            if (pop.Shell.Visible) _bubble.Show(pop.Shell, paperPickups);
            pop.Shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("hole"), new Vector4(pop.Impact.X, pop.Impact.Y, pop.Impact.Z, Mathf.Max(open, 0.001f)));
            // The lantern flares as the film gives way, then dies.
            pop.Shell.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lantern"), pop.Light * FlareGain * Mathf.Max(0f, 1f - pop.Age / FlareSeconds));
            for (int d = 0; d < pop.Drops.Length; d++)
            {
                float t = pop.Age - pop.DropBorn[d];
                pop.Drops[d].Visible = t >= 0f && t < DropSeconds;
                if (!pop.Drops[d].Visible) continue;
                float k = t / DropSeconds;
                pop.Drops[d].Position = pop.DropAt[d] * pop.Radius + pop.DropVel[d] * t * (1f - 0.45f * k);
                pop.Drops[d].Scale = Vector3.One * pop.Radius * 0.11f * (1f - 0.6f * k);
                pop.Drops[d].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("fade"), 1f - k * k);
                if (pop.Light > 0f) pop.Drops[d].SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("lantern"), Mathf.Max(0f, 1f - pop.Age / (FlareSeconds * 2f)));
            }
        }
        foreach (var shell in _standFilms) _bubble.Show(shell, paperPickups);

        // Shockwaves' flashes: gone in a blink.
        for (int i = _shocks.Count - 1; i >= 0; i--)
        {
            var s = _shocks[i];
            s.Age += dt;
            if (s.Age >= s.Life)
            {
                s.Node.QueueFree();
                _shocks.RemoveAt(i);
                continue;
            }
            float f = Mathf.Clamp(1f - s.Age / 0.12f, 0f, 1f);
            s.Core.Scale = Vector3.One * (0.25f + 0.5f * (1f - f)) * Mathf.Min(s.Reach, 3f) * 0.5f;
            s.Flash.AlbedoColor = new Color(1f, 1f, 1f, 0.9f * f);
            if (s.Ring is { } ring && s.RingMaterial is { } material)
            {
                float t = s.Age / s.Life;
                float eased = 1f - (1f - t) * (1f - t);
                ring.Scale = Vector3.One * Mathf.Lerp(0.15f, s.Reach, eased);
                material.AlbedoColor = new Color(1f, 0.8f, 0.43f, 0.65f * (1f - t));
            }
        }


        while (_pearls.Count < world.Pearls.Count) AddPearl(world.Pearls[_pearls.Count], _time);
        for (int i = 0; i < _pearls.Count && i < world.Pearls.Count; i++)
        {
            var pearl = world.Pearls[i];
            var (look, light) = _pearlLooks[i];
            if (pearl.Absorbing)
            {
                // The ritual: it circles her, paling as she takes its look, and is gone when it shatters.
                _pearls[i].Visible = pearl.Ritual < PearlRitual.ShatterAt;
                float pale = Mathf.Clamp(pearl.Ritual / PearlRitual.Mimic, 0f, 1f);
                _pearls[i].Position = BellView.RitualAt(HerAt, pearl.Ritual);
                _pearls[i].Rotation = new Vector3(0f, _time * 2.5f, 0f);
                // Held, the empty vessel trembles before it breaks.
                float tremble = pearl.Ritual > PearlRitual.Mimic ? 0.04f * Mathf.Sin(_time * 70f) : 0f;
                _pearls[i].Scale = Vector3.One * (0.85f + tremble);
                look?.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("pale"), pale);
                Outline(_pearls[i].GetChild<MeshInstance3D>(0), 0f);
                light.LightEnergy = WorldPearlLight * (1f - 0.85f * pale);
                continue;
            }
            // (Shut in its clam it is out of sight.)
            _pearls[i].Visible = !pearl.Taken && !world.Shut(pearl);
            _pearls[i].Scale = Vector3.One;
            float fall = Mathf.Clamp((_time - _pearlBorn[i]) / PearlFall, 0f, 1f);
            float drop = PearlFallHeight * (1f - fall) * (1f - fall);
            // Every pearl floats slowly up and down: a clam's just over its lower valve, others on her plane.
            bool resting = world.Clams.Exists(c => c.Pearl == pearl);
            float y = resting ? ClamRoomView.RestHeight + PearlBob(_time, i) * 0.5f : LevelMap.SwimBand - PearlBobHeight * 0.5f + PearlBob(_time, i);
            // In its clam its light is shadowed: the shell keeps it off what lies behind.
            _pearlLooks[i].Light.ShadowEnabled = resting && OctoShoots.Game.Settings.ViewOptions.Shadows;
            _pearls[i].Position = new Vector3(pearl.Position.X, y + drop, pearl.Position.Y);
            _pearls[i].Rotation = new Vector3(0f, _time * 0.7f, 0f);
            Outline(_pearls[i].GetChild<MeshInstance3D>(0), world.HerLightAt(pearl.Position));
        }
        // The shattered pearl's pieces tumble out and dissolve.
        for (int i = _shards.Count - 1; i >= 0; i--)
        {
            var sh = _shards[i];
            sh.Age += dt;
            if (sh.Age >= ShardSeconds)
            {
                sh.Mesh.QueueFree();
                _shards.RemoveAt(i);
                continue;
            }
            float k = sh.Age / ShardSeconds;
            sh.Velocity *= Mathf.Exp(-3f * dt);
            sh.Mesh.Position += sh.Velocity * dt;
            sh.Mesh.Rotation += sh.Spin * dt;
            sh.Material.AlbedoColor = sh.Material.AlbedoColor with { A = 0.95f * (1f - k) };
            sh.Material.EmissionEnergyMultiplier = 0.5f * (1f - k);
            sh.Mesh.Scale *= 1f - 1.5f * dt;
        }

        // Shells: a nautilus each, lying as it fell (any way round), turning slowly about its tilt and bobbing a little.
        foreach (var sh in world.Shells)
        {
            if (_shells.ContainsKey(sh)) continue;
            var m = new MeshInstance3D { Mesh = OctoShoots.Game.Fx.NautilusShell.Mesh, MaterialOverride = OctoShoots.Game.Fx.NautilusShell.Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.On, Scale = Vector3.One * ShellSize * ShellScale(sh.Kind), MaterialOverlay = LitOutline };
            float phase = GD.Randf() * Mathf.Tau;
            // Lying in the reef it shimmers (a sweep of light over it, a breathing sheen) inside a soft pearly glow.
            m.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("shimmer"), 1f);
            m.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("shimmer_seed"), phase / Mathf.Tau);
            AddChild(m);
            var halo = new MeshInstance3D { Mesh = _haloQuad, MaterialOverride = _halo, Scale = Vector3.One * ShellHalo * ShellScale(sh.Kind), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("color"), new Vector3(1f, 0.95f, 0.85f));
            AddChild(halo);
            var lie = Basis.FromEuler(new Vector3(GD.Randf(), GD.Randf(), GD.Randf()) * Mathf.Tau);
            _shells[sh] = (m, lie, _fireworks.RandDir(), phase, halo);
        }
        if (_shells.Count > world.Shells.Count)
            foreach (var gone in _shells.Keys.Where(k => !world.Shells.Contains(k)).ToList())
            {
                _shells[gone].Mesh.QueueFree();
                _shells[gone].Halo.QueueFree();
                _shells.Remove(gone);
                _shellsInBeam.Remove(gone);
            }
        foreach (var (sh, view) in _shells)
        {
            view.Mesh.Position = new Vector3(sh.Position.X, LevelMap.SwimBand - 0.25f + 0.08f * Mathf.Sin(_time * 2.2f + view.Phase), sh.Position.Y);
            view.Mesh.Basis = (new Basis(view.Spin, 0.35f * _time + view.Phase) * view.Lie).Scaled(Vector3.One * ShellSize * ShellScale(sh.Kind));
            view.Halo.Position = view.Mesh.Position;
            float illumination = Mathf.Clamp(world.LightAt(sh.Position), 0f, 1f);
            view.Mesh.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("illumination"), illumination);
            Outline(view.Mesh, world.HerLightAt(sh.Position));
            view.Halo.Visible = illumination > 0f;
            bool inBeam = false;
            foreach (var (beam, _) in world.HerBeams)
                if (beam.Shining && world.BeamLight(beam, sh.Position, 0f, 0.2f) > 0f) { inBeam = true; break; }
            if (!inBeam) _shellsInBeam.Remove(sh);
            else if (_shellsInBeam.Add(sh)) LumenClouds.Spark(sh.Position, ShellFlash);
            float rare = 1f + 0.35f * (int)sh.Kind;
            view.Halo.SetInstanceShaderParameter(OctoShoots.Game.Fx.SN.Of("strength"), (0.27f + 0.12f * Mathf.Sin(_time * 2.6f + view.Phase)) * rare * illumination);
        }
        // (An open level's places come in with their chunks: their stands, and the shops among them.)
        while (_stands.Count < world.Stands.Count) AddStand(world.Stands[_stands.Count]);
        if (_shopsOf != world.Map.Pois.Count)
        {
            _shopsOf = world.Map.Pois.Count;
            _shops.Clear();
            _shops.AddRange(world.Map.Pois.Where(p => p.Kind is PoiKind.Shop or PoiKind.CrabDeal or PoiKind.Shrine));
        }
        for (int i = 0; i < _stands.Count && i < world.Stands.Count; i++)
        {
            var stand = world.Stands[i];
            _stands[i].Visible = !stand.Sold;
            _stands[i].Position = new Vector3(stand.Position.X, LevelMap.SwimBand - PearlBobHeight * 0.5f + PearlBob(_time, i * 1.3f), stand.Position.Y);
        }
        bool inShop = _shops.Exists(shop => System.Numerics.Vector2.Distance(world.Player.Position, shop.Position) <= shop.Radius + 1f);
        foreach (var price in _prices) price.Visible = inShop;

    }
}
