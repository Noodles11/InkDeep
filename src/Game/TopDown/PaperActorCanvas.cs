using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Draws the playing silhouettes and their effects on the screen canvas. Their old nodes supply poses to
/// the beam and shatter queries, with no spatial draw while their canvas item is active.</summary>
public partial class PaperActorCanvas : CanvasLayer
{
    internal const Mesh.ArrayFormat HeightAndStyle = Mesh.ArrayFormat.FlagUse2DVertices |
        (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
    static readonly StringName Sources = "paper_actor_sources";
    /// <summary>The paper canvases need a RenderingDevice (none headless).</summary>
    internal static bool Requested { get; } = RenderingServer.GetRenderingDevice() is not null;
    static readonly bool Profile = Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-perf") >= 0;
    static readonly string[] ShellUniforms = { "pull", "swim", "tear", "seed", "red", "wake", "rating", "fade", "hit", "backwake", "core_look", "core_spots", "dash_cue" };
    static readonly string[] MoteUniforms = { "radius", "bright", "clip", "red", "indigo", "bomb", "flash", "dormant", "cut", "rating", "hue", "lid", "lid_lean" };
    static readonly string[] RibbonUniforms = { "hurt", "ink", "glow", "flash", "mimic", "mimic_c0", "mimic_c1", "burst", "bell_centre", "bell_radius", "own_body", "own_light", "own_tips" };
    static readonly string[] ShardUniforms = { "age", "life", "size", "push", "glow" };
    static readonly string[] SparkUniforms = { "seed", "ink", "prism_hue", "lantern", "warmth", "motion", "twin", "points", "spin", "pearl" };
    static readonly string[] TrailUniforms = { "tension", "length_scale" };
    static readonly string[] MoonBellPaint = { "pulse", "waking", "gonads", "warning", "illuminated" };
    static readonly string[] MoonStrandPaint = { "summoning", "charge_time", "illuminated" };
    static readonly string[] NoUniforms = Array.Empty<string>();
    static readonly string[] KelpPaint = { "kelp_offsets", "kelp_eye", "kelp_world", "kelp_depth", "kelp_time" };
    enum Geometry { Xz, Xy, Billboard, Shell, Shards, Needle, EffectSurface }
    static readonly string[] FilmUniforms = { "fade", "rainbow", "ink", "seed", "wobble", "hole", "lantern", "warmth", "dark", "soap", "blur", "dissolve" };
    static readonly string[] FilmPaint = { "tint", "soap_edge", "base_light" };
    enum Family { Bell, Shell, Ripple, Mote, Ribbon, Shard, Wake, Spark, Stroke, Needle, Bolt, ArmGhost, Tube, Film, MoonBell, EffectSurface }
    readonly record struct Style(Family Family, Geometry Geometry, int Order, string Shader, string[] Instance, string[] Material);
    static readonly Dictionary<string, Style> Styles = new()
    {
        ["paper_actor_sprite"] = new(Family.Bell, Geometry.Xy, 4, "canvas_actor_sprite", NoUniforms, ["sprite"]),
        // (0.385.0) Her outline over whatever covers her (the kelp over her plane, Order 8).
        ["paper_bell_outline"] = new(Family.Bell, Geometry.Xy, 9, "canvas_bell_outline", NoUniforms, ["sprite", "shown"]),
        ["paper_murkling"] = new(Family.Shell, Geometry.Shell, 1, "canvas_murkling", ShellUniforms, NoUniforms),
        ["paper_murkling_ripple"] = new(Family.Ripple, Geometry.Shell, 2, "canvas_murkling_ripple", ShellUniforms, NoUniforms),
        ["light_mote"] = new(Family.Mote, Geometry.Billboard, 6, "canvas_light_mote", MoteUniforms, NoUniforms),
        ["clementine_trail"] = new(Family.Ribbon, Geometry.Xz, 3, "canvas_clementine_trail", NoUniforms, RibbonUniforms),
        ["shatter"] = new(Family.Shard, Geometry.Shards, 2, "canvas_shatter", NoUniforms, ShardUniforms),
        ["backwake_trail"] = new(Family.Wake, Geometry.Xy, 0, "canvas_backwake_trail", TrailUniforms, NoUniforms),
        ["murk_tube"] = new(Family.Tube, Geometry.Xz, 0, "canvas_murk_tube", ["len", "on", "seed"], ["width"]),
        ["murk_smoke"] = new(Family.Tube, Geometry.Xz, 0, "canvas_murk_smoke", ["len", "span", "body", "seed", "tint"], NoUniforms),
        ["light_wash"] = new(Family.Stroke, Geometry.Xz, 0, "canvas_light_wash", NoUniforms, NoUniforms),
        ["light_stroke"] = new(Family.Stroke, Geometry.Xz, 5, "canvas_light_stroke", NoUniforms, ["use_weapon_tint"]),
        ["needle"] = new(Family.Needle, Geometry.Needle, 5, "canvas_needle", ["fade"], NoUniforms),
        ["paper_enemy_bolt"] = new(Family.Bolt, Geometry.Xy, 5, "canvas_enemy_bolt", NoUniforms, NoUniforms),
        ["oral_arm_ghost"] = new(Family.ArmGhost, Geometry.Xz, 3, "canvas_oral_arm_ghost", ["fade"], NoUniforms),
        ["light_shot"] = new(Family.Spark, Geometry.Billboard, 5, "canvas_light_shot", SparkUniforms, NoUniforms),
        ["passage_tracer"] = new(Family.Spark, Geometry.Billboard, 5, "canvas_tracer_sprite",
            ["tracer_axis", "tracer_width", "tracer_tint"], NoUniforms),
        ["plane_bubble"] = new(Family.Film, Geometry.Xz, 5, "canvas_plane_bubble", FilmUniforms, FilmPaint),
        ["vault_bubble"] = new(Family.Film, Geometry.Xz, 5, "canvas_vault_bubble", FilmUniforms, FilmPaint),
        ["hollow_moon_bell"] = new(Family.MoonBell, Geometry.Xz, 4, "canvas_hollow_moon_bell", NoUniforms, MoonBellPaint),
        ["hollow_moon_strands"] = new(Family.Ribbon, Geometry.Xz, 3, "canvas_hollow_moon_strands", NoUniforms, MoonStrandPaint),
        // (0.385.0) The Kelp Forest's strands (KelpView): under every actor, and over her above her plane.
        ["kelp_under"] = new(Family.Ribbon, Geometry.Xz, -1, "canvas_kelp_under", NoUniforms, KelpPaint),
        ["kelp_over"] = new(Family.Ribbon, Geometry.Xz, 8, "canvas_kelp_over", NoUniforms, KelpPaint),
        ["boss_paper_alpha"] = new(Family.EffectSurface, Geometry.EffectSurface, 1, "canvas_boss_alpha", NoUniforms, ["paint"]),
        ["boss_paper_add"] = new(Family.EffectSurface, Geometry.EffectSurface, 1, "canvas_boss_add", NoUniforms, ["paint"]),
        ["paper_scenery_unshaded_alpha"] = new(Family.EffectSurface, Geometry.EffectSurface, 1, "canvas_scenery_alpha",
            NoUniforms, ["paint", "vertex_colour", "glow", "glow_energy"]),
        ["paper_scenery_add"] = new(Family.EffectSurface, Geometry.EffectSurface, 1, "canvas_scenery_add",
            NoUniforms, ["paint", "vertex_colour", "glow", "glow_energy"]),
        ["pearl_floor_light"] = new(Family.EffectSurface, Geometry.EffectSurface, 0, "canvas_pearl_floor_light",
            NoUniforms, ["glow_pos", "glow_c0", "glow_c1", "glow_c2", "glow_seed", "glow_strength", "facing", "half_angle", "edge", "reach"]),
        ["seal_emblem"] = new(Family.EffectSurface, Geometry.EffectSurface, 1, "canvas_seal_emblem", NoUniforms,
            ["fill", "flash", "fade", "light_color", "shape", "ember"]),
        ["corruption_orb"] = new(Family.EffectSurface, Geometry.EffectSurface, 2, "canvas_corruption_orb",
            ["ember", "wobble", "seed", "swell", "fade", "ember_tint", "skin", "aim", "pull", "bud", "drip", "hit", "worn"],
            ["ember_color", "rim_color"]),
        ["light_core"] = new(Family.EffectSurface, Geometry.EffectSurface, 5, "canvas_light_core", ["fade"], ["tint"]),
    };

    sealed class Draw
    {
        public required MeshInstance2D Item;
        public Mesh? SourceMesh;
        public Material? SourceMaterial;
        public ShaderMaterial? Ink;
        public int BlendShapes;
        public bool Taken, Projected;
        public float EffectExtent;
        public Rect2? EffectBounds;
        public Transform3D? EffectPose;
        public GeometryInstance3D.ShadowCastingSetting? Shadow;
    }

    readonly Dictionary<MeshInstance3D, Draw> _draws = new();
    readonly Dictionary<Mesh, ArrayMesh> _shells = new();
    readonly Dictionary<string, Shader> _shaders = new();
    readonly Dictionary<string, ShaderMaterial> _inks = new();
    readonly Dictionary<Shader, Style?> _sourceStyles = new();
    readonly List<MeshInstance3D> _gone = new();
    readonly Dictionary<(Node3D, BatchKind), CanvasBatch> _batches = new();
    readonly List<(Node3D, BatchKind)> _closedBatches = new();
    static PaperActorCanvas? _current;
    internal Camera3D Camera { get; init; } = null!;
    internal bool ProjectTitle { get; init; }
    PaperSceneDepth? _sceneDepth;
    ulong? _sheetFrame;
    ulong? _opaqueFrame;
    Texture2D? _opaqueDepth;
    Vector4 _opaqueRect, _opaqueSample;
    bool _opaquePublished;
    bool _sceneDepthActive;
    bool _depthRequested;
    bool _projected, _depthPublished;
    Vector2 _sceneRange;
    Transform2D _lastView;
    bool _active;
    Node2D _actors = null!;

    public override void _Ready()
    {
        Layer = -2; // The frame samples actors before the HUD. The shore draws immediately below them.
        ProcessPriority = 65;
        Visible = false;
        _actors = new Node2D();
        AddChild(_actors);
        if (RenderingServer.GetRenderingDevice() is not null)
        {
            _sceneDepth = new PaperSceneDepth();
            Camera.Compositor = new Compositor { CompositorEffects = [_sceneDepth] };
        }
    }

    internal static void Track(MeshInstance3D source)
    {
        if (Requested && !source.IsInGroup(Sources)) source.AddToGroup(Sources);
    }

    internal void UseSheetsThisFrame() => _sheetFrame = Engine.GetProcessFrames();
    internal void UseOpaqueDepthThisFrame(Texture2D depth, Vector4 rect, Vector4 sample)
    {
        _opaqueFrame = Engine.GetProcessFrames();
        _opaqueRect = rect;
        _opaqueSample = sample;
        if (_opaqueDepth != depth)
        {
            _opaqueDepth = depth;
            _opaquePublished = false;
        }
    }

    void PublishOpaqueDepth(bool active)
    {
        if (active)
        {
            RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_opaque_rect"), _opaqueRect);
            RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_opaque_sample"), _opaqueSample);
        }
        if (active == _opaquePublished) return;
        if (active && !_opaquePublished && _opaqueDepth is not null)
            RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_opaque_depth"), _opaqueDepth);
        RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_use_opaque_depth"), active);
        _opaquePublished = active;
    }

    void Frame(Transform2D screenFromWorld, bool fromScene)
    {
        if (_current != this)
        {
            _depthPublished = false;
            _opaquePublished = false;
            _sceneRange = new Vector2(float.NaN, float.NaN);
        }
        if (_current != this || _sceneDepthActive != fromScene)
            RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_use_scene_depth"), _sceneDepthActive = fromScene);
        if (fromScene) UpdateSceneRange();
        if (fromScene || _projected) PublishDepth();
        _current = this;
        _active = Visible = true;
        if (_lastView != screenFromWorld) Transform = _lastView = screenFromWorld;
    }

    void Stop()
    {
        if (!_active) return;
        if (_current == this) ClearCurrent();
        _active = Visible = false;
        foreach (var batch in _batches.Values) batch.Hide();
        foreach (var (source, draw) in _draws)
            if (IsInstanceValid(source)) Restore(source, draw);
    }

    public override void _ExitTree()
    {
        _sceneDepth?.Release();
        if (_current == this) ClearCurrent();
        if (!_active) return;
        _active = false;
        // The scene may be quitting. Avoid relinking light and geometry instances during world teardown.
        foreach (var (source, draw) in _draws)
            if (draw.Taken && IsInstanceValid(source) && source.IsInsideTree())
                Callable.From(() =>
                {
                    if (IsInstanceValid(source) && source.IsInsideTree())
                        RestoreSpatial(source, draw);
                }).CallDeferred();
    }

    static void ClearCurrent()
    {
        _current = null;
        RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_use_scene_depth"), false);
        RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_use_opaque_depth"), false);
    }

    public override void _Process(double delta)
    {
        var viewport = GetViewport();
        var camera = Camera;
        bool current = camera == viewport.GetCamera3D();
        bool overhead = current && PaperCameraFrame.Supports(camera);
        bool projected = current && (ProjectTitle || !overhead);
        bool sheets = !projected && overhead && _sheetFrame == Engine.GetProcessFrames();
        bool needSceneDepth = !projected && overhead && !sheets;
        bool opaque = sheets && _opaqueFrame == Engine.GetProcessFrames();
        bool captureDepth = needSceneDepth ||
            (projected && _sceneDepth is { } depth && (!depth.Ready || _projectedBatchFrame == Engine.GetProcessFrames()));
        if (!current || (needSceneDepth && _sceneDepth is not { Ready: true }))
        {
            EnableDepth(captureDepth);
            Stop();
            return;
        }
        if (projected && !_projected)
            foreach (var batch in _batches.Values) batch.Hide();
        _projected = projected;
        Frame(projected ? Transform2D.Identity : PaperCameraFrame.From(camera, LevelMap.SwimBand).ScreenFromWorld, needSceneDepth);
        PublishOpaqueDepth(opaque);
        if (opaque) UpdateSceneRange();
        if (projected) UpdateEffectView();
        uint mask = camera.CullMask;
        var eye = camera.GlobalBasis;
        bool? effectDepthAvailable = null;
        foreach (var node in GetTree().GetNodesInGroup(Sources))
        {
            if (node is not MeshInstance3D source || source.GetViewport() != viewport) continue;
            _draws.TryGetValue(source, out var draw);
            if (!source.IsVisibleInTree() || (source.Layers & mask) == 0 || source.Mesh is not { } mesh ||
                (source.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly && draw?.Shadow is null) ||
                source.MaterialOverride is not { } material || StyleFor(material) is not { } style ||
                (projected && !CanProject(style)) ||
                !Supported(source, mesh, style))
            {
                if (draw is not null) Restore(source, draw);
                continue;
            }
            if (style.Geometry == Geometry.EffectSurface || projected && (ProjectsSurface(style) || style.Shader == "canvas_clementine_trail"))
            {
                captureDepth = true;
                if ((effectDepthAvailable ??= ShareEffectDepth()) != true)
                {
                    if (draw is not null) Restore(source, draw);
                    continue;
                }
            }
            draw ??= AddDraw(source);
            if (projected && style.Family is Family.Spark or Family.Mote) captureDepth = true;
            Sync(source, mesh, material, style, draw, eye);
        }
        EnableDepth(captureDepth);
        _gone.Clear();
        foreach (var (source, draw) in _draws)
        {
            if (IsInstanceValid(source)) continue;
            draw.Item.QueueFree();
            _gone.Add(source);
        }
        foreach (var source in _gone) _draws.Remove(source);
        _closedBatches.Clear();
        foreach (var (key, batch) in _batches)
        {
            if (IsInstanceValid(key.Item1))
            {
                batch.Item.Visible = key.Item1.IsVisibleInTree();
                continue;
            }
            batch.Item.QueueFree();
            _closedBatches.Add(key);
        }
        foreach (var key in _closedBatches) _batches.Remove(key);
    }

    static bool ProjectsSurface(Style style) => style.Family is Family.Stroke or Family.Shard or Family.ArmGhost or Family.MoonBell ||
        style.Shader == "canvas_hollow_moon_strands";

    bool CanProject(Style style) => style.Family is Family.Bell or Family.EffectSurface || ProjectsSurface(style) ||
        style.Shader == "canvas_clementine_trail" ||
        (style.Family is Family.Spark or Family.Mote && _depthPublished);

    Style? StyleFor(Material material) => material switch
    {
        ShaderMaterial { Shader: { } shader } => StyleFor(shader),
        StandardMaterial3D
        {
            ShadingMode: BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency: BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode: BaseMaterial3D.CullModeEnum.Back,
            NoDepthTest: false,
            BlendMode: BaseMaterial3D.BlendModeEnum.Add or BaseMaterial3D.BlendModeEnum.Mix,
        } paint => Styles[paint.BlendMode == BaseMaterial3D.BlendModeEnum.Add ? "boss_paper_add" : "boss_paper_alpha"],
        _ => null,
    };

    Style? StyleFor(Shader shader)
    {
        if (_sourceStyles.TryGetValue(shader, out var cached)) return cached;
        return _sourceStyles[shader] = Styles.TryGetValue(shader.ResourcePath.GetFile().GetBaseName(), out var style)
            ? style : null;
    }

    bool Supported(MeshInstance3D source, Mesh mesh, Style style) => mesh.GetSurfaceCount() > 0 && (style.Family switch
    {
        Family.Shell or Family.Ripple => mesh is ArrayMesh,
        Family.Shard when _projected => mesh is ArrayMesh && PlanarEffects.Active(Camera, projected: true),
        Family.Shard or Family.Ribbon or Family.Stroke or Family.Needle or Family.ArmGhost or Family.MoonBell =>
            mesh is ArrayMesh planar && (planar.SurfaceGetFormat(0) & Mesh.ArrayFormat.FlagUse2DVertices) != 0,
        Family.Wake => Mathf.Abs(source.Basis.Y.Z) > 0.99f,
        Family.Film => mesh == PlanarEffects.BubbleCap,
        Family.EffectSurface => mesh.GetSurfaceCount() == 1 &&
            source.CastShadow != GeometryInstance3D.ShadowCastingSetting.DoubleSided &&
            (mesh is not ArrayMesh surface || surface.SurfaceGetPrimitiveType(0) == Mesh.PrimitiveType.Triangles),
        _ => true,
    });

    Draw AddDraw(MeshInstance3D source)
    {
        var item = new MeshInstance2D { Visible = false };
        _actors.AddChild(item);
        return _draws[source] = new Draw { Item = item };
    }

    static void Restore(MeshInstance3D source, Draw draw)
    {
        if (draw.Taken) RestoreSpatial(source, draw);
        draw.Taken = draw.Item.Visible = false;
    }

    static void RestoreSpatial(MeshInstance3D source, Draw draw)
    {
        if (draw.Shadow is { } shadow && source.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly)
            source.CastShadow = shadow;
        draw.Shadow = null;
        RenderingServer.InstanceSetVisible(source.GetInstance(), source.IsVisibleInTree());
    }

    void Sync(MeshInstance3D source, Mesh sourceMesh, Material material, Style style, Draw draw, Basis eye)
    {
        var item = draw.Item;
        if (!ReferenceEquals(draw.SourceMaterial, material) || draw.Projected != _projected)
        {
            draw.SourceMaterial = material;
            draw.Projected = _projected;
            if (!_shaders.TryGetValue(style.Shader, out var shader))
            {
                _shaders[style.Shader] = shader = GD.Load<Shader>($"res://assets/shaders/{style.Shader}.gdshader");
                if (Profile) GD.Print($"Canvas actors ({(_projected ? "camera projection" : _sceneDepthActive ? "scene depth" : "reef sheets")}): {style.Shader}");
            }
            bool projectedMote = style.Family == Family.Mote;
            if (style.Material.Length > 0 || (_projected && !projectedMote))
                draw.Ink = new ShaderMaterial { Shader = shader };
            else
            {
                if (!_inks.TryGetValue(style.Shader, out var ink))
                    _inks[style.Shader] = ink = new ShaderMaterial { Shader = shader };
                draw.Ink = ink;
            }
            item.Material = draw.Ink;
            if (_projected && !projectedMote) draw.Ink.SetShaderParameter(SN.Of("projected_view"), true);
            if (projectedMote && !_projected)
                item.SetInstanceShaderParameter(SN.Of("mote_projection"), new Vector4(0f, 0f, 0f, -1f));
            if (draw.EffectBounds.HasValue)
                RenderingServer.CanvasItemSetCustomRect(item.GetCanvasItem(), false);
            draw.EffectBounds = null;
            draw.EffectPose = null;
            draw.SourceMesh = null;
            item.ZIndex = style.Order;
        }
        if (!ReferenceEquals(draw.SourceMesh, sourceMesh))
        {
            draw.SourceMesh = sourceMesh;
            draw.BlendShapes = style.Geometry == Geometry.Shell ? source.GetBlendShapeCount() : 0;
            if (style.Geometry == Geometry.EffectSurface)
            {
                var box = sourceMesh.GetAabb();
                draw.EffectExtent = box.Position.Abs().Max(box.End.Abs()).Length();
            }
            item.Mesh = style.Geometry switch
            {
                Geometry.Shell => Shell((ArrayMesh)sourceMesh),
                Geometry.Shards => Shards((ArrayMesh)sourceMesh),
                Geometry.EffectSurface => ProjectedEffect(sourceMesh),
                Geometry.Billboard when style.Family == Family.Mote => PlanarEffects.Mote,
                Geometry.Billboard => PlanarEffects.Quad,
                Geometry.Xz when style.Family == Family.Tube => PlanarEffects.Quad,
                Geometry.Xz when style.Family == Family.MoonBell => MoonBellGeometry,
                _ => sourceMesh,
            };
        }
        var pose = source.GlobalTransform;
        var basis = pose.Basis;
        var x = basis.X;
        var z = style.Geometry == Geometry.Xy ? basis.Y : basis.Z;
        if (style.Geometry == Geometry.Billboard)
        {
            // The original mote shader replaces the model's basis with the camera's unit axes.
            x = style.Family == Family.Mote ? eye.X : eye.X * basis.X.Length();
            z = style.Family == Family.Mote ? eye.Y : eye.Y * basis.Y.Length();
        }
        if (style.Geometry == Geometry.Needle)
        {
            z = basis.Y;
            x = new Vector3(-z.Z, 0f, z.X);
        }
        if (style.Geometry == Geometry.EffectSurface || (_projected && ProjectsSurface(style)))
            PlaceEffect(draw, pose);
        else if (_projected)
        {
            if (style.Family is Family.Bell or Family.Spark or Family.Mote)
            {
                var view = BillboardView();
                if (!view.TryProject(pose.Origin, x, z, out var screen, out float depth))
                {
                    Restore(source, draw);
                    return;
                }
                item.Transform = screen;
                if (style.Family == Family.Spark)
                {
                    var direction = style.Shader == "canvas_tracer_sprite" ? "tracer_axis" : "motion";
                    var motion = source.GetInstanceShaderParameter(SN.Of(direction)).AsVector4();
                    var aim = view.CameraFromWorld.Basis * new Vector3(motion.X, motion.Y, motion.Z);
                    draw.Ink!.SetShaderParameter(SN.Of("projected_shot_depth"), depth);
                    draw.Ink.SetShaderParameter(SN.Of("projected_shot_aim"), new Vector2(aim.X, aim.Y));
                }
                else if (style.Family == Family.Mote)
                {
                    if (depth < 0f || depth > 1f)
                    {
                        Restore(source, draw);
                        return;
                    }
                    var at = pose.Origin;
                    item.SetInstanceShaderParameter(SN.Of("mote_projection"), new Vector4(at.X, at.Y, at.Z, depth));
                }
            }
            else
            {
                item.Transform = Transform2D.Identity;
                draw.Ink!.SetShaderParameter(SN.Of("actor_view_projection"), _effectView.Clip);
                draw.Ink.SetShaderParameter(SN.Of("actor_view_pixels"), _effectView.Pixels);
            }
        }
        else item.Transform = new Transform2D(Xz(x), Xz(z), Xz(pose.Origin));
        if (style.Geometry == Geometry.Shell)
        {
            float morph = draw.BlendShapes == 0 ? 0f : source.GetBlendShapeValue(0);
            if (draw.BlendShapes == 3)
                morph += (1f + MagnetMotion.ExtraCurl) * source.GetBlendShapeValue(1) - MagnetMotion.ExtraCurl * source.GetBlendShapeValue(2);
            item.SetInstanceShaderParameter(SN.Of("actor_pose"), new Vector3(pose.Origin.Y, basis.Y.Length(), morph));
        }
        else if (style.Family == Family.Film)
            item.SetInstanceShaderParameter(SN.Of("film_elevation"), new Vector2(pose.Origin.Y, basis.Y.Length()));
        else if (style.Family == Family.MoonBell)
        {
            item.SetInstanceShaderParameter(SN.Of("moon_elevation"), new Vector4(pose.Origin.Y, basis.X.Y, basis.Y.Y, basis.Z.Y));
            item.SetInstanceShaderParameter(SN.Of("moon_lean"), Xz(basis.Y));
        }
        else if (style.Family is not (Family.Ribbon or Family.Stroke or Family.EffectSurface))
            item.SetInstanceShaderParameter(SN.Of("actor_y"), pose.Origin.Y);
        foreach (string key in style.Instance)
        {
            var name = SN.Of(key);
            item.SetInstanceShaderParameter(name, source.GetInstanceShaderParameter(name));
        }
        foreach (string key in style.Material)
        {
            var name = SN.Of(key);
            Variant value = material is ShaderMaterial shader ? shader.GetShaderParameter(name) : ((StandardMaterial3D)material).AlbedoColor;
            if (value.VariantType != Variant.Type.Nil) draw.Ink!.SetShaderParameter(name, value);
        }
        if (style.Geometry == Geometry.EffectSurface && source.CastShadow == GeometryInstance3D.ShadowCastingSetting.On)
        {
            draw.Shadow = source.CastShadow;
            source.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
            RenderingServer.InstanceSetVisible(source.GetInstance(), true);
        }
        else if (draw.Shadow is null || source.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly)
        {
            draw.Shadow = null;
            RenderingServer.InstanceSetVisible(source.GetInstance(), false);
        }
        draw.Taken = item.Visible = true;
    }

    static Vector2 Xz(Vector3 point) => new(point.X, point.Z);

    static ArrayMesh? _moonBellGeometry;
    static ArrayMesh MoonBellGeometry
    {
        get
        {
            if (_moonBellGeometry is not null) return _moonBellGeometry;
            using var guide = BellView.BakeBell(20, 72);
            return _moonBellGeometry = PaperBellView.Flatten(guide);
        }
    }

    ArrayMesh Shell(ArrayMesh source)
    {
        if (_shells.TryGetValue(source, out var mesh)) return mesh;
        using var arrays = source.SurfaceGetArrays(0);
        var positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var rims = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        var poses = source.SurfaceGetBlendShapeArrays(0);
        Vector3[]? target = null, directions = null;
        if (poses.Count > 0)
        {
            using var pose = poses[0];
            target = pose[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            directions = pose[(int)Mesh.ArrayType.Normal].AsVector3Array();
        }
        var vertices = new Vector2[positions.Length];
        var shape = new float[vertices.Length * 4];
        var facing = new float[shape.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            int j = i * 4;
            vertices[i] = Xz(positions[i]);
            shape[j] = normals[i].X;
            shape[j + 1] = normals[i].Z;
            if (target is not null && directions is not null)
            {
                shape[j + 2] = target[i].X - positions[i].X;
                shape[j + 3] = target[i].Z - positions[i].Z;
                facing[j] = directions[i].X - normals[i].X;
                facing[j + 1] = directions[i].Z - normals[i].Z;
            }
            facing[j + 2] = rims[i].X;
            facing[j + 3] = rims[i].Y;
        }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = default(Variant);
        arrays[(int)Mesh.ArrayType.Custom0] = shape;
        arrays[(int)Mesh.ArrayType.Custom1] = facing;
        return _shells[source] = PackedMesh(arrays, Mesh.ArrayCustomFormat.RgbaFloat, new Aabb(new Vector3(-3f, -3f, -0.01f), new Vector3(6f, 6f, 0.02f)));
    }

    static ArrayMesh Shards(ArrayMesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        var positions = arrays[(int)Mesh.ArrayType.Vertex];
        var rims = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var (vertices, heights) = SurfaceCoordinates(positions, arrays[(int)Mesh.ArrayType.Custom0]);
        var shape = new float[vertices.Length * 3];
        var facing = new float[shape.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            int j = i * 3;
            shape[j] = heights[i];
            shape[j + 1] = rims[i].X;
            shape[j + 2] = rims[i].Y;
            facing[j] = normals[i].X;
            facing[j + 1] = normals[i].Y;
            facing[j + 2] = normals[i].Z;
        }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = default(Variant);
        arrays[(int)Mesh.ArrayType.TexUV2] = default(Variant);
        arrays[(int)Mesh.ArrayType.Custom0] = shape;
        arrays[(int)Mesh.ArrayType.Custom1] = facing;
        return PackedMesh(arrays, Mesh.ArrayCustomFormat.RgbFloat, new Aabb(new Vector3(-8f, -8f, -0.01f), new Vector3(16f, 16f, 0.02f)));
    }

    static ArrayMesh PackedMesh(Godot.Collections.Array arrays, Mesh.ArrayCustomFormat format, Aabb bounds)
    {
        var custom = (ulong)format;
        var flags = Mesh.ArrayFormat.FlagUse2DVertices | (Mesh.ArrayFormat)((custom << (int)Mesh.ArrayFormat.FormatCustom0Shift)
            | (custom << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        var mesh = new ArrayMesh { CustomAabb = bounds };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags);
        return mesh;
    }
}
