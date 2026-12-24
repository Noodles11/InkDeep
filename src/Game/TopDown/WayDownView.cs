using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.424.0) The way down, seen only with her light off: sparse motes along the way to the nearest dive funnel (WayDown).
/// (0.426.0) A hint, not a sign: faint turquoise specks, each of its own tone, strewn a little about the way on a reef
/// layer under her plane, a little brighter round her as she swims by; nothing in them tells which end the funnel is at.
/// The way stays where it is while she keeps near it, and is found anew once she strays.
/// </summary>
public partial class WayDownView : Node3D
{
    /// <summary>Metres between motes, how far off the way she may stray (m), and how long the motes take to come and go (s).</summary>
    const float Apart = 2.4f, Stray = 5f, FadeTime = 0.7f;
    /// <summary>The motes about her that light up: within a circle this share of the screen's height across (its edge soft).</summary>
    const float LitAcross = 0.5f;
    /// <summary>The reef layer they lie on (PaperLayers), a mote's radius (m), how strongly it glows far off and near her, and how far it lies off the way (m).</summary>
    const int Layer = 2, Most = 1024;
    const float Size = 0.09f, Far = 0.34f, Near = 0.75f, Strewn = 0.45f;

    sealed class Mote
    {
        /// <summary>Its place on the way (sea metres), its look (0..1, its own), and how far it has come up.</summary>
        public SVec At;
        public float Look, Shown;
        public bool Stays;
    }

    MultiMeshInstance2D? _grains;
    (FiniteReef Reef, int Band, bool Found)? _of;
    Task<WayDown>? _making;
    WayDown? _ways;
    List<SVec> _way = new();
    readonly List<Mote> _motes = new();
    bool _was;
    float _wait;

    /// <summary>A frame (<paramref name="origin"/>: the window's corner, sea metres).</summary>
    public void Sync(PlaneWorld world, OpenSea? sea, SVec origin, Camera3D camera, float dt)
    {
        if (sea is not { Finite: { } reef } || world.Map.FinalArena || sea.DiveSites.Count == 0)
        {
            _of = null;
            _ways = null;
            _making = null;
            _motes.Clear();
            if (_grains is not null) _grains.Visible = false;
            return;
        }
        var level = (reef, sea.Slice, world.Map.SecretFound);
        if (_of != level)
        {
            // (Another depth's motes go at once; the same one's, a secret room opened, stay till the way is found again.)
            if (_of is not { } was || was.Reef != reef || was.Band != sea.Slice) _motes.Clear();
            _of = level;
            _ways = null;
            _way.Clear();
            _making = Task.Run(() => WayDown.For(level.Item1, level.Item2, level.Item3));
        }
        if (_making is { IsCompleted: true } made)
        {
            _making = null;
            if (made.IsCompletedSuccessfully) _ways = made.Result;
            else GD.PushError(made.Exception?.ToString());
        }

        var her = world.Player.Position + origin;
        bool dark = !world.BeamOn && !world.Defeated;
        _wait -= dt;
        if (dark && _ways is not null && _wait <= 0f && (!_was || _way.Count == 0 || _way.Min(p => SVec.DistanceSquared(p, her)) > Stray * Stray))
        {
            Find(her, sea);
            _wait = 0.25f;
            _was = true;
        }
        if (!dark) _was = false;

        var grains = Grains();
        int shown = 0;
        float under = PaperLayers.Under(Layer), blur = PaperLayers.Blur(under, camera.Size);
        float reach = camera.Size * LitAcross * 0.5f;
        for (int i = _motes.Count - 1; i >= 0; i--)
        {
            var m = _motes[i];
            m.Shown = Mathf.MoveToward(m.Shown, dark && m.Stays ? 1f : 0f, dt / FadeTime);
            if (m.Shown <= 0f && !m.Stays)
            {
                _motes.RemoveAt(i);
                continue;
            }
            if (m.Shown <= 0f || grains is null || shown == Most) continue;
            float lit = 1f - Mathf.SmoothStep(0.75f * reach, 1.2f * reach, SVec.Distance(m.At, her));
            float size = Size * (0.7f + 0.6f * Share(m.Look * 7f)), half = size + blur;
            var at = new Vector2(m.At.X - origin.X, m.At.Y - origin.Y) + Vector2.FromAngle(m.Look * Mathf.Tau) * Strewn * Share(m.Look * 13f);
            grains.SetInstanceTransform2D(shown, PaperLayers.Seen(new Transform2D(0f, at).ScaledLocal(Vector2.One * 2f * half), under));
            grains.SetInstanceCustomData(shown++, new Color(m.Shown * Mathf.Lerp(Far, Near, lit), 2f * Share(m.Look * 29f) - 1f, size / half, 0f));
        }
        if (grains is not null) grains.VisibleInstanceCount = shown;
    }

    static float Share(float x) => x - Mathf.Floor(x);

    /// <summary>The motes' mesh on the paper canvas (none while it does not draw).</summary>
    MultiMesh? Grains()
    {
        var root = PaperActorCanvas.Root(this);
        if (_grains is not null && (!IsInstanceValid(_grains) || _grains.GetParent() != root))
        {
            if (IsInstanceValid(_grains)) _grains.QueueFree();
            _grains = null;
        }
        if (root is null) return null;
        if (_grains is null)
        {
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseCustomData = true, Mesh = PlanarEffects.Quad, InstanceCount = Most, VisibleInstanceCount = 0,
                // (Strewn over the whole sea: never culled by where the first of them were.)
                CustomAabb = new Aabb(new Vector3(-100000f, -100000f, -1f), new Vector3(200000f, 200000f, 2f)) };
            _grains = new MultiMeshInstance2D { Multimesh = mesh, ZIndex = PaperLayers.Order(Layer),
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_way_grain.gdshader") } };
            _grains.SetInstanceShaderParameter("layer_under", PaperLayers.Under(Layer));
            root.AddChild(_grains);
        }
        _grains.Visible = true;
        return _grains.Multimesh;
    }

    /// <summary>The way from where she is; the motes it shares with the one shown stay.</summary>
    void Find(SVec her, OpenSea sea)
    {
        _way = _ways!.From(her);
        foreach (var m in _motes) m.Stays = false;
        if (_way.Count == 0) return;
        var funnel = sea.DiveSites.MinBy(s => SVec.DistanceSquared(s, _way[^1]));
        var crumbs = WayDown.Crumbs(_way, Apart);
        foreach (var at in crumbs)
        {
            // (None in the funnel's own mouth.)
            if (SVec.Distance(at, funnel) < OpenSea.ShaftUseRadius) continue;
            var had = _motes.Find(m => SVec.DistanceSquared(m.At, at) < 0.25f);
            if (had is null) _motes.Add(had = new Mote { At = at, Look = Share(Mathf.Sin(at.X * 12.9898f + at.Y * 78.233f) * 43758.547f) });
            had.Stays = true;
        }
    }
}
