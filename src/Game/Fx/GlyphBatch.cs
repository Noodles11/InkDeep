using System.Collections.Generic;
using Godot;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Fx;

/// <summary>One upload for a frame of camera-facing light or ink glyphs. The canvas only needs visible glyphs.</summary>
sealed class GlyphBatch
{
    readonly Node3D _owner;
    readonly int _capacity;
    readonly PaperActorCanvas.BatchKind _kind;
    readonly PlanarEffectBatch _spatial;
    readonly List<PlanarEffectBatch.Mark> _glyphs = new();
    bool _canvas;
    Rect2? _visibleWorld;
    Transform3D _worldFromOwner;

    public GlyphBatch(Node3D owner, int capacity, bool lumens)
    {
        _owner = owner;
        _capacity = capacity;
        _kind = lumens ? PaperActorCanvas.BatchKind.LumenGlyph : PaperActorCanvas.BatchKind.MagicGlyph;
        string name = lumens ? "lumen_particle" : "magic_particle";
        var ink = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{name}.gdshader"),
            RenderPriority = lumens ? 3 : 0 };
        _spatial = new PlanarEffectBatch(owner, PlanarEffects.Quad, ink);
    }

    public void Begin()
    {
        _glyphs.Clear();
        _canvas = PaperActorCanvas.ActiveFor(_owner);
        _visibleWorld = _canvas ? PaperActorCanvas.GlyphBounds(_owner) : null;
        _worldFromOwner = _canvas ? _owner.GlobalTransform : Transform3D.Identity;
    }

    public void Add(Vector3 position, Basis facing, float size, int shape, Color ink)
    {
        if (_glyphs.Count >= _capacity) return;
        if (_canvas)
        {
            position = _worldFromOwner * position;
            if (_visibleWorld is { } view && !view.Grow(size).HasPoint(new Vector2(position.X, position.Z))) return;
            facing = _worldFromOwner.Basis * facing;
        }
        var pose = new Transform3D(facing.Scaled(Vector3.One * size), position);
        _glyphs.Add(new PlanarEffectBatch.Mark(pose, new Vector4(shape, 0f, 0f, 0f), ink));
    }

    public void Draw()
    {
        if (_canvas && PaperActorCanvas.DrawBatch(_owner, _kind, _glyphs)) _spatial.Hide();
        else _spatial.Draw(_glyphs);
    }

    public void Clear()
    {
        _glyphs.Clear();
        _spatial.Hide();
        PaperActorCanvas.DrawBatch(_owner, _kind, _glyphs);
    }
}
