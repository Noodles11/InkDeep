using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Freed Murkling cores. Ruby cores keep the pose and the same light mote material they had inside the shell.
/// </summary>
public partial class CoreView : Node3D
{
    /// <summary>Its size as it appears and as it fades (metres across), and how high over her plane it hangs.</summary>
    const float SizeNew = 0.55f, SizeGone = 1.5f, Lift = 0.25f;

    readonly List<MeshInstance3D> _pool = new();
    readonly Dictionary<PlaneCore, MeshInstance3D> _settled = new();
    readonly HashSet<PlaneCore> _seen = new();
    readonly List<PlaneCore> _gone = new();
    LumenSprites? _paper;
    SphereMesh _mesh = null!;
    ShaderMaterial _material = null!;

    public override void _Ready()
    {
        _mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 };
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_core.gdshader") };
    }

    public void Sync(PlaneWorld world)
    {
        var cores = world.Cores;
        _seen.Clear();
        int i = 0;
        var viewport = GetViewport();
        var camera = viewport.GetCamera3D();
        bool planar = PlanarEffects.PickupsActive(camera);
        if (planar)
        {
            _paper ??= new LumenSprites(this);
            _paper.Begin(camera!);
        }
        else _paper?.Clear();
        _material.SetShaderParameter("tint", OctoShoots.Game.Fx.HerColor.Light);
        foreach (var core in cores)
        {
            if (core.Settled)
            {
                var pose = core.MainPose ?? new CoreMotePose(SVec.Zero, LevelMap.SwimBand + LightMote.Lift,
                    core.Triggered ? 1f : 0f, core.Triggered ? LightMote.HeartWoken : LightMote.Heart, LightMote.Steady, 0f, 0f);
                var at = core.Position + pose.Offset;
                float seed = core.GetHashCode() * 0.001f;
                if (planar)
                {
                    _paper!.Add(world, at, seed, pose.Y, core.Hue);
                    continue;
                }
                if (!_settled.TryGetValue(core, out var mote))
                {
                    mote = MakeMote();
                    _settled.Add(core, mote);
                }
                // (Every dropped lumen is one look with a loose one, its beat in her beam too.)
                // (0.296.0) Loot now: its own colour shows.
                LightMote.SetLumen(mote, world, at, seed, core.Hue);
                mote.Position = At(core, pose);
                _seen.Add(core);
                continue;
            }
            if (i == _pool.Count)
            {
                var node = new MeshInstance3D { Mesh = _mesh, MaterialOverride = _material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(node);
                PaperActorCanvas.Track(node);
                _pool.Add(node);
            }
            var view = _pool[i++];
            view.Visible = true;
            float k = core.Fade;
            float size = Mathf.Lerp(SizeNew, SizeGone, Mathf.Sqrt(k)) * (core.Light >= CoreTuning.PrimeLight ? 1.8f : 1f);
            view.Position = new Vector3(core.Position.X, LevelMap.SwimBand + Lift, core.Position.Y);
            if (camera is not null)
            {
                float depth = camera.GlobalBasis.Z.Dot(camera.GlobalPosition - view.GlobalPosition);
                float minSize = 6f * CameraRig.ViewHeight(camera, depth) / Mathf.Max(1f, viewport.GetVisibleRect().Size.Y);
                size = Mathf.Max(size, minSize);
            }
            view.Scale = Vector3.One * size;
            view.SetInstanceShaderParameter("fade", k);
        }
        if (planar) _paper!.Draw();
        for (; i < _pool.Count; i++) _pool[i].Visible = false;
        foreach (var core in _settled.Keys)
            if (!_seen.Contains(core)) _gone.Add(core);
        foreach (var core in _gone)
        {
            _settled[core].QueueFree();
            _settled.Remove(core);
        }
        _gone.Clear();
    }

    static Vector3 At(PlaneCore core, CoreMotePose pose) => new(core.Position.X + pose.Offset.X, pose.Y, core.Position.Y + pose.Offset.Y);

    internal static void Preserve(PlaneCore core, MeshInstance3D? main, MeshInstance3D? pole)
    {
        if (main is not null) core.MainPose = ReadPose(main);
        if (pole is { Visible: true }) core.OtherPolePose = ReadPose(pole);

        CoreMotePose ReadPose(MeshInstance3D source)
        {
            var at = source.Position;
            return new CoreMotePose(new SVec(at.X - core.Position.X, at.Z - core.Position.Y), at.Y,
                Read("red", 0f), Read("radius", LightMote.Heart), Read("bright", LightMote.Steady), Read("clip", 0f), Read("indigo", 0f));

            float Read(string name, float fallback)
            {
                var value = source.GetInstanceShaderParameter(name);
                return value.VariantType == Variant.Type.Nil ? fallback : value.AsSingle();
            }
        }
    }

    /// <summary>A dropped core is a lumen like any other (0.237.0): one gold mote where the core was, never red.</summary>
    MeshInstance3D MakeMote()
    {
        var view = LightMote.Make();
        AddChild(view);
        LightMote.Set(view, Vector3.Zero, 0f, LightMote.LumenHeart, LightMote.Steady, LightMote.LumenClip);
        return view;
    }
}
