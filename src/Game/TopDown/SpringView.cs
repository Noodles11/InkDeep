using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The light springs (docs/CORRUPTION.md): a god ray — one cone of sunlight falling slantwise from the surface onto the
/// seabed (god_ray.gdshader), a spotlight lighting the floor it falls on — and her emblem in white light on the floor
/// there (the gonads and a circle, still). While it heals her it glows brighter and
/// warmer, sparkles stream up round it and twirl round her bell (the screen trembles and the controller hums:
/// TopDownMain); the ray dims a little as its store of healing is used. Once spent, the ray and the emblem fade quickly away (SpentFade).
/// Before she first swims over it (LightSpring.Found) her beam only shows the faint emblem on the floor.
/// On discovery the spring lights up over WakeSeconds with a burst of sparkles.
/// </summary>
public partial class SpringView : Node3D
{
    sealed class View
    {
        public required LightSpring Spring;
        public required MeshInstance3D Pool, Ray;
        public required SpotLight3D Light;
        public required Label3D Bank;
        /// <summary>Under it, the way to her next upgrade: a purple track and its gold fill.</summary>
        public required Sprite3D Track, Fill;
        /// <summary>(0.319.0) Before the bar, a gold dot for every upgrade she has taken.</summary>
        public readonly List<Sprite3D> Dots = new();
        public required float Floor;
        public float Glow, Spark, Halo, Fade = 1f, Wake, Seen;
        public bool Planar;
    }

    const float SpentFade = 0.8f;
    /// <summary>Dormant: the emblem's strength in her full light (her light on it ≥ FaintLight), and how fast it follows her light; found, how long it takes to light up.</summary>
    const float Faint = 0.09f, FaintLight = 0.35f, WakeSeconds = 1.4f;
    /// <summary>The ray: where the surface is above the floor, how far from upright it falls, and from which side (north-west, so it rises up the screen).</summary>
    const float RayHeight = 17f, RaySlant = 32f;
    static readonly Vector2 RayFrom = new Vector2(-0.45f, -0.89f).Normalized();
    /// <summary>The ray's width at the surface, and on the floor (shares of the spring's radius).</summary>
    const float RayTop = 0.5f, RayFoot = 1.05f;

    readonly List<View> _views = new();
    readonly QuadMesh _floor = new() { Size = Vector2.One * (2f * SpringTuning.Radius), Orientation = PlaneMesh.OrientationEnum.Y };
    ArrayMesh? _rayCone, _raySheet;
    ShaderMaterial _pool = null!, _ray = null!;
    FxParticles _sparkles = null!;
    LevelMap? _map;
    /// <summary>Her jelly's banked lumens as they stand, counting up while she banks (TopDownMain sets it): shown over each found spring.</summary>
    public float Banked;
    /// <summary>The share of the way to her next upgrade (0..1), or below 0 when every stat is at its top: the bar hidden.</summary>
    public float Progress = -1f;
    /// <summary>The upgrades she has taken: a dot each before the bar, the bar shortened from its left to make room (its
    /// right end stays; down to BarLeast wide, the dots going on further left past that).</summary>
    public int Upgrades;
    const int DotSize = 6, DotGap = 3, BarLeast = 48;
    static Texture2D? _dotTexture;
    /// <summary>The bar's size in the tag's pixels, and its colours (0.282.0).</summary>
    const int BarWidth = 120, BarHeight = 6;
    static readonly Color BarTrack = new(0.36f, 0.2f, 0.55f, 0.85f), BarFill = new(1f, 0.8f, 0.38f);
    static Texture2D? _barTexture;

    public override void _Ready()
    {
        _pool = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_spring.gdshader"), RenderPriority = 1 };
        _ray = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/god_ray.gdshader"), RenderPriority = 2 };
        _sparkles = new FxParticles(384, additive: true);
        AddChild(_sparkles);
    }

    /// <summary>A new level: its springs, if any.</summary>
    public void Show(PlaneWorld world)
    {
        _map = world.Map;
        foreach (var v in _views)
        {
            v.Pool.QueueFree();
            v.Ray.QueueFree();
            v.Light.QueueFree();
            v.Bank.QueueFree();
            v.Track.QueueFree();
            v.Fill.QueueFree();
            foreach (var dot in v.Dots) dot.QueueFree();
        }
        _views.Clear();
        _sparkles.Clear();
        foreach (var spring in world.Springs) _views.Add(Make(spring));
    }

    View Make(LightSpring spring)
    {
        float floor = Mathf.Min(_map!.HeightAt(spring.Position), LevelMap.BlockHeight);
        float r = SpringTuning.Radius;
        var at = new Vector3(spring.Position.X, floor, spring.Position.Y);
        var pool = new MeshInstance3D
        {
            Mesh = _floor,
            MaterialOverride = _pool,
            Position = at + Vector3.Up * 0.06f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        // The ray: from the surface, up and off to the north-west, down onto the spring.
        float reach = RayHeight * Mathf.Tan(Mathf.DegToRad(RaySlant));
        var top = new Vector3(RayFrom.X * reach, RayHeight, RayFrom.Y * reach);
        var ray = new MeshInstance3D
        {
            Mesh = _rayCone ??= RayMesh(top, r * RayTop, r * RayFoot, rings: 16),
            MaterialOverride = _ray,
            Position = at,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        ray.SetInstanceShaderParameter(SN.Of("seed"), spring.Position.X * 0.37f + spring.Position.Y * 0.11f);
        // Its light on the floor: a spot from high up the ray, its cone just covering the spring. Shadowed like hers,
        // so the rocks and kelp round it cast long slanting shadows.
        var down = -top.Normalized();
        var from = at + top * 0.7f;
        float dist = from.DistanceTo(at);
        var light = new SpotLight3D
        {
            LightColor = new Color(0.8f, 0.94f, 1f),
            LightEnergy = 3f,
            SpotRange = dist * 1.4f,
            SpotAngle = Mathf.RadToDeg(Mathf.Atan(r * 1.25f / dist)),
            SpotAngleAttenuation = 0.6f,
            ShadowEnabled = OctoShoots.Game.Settings.ViewOptions.Shadows,
            ShadowBias = 0.08f,
            ShadowBlur = 1.5f,
        };
        // Its bank: the lumens banked so far, over the spring's far edge (the top of the screen).
        var bank = HoleView.WorldTag();
        bank.Modulate = new Color(1f, 0.88f, 0.55f);
        bank.Position = at + new Vector3(0f, 0.6f, -r * 0.85f);
        AddChild(pool);
        AddChild(ray);
        AddChild(light);
        AddChild(bank);
        Sprite3D Bar(Color colour, int priority)
        {
            if (_barTexture is null)
            {
                var image = Image.CreateEmpty(BarWidth, BarHeight, false, Image.Format.Rgba8);
                image.Fill(Colors.White);
                _barTexture = ImageTexture.CreateFromImage(image);
            }
            var bar = new Sprite3D
            {
                Texture = _barTexture, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true,
                PixelSize = bank.PixelSize, NoDepthTest = true, Shaded = false, RenderPriority = priority, Modulate = colour,
                Centered = false, Offset = new Vector2(-BarWidth * 0.5f, -30f), Position = bank.Position,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(bar);
            return bar;
        }
        var track = Bar(BarTrack, 5);
        var fill = Bar(BarFill, 6);
        fill.RegionEnabled = track.RegionEnabled = true;
        light.LookAtFromPosition(from, at, Mathf.Abs(down.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
        return new View { Spring = spring, Pool = pool, Ray = ray, Light = light, Bank = bank, Track = track, Fill = fill, Floor = floor };
    }

    /// <summary>The bar after its dots: as many dots as her upgrades, the bar from after them to its fixed right end.</summary>
    void SyncDots(View v)
    {
        int step = DotSize + DotGap;
        float width = Mathf.Max(BarLeast, BarWidth - Upgrades * step);
        float left = BarWidth * 0.5f - width;
        v.Track.Offset = v.Fill.Offset = new Vector2(left, v.Track.Offset.Y);
        v.Track.RegionRect = new Rect2(0f, 0f, width, BarHeight);
        v.Fill.RegionRect = new Rect2(0f, 0f, Mathf.Max(width * Mathf.Clamp(Progress, 0f, 1f), 0.01f), BarHeight);
        if (_dotTexture is null)
        {
            var image = Image.CreateEmpty(DotSize, DotSize, false, Image.Format.Rgba8);
            float r = DotSize * 0.5f;
            for (int y = 0; y < DotSize; y++)
                for (int x = 0; x < DotSize; x++)
                {
                    float d = new Vector2(x + 0.5f - r, y + 0.5f - r).Length();
                    image.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp(r - d + 0.5f, 0f, 1f)));
                }
            _dotTexture = ImageTexture.CreateFromImage(image);
        }
        while (v.Dots.Count < Upgrades)
        {
            var dot = (Sprite3D)v.Fill.Duplicate();
            dot.Texture = _dotTexture;
            dot.RegionEnabled = false;
            AddChild(dot);
            v.Dots.Add(dot);
        }
        for (int i = 0; i < v.Dots.Count; i++)
        {
            var dot = v.Dots[i];
            dot.Visible = i < Upgrades && v.Track.Visible;
            // Right to left from the bar: the newest dot next to it.
            dot.Offset = new Vector2(left - DotGap - DotSize - (Upgrades - 1 - i) * step, v.Track.Offset.Y);
        }
    }

    /// <summary>
    /// The ray: an oblique cone, open at both ends — a circle of footRadius on the floor (at the origin) up to one of
    /// topRadius round top. UV x round it, y from the top (0) to the floor (1).
    /// </summary>
    static ArrayMesh RayMesh(Vector3 top, float topRadius, float footRadius, int rings)
    {
        const int segments = 48;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var axis = top.Normalized();
        for (int i = 0; i <= rings; i++)
            for (int j = 0; j <= segments; j++)
            {
                float v = i / (float)rings, a = j / (float)segments * Mathf.Tau;
                var round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float radius = Mathf.Lerp(topRadius, footRadius, v);
                var centre = top * (1f - v);
                // Its normal: outward from the axis.
                var n = (round - axis * round.Dot(axis)).Normalized();
                st.SetNormal(n);
                st.SetUV(new Vector2(j / (float)segments, v));
                st.AddVertex(centre + round * radius);
            }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < segments; j++)
            {
                int k = i * (segments + 1) + j, k1 = k + 1, n0 = k + segments + 1, n1 = n0 + 1;
                st.AddIndex(k); st.AddIndex(n0); st.AddIndex(k1);
                st.AddIndex(k1); st.AddIndex(n0); st.AddIndex(n1);
            }
        return st.Commit();
    }

    void SetSheet(View view, bool planar)
    {
        if (view.Planar == planar) return;
        view.Planar = planar;
        view.Pool.Mesh = planar ? PlanarEffects.Quad : _floor;
        view.Pool.Rotation = planar ? Vector3.Left * (Mathf.Pi * 0.5f) : Vector3.Zero;
        view.Pool.Scale = planar ? Vector3.One * (SpringTuning.Radius * 2f) : Vector3.One;
        if (planar && _raySheet is null)
        {
            float reach = RayHeight * Mathf.Tan(Mathf.DegToRad(RaySlant));
            using var cone = RayMesh(new Vector3(RayFrom.X * reach, RayHeight, RayFrom.Y * reach),
                SpringTuning.Radius * RayTop, SpringTuning.Radius * RayFoot, rings: 8);
            _raySheet = PlanarEffects.Sheet(cone);
        }
        view.Ray.Mesh = planar ? _raySheet : _rayCone;
        view.Ray.SetInstanceShaderParameter(SN.Of("paper_sheet"), planar);
    }

    /// <summary>A frame: each spring's light, and its sparkles (round her bell, at her, while it heals her).</summary>
    public void Sync(float dt, Camera3D? camera, Vector3 her, PlaneWorld world)
    {
        bool planar = PlanarEffects.LandmarksActive(camera);
        foreach (var v in _views)
        {
            if (v.Spring.Spent) v.Fade = Mathf.MoveToward(v.Fade, 0f, dt / SpentFade);
            bool shown = v.Fade > 0f;
            v.Pool.Visible = v.Ray.Visible = v.Light.Visible = shown;
            v.Bank.Visible = shown && v.Spring.Found;
            v.Track.Visible = v.Fill.Visible = v.Bank.Visible && Progress >= 0f;
            SyncDots(v);
            v.Bank.Text = $"{Banked:0.00} {(Mathf.Abs(Banked - 1f) < 0.005f ? "lumen" : "lumens")} banked";
            if (!shown) continue;
            SetSheet(v, planar);
            if (!v.Spring.Found)
            {
                // Dormant: only the emblem, faint, where her light falls on it.
                float seen = Mathf.Clamp(world.HerLightOn(v.Spring.Position) / FaintLight, 0f, 1f);
                v.Seen = Mathf.MoveToward(v.Seen, seen, dt * 2f);
                v.Ray.Visible = v.Light.Visible = false;
                v.Pool.SetInstanceShaderParameter(SN.Of("glow"), 0f);
                v.Pool.SetInstanceShaderParameter(SN.Of("fade"), Faint * v.Seen);
                continue;
            }
            if (v.Wake <= 0f)
            {
                // Found: a burst of sparkles as it lights up.
                var c = new Vector3(v.Spring.Position.X, v.Floor + 0.1f, v.Spring.Position.Y);
                for (int i = 0; i < 60; i++)
                {
                    float a = _sparkles.RandRange(0f, Mathf.Tau), d = Mathf.Sqrt(_sparkles.RandRange(0f, 1f)) * SpringTuning.Radius;
                    var col = _sparkles.RandRange(0f, 1f) < 0.5f ? new Color(1f, 0.88f, 0.55f) : new Color(0.75f, 0.97f, 1f);
                    _sparkles.Emit(c + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), new Vector3(0f, _sparkles.RandRange(1.5f, 3.5f), 0f) + _sparkles.RandDir() * 0.5f,
                        _sparkles.RandRange(1f, 2f), _sparkles.RandRange(0.08f, 0.16f), 0.01f, col, col with { A = 0f }, drag: 0.6f, buoyancy: 0.4f);
                }
            }
            v.Wake = Mathf.MoveToward(v.Wake, 1f, dt / WakeSeconds);
            // Fading (spent), it eases out (slow at first, then gone); found, it eases in from its faint emblem.
            float k = v.Fade * v.Fade * Mathf.Max(v.Wake * v.Wake, Faint * v.Seen);
            float store = v.Spring.PoolMax > 0f ? v.Spring.Pool / v.Spring.PoolMax : 0f;
            v.Glow = Mathf.MoveToward(v.Glow, v.Spring.Banking ? 1f : 0f, dt * 2.5f);
            v.Pool.SetInstanceShaderParameter(SN.Of("glow"), v.Glow);
            v.Pool.SetInstanceShaderParameter(SN.Of("fade"), k);
            v.Ray.SetInstanceShaderParameter(SN.Of("glow"), v.Glow);
            v.Ray.SetInstanceShaderParameter(SN.Of("store"), store);
            v.Ray.SetInstanceShaderParameter(SN.Of("fade"), k);
            v.Light.LightEnergy = (3f + 3.5f * v.Glow) * (0.6f + 0.4f * store) * k;
            v.Light.LightColor = new Color(0.8f, 0.94f, 1f).Lerp(new Color(1f, 0.86f, 0.6f), 0.45f * v.Glow);
            var at = new Vector3(v.Spring.Position.X, v.Floor, v.Spring.Position.Y);
            // While she banks (0.256.0), her light leaves her bell as a swarm of moths: motes flitting up and away, fading
            // as they go (only while lumens actually pour out, not as the glow eases off).
            v.Halo += dt * 70f * (v.Spring.Banking ? 1f : 0f) * k;
            while (v.Halo >= 1f)
            {
                v.Halo -= 1f;
                float a = _sparkles.RandRange(0f, Mathf.Tau);
                var round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var c0 = _sparkles.RandRange(0f, 1f) < 0.65f ? new Color(1f, 0.86f, 0.5f) : new Color(1f, 0.97f, 0.85f);
                // Each moth its own way: a slant off her bell, up, with a sideways flit; some spin as they go.
                var flit = round * _sparkles.RandRange(0.6f, 1.6f) + _sparkles.RandDir() * 0.6f;
                _sparkles.Emit(her + round * _sparkles.RandRange(0.1f, 0.4f) + Vector3.Up * 0.2f, flit + Vector3.Up * _sparkles.RandRange(1.8f, 3.2f),
                    _sparkles.RandRange(0.9f, 1.6f), _sparkles.RandRange(0.13f, 0.21f), 0.03f, c0, c0 with { A = 0f }, drag: 0.9f, buoyancy: 0.9f,
                    spin: _sparkles.RandRange(-9f, 9f));
            }
            // Sparkles rise from the floor while she banks.
            v.Spark += dt * 34f * v.Glow * k;
            while (v.Spark >= 1f)
            {
                v.Spark -= 1f;
                float a = _sparkles.RandRange(0f, Mathf.Tau), d = Mathf.Sqrt(_sparkles.RandRange(0f, 1f)) * SpringTuning.Radius * 0.85f;
                var from = at + new Vector3(Mathf.Cos(a) * d, 0.1f, Mathf.Sin(a) * d);
                bool gold = _sparkles.RandRange(0f, 1f) < 0.35f + 0.4f * v.Glow;
                var c0 = gold ? new Color(1f, 0.85f, 0.5f) : new Color(0.6f, 0.97f, 1f);
                _sparkles.Emit(from, new Vector3(0f, _sparkles.RandRange(0.8f, 2.2f), 0f) + _sparkles.RandDir() * 0.25f,
                    _sparkles.RandRange(1.4f, 2.6f), _sparkles.RandRange(0.06f, 0.14f), 0.01f, c0, c0 with { A = 0f }, drag: 0.4f, buoyancy: 0.5f);
            }
        }
        if (camera is not null) _sparkles.Tick(dt, camera.GlobalBasis);
    }
}
