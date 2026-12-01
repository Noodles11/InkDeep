using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// An open level's ground (OpenSea): no ground of its own, only the reef volume's tiles (Reef, a ReefStreamer, which a dive
/// hands on to the level below: AdoptReef) and each of her band's tiles' decoration, all under one node that sits where
/// the sea's window puts them (<see cref="SetSeaOrigin"/>).
/// </summary>
public partial class LevelView
{
    Node3D? _seaRoot;
    readonly HashSet<(int X, int Z)> _seaDecorShown = new();

    /// <summary>The reef volume's streamer (an open level's, once shown or handed on).</summary>
    public ReefStreamer? Reef { get; private set; }

    /// <summary>The level's materials and its reef tiles' own copies of its ground's (they all take its frame).</summary>
    IEnumerable<ShaderMaterial> Materials => Reef is null ? _materials : _materials.Concat(Reef.Materials);

    /// <summary>A tile's decoration (its flora, its biome's things), grown on a worker.</summary>
    public sealed record SeaDecor(List<FloraItem> Flora, List<BiomePropView.Part> Props);

    /// <summary>A tile's decoration, on its own ground at her plane in sea metres (the same every visit, meeting its neighbours'). Pure: any thread.</summary>
    internal static SeaDecor GrowSeaDecor(OpenSea sea, ReefTile t)
    {
        var flora = new List<FloraItem>();
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nodecor")) return new SeaDecor(flora, new List<BiomePropView.Part>());
        var ground = DecorGround.Of(sea, t);
        // (Its plants on the reef's sides at her plane alone, its things at their feet: there is no floor.)
        var sides = ground.Keeping(p => ground.Height(p) is > -5f and < 2.2f && ground.Gradient(p).Length() > 0.9f);
        Scatter(sides, flora);
        if (ReefLook.Painted) Gardens(sides, flora);
        return new SeaDecor(flora, BiomePropView.Scatter(ground.Keeping(p => ground.Height(p) is > -1.5f and < 0.5f)));
    }

    /// <summary>A tile's decoration shown (once): its flora in the level's flora skins, its things as made.</summary>
    public void ShowTileDecor(ReefTile t, SeaDecor decor, Node3D props)
    {
        if (_seaRoot is null || !_seaDecorShown.Add((t.X, t.Z)))
        {
            props.QueueFree();
            return;
        }
        var node = new Node3D();
        _seaRoot.AddChild(node);
        _flora.AddTo(node, decor.Flora);
        node.AddChild(props);
    }

    void ShowSea(LevelShape shape, bool below)
    {
        _seaRoot = new Node3D();
        AddChild(_seaRoot);
        _seaDecorShown.Clear();
        SetSeaOrigin(shape.SeaOrigin);
        Reef = null;
        // (The level below of a dive has none till she lands: the streamer is handed on to it then.)
        if (!below) AdoptReef(new ReefStreamer());
    }

    /// <summary>The reef's streamer is this level's now (a dive landed on it): moved under its sea, its tiles drawn in its ground.</summary>
    public void AdoptReef(ReefStreamer reef)
    {
        if (_seaRoot is null || reef == Reef) return;
        Reef?.QueueFree();
        Reef = reef;
        if (reef.GetParent() is { } parent) parent.RemoveChild(reef);
        _seaRoot.AddChild(reef);
        reef.Material = _ground;
    }

    /// <summary>Where the sea's window lies (its corner, sea metres): the tiles are drawn in its coordinates.</summary>
    public void SetSeaOrigin(System.Numerics.Vector2 w)
    {
        if (_seaRoot is not null) _seaRoot.Position = new Vector3(-w.X, 0f, -w.Y);
    }
}
