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

    /// <summary>A tile's decoration (its flora, its biome's things), grown on a worker.</summary>
    public sealed record SeaDecor(List<FloraItem> Flora, List<BiomePropView.Part> Props);

    /// <summary>
    /// A tile's decoration, in sea metres (the same every visit, meeting its neighbours'). Pure: any thread. The flora on
    /// the walls where they break her plane, and The Approach's whole set (its scatter, gardens, meadows and bommies, its
    /// biome's things) on the reef's surface below her plane, read against its floor nearby so the rock tops and the walls'
    /// feet grow at any depth.
    /// </summary>
    internal static SeaDecor GrowSeaDecor(OpenSea sea, ReefTile t)
    {
        var flora = new List<FloraItem>();
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nodecor")) return new SeaDecor(flora, new List<BiomePropView.Part>());
        var plane = DecorGround.Plane(sea, t);
        var sides = plane.Keeping(p => plane.Height(p) is > -5f and < 2.2f && plane.Gradient(p).Length() > 0.9f);
        Scatter(sides, flora);
        if (ReefLook.Painted) Gardens(sides, flora);
        var surface = DecorGround.Of(sea, t);
        var relative = surface.Relative(SeaFloorRadius, SeaFloorScale, SeaFloorSink);
        // (Under her plane only, and not where no rock lies within the band.)
        var ground = relative.Keeping(p => surface.Height(p) is < -0.5f and > -ReefField.Band + 0.5f);
        int wall = flora.Count;
        Scatter(ground, flora);
        if (ReefLook.Painted) Gardens(ground, flora);
        Meadows(ground, flora);
        Vector3 Lift(Vector3 at)
        {
            var p = new System.Numerics.Vector2(at.X, at.Z);
            return at + Vector3.Up * (surface.Height(p) - relative.Height(p));
        }
        for (int i = wall; i < flora.Count; i++)
            flora[i] = flora[i] with { Transform = flora[i].Transform with { Origin = Lift(flora[i].Transform.Origin) } };
        var props = BiomePropView.Scatter(ground).ConvertAll(q => q with { At = q.At with { Origin = Lift(q.At.Origin) } });
        return new SeaDecor(flora, props);
    }

    /// <summary>
    /// How wide the reef's floor nearby is taken (metres), how much of a rise over it is read (gentler, as a template
    /// level's ground), and how far under it the ground reads (negative: above, so level rock reads as a template level's
    /// wall tops and grows its gardens, the hollows as its floor and grow its meadows and the walls' feet).
    /// </summary>
    const float SeaFloorRadius = 6f, SeaFloorScale = 0.7f, SeaFloorSink = -0.8f;

    /// <summary>A tile's decoration shown (once), kept by the reef's streamer with its tile: its flora in the level's flora skins, its things as made.</summary>
    public void ShowTileDecor(ReefTile t, SeaDecor decor, Node3D props)
    {
        var node = new Node3D();
        node.AddChild(props);
        if (Reef is null || Reef.HasDecor(t))
        {
            node.QueueFree();
            return;
        }
        _flora.AddTo(node, decor.Flora);
        if (OS.GetCmdlineUserArgs().Length > 0) GD.Print($"Tile decor {t.X},{t.Z}: {decor.Flora.Count} plants, {decor.Props.Count} parts");
        Reef.ShowDecor(t, node);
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
        var wall = new MeshInstance3D { Mesh = ToMesh(surface), MaterialOverride = _ground };
        _seaSeal.AddChild(wall);
        MeshInstance3D? remains = null;
        if (rock.Gate < rock.Radius && RemainsSurface(map, rock) is { } rest)
        {
            remains = new MeshInstance3D { Mesh = ToMesh(rest), MaterialOverride = _ground, Visible = false };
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
