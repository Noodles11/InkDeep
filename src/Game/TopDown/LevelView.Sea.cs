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

    /// <summary>The reef volume's streamer (an open level's, once shown or handed on).</summary>
    public ReefStreamer? Reef { get; private set; }

    /// <summary>The level's materials and its reef tiles' own copies of its ground's (they all take its frame).</summary>
    IEnumerable<ShaderMaterial> Materials => Reef is null ? _materials : _materials.Concat(Reef.Materials);

    /// <summary>A tile's decoration (its flora, its biome's things), grown on a worker in <see cref="GrowMs"/>.</summary>
    public sealed record SeaDecor(List<BiomePropView.Part> Props, double GrowMs = 0);

    static readonly bool SkipDecor = OS.GetCmdlineUserArgs().Contains("--dbg-nodecor");
    internal static bool DrawStreamedDecor => !SkipDecor;

    /// <summary>
    /// A tile's decoration, in sea metres (the same every visit, meeting its neighbours'). Pure: any thread. The Approach's
    /// set on the reef as the camera sees it: its walls' growth where they break her plane (WallSides); its scatter,
    /// gardens, meadows, bommies and biome's things on the rock below her plane and on the walls' tops under the view's
    /// cap (the band above's rock, built here as the streamer builds it, places' nudges in), read against the floor nearby
    /// so the rock tops, the walls' tops and their feet grow at any height; none where the cap cuts the rock.
    /// </summary>
    // (0.321.0) None in the minimal reef: its kelp fronds read as black weed all over the paper reef.
    internal static SeaDecor GrowSeaDecor(OpenSea sea, ReefTile t) => new(new List<BiomePropView.Part>());

    /// <summary>
    /// How wide the reef's floor nearby is taken (metres), how much of a rise over it is read (gentler, as a template
    /// level's ground), and how far under it the ground reads (negative: above, so level rock reads as a template level's
    /// wall tops and grows its gardens, the hollows as its floor and grow its meadows and the walls' feet).
    /// </summary>
    const float SeaFloorRadius = 6f, SeaFloorScale = 0.7f, SeaFloorSink = -0.8f;

    /// <summary>
    /// A tile's decoration shown (once), kept by the reef's streamer with its tile: its flora in the level's flora skins, its
    /// things as made. <paramref name="reef"/>: the streamer it goes to (this level's; for the level below of a dive, the
    /// one above's, which it takes over on landing).
    /// </summary>
    public void ShowTileDecor(ReefTile t, SeaDecor decor, Node3D props, ReefStreamer? reef = null)
    {
        reef ??= Reef;
        if (reef is null || reef.HasDecor(t))
        {
            props.QueueFree();
            return;
        }
        if (reef.Perf) GD.Print($"Tile decor {t.X},{t.Z}: {decor.Props.Count} parts, grown in {decor.GrowMs:0} ms");
        reef.ShowDecor(t, props);
    }

    void ShowSea(LevelShape shape, bool below)
    {
        _seaRoot = new Node3D();
        AddChild(_seaRoot);
        _seaSeal = null;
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

    /// <summary>The boss arena's sealed wall (under the sea's root, so it moves with the window), and where it stands in the window.</summary>
    Node3D? _seaSeal;
    System.Numerics.Vector2 _seaSealAt, _seaSealMoved;

    /// <summary>
    /// The boss arena's sealed wall shown (window coordinates; the window's corner <paramref name="w"/>): a stretch of wall
    /// as a template level's (its heights LevelMap.Sealed), drawn in the sea's frame so it stays put as the window moves.
    /// </summary>
    public void AddSeaSeal(LevelMap map, WeakRock rock, System.Numerics.Vector2 w)
    {
        RemoveSeaSeal();
        if (_seaRoot is null || SealSurface(map, rock) is not { } surface) return;
        // (The wall at its holder's origin: Slide moves the wall itself.)
        _seaSeal = new Node3D { Position = new Vector3(w.X, 0f, w.Y) };
        _seaRoot.AddChild(_seaSeal);
        var wall = MakeSurface(surface, _ground);
        _seaSeal.AddChild(wall);
        MeshInstance3D? remains = null;
        if (rock.Gate < rock.Radius && RemainsSurface(map, rock) is { } rest)
        {
            remains = MakeSurface(rest, _ground, visible: false);
            _seaSeal.AddChild(remains);
        }
        _seaSealAt = rock.Center;
        _seaSealMoved = System.Numerics.Vector2.Zero;
        _seals.Add((rock.Center, wall, remains, SealDrop(map, rock)));
    }

    /// <summary>The boss arena's sealed wall gone (its arena left the window).</summary>
    public void RemoveSeaSeal()
    {
        if (_seaSeal is null) return;
        _seals.RemoveAll(s => s.Wall.GetParent() == _seaSeal);
        _seaSeal.QueueFree();
        _seaSeal = null;
    }

    /// <summary>The window moved on by <paramref name="by"/>: the sealed wall is found where the sim's seal now stands.</summary>
    public void ShiftSeaSeal(System.Numerics.Vector2 by)
    {
        if (_seaSeal is null) return;
        int i = _seals.FindIndex(s => s.At == _seaSealAt);
        _seaSealAt -= by;
        _seaSealMoved += by;
        if (i >= 0) _seals[i] = _seals[i] with { At = _seaSealAt };
    }

    /// <summary>
    /// What a carving laid out in the window as it is now is moved by in its wall's own frame (laid out in the window as it
    /// was when the wall was made): an open level's sealed wall's, by how far the window has moved since; none for others.
    /// </summary>
    public Vector3 SealFrame(System.Numerics.Vector2 at) => _seaSeal is not null && at == _seaSealAt ? new Vector3(_seaSealMoved.X, 0f, _seaSealMoved.Y) : Vector3.Zero;

    /// <summary>Where the sea's window lies (its corner, sea metres): the tiles are drawn in its coordinates.</summary>
    public void SetSeaOrigin(System.Numerics.Vector2 w)
    {
        if (_seaRoot is not null) _seaRoot.Position = new Vector3(-w.X, 0f, -w.Y);
    }
}
