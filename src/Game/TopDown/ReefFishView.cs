using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The reef fish on screen (docs/archive/REEF-FISH-PROPOSAL.md §4), presentation only: a MultiMesh per school, per anemone's
/// clownfish and for the tangs (ReefFishMeshes in reef_fish.gdshader), bounded to where its fish are so a group off the
/// screen is not drawn. Each fish swum from the sim's position, heading and speed — its stroke quickening with its pace,
/// a bank into turns, a slow bob, a tang dipping its nose to graze — at its kind's depth in the water: clownfish low over
/// their anemones (drawn here too), chromis schools a little under the swim level, tangs at it.
/// </summary>
public partial class ReefFishView : Node3D
{
    sealed class Pose
    {
        public float Yaw, Roll, Pitch, Tail, Fin, Swim, Height = float.NaN, Time;
        public int Group, Slot;
    }

    /// <summary>Fish drawn together: one kind's, about one anemone or in one school (or all the tangs).</summary>
    sealed class Group
    {
        public MultiMesh Mesh = null!;
        public Vector3 Min, Max;
        public float[]? Instances;
        public bool Dirty;
        /// <summary>(0.401.0) Its layer (PaperLayers) and, while the paper canvas draws, its own MultiMesh there (a blur of
        /// quads off the layers in focus).</summary>
        public int Layer, Kind;
        public MultiMesh? Flat;
        public bool Blur;
    }
    const int InstanceStride = 20;

    /// <summary>A kind's swimming: its cruising speed, its stroke and fin beats (Hz, at rest → at cruise), its shader's reach.</summary>
    sealed record Style(ReefFishMeshes.Spec Spec, float Cruise, float StrokeRest, float StrokeCruise, float FinBeat, float Waves, float WaveAmp, float TailAmp, float FinAmp);

    static readonly Style[] Styles =
    {
        new(ReefFishMeshes.Clownfish, ReefFishTuning.ClownSpeed, 1.2f, 3.4f, 3.6f, 0.8f, 0.07f, 0.35f, 0.6f),
        new(ReefFishMeshes.BlueTang, ReefFishTuning.TangSpeed, 0.5f, 1.8f, 2.2f, 0.7f, 0.04f, 0.22f, 0.75f),
        new(ReefFishMeshes.Chromis, 1.5f, 2f, 5f, 5.5f, 1f, 0.09f, 0.4f, 0.4f),
    };

    static readonly Color[] AnemoneColours = { new(0.74f, 0.62f, 0.42f), new(0.6f, 0.7f, 0.45f), new(0.76f, 0.56f, 0.72f) };

    readonly Mesh[] _bodies = new Mesh[3];
    readonly ShaderMaterial[] _materials = new ShaderMaterial[3];
    ShaderMaterial _anemone = null!;
    Mesh _anemoneMesh = null!;
    /// <summary>Each anemone's own MultiMesh and where it stands (the adventure hides one while it is an Inkwarden).</summary>
    readonly List<(MultiMesh Mesh, Transform3D At)> _anemones = new();
    readonly List<Group> _groups = new();
    readonly List<Node> _nodes = new();
    readonly List<Pose> _poses = new();
    readonly List<float> _hostTops = new();
    /// <summary>The fish and anemones its poses were made for (an open level's chunks bring theirs and take them away).</summary>
    readonly List<PlaneReefFish> _shownFish = new();
    readonly List<PlaneAnemone> _shownAnemones = new();
    /// <summary>Whether each anemone is shown as turned (hidden), so it is set only when that changes.</summary>
    readonly List<bool> _hidden = new();
    LevelMap? _map;
    bool _planar;
    /// <summary>Fish farther than this from her are off the screen: they keep their last pose (metres).</summary>
    const float Drawn = 50f;

    public override void _Ready()
    {
        _planar = PlanarEffects.ReefLifeActive;
        var shader = GD.Load<Shader>("res://assets/shaders/reef_fish.gdshader");
        for (int k = 0; k < Styles.Length; k++)
        {
            var st = Styles[k];
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("kind"), k);
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("body_length"), st.Spec.Length);
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("waves"), st.Waves);
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("wave_amp"), st.WaveAmp);
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("tail_amp"), st.TailAmp);
            material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("fin_amp"), st.FinAmp);
            material.SetShaderParameter(SN.Of("paper_fish"), _planar);
            _materials[k] = material;
            var body = ReefFishMeshes.Build(st.Spec);
            _bodies[k] = _planar ? PlanarEffects.FishSheet(body) : body;
            if (_planar) body.Dispose();
        }
        _anemone = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/anemone.gdshader") };
        _anemone.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("tip_color"), new Color(0.97f, 0.9f, 0.72f));
        _anemoneMesh = ReefMeshes.Anemone();
    }

    MultiMesh Add(Mesh mesh, Material material, int count, bool shadow)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = mesh, InstanceCount = count };
        var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(node);
        _nodes.Add(node);
        return mm;
    }

    /// <summary>A new level: its anemones in place, a pose for every fish.</summary>
    public void Show(PlaneWorld world)
    {
        _map = world.Map;
        foreach (var node in _nodes) node.QueueFree();
        _nodes.Clear();
        _anemones.Clear();
        _hidden.Clear();
        _groups.Clear();
        _poses.Clear();
        _shownFish.Clear();
        _shownFish.AddRange(world.ReefFish);
        _shownAnemones.Clear();
        _shownAnemones.AddRange(world.Anemones);
        var index = new Dictionary<(ReefFishKind, int, int), int>();
        var layers = new List<int>();
        var counts = new List<int>();
        var kinds = new List<ReefFishKind>();
        foreach (var f in world.ReefFish)
        {
            var key = (f.Kind, f.Kind == ReefFishKind.BlueTang ? -1 : f.Host, LayerOf(f, world));
            if (!index.TryGetValue(key, out int g))
            {
                index[key] = g = counts.Count;
                counts.Add(0);
                kinds.Add(f.Kind);
                layers.Add(key.Item3);
            }
            _poses.Add(new Pose { Group = g, Slot = counts[g]++, Time = f.Id * 0.73f });
        }
        for (int g = 0; g < counts.Count; g++)
            _groups.Add(new Group
            {
                Mesh = Add(_bodies[(int)kinds[g]], _materials[(int)kinds[g]], counts[g], shadow: true),
                Instances = _planar ? new float[counts[g] * InstanceStride] : null,
                Layer = layers[g], Kind = (int)kinds[g],
            });
        DropFlat();

        _hostTops.Clear();
        for (int i = 0; i < world.Anemones.Count; i++)
        {
            var a = world.Anemones[i];
            float floor = world.Map.HeightAt(a.Position);
            var basis = new Basis(Vector3.Up, i * 2.4f).Scaled(Vector3.One * a.Scale);
            var mm = Add(_anemoneMesh, _anemone, 1, shadow: true);
            var place = new Transform3D(basis, new Vector3(a.Position.X, floor, a.Position.Y));
            mm.SetInstanceTransform(0, place);
            _anemones.Add((mm, place));
            _hidden.Add(false);
            var c = AnemoneColours[i % AnemoneColours.Length];
            mm.SetInstanceCustomData(0, new Color(c.R, c.G, c.B, 0f));
            // Where its clownfish nestle: among the tentacles, a little under their tips.
            _hostTops.Add(floor + 0.95f * a.Scale);
        }
    }

    // (0.401.0) The paper canvas's own drawing of them: each group (and each anemone, with its clownfish) on its layer.
    static readonly Color[] BlurColours = { new(0.95f, 0.5f, 0.15f), new(0.12f, 0.3f, 0.85f), new(0.35f, 0.75f, 0.7f) };
    static readonly StringName LayerUnder = "layer_under";
    const float BlurBreadth = 0.11f, AnemoneReach = 0.35f;
    Node2D? _flatRoot;
    readonly List<Node2D> _flatNodes = new();
    readonly List<(MultiMesh Mesh, int Layer, bool Blur)> _flatAnemones = new();
    ShaderMaterial[]? _flatInks, _blurInks;
    ShaderMaterial? _flatAnemoneInk, _blurAnemoneInk;
    Mesh[]? _flatBodies;
    Mesh? _flatAnemoneMesh;
    bool Flat => _flatRoot is not null;

    /// <summary>A fish's layer: a school's always her plane (its arrow is read there), a clownfish with an anemone its
    /// anemone's, any other one of the layers in view, steady for the fish.</summary>
    static int LayerOf(PlaneReefFish f, PlaneWorld world) => f.Kind switch
    {
        ReefFishKind.Chromis => 0,
        ReefFishKind.Clownfish when f.Host >= 0 && f.Host < world.Anemones.Count => AnemoneLayer(world.Anemones[f.Host]),
        _ => PaperLayers.Pick(f.Id * 0.7311f + 3.1f, -PaperLayers.Highest, PaperLayers.Deepest),
    };

    static int AnemoneLayer(PlaneAnemone a) => PaperLayers.Pick(a.Scale * 113.7f, -PaperLayers.Highest, PaperLayers.Deepest);

    /// <summary>Only her plane and the sheet next to it either side are in focus: farther, a fish is drawn as its blur.</summary>
    static bool Blurred(int layer) => layer is < -1 or > 1;

    void DropFlat()
    {
        foreach (var node in _flatNodes) node.QueueFree();
        _flatNodes.Clear();
        _flatAnemones.Clear();
        foreach (var g in _groups) g.Flat = null;
        _flatRoot = null;
    }

    MultiMesh AddFlat(Node2D root, Mesh mesh, Material ink, int count, int layer)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = count };
        var node = new MultiMeshInstance2D { Multimesh = mm, Material = ink, ZIndex = PaperLayers.Order(layer) };
        node.SetInstanceShaderParameter(LayerUnder, PaperLayers.Under(layer));
        root.AddChild(node);
        _flatNodes.Add(node);
        return mm;
    }

    /// <summary>While the paper canvas draws for it, its groups and anemones there (the 3D ones hidden); else the 3D ones.</summary>
    void Flatten(PlaneWorld world)
    {
        var root = PaperActorCanvas.Root(this);
        if (root == _flatRoot) return;
        DropFlat();
        foreach (var node in _nodes) ((Node3D)node).Visible = root is null;
        if (root is null) return;
        _flatRoot = root;
        if (_flatInks is null)
        {
            var shader = GD.Load<Shader>("res://assets/shaders/canvas_reef_fish.gdshader");
            var blur = GD.Load<Shader>("res://assets/shaders/canvas_reef_fish_blur.gdshader");
            _flatInks = new ShaderMaterial[Styles.Length];
            _blurInks = new ShaderMaterial[Styles.Length];
            _flatBodies = new Mesh[Styles.Length];
            for (int k = 0; k < Styles.Length; k++)
            {
                var st = Styles[k];
                var ink = _flatInks[k] = new ShaderMaterial { Shader = shader };
                ink.SetShaderParameter(SN.Of("kind"), k);
                ink.SetShaderParameter(SN.Of("body_length"), st.Spec.Length);
                ink.SetShaderParameter(SN.Of("waves"), st.Waves);
                ink.SetShaderParameter(SN.Of("wave_amp"), st.WaveAmp);
                ink.SetShaderParameter(SN.Of("tail_amp"), st.TailAmp);
                ink.SetShaderParameter(SN.Of("fin_amp"), st.FinAmp);
                _blurInks[k] = new ShaderMaterial { Shader = blur };
                _blurInks[k].SetShaderParameter(SN.Of("body_colour"), BlurColours[k]);
                using var body = ReefFishMeshes.Build(st.Spec);
                _flatBodies[k] = PlanarEffects.FishCanvas(body);
            }
            _flatAnemoneInk = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_anemone.gdshader") };
            _flatAnemoneInk.SetShaderParameter(SN.Of("tip_color"), new Color(0.97f, 0.9f, 0.72f));
            _blurAnemoneInk = new ShaderMaterial { Shader = blur };
            _blurAnemoneInk.SetShaderParameter(SN.Of("body_colour"), new Color(0.72f, 0.6f, 0.48f));
            _flatAnemoneMesh = PlanarEffects.AnemoneCanvas((ArrayMesh)_anemoneMesh);
        }
        foreach (var g in _groups)
        {
            g.Blur = Blurred(g.Layer);
            int count = g.Mesh.InstanceCount;
            g.Flat = g.Blur ? AddFlat(root, PlanarEffects.Quad, _blurInks![g.Kind], count, g.Layer)
                : AddFlat(root, _flatBodies![g.Kind], _flatInks[g.Kind], count, g.Layer);
            for (int i = 0; i < count; i++) g.Flat.SetInstanceTransform2D(i, new Transform2D(0f, Vector2.Zero).ScaledLocal(Vector2.Zero));
        }
        for (int i = 0; i < world.Anemones.Count; i++)
        {
            int layer = AnemoneLayer(world.Anemones[i]);
            bool blur = Blurred(layer);
            var mm = blur ? AddFlat(root, PlanarEffects.Quad, _blurAnemoneInk!, 1, layer) : AddFlat(root, _flatAnemoneMesh!, _flatAnemoneInk!, 1, layer);
            var c = AnemoneColours[i % AnemoneColours.Length];
            if (!blur) mm.SetInstanceCustomData(0, new Color(c.R, c.G, c.B, 0f));
            _flatAnemones.Add((mm, layer, blur));
        }
    }

    /// <summary>The anemones on the canvas, each on its layer (its clownfish's), a turned one gone.</summary>
    void FlatAnemones(PlaneWorld world, float view)
    {
        for (int i = 0; i < _flatAnemones.Count && i < world.Anemones.Count && i < _anemones.Count; i++)
        {
            var (mm, layer, blur) = _flatAnemones[i];
            var a = world.Anemones[i];
            if (a.Turned)
            {
                mm.SetInstanceTransform2D(0, new Transform2D(0f, Vector2.Zero).ScaledLocal(Vector2.Zero));
                continue;
            }
            float under = PaperLayers.Under(layer);
            var at = OnCanvas(_anemones[i].At.Origin);
            if (!blur)
            {
                mm.SetInstanceTransform2D(0, PaperLayers.Seen(new Transform2D(i * 2.4f, at).ScaledLocal(Vector2.One * a.Scale), under));
                continue;
            }
            float reach = AnemoneReach * a.Scale, r = PaperLayers.Blur(under, view);
            mm.SetInstanceTransform2D(0, PaperLayers.Seen(new Transform2D(0f, at).ScaledLocal(Vector2.One * 2f * (reach + r)), under));
            mm.SetInstanceCustomData(0, new Color(reach, reach, r, 0f));
        }
    }

    float ViewMetres => GetViewport().GetCamera3D() is { } camera ? camera.Size : 20f;

    Vector2 OnCanvas(Vector3 at)
    {
        var g = ToGlobal(at);
        return new Vector2(g.X, g.Z);
    }

    /// <summary>One fish on the canvas, on its group's layer: its body, or (out of focus) its blur laid along it.</summary>
    void WriteFlat(Group group, int slot, Transform3D transform, Color tint, Color swim, float length, float view)
    {
        var b = transform.Basis;
        float under = PaperLayers.Under(group.Layer);
        var at = OnCanvas(transform.Origin);
        if (!group.Blur)
        {
            var t = new Transform2D(new Vector2(b.X.X, b.X.Z), new Vector2(b.Z.X, b.Z.Z), at);
            group.Flat!.SetInstanceTransform2D(slot, PaperLayers.Seen(t, under));
            group.Flat.SetInstanceColor(slot, tint);
            group.Flat.SetInstanceCustomData(slot, swim);
            return;
        }
        var along = new Vector2(b.X.X, b.X.Z).Normalized();
        float r = PaperLayers.Blur(under, view), half = 0.5f * length, breadth = BlurBreadth * length;
        var blob = new Transform2D(along * 2f * (half + r), new Vector2(-along.Y, along.X) * 2f * (breadth + r), at);
        group.Flat!.SetInstanceTransform2D(slot, PaperLayers.Seen(blob, under));
        group.Flat.SetInstanceCustomData(slot, new Color(half, breadth, r, tint.R));
    }

    static bool Same<T>(List<T> shown, List<T> now) where T : class
    {
        if (shown.Count != now.Count) return false;
        for (int i = 0; i < now.Count; i++)
            if (!ReferenceEquals(shown[i], now[i])) return false;
        return true;
    }

    public void Sync(PlaneWorld world, float dt)
    {
        if (_map is null) return;
        // Fish come into the reef (those Drippus Prime took, swimming out of it as it is freed): a pose for each.
        // (On an open level the fish and anemones of chunks that left and came in may number as before: each is checked.)
        if (!Same(_shownFish, world.ReefFish) || !Same(_shownAnemones, world.Anemones)) Show(world);
        Flatten(world);
        float view = ViewMetres;
        if (Flat) FlatAnemones(world, view);
        // An anemone turned (an Inkwarden now, BlightView draws it) is gone from its shelf until it is freed. (An open
        // level's window moves it on: it keeps over its sim.)
        for (int i = 0; i < _anemones.Count && i < world.Anemones.Count; i++)
        {
            var now = world.Anemones[i].Position;
            if (_anemones[i].At.Origin.X != now.X || _anemones[i].At.Origin.Z != now.Y)
            {
                var at = _anemones[i].At;
                at.Origin = new Vector3(now.X, at.Origin.Y, now.Y);
                _anemones[i] = (_anemones[i].Mesh, at);
                _hidden[i] = !world.Anemones[i].Turned;
            }
            bool turned = world.Anemones[i].Turned;
            if (_hidden[i] == turned) continue;
            _hidden[i] = turned;
            _anemones[i].Mesh.SetInstanceTransform(0, turned ? new Transform3D(Basis.Identity.Scaled(Vector3.Zero), _anemones[i].At.Origin) : _anemones[i].At);
        }
        foreach (var g in _groups)
        {
            g.Min = Vector3.Inf;
            g.Max = -Vector3.Inf;
        }
        for (int i = 0; i < world.ReefFish.Count; i++)
        {
            var f = world.ReefFish[i];
            var p = _poses[i];
            var st = Styles[(int)f.Kind];
            var group = _groups[p.Group];
            if (f.Corrupted || f.Gone)
            {
                // A lesser murkling now (BlightView draws it): out of the reef until it is freed. Or swum off, gone.
                if (group.Instances is { } hidden)
                {
                    hidden.AsSpan(p.Slot * InstanceStride, InstanceStride).Clear();
                    group.Dirty = true;
                }
                else group.Mesh.SetInstanceTransform(p.Slot, new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero));
                group.Flat?.SetInstanceTransform2D(p.Slot, new Transform2D(0f, Vector2.Zero).ScaledLocal(Vector2.Zero));
                continue;
            }
            if (System.Numerics.Vector2.DistanceSquared(f.Position, world.Player.Position) > Drawn * Drawn && !float.IsNaN(p.Height))
            {
                // Far off the screen: it keeps the pose it was last drawn in (its group's bounds still hold it).
                var still = new Vector3(f.Position.X, p.Height, f.Position.Y);
                group.Min = group.Min.Min(still);
                group.Max = group.Max.Max(still);
                continue;
            }
            // Turning: ink creeps over it as it shrinks toward the bead it will be.
            float ink = f.Turning > 0f ? 1f - f.Turning / MurkFishTuning.TurnSeconds : 0f;
            p.Time += dt;
            float speed = f.Velocity.Length();
            p.Swim = Mathf.Lerp(p.Swim, Mathf.Clamp(speed / st.Cruise, 0f, 1.5f), 1f - Mathf.Exp(-5f * dt));
            p.Tail = Mathf.PosMod(p.Tail + dt * Mathf.Tau * Mathf.Lerp(st.StrokeRest, st.StrokeCruise, Mathf.Min(p.Swim, 1.5f)), Mathf.Tau);
            p.Fin = Mathf.PosMod(p.Fin + dt * Mathf.Tau * st.FinBeat * (0.8f + 0.3f * p.Swim), Mathf.Tau);
            p.Yaw = Mathf.LerpAngle(p.Yaw, -f.Heading, 1f - Mathf.Exp(-16f * dt));
            p.Roll = Mathf.Lerp(p.Roll, Mathf.Clamp(-f.TurnRate * 0.12f, -0.4f, 0.4f), 1f - Mathf.Exp(-6f * dt));
            // A resting tang tips its nose down to graze; a swimmer dips a hair into its stroke.
            float pitch = f.Kind == ReefFishKind.BlueTang && p.Swim < 0.2f ? -0.3f : -0.05f * p.Swim;
            p.Pitch = Mathf.Lerp(p.Pitch, pitch, 1f - Mathf.Exp(-2.5f * dt));

            float floor = _map.HeightAt(f.Position);
            float want = f.Kind switch
            {
                ReefFishKind.Clownfish when f.Host >= 0 => _hostTops[f.Host] + (f.Hiding ? -0.2f : 0.12f),
                ReefFishKind.Clownfish => LevelMap.SwimBand,
                ReefFishKind.BlueTang => LevelMap.SwimBand + 0.05f,
                _ => LevelMap.SwimBand - 0.3f + 0.5f * (Mathf.PosMod(f.Id * 0.618f, 1f) - 0.5f),
            };
            // (Min then max, not Clamp: a fish off an open level's window reads the rock beyond it.)
            want = Mathf.Min(Mathf.Max(want, floor + 0.2f), LevelMap.SwimBand + 0.3f);
            p.Height = float.IsNaN(p.Height) ? want : Mathf.Lerp(p.Height, want, 1f - Mathf.Exp(-3f * dt));
            float bob = 0.05f * Mathf.Sin(p.Time * 1.1f + f.Id * 1.9f) * st.Spec.Length / 0.45f;

            float turn = Mathf.Clamp(f.TurnRate / 2.5f, -1f, 1f);
            // In its school's arrow (lit by her), it shines and is drawn a little larger, so the arrow reads.
            float shine = f.Kind == ReefFishKind.Chromis && f.Host >= 0 && f.Host < world.Schools.Count ? world.Schools[f.Host].Form : 0f;
            float speciesScale = f.Kind == ReefFishKind.Chromis ? 0.5f : 1f;
            float scale = ReefFishMeshes.DisplayScale * speciesScale * (1f - 0.35f * ink) * (1f + 0.7f * shine);
            var basis = (new Basis(Vector3.Up, p.Yaw) * new Basis(Vector3.Right, p.Roll) * new Basis(Vector3.Back, p.Pitch)).Scaled(Vector3.One * scale);
            var at = new Vector3(f.Position.X, p.Height + bob, f.Position.Y);
            var transform = new Transform3D(basis, at);
            var tint = new Color(ink, shine, 0f, 1f);
            if (group.Instances is { } data)
            {
                var instance = data.AsSpan(p.Slot * InstanceStride, InstanceStride);
                FxParticles.WriteInstance(instance, transform, tint);
                instance[16] = p.Tail;
                instance[17] = p.Fin;
                instance[18] = p.Swim;
                instance[19] = turn;
                group.Dirty = true;
            }
            else
            {
                group.Mesh.SetInstanceTransform(p.Slot, transform);
                group.Mesh.SetInstanceCustomData(p.Slot, new Color(p.Tail, p.Fin, p.Swim, turn));
                group.Mesh.SetInstanceColor(p.Slot, tint);
            }
            if (Flat) WriteFlat(group, p.Slot, transform, tint, new Color(p.Tail, p.Fin, p.Swim, turn), st.Spec.Length * scale, view);
            group.Min = group.Min.Min(at);
            group.Max = group.Max.Max(at);
        }
        // Each group's bounds round its fish (a body length and its swing spare), so the camera skips the ones out of view.
        var padding = Vector3.One * ReefFishMeshes.DisplayScale;
        foreach (var g in _groups)
        {
            if (g.Dirty && g.Instances is { } data)
            {
                g.Mesh.Buffer = data;
                g.Dirty = false;
            }
            if (g.Min.X <= g.Max.X) g.Mesh.CustomAabb = new Aabb(g.Min - padding, g.Max - g.Min + 2f * padding);
        }
    }
}
