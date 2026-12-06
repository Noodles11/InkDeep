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
    public sealed record SeaDecor(List<FloraItem> Flora, List<BiomePropView.Part> Props, double GrowMs = 0);

    /// <summary>
    /// A tile's decoration, in sea metres (the same every visit, meeting its neighbours'). Pure: any thread. The Approach's
    /// set on the reef as the camera sees it: its walls' growth where they break her plane (WallSides); its scatter,
    /// gardens, meadows, bommies and biome's things on the rock below her plane and on the walls' tops under the view's
    /// cap (the band above's rock, built here as the streamer builds it, places' nudges in), read against the floor nearby
    /// so the rock tops, the walls' tops and their feet grow at any height; none where the cap cuts the rock.
    /// </summary>
    internal static SeaDecor GrowSeaDecor(OpenSea sea, ReefTile t)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var flora = new List<FloraItem>();
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nodecor")) return new SeaDecor(flora, new List<BiomePropView.Part>());
        WallSides(DecorGround.Plane(sea, t), t, flora);
        var above = sea.BuildTile(t.X, t.Z, t.Band - 1, below: t.Density).Density;
        var surface = DecorGround.Of(sea, t, above, ReefStreamer.ViewAbove);
        var relative = surface.Relative(SeaFloorRadius, SeaFloorScale, SeaFloorSink);
        // (The surface read exactly where a thing stands, not between the half-metre samples: at a wall's foot they
        // would put it inside the wall or beside it in the water.)
        var min = new System.Numerics.Vector2(t.X, t.Z) * ReefField.Tile;
        float Exact(System.Numerics.Vector2 p) => ReefSurface.Seen(t.Density, above, p.X - min.X, p.Y - min.Y, ReefStreamer.ViewAbove);
        // (The rock under her plane, where some lies within the band, and the walls' tops where the cap does not cut them.)
        var ground = relative.Keeping(p => Exact(p) is (< -0.5f and > -ReefField.Band + 0.5f) or (> 0f and < ReefStreamer.ViewAbove - 0.5f));
        int sides = flora.Count;
        Scatter(ground, flora);
        if (ReefLook.Painted) Gardens(ground, flora);
        Meadows(ground, flora);
        Vector3 Lift(Vector3 at)
        {
            var p = new System.Numerics.Vector2(at.X, at.Z);
            return at + Vector3.Up * (Exact(p) - relative.Height(p));
        }
        for (int i = sides; i < flora.Count; i++)
            flora[i] = flora[i] with { Transform = flora[i].Transform with { Origin = Lift(flora[i].Transform.Origin) } };
        var props = BiomePropView.Scatter(ground).ConvertAll(q => q with { At = q.At with { Origin = Lift(q.At.Origin) } });
        foreach (var poi in sea.Places.In(min, min + new System.Numerics.Vector2(ReefField.Tile)))
        {
            var key = poi.Kind switch { PoiKind.TreasureCave => "keel", PoiKind.Shop => "yard", PoiKind.Shrine => "broken-arch", _ => null };
            if (key is null) continue;
            var at = poi.At + (poi.Facing is { } facing ? facing * 2.5f : new System.Numerics.Vector2(2.5f, 2f));
            if (at.X < min.X || at.Y < min.Y || at.X >= min.X + ReefField.Tile || at.Y >= min.Y + ReefField.Tile
                || Exact(at) is not (< -0.5f and > -ReefField.Band + 0.5f)) at = poi.At;
            float floor = Exact(at);
            if (floor is < -0.5f and > -ReefField.Band + 0.5f)
            {
                var basis = key == "yard" ? new Basis(Vector3.Forward, 0.25f) : new Basis(Vector3.Up, 0.45f);
                props.Add(new(key, new Transform3D(basis, new Vector3(at.X, floor + (key == "yard" ? 1.4f : 0f), at.Y))));
            }
        }
        return new SeaDecor(flora, props, (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
    }

    /// <summary>How deep under her plane the walls' growth is rooted on their face (metres).</summary>
    const float SideDepth = 0.8f;

    /// <summary>
    /// The walls' growth where they break her plane (TopDownGenerator.Decorate's "reef wall where it breaks the swim
    /// level": sea fans, sea rods, tube sponges by its zone noise), a modest share of points 2 m apart along the walls,
    /// each moved on to the rock's face <see cref="SideDepth"/> under her plane and rooted a little into it.
    /// </summary>
    static void WallSides(DecorGround plane, ReefTile t, List<FloraItem> items)
    {
        uint seed = plane.Salt ^ 0x51DE5u;
        float Hash(float x, float y, int k) => DecorHash(seed, x, y, k);
        var min = new System.Numerics.Vector2(t.X, t.Z) * ReefField.Tile;
        float At(System.Numerics.Vector2 p, float depth)
        {
            var g = (p - min) / ReefField.Cell;
            return ReefMesher.Interpolate(t.Density, new System.Numerics.Vector3(System.Math.Clamp(g.X, -1f, ReefField.TileCells + 0.999f),
                depth / ReefField.VerticalCell, System.Math.Clamp(g.Y, -1f, ReefField.TileCells + 0.999f)));
        }
        float D(System.Numerics.Vector2 p) => At(p, SideDepth);
        System.Numerics.Vector2 Slope(System.Numerics.Vector2 p)
        {
            const float e = 0.25f;
            return new System.Numerics.Vector2(D(p + new System.Numerics.Vector2(e, 0f)) - D(p - new System.Numerics.Vector2(e, 0f)),
                D(p + new System.Numerics.Vector2(0f, e)) - D(p - new System.Numerics.Vector2(0f, e))) / (2f * e);
        }
        foreach (var from in OctoShoots.Core.Gen.PoissonTile.In(2f, plane.Lo, plane.Hi))
        {
            if (Hash(from.X, from.Y, 3) > 0.35f || plane.Blocked(from, 1.5f) || plane.NearPlace(from, 1f)) continue;
            // (Near a wall's edge at her plane: its ramp, OpenSea's density there risen, part way up.)
            if (Mathf.Abs(plane.Height(from)) > 1.5f) continue;
            // (On to the face: Newton's steps along the field's slope.)
            var p = from;
            for (int k = 0; k < 5; k++)
            {
                var g = Slope(p);
                if (g.LengthSquared() < 1e-8f) break;
                p -= g * D(p) / g.LengthSquared();
            }
            var slope = Slope(p);
            if (Mathf.Abs(D(p)) > 0.005f || System.Numerics.Vector2.Distance(p, from) > 2f || slope.LengthSquared() < 1e-8f) continue;
            // (Rooted: a hand into the rock, which lies up the field's slope; not under an overhang, where the rock just
            // under her plane reaches out over the water side; still off the places once moved.)
            var into = System.Numerics.Vector2.Normalize(slope);
            if (At(p - into * 0.3f, 0.2f) >= 0f) continue;
            p += into * 0.15f;
            if (plane.Blocked(p, 1.5f) || plane.NearPlace(p, 1f)) continue;
            float zone = 0.5f + 0.5f * TerrainNoise.Fbm(p.X * 0.08f, p.Y * 0.08f, seed, 2);
            var kind = zone > 0.62f ? FloraKind.SeaFan : zone > 0.38f ? FloraKind.SeaRod : FloraKind.TubeSponge;
            float scale = (0.7f + 0.7f * Hash(from.X, from.Y, 4)) * (kind == FloraKind.SeaFan ? 1.45f : 1.3f);
            var basis = new Basis(Vector3.Up, Hash(from.X, from.Y, 5) * Mathf.Tau).Scaled(Vector3.One * scale);
            var tint = new Color(Hash(from.X, from.Y, 6) < 0.42f ? 1f : 0f, 0.86f + 0.26f * Hash(from.X, from.Y, 7), 1f, Hash(from.X, from.Y, 8));
            items.Add(new FloraItem(kind, new Transform3D(basis, new Vector3(p.X, -SideDepth, p.Y)), tint));
        }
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
        if (Reef.Perf) GD.Print($"Tile decor {t.X},{t.Z}: {decor.Flora.Count} plants, {decor.Props.Count} parts, grown in {decor.GrowMs:0} ms");
        Reef.ShowDecor(t, node);
    }

    void ShowSea(LevelShape shape, bool below)
    {
        _seaRoot = new Node3D();
        AddChild(_seaRoot);
        _seaSeal = null;
        SetSeaOrigin(shape.SeaOrigin);
        if (shape.Sea is { Finite: { } reef } sea && sea.DiveSites.Count > 0)
        {
            var rim = new TorusMesh
            {
                InnerRadius = OpenSea.ShaftUseRadius - 0.08f, OuterRadius = OpenSea.ShaftUseRadius + 0.14f,
                Rings = 48, RingSegments = 6,
            };
            foreach (var shaft in sea.DiveSites)
            {
                var colour = ReefKinds.Colour(reef.BiomeAt(shaft, sea.Slice + 1));
                var material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    AlbedoColor = new Color(colour, 0.72f),
                };
                _seaRoot.AddChild(new MeshInstance3D
                {
                    Mesh = rim, MaterialOverride = material, Position = new Vector3(shaft.X, LevelMap.SwimBand + 0.10f, shaft.Y),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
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
