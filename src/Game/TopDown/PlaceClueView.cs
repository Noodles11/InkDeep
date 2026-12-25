using System;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.432.0) The small things on the floor that tell her a place is near (FiniteReef.Clues): nacre by the clam, shells
/// before a shop, ink stains round an elite's nest, a crab's scratches. The water over a nest that still holds its elite
/// bends in a slow ring.
/// </summary>
public partial class PlaceClueView : Node3D
{
    /// <summary>The reef layer they lie on: the first sheet under her plane.</summary>
    const int Layer = 1;
    /// <summary>A nest's rings: how often (s), and from how near her (m).</summary>
    const float RingEvery = 2.6f, RingSeen = 40f;

    MultiMeshInstance2D? _things;
    PlaceClue[] _clues = Array.Empty<PlaceClue>();
    (FiniteReef Reef, int Band)? _of;
    float _ring;

    /// <summary>Its half side (m) on the floor.</summary>
    static float Size(PoiKind place) => place switch { PoiKind.TreasureCave => 0.6f, PoiKind.Shop => 0.36f, PoiKind.Nest => 0.95f, _ => 0.6f };

    static float Look(PoiKind place) => place switch { PoiKind.TreasureCave => 0f, PoiKind.Shop => 1f, PoiKind.Nest => 2f, _ => 3f };

    /// <summary>A frame (<paramref name="origin"/>: the window's corner, sea metres).</summary>
    public void Sync(PlaneWorld world, OpenSea? sea, SVec origin, WaterSwells swells, float dt)
    {
        if (sea is not { Finite: { } reef } || world.Map.FinalArena)
        {
            _of = null;
            if (_things is not null) _things.Visible = false;
            return;
        }
        var root = PaperActorCanvas.Root(this);
        if (_of != (reef, sea.Slice) || _things is not null && (!IsInstanceValid(_things) || _things.GetParent() != root))
        {
            _clues = System.Linq.Enumerable.ToArray(reef.Clues(sea.Slice));
            if (IsInstanceValid(_things)) _things!.QueueFree();
            _things = null;
            _of = (reef, sea.Slice);
        }
        if (root is null) return;
        _things ??= Make(root);
        _things.Visible = true;
        // (All of a depth's lie in one mesh of sea metres: only the whole of it moves.)
        _things.Transform = PaperLayers.Seen(new Transform2D(0f, new Vector2(-origin.X, -origin.Y)), PaperLayers.Under(Layer));

        _ring -= dt;
        if (_ring > 0f) return;
        _ring = RingEvery;
        foreach (var nest in world.Nests)
            if (!nest.Cleared && world.Map.Pois[nest.Poi].Position is var at && SVec.Distance(at, world.Player.Position) < RingSeen)
                swells.AddRing(new Vector2(at.X, at.Y), 0.9f, 9f, 2.4f, snap: 1f, startRadius: 1.2f);
    }

    MultiMeshInstance2D Make(Node root)
    {
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseCustomData = true, Mesh = PlanarEffects.Quad, InstanceCount = _clues.Length };
        for (int i = 0; i < _clues.Length; i++)
        {
            var clue = _clues[i];
            mesh.SetInstanceTransform2D(i, new Transform2D(clue.Turn, new Vector2(clue.At.X, clue.At.Y)).ScaledLocal(Vector2.One * 2f * Size(clue.Place) * clue.Size));
            mesh.SetInstanceCustomData(i, new Color(Look(clue.Place), clue.Turn / Mathf.Tau, 0f));
        }
        var things = new MultiMeshInstance2D { Multimesh = mesh, ZIndex = PaperLayers.Order(Layer),
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/canvas_place_clue.gdshader") } };
        things.SetInstanceShaderParameter("layer_under", PaperLayers.Under(Layer));
        root.AddChild(things);
        return things;
    }
}
