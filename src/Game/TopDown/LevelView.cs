using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Game.Fx;
using InkDeep.Game.Util;

namespace InkDeep.Game.TopDown;

/// <summary>
/// Everything about a level's look that takes time to work out — the ground's meshes, the cave roofs, the flora —
/// prepared off the main thread (<see cref="Prepare"/>), so the level below can be readied while she plays.
/// </summary>
public sealed class LevelShape
{
    public sealed record Surface(Vector3[] Vertices, Vector3[] Normals, Color[] Colors, int[] Indices);

    public LevelMap Map { get; init; } = null!;
    public List<Surface> Ground { get; } = new();
    /// <summary>Per cave, its roof (null where the roof is flush with the ground).</summary>
    public List<Surface?> Lids { get; } = new();
    /// <summary>Per secret cave, by its index, its roof once its wall is down: its way in open, as any cave's.</summary>
    public Dictionary<int, Surface> OpenLids { get; } = new();
    /// <summary>Per roofed corridor (a shortcut tunnel), by its index, its roof.</summary>
    public Dictionary<int, Surface> TunnelRoofs { get; } = new();
    /// <summary>Per cave opening (a region's mouths in order, then a leak cave's way out), its rock: roof, face and plug.</summary>
    public List<LevelView.DoorRock> Doors { get; } = new();
    public List<Transform3D> Rocks { get; } = new();
    public List<Transform3D> Glows { get; } = new();
    /// <summary>
    /// Its sub-levels (docs/LIGHT-AND-GRAPH.md §7), made with it: the leak cave behind each of its mouths, in
    /// order (none of their own).
    /// </summary>
    public IReadOnlyList<LevelShape> Caves { get; set; } = Array.Empty<LevelShape>();

    /// <summary>An open level's sea (its map a window onto it, its corner at SeaOrigin): no ground of its own, its reef streamed (ReefStreamer).</summary>
    public OpenSea? Sea { get; init; }
    public System.Numerics.Vector2 SeaOrigin { get; init; }
    public SeaPoint? SeaArrival { get; init; }
    public IReadOnlyList<SeaRoute> SeaRoutes { get; init; } = Array.Empty<SeaRoute>();

    /// <summary>Pure work on the map: safe to run on any thread.</summary>
    public static LevelShape Prepare(LevelMap map)
    {
        var shape = new LevelShape { Map = map };
        const int chunk = 32;
        // Every chunk on its own (plain arrays from the map alone), so they are built at once, kept in this order.
        var pieces = new List<Func<LevelShape.Surface?>>();
        for (int cy = 0; cy < map.Size; cy += chunk)
        for (int cx = 0; cx < map.Size; cx += chunk)
        {
            int x0 = cx, y0 = cy;
            pieces.Add(() => LevelView.ChunkSurface(map, x0, y0, Math.Min(x0 + chunk, map.Size), Math.Min(y0 + chunk, map.Size)));
        }
        // The reef carries on past the rim, so swimming along the edge never shows the void beyond the square.
        var spans = new List<(int A, int B, bool Inside)> { (-LevelView.Skirt, 0, false) };
        for (int c = 0; c < map.Size; c += chunk) spans.Add((c, Math.Min(c + chunk, map.Size), true));
        spans.Add((map.Size, map.Size + LevelView.Skirt, false));
        foreach (var sy in spans)
        foreach (var sx in spans)
            if (!sx.Inside || !sy.Inside) pieces.Add(() => LevelView.SkirtSurface(map, sx.A, sy.A, sx.B, sy.B));
        var built = new LevelShape.Surface?[pieces.Count];
        System.Threading.Tasks.Parallel.For(0, pieces.Count, k => built[k] = pieces[k]());
        foreach (var surface in built) shape.Ground.Add(surface!);
        foreach (var cave in map.Caves) shape.Lids.Add(LevelView.LidSurface(map, cave));
        foreach (var rock in map.WeakRocks)
            if (rock.Kind == SealKind.Secret && rock.Cave >= 0 && LevelView.LidSurface(map, map.Caves[rock.Cave], opened: true) is { } open) shape.OpenLids[rock.Cave] = open;
        for (int c = 0; c < map.Corridors.Count; c++)
            if (map.Corridors[c].Roofed && LevelView.TunnelRoofSurface(map, map.Corridors[c]) is { } roof) shape.TunnelRoofs[c] = roof;
        foreach (var door in map.Mouths) shape.Doors.Add(LevelView.DoorSurfaces(map, door));
        if (map.Way is { } way) shape.Doors.Add(LevelView.DoorSurfaces(map, way));
        // (No coral, sponge or grass decoration under her plane since 0.233.0, for the frame rate: BiomePropView keeps each
        // habitat's signature things.)
        return shape;
    }
}

/// <summary>
/// Shows a <see cref="LevelMap"/>: the heightfield as static 32 m chunks coloured by height band, the canopy layer
/// (arches, cave roofs, overhangs) that fades while Clementine is underneath, the POIs in the landmark colour
/// language, weak rock, and the decoration the generator chose. Purely presentation: nothing here generates,
/// randomises or decides placement.
/// The level below (DESIGN-TOPDOWN §4.6) is shown by a second LevelView placed under the hole (<see cref="Place"/>), drawn
/// only through the shaft (<see cref="SetPortal"/>) until she dives; then it is promoted (<see cref="Promote"/>).
/// </summary>
public partial class LevelView : Node3D
{

    /// <summary>Landmark light language (DESIGN-TOPDOWN §4.2, THEME-BIBLE §6.3).</summary>
    public static Color PoiColor(PoiKind kind) => kind switch
    {
        PoiKind.TreasureCave => new Color(1f, 0.78f, 0.25f),   // gold
        PoiKind.Shop => new Color(0.35f, 0.95f, 0.45f),        // green
        PoiKind.CurseDen => new Color(1f, 0.25f, 0.25f),       // red
        PoiKind.Secret => new Color(0.7f, 0.4f, 1f),           // violet (no beacon)
        PoiKind.CrabDeal => new Color(0.95f, 0.4f, 0.3f),      // crab red (no beacon)
        PoiKind.Nest => new Color(0.6f, 0.42f, 0.9f),          // the elites' violet (no beacon)
        PoiKind.Exit => new Color(1f, 0.55f, 0.15f),           // orange (the Crack, the way down)
        PoiKind.ShellCache => new Color(0.3f, 0.9f, 0.85f),    // teal (the treasure pool's colour)
        PoiKind.Shrine => new Color(1f, 0.92f, 0.72f),         // her warm light
        PoiKind.Hole => new Color(0.55f, 0.8f, 1f),            // deep water blue (a hole down)
        _ => new Color(0.95f, 0.95f, 0.95f),                   // the start: white
    };


    LevelMap _map = null!;
    ShaderMaterial _ground = null!;
    PaperLevelSheet? _paperGround;
    readonly List<PaperLevelSheet> _paperSheets = new();
    /// <summary>Every material of the level's ground, rock and flora: they all take its frame and the dive's portal.</summary>
    readonly List<ShaderMaterial> _materials = new();
    /// <summary>Drawn below the current level: no Crack of its own yet.</summary>
    bool _below;
    readonly List<(Canopy Canopy, ShaderMaterial Material, float Alpha)> _canopies = new();
    readonly List<ShaderMaterial> _lids = new();
    /// <summary>How far under a cave's roof its sun shadow is cast from.</summary>
    const float LidShadowDrop = 6f;
    /// <summary>
    /// The secret caves still sealed (by cave), and what of them is kept whole till their wall opens: the roof and the
    /// wall itself are never faded nor carved away round her, so nothing shows there is a chamber behind the rock.
    /// </summary>
    readonly HashSet<int> _sealedCaves = new();
    readonly Dictionary<int, List<ShaderMaterial>> _keptWhole = new();
    /// <summary>Per sealed secret cave, its roof over the way in (shown till the wall comes down) and the one that leaves it open.</summary>
    readonly Dictionary<int, (List<MeshInstance3D> Sealed, List<MeshInstance3D> Open)> _lidSwaps = new();
    readonly Dictionary<int, ShaderMaterial> _tunnelRoofs = new();
    Shader _rock = null!;

    /// <summary>Free-standing reef rock in the reef's skin, lumped by <paramref name="lumps"/> metres (reef_rock.gdshader).</summary>
    ShaderMaterial Rock(float lumps, Color? tint = null)
    {
        var m = new ShaderMaterial { Shader = _rock };
        Track(m);
        m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("lumps"), lumps);
        m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("tint"), tint ?? Colors.White);
        return m;
    }

    readonly List<(System.Numerics.Vector2 At, MeshInstance3D Wall, MeshInstance3D? Remains, float Height)> _seals = new();

    /// <summary>A sealed wall's slide down into the sand: how long it takes, and how far down it has gone at t (0..1 of its height).</summary>
    public const float SlideSeconds = 2.2f;

    /// <summary>
    /// The slide's curve: a jolt as it gives (a few centimetres), a moment's strain, then down — slow to start, as heavy rock
    /// is, steady, easing as it beds into the sand.
    /// </summary>
    public static float SlideAt(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        if (t < 0.08f) return 0.015f * Mathf.Sin(t / 0.08f * Mathf.Pi);
        float u = (t - 0.08f) / 0.92f;
        return u * u * (3f - 2f * u);
    }

    /// <summary>
    /// A sealed wall slides down into the sand: its stretch of wall shudders as it gives, then sinks out of sight. A long
    /// one opens only its gate: what stands either side of it (its remains) is there at once, and the wall sinks behind it,
    /// so only the gate is seen going down.
    /// </summary>
    public void Slide(System.Numerics.Vector2 at) => Move(at, up: false);

    /// <summary>The stretch of wall a seal stands as (its carvings are cut in it), if it has one.</summary>
    public MeshInstance3D? SealWall(System.Numerics.Vector2 at) => _seals.Find(s => s.At == at).Wall;

    /// <summary>A barred boss arena's way in rises back up out of the sand: the slide played backwards.</summary>
    public void Raise(System.Numerics.Vector2 at) => Move(at, up: true);

    void Move(System.Numerics.Vector2 at, bool up)
    {
        int i = _seals.FindIndex(s => s.At == at);
        if (i < 0) return;
        // A secret's wall coming down: its cave is no longer hidden (its roof fades over her and carves away again).
        if (!up && _map.WeakRocks.Any(r => r.Center == at && r.Kind == SealKind.Secret) && _map.WeakRocks.First(r => r.Center == at).Cave is int cave and >= 0)
        {
            _sealedCaves.Remove(cave);
            _keptWhole.Remove(cave);
            _seeThrough = default;
            // The rock over its way in goes with the wall: the passage to the chamber lies open.
            if (_lidSwaps.Remove(cave, out var swap))
            {
                foreach (var m in swap.Sealed) m.Visible = false;
                foreach (var m in swap.Open) m.Visible = true;
            }
        }
        var (_, wall, remains, height) = _seals[i];
        // (Down already: an open level's seals are shown again as its window moves.)
        if (!up && !wall.Visible) return;
        if (remains is not null) remains.Visible = true;
        wall.Visible = true;
        // (Bound to its wall: an open level's wall can go with its arena mid-slide.)
        var tween = CreateTween().BindNode(wall);
        tween.TweenMethod(Callable.From<float>(t =>
        {
            // A tremor all through it as it grinds.
            float shake = t < 0.95f ? 0.035f * Mathf.Sin(t * 170f) * (1f - t) : 0f;
            wall.Position = new Vector3(shake, -(height + 0.3f) * SlideAt(up ? 1f - t : t), shake * 0.6f);
        }), 0f, 1f, SlideSeconds);
        // Down, it is gone; up, it is whole again (its remains are part of it).
        tween.TweenCallback(Callable.From(() =>
        {
            wall.Visible = up;
            if (up && remains is not null) remains.Visible = false;
        }));
    }

    public override void _Ready()
    {
        _ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/topdown_ground.gdshader") };
        _rock = GD.Load<Shader>("res://assets/shaders/reef_rock.gdshader");
        if (OS.GetCmdlineUserArgs().Contains("--dbg-normals")) _ground.SetShaderParameter(InkDeep.Game.Fx.SN.Of("debug_normals"), true);
    }

    /// <summary>Shows a level: the current one, or (<paramref name="below"/>) the one under the hole, without its Crack.</summary>
    public void Show(LevelShape shape, bool below = false)
    {
        foreach (var sheet in _paperSheets) sheet.Hide();
        _paperSheets.Clear();
        _paperGround = null;
        foreach (var child in GetChildren())
            child.QueueFree();
        _canopies.Clear();
        _spans.Clear();
        _materials.Clear();
        _seeThrough = default;
        Track(_ground);
        if (_ground.NextPass is ShaderMaterial shoreline) Track(shoreline);
        var map = _map = shape.Map;
        _rockCeiling = null;
        _below = below;

        var ground = new List<MeshInstance3D>(shape.Ground.Count);
        foreach (var surface in shape.Ground)
        {
            var chunk = MakeSurface(surface, _ground);
            ground.Add(chunk);
            AddChild(chunk);
        }
        if (PaperLevelSheet.Requested && shape.Sea is null && ground.Count > 0)
        {
            _paperGround = new PaperLevelSheet(shape.Ground, ground, PaperLevelSheet.SurfaceKind.Floor);
            _paperGround.Material.SetShaderParameter("debug_normals", _ground.GetShaderParameter("debug_normals"));
            AddSheet(_paperGround);
        }
        // The caps: the cutout's hatched fill inside all the rock at the cut's height, there all the time (seen where the
        // rock over it is cut away).
        _seeCut = null;
        SeeCutStale();
        var caps = new List<LevelShape.Surface>();
        var capMeshes = new List<MeshInstance3D>();
        if (shape.Ground.Count > 0)
            for (int cy = 0; cy < map.Size; cy += CapChunk)
            for (int cx = 0; cx < map.Size; cx += CapChunk)
                if (Cap(map.Size, (x, y) => SmoothHeight(map, x, y), cx, cy, Math.Min(cx + CapChunk, map.Size), Math.Min(cy + CapChunk, map.Size)) is { } cap)
                {
                    var surface = MakeSurface(cap, _ground);
                    surface.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    AddChild(surface);
                    if (_paperGround is not null)
                    {
                        caps.Add(cap);
                        capMeshes.Add(surface);
                    }
                }
        if (caps.Count > 0) AddSheet(new PaperLevelSheet(caps, capMeshes, PaperLevelSheet.SurfaceKind.Cap));

        _lids.Clear();
        _sealedCaves.Clear();
        _keptWhole.Clear();
        _lidSwaps.Clear();
        foreach (var rock in map.WeakRocks)
            if (rock.Kind == SealKind.Secret && rock.Cave >= 0) _sealedCaves.Add(rock.Cave);
        for (int i = 0; i < map.Caves.Count; i++)
        {
            var lid = Rock(0f);
            _lids.Add(lid);
            if (_sealedCaves.Contains(i)) KeepWhole(i, lid);
            if (shape.Lids[i] is { } surface)
            {
                // The roof casts no sunlight shadow of its own (a single sheet over the hollow, it shaded itself: a dark
                // pit over every cave, giving the chamber away); a copy a little under it, seen only by the sun, keeps
                // the chamber in shade.
                var sealedLid = AddLid(surface, lid, true, i);
                if (shape.OpenLids.TryGetValue(i, out var opened)) _lidSwaps[i] = (sealedLid, AddLid(opened, lid, false, i));
            }
        }
        _tunnelRoofs.Clear();
        foreach (var (corridor, surface) in shape.TunnelRoofs)
        {
            var roof = Rock(0f);
            _tunnelRoofs[corridor] = roof;
            var top = MakeSurface(surface, roof);
            AddChild(top);
            AddRoofSheet(surface, top, roof);
        }
        foreach (var canopy in map.Canopies) AddCanopy(canopy);
        AddShopGates(map);
        AddDoors(map, shape);
        // Sealed walls: the reef wall carried on across their passage (LevelMap.Sealed), in the reef's own ground, so each is
        // one more stretch of wall. SealView carves its emblem; Slide brings it down.
        _seals.Clear();
        foreach (var rock in map.WeakRocks)
        {
            if (SealSurface(map, rock) is not { } surface) continue;
            // A secret's wall is the reef's ground, but its own copy of it, so it is not carved away round her either.
            var face = _ground;
            if (rock.Kind == SealKind.Secret && rock.Cave >= 0)
            {
                face = (ShaderMaterial)_ground.Duplicate();
                Track(face);
                KeepWhole(rock.Cave, face);
            }
            var wall = AddGroundPatch(surface, face, sealedCave: rock.Kind == SealKind.Secret ? rock.Cave : -1);
            // A long one's remains (what stands either side of its gate once it opens), hidden till then.
            MeshInstance3D? remains = null;
            if (rock.Gate < rock.Radius && RemainsSurface(map, rock) is { } rest)
            {
                remains = AddGroundPatch(rest, _ground, visible: false);
            }
            _seals.Add((rock.Center, wall, remains, SealDrop(map, rock)));
        }
        ShowDecor(shape);
        _cover = _rift = null;
        _riftMat = null;
        _sandFall = null;
        _crackOpen = 0f;
        _crackFade = 1f;
        if (map.HasBoss && !map.FinalArena) ShowCover(map);
        ShowHoleCovers(map);
        if (!below) ShowCrack(map);
        _seaRoot = null;
        Reef = null;
        if (shape.Sea is not null) ShowSea(shape, below);
        if (OS.GetCmdlineUserArgs().Contains("--dbg-nocanopy")) foreach (var c in _canopies) c.Material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), 0f);
    }

    /// <summary>A cave's roof, and its copy under it that only the sun sees.</summary>
    List<MeshInstance3D> AddLid(LevelShape.Surface surface, ShaderMaterial lid, bool visible, int cave)
    {
        var top = MakeSurface(surface, lid, visible);
        top.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var shade = new MeshInstance3D { Mesh = top.Mesh, MaterialOverride = lid,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, Position = Vector3.Down * LidShadowDrop, Visible = visible };
        if (PaperScenery.Active) shade.SetInstanceShaderParameter(PaperScenery.Height, true);
        AddChild(top);
        AddChild(shade);
        AddRoofSheet(surface, top, lid, cave);
        return new List<MeshInstance3D> { top, shade };
    }

    void AddRoofSheet(LevelShape.Surface surface, MeshInstance3D top, ShaderMaterial roof, int cave = -1)
    {
        if (_paperGround is null) return;
        var sheet = new PaperLevelSheet(new[] { surface }, new[] { top }, PaperLevelSheet.SurfaceKind.Roof, roof);
        if (_sealedCaves.Contains(cave)) KeepWhole(cave, sheet.Material);
        AddSheet(sheet);
    }

    MeshInstance3D AddGroundPatch(LevelShape.Surface surface, ShaderMaterial paint, bool visible = true, int sealedCave = -1)
    {
        var source = MakeSurface(surface, paint, visible);
        AddChild(source);
        if (_paperGround is null) return source;

        var sheet = new PaperLevelSheet(new[] { surface }, new[] { source }, PaperLevelSheet.SurfaceKind.Wall);
        foreach (var parameter in GroundPatchParameters)
            sheet.Material.SetShaderParameter(parameter, paint.GetShaderParameter(parameter));
        if (_sealedCaves.Contains(sealedCave)) KeepWhole(sealedCave, sheet.Material);
        AddSheet(sheet, source);
        return source;
    }

    static readonly StringName[] GroundPatchParameters = { "doors", "door_count", "door_size", "debug_normals" };

    void AddSheet(PaperLevelSheet sheet, Node3D? holder = null)
    {
        _paperSheets.Add(sheet);
        Track(sheet.Material);
        (holder ?? this).AddChild(sheet);
    }

    void Track(ShaderMaterial m)
    {
        if (!_materials.Contains(m)) _materials.Add(m);
    }

    void KeepWhole(int cave, ShaderMaterial m)
    {
        if (!_keptWhole.TryGetValue(cave, out var list)) _keptWhole[cave] = list = new List<ShaderMaterial>();
        list.Add(m);
    }

    /// <summary>Whether this material is kept whole (a sealed secret's roof or wall).</summary>
    bool KeptWhole(ShaderMaterial m) => _keptWhole.Values.Any(list => list.Contains(m));

    /// <summary>
    /// Where the level sits in the world (its offset) and its absolute origin, which its patterns are drawn from: a
    /// level looks the same wherever it is placed, so moving it back to the origin after the dive changes nothing.
    /// </summary>
    public void Place(Vector3 offset, Vector2 origin)
    {
        Position = offset;
        foreach (var m in Materials)
        {
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("level_offset"), offset);
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("level_origin"), origin);
        }
    }

    /// <summary>The level's corruption on its floor (docs/CORRUPTION.md): the field's texture, or null for none.</summary>
    public void SetCorruption(Texture2D? texture)
    {
        foreach (var m in Materials)
        {
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("corruption_map"), texture is null ? default(Variant) : texture);
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("corruption_on"), texture is null ? 0f : 1f);
        }
    }

    /// <summary>The dive's portal: world xz centre, radius, and mode (0 off, 1 cut away inside, 2 only the inside).</summary>
    /// <summary>
    /// Rock between the camera and her plane round her (world xz, this far round, at her plane's height) is carved away by
    /// this much (0 none), so no wall ever hides her (level_frame's lf_see_cut).
    /// </summary>
    /// (The cutout of inkdeep-cubes: radius is how far behind her her line lies; amount on (> 0) or off, no transition.)
    public void SeeThrough(Vector3 her, float radius, float amount, Vector3 orthoRay = default)
    {
        var v = new Vector4(her.X, her.Z, radius, amount);
        if (amount > 0f) SeeCut(her, radius);
        if (v == _seeThrough && orthoRay == _seeThroughRay) return;
        _seeThrough = v;
        _seeThroughRay = orthoRay;
        foreach (var m in Materials)
        {
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("see_through"), KeptWhole(m) ? v with { W = 0f } : v);
            // (Cut at the swim plane's own height, never her bobbing: where the caps lie.)
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("see_through_y"), Position.Y + LevelMap.SwimBand);
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("see_through_ray"), orthoRay);
        }
    }
    Vector4 _seeThrough;
    Vector3 _seeThroughRay;

    /// <summary>
    /// The rock the cutout takes (level_frame's see_cut, see_cut_box), a metre a texel round her. No wall is drawn but
    /// one that may be: all rock on the camera's side of her line is cut; behind it, the rock (a roof or a lid over the
    /// water counted as rock) is told apart into bodies, joined through rock behind her line only, and a body is drawn
    /// whole unless it is rooted in front of her (it meets rock on the camera's side of her line), comes within
    /// CoverNear of her, or is a crumb under StandLeast. The cut reaches CutSpread out over the water at cut rock's feet.
    /// Made again as she moves (each SeeCutStep) or her map changes.
    /// </summary>
    void SeeCut(Vector3 her, float reach)
    {
        var at = new Vector2(her.X - Position.X, her.Z - Position.Z);
        if (_seeCut is not null && at.DistanceTo(_seeCutAt) < SeeCutStep) return;
        var cam = GetViewport()?.GetCamera3D();
        if (cam is null) return;
        _seeCutAt = at;
        const int n = SeeCutSize;
        int x0 = Mathf.FloorToInt(at.X) - n / 2, y0 = Mathf.FloorToInt(at.Y) - n / 2;
        var toward = new Vector2(cam.GlobalPosition.X - her.X, cam.GlobalPosition.Z - her.Z);
        toward = toward.LengthSquared() < 1e-6f ? new Vector2(0f, 1f) : toward.Normalized();
        // Rock, and which of it is in front of her line.
        var rock = new bool[n * n];
        var front = new bool[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            int gx = x0 + i, gy = y0 + j;
            if (gx < 0 || gy < 0 || gx > _map.Size || gy > _map.Size) continue;
            if (_map[gx, gy] <= CapHeight && float.IsNaN(_map.RoofAt(gx, gy)) && float.IsNaN(_map.LidAt(gx, gy))) continue;
            int k = j * n + i;
            rock[k] = true;
            front[k] = (gx - at.X) * toward.X + (gy - at.Y) * toward.Y + reach > 0f;
        }
        // The bodies behind her line, and which of them may be drawn.
        var body = new int[n * n];
        Array.Fill(body, -1);
        var drawn = new List<bool>();
        var todo = new Stack<int>();
        Span<int> near = stackalloc int[4];
        for (int start = 0; start < n * n; start++)
        {
            if (!rock[start] || front[start] || body[start] >= 0) continue;
            int id = drawn.Count, size = 0;
            bool may = true;
            body[start] = id;
            todo.Push(start);
            while (todo.Count > 0)
            {
                int c = todo.Pop();
                size++;
                int ci = c % n, cj = c / n;
                if (may && (new Vector2(x0 + ci, y0 + cj) - at).Length() < CoverNear) may = false;
                near[0] = ci > 0 ? c - 1 : -1;
                near[1] = ci < n - 1 ? c + 1 : -1;
                near[2] = cj > 0 ? c - n : -1;
                near[3] = cj < n - 1 ? c + n : -1;
                foreach (int q in near)
                {
                    if (q < 0 || !rock[q]) continue;
                    // (Meeting rock in front of her line: rooted there, it goes with it.)
                    if (front[q]) { may = false; continue; }
                    if (body[q] < 0) { body[q] = id; todo.Push(q); }
                }
            }
            drawn.Add(may && size >= StandLeast);
        }
        var cut = new byte[n * n];
        for (int k = 0; k < cut.Length; k++)
            if (rock[k] && !(body[k] >= 0 && drawn[body[k]])) cut[k] = 255;
        // (And on out over the water at its feet by CutSpread: the rock's skin past its cells, a wall's foot sloping out
        // over them, is cut with it. Only what stands over the cut's height goes, never the floor.)
        for (int pass = 0; pass < CutSpread; pass++)
        {
            var was = (byte[])cut.Clone();
            for (int k = 0; k < cut.Length; k++)
            {
                if (was[k] != 0 || rock[k]) continue;
                int ci = k % n, cj = k / n;
                if (ci > 0 && was[k - 1] != 0 || ci < n - 1 && was[k + 1] != 0 || cj > 0 && was[k - n] != 0 || cj < n - 1 && was[k + n] != 0)
                    cut[k] = 255;
            }
        }
        var image = Image.CreateFromData(n, n, false, Image.Format.R8, cut);
        if (_seeCut is null) _seeCut = ImageTexture.CreateFromImage(image);
        else _seeCut.Update(image);
        // (Texel centres on the metres: its corner half a metre short of the first.)
        _seeCutBox = new Vector3(x0 - 0.5f + Position.X, y0 - 0.5f + Position.Z, n);
        foreach (var m in Materials)
        {
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("see_cut"), _seeCut);
            m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("see_cut_box"), _seeCutBox);
        }
    }

    /// <summary>A body behind her line coming within this of her (metres) covers her: it is cut.</summary>
    const float CoverNear = 2.5f;

    /// <summary>How far (metres) the cut reaches out over the water past cut rock.</summary>
    const int CutSpread = 3;

    /// <summary>The least body of rock (m²) that may stand.</summary>
    const int StandLeast = 40;

    /// <summary>The cut's map round her: its span (metres), and how far she swims before it is made again.</summary>
    const int SeeCutSize = 128;
    const float SeeCutStep = 0.25f;
    ImageTexture? _seeCut;
    Vector2 _seeCutAt = new(float.MaxValue, float.MaxValue);
    Vector3 _seeCutBox;

    /// <summary>Her map changed round her: the cut's map made again at once.</summary>
    public void SeeCutStale() => _seeCutAt = new(float.MaxValue, float.MaxValue);

    /// <summary>
    /// The height (local metres) the cutout cuts at, and the caps lie at: CapOver over the swim plane (level_frame's
    /// LF_SEE_OVER); the caps a hair under it, so the cut rock's rim stands just over them.
    /// </summary>
    public const float CapOver = 0.5f, CapHeight = LevelMap.SwimBand + CapOver - 0.02f;
    const int CapChunk = 32;

    /// <summary>The caps' vertex colour: its alpha marks them for topdown_ground (and keeps them from rising with the walls).</summary>
    static readonly Color CapColour = new(0.5f, 0.5f, 0.5f, 0.5f);

    /// <summary>The depth into the rock the caps' colour carries, at most (metres: topdown_ground's CAP_DEPTH).</summary>
    const float CapDepth = 6f;

    /// <summary>
    /// A cap over a square of ground (its height there): flat at CapHeight wherever the rock stands over it, its outline
    /// on the rock's own line at that height. Null where no rock does.
    /// </summary>
    public static LevelShape.Surface? Cap(int size, Func<float, float, float> height, int x0, int y0, int x1, int y1)
    {
        Func<float, float, float> field = (x, y) => height(x, y) - CapHeight;
        if (SurfaceMesh(size, (_, _) => CapHeight, x0, y0, x1, y1, (x, y) => field(x, y) > 0f) is not { } s) return null;
        var indices = new List<int>(s.Indices);
        SnapOutline(s.Vertices, s.Normals, s.Colors, indices, (x1 - x0) * Sub + 1, (y1 - y0) * Sub + 1, (_, _) => CapHeight, field, size);
        // (Each vertex's depth into the rock in its red, over CapDepth metres: the field over its slope, so near the edge
        // it is the distance itself.)
        var colours = new Color[s.Colors.Length];
        const float e = 0.25f;
        for (int k = 0; k < colours.Length; k++)
        {
            float x = s.Vertices[k].X, y = s.Vertices[k].Z;
            float f = height(x, y) - CapHeight;
            float gx = (height(x + e, y) - height(x - e, y)) / (2f * e), gy = (height(x, y + e) - height(x, y - e)) / (2f * e);
            float slope = Mathf.Max(Mathf.Sqrt(gx * gx + gy * gy), 0.05f);
            colours[k] = CapColour with { R = Mathf.Clamp(Mathf.Max(f, 0f) / slope / CapDepth, 0f, 1f) };
        }
        var normals = new Vector3[s.Normals.Length];
        Array.Fill(normals, Vector3.Up);
        return new LevelShape.Surface(s.Vertices, normals, colours, s.Indices);
    }


    /// <summary>How far round her middle (metres) rock counts as hiding her: her bell and the strands under it.</summary>
    const float HerReach = 0.8f;

    /// <summary>
    /// Whether rock (the reef, a tunnel's roof, a cave's lid) stands between the camera and her, over any part of her
    /// (her middle, and round it to HerReach): only then is the rock in front carved away (SeeThrough), so walls she
    /// merely swims beside stay whole.
    /// </summary>
    public bool Hides(Vector3 her, Vector3 camera, Vector3? orthoRay = null)
    {
        her -= Position;
        camera -= Position;
        for (int k = 0; k <= 8; k++)
        {
            float a = k * Mathf.Tau / 8f;
            var at = k == 0 ? her : her + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * HerReach;
            var d = orthoRay ?? (camera - at);
            if (d.Y <= 0.1f) continue;
            for (float h = at.Y + 0.3f; h < Mathf.Min(camera.Y, RockCeiling); h += 0.35f)
            {
                var p = at + d * ((h - at.Y) / d.Y);
                if (RockTop(p.X, p.Z) > h) return true;
            }
        }
        return false;
    }

    /// <summary>The level's highest rock (nothing above it can hide her).</summary>
    float RockCeiling => _rockCeiling ??= _map.Heights.Concat(_map.Roof).Concat(_map.Lid).Where(h => !float.IsNaN(h)).Max() + 0.5f;
    float? _rockCeiling;

    /// <summary>The highest rock at a point: the reef, or a tunnel's roof or a cave's lid over it.</summary>
    float RockTop(float x, float y) => Mathf.Max(SmoothHeight(_map, x, y), Mathf.Max(SmoothTunnelRoof(_map, x, y), SmoothRoof(_map, x, y)));

    public void SetPortal(Vector2 centre, float radius, int mode)
    {
        var portal = new Vector4(centre.X, centre.Y, radius, mode);
        foreach (var sheet in _paperSheets) sheet.Portal = portal;
        foreach (var m in Materials) m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("portal"), portal);
        Reef?.SetDecorPortal(portal);
    }

    /// <summary>The level below becomes the current one, back at the origin: its Crack, its lights.</summary>
    public void Promote(Vector2 origin)
    {
        _below = false;
        Place(Vector3.Zero, origin);
        SetPortal(Vector2.Zero, 0f, 0);
        ShowCrack(_map);
    }

    static MeshInstance3D MakeSurface(LevelShape.Surface surface, ShaderMaterial paint, bool visible = true)
    {
        bool paper = PaperScenery.Active;
        var part = new MeshInstance3D { Mesh = ToMesh(surface, paper), MaterialOverride = paint, Visible = visible };
        if (paper) part.SetInstanceShaderParameter(PaperScenery.Height, true);
        return part;
    }

    static ArrayMesh ToMesh(LevelShape.Surface surface, bool planar = false)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = surface.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = surface.Normals;
        arrays[(int)Mesh.ArrayType.Color] = surface.Colors;
        arrays[(int)Mesh.ArrayType.Index] = surface.Indices;
        if (planar) return PlanarEffects.Sheet(arrays);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // ───────────────────────── ground ─────────────────────────

    /// <summary>Mesh vertices per metre: half-metre steps keep steep walls and summits smooth.</summary>
    const int Sub = 2;

    /// <summary>
    /// Colour by height: the seabed under the swim level by depth (sand shallows, sea-green mid water, blue-black deeps),
    /// the reef wall breaking the swim level, steep reef rock, coralline peaks, the dark rim.
    /// </summary>
    static Color Band(float h, float x, float y, int size)
    {
        Color c;
        if (h < 0f)
        {
            float depth = -h;
            c = depth <= 4f ? new Color(0.8f, 0.72f, 0.53f).Lerp(new Color(0.55f, 0.6f, 0.47f), depth / 4f)
                : depth <= 10f ? new Color(0.55f, 0.6f, 0.47f).Lerp(new Color(0.22f, 0.36f, 0.4f), (depth - 4f) / 6f)
                : new Color(0.22f, 0.36f, 0.4f).Lerp(new Color(0.04f, 0.1f, 0.17f), Mathf.Clamp((depth - 10f) / 8f, 0f, 1f));
        }
        else if (h <= 6f) c = new Color(0.5f, 0.54f, 0.36f).Lerp(new Color(0.43f, 0.4f, 0.33f), h / 6f);
        else if (h <= 10f) c = new Color(0.43f, 0.4f, 0.33f).Lerp(new Color(0.4f, 0.36f, 0.32f), (h - 6f) / 4f);
        else c = new Color(0.4f, 0.36f, 0.32f).Lerp(new Color(0.66f, 0.43f, 0.52f), Mathf.Clamp((h - 10f) / 4f, 0f, 1f));
        float e = Mathf.Max(Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - x, size - y)), 0f);
        // (size < 0: an open level's chunk, which has no rim.)
        if (size >= 0 && e < LevelMap.RimWidth) c = c.Lerp(new Color(0.24f, 0.23f, 0.26f), 1f - e / LevelMap.RimWidth);
        // A little grain so flat colour reads as ground.
        uint hash = unchecked((uint)((int)(x * Sub) * 73856093 ^ (int)(y * Sub) * 19349663));
        float grain = 0.95f + 0.1f * ((hash & 1023) / 1023f);
        return new Color(c.R * grain, c.G * grain, c.B * grain);
    }

    /// <summary>
    /// The terrain as a smooth surface: bicubic (Catmull-Rom) through the height samples, so it still passes through
    /// every grid point the simulation collides against, but without creases between them. Around the Crack it is
    /// plain bilinear: its walls drop sheer, without the bicubic's ripples. (A blue hole's bowl slopes smoothly, and is
    /// smooth all through: no seam rings it.)
    /// </summary>
    static float SmoothHeight(LevelMap map, float x, float y) =>
        map.HasBoss && map.Shaft.Contains(new System.Numerics.Vector2(x, y), 3f) ? map.HeightAt(new System.Numerics.Vector2(x, y)) : SmoothSample((i, j) => map[i, j], x, y, map.Size);

    /// <summary>A tunnel's roof where there is one, the terrain elsewhere (so its edge meets the ground exactly).</summary>
    static float SmoothTunnelRoof(LevelMap map, float x, float y) => SmoothSample((i, j) => float.IsNaN(map.RoofAt(i, j)) ? map[i, j] : map.RoofAt(i, j), x, y, map.Size);

    /// <summary>The cave roof where there is one, the terrain elsewhere (so a roof's edge meets the ground exactly).</summary>
    static float SmoothRoof(LevelMap map, float x, float y) => SmoothSample((i, j) => float.IsNaN(map.LidAt(i, j)) ? map[i, j] : map.LidAt(i, j), x, y, map.Size);

    static float SmoothSample(Func<int, int, float> grid, float x, float y, int size)
    {
        x = Mathf.Clamp(x, 0f, size);
        y = Mathf.Clamp(y, 0f, size);
        int ix = Math.Min((int)x, size - 1), iy = Math.Min((int)y, size - 1);
        float fx = x - ix, fy = y - iy;
        float Row(int j)
        {
            int yy = Math.Clamp(j, 0, size);
            float H(int i) => grid(Math.Clamp(i, 0, size), yy);
            return CatmullRom(H(ix - 1), H(ix), H(ix + 1), H(ix + 2), fx);
        }
        float v = CatmullRom(Row(iy - 1), Row(iy), Row(iy + 1), Row(iy + 2), fy);
        // Never past the cell's own corners: over a big drop the spline would ring (ridges and pits along a cliff).
        float c00 = grid(ix, iy), c10 = grid(Math.Min(ix + 1, size), iy), c01 = grid(ix, Math.Min(iy + 1, size)), c11 = grid(Math.Min(ix + 1, size), Math.Min(iy + 1, size));
        return Mathf.Clamp(v, Mathf.Min(Mathf.Min(c00, c10), Mathf.Min(c01, c11)), Mathf.Max(Mathf.Max(c00, c10), Mathf.Max(c01, c11)));
    }

    static float CatmullRom(float p0, float p1, float p2, float p3, float t) =>
        0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);

    /// <summary>The way a sealed wall faces: toward the side it is met from.</summary>
    public static System.Numerics.Vector2 SealFacing(LevelMap map, WeakRock rock) =>
        rock.Thick > 0f ? rock.Facing : rock.Cave >= 0 && rock.Cave < map.Caves.Count ? map.Caves[rock.Cave].Facing : System.Numerics.Vector2.UnitY;

    /// <summary>Whether a grid point is part of this sealed wall (nearer it than any other).</summary>
    static bool OfSeal(LevelMap map, WeakRock rock, int x, int y)
    {
        var p = new System.Numerics.Vector2(x, y);
        float reach = rock.Radius + (rock.Thick > 0f ? rock.Thick : rock.Radius) + 10f;
        if (System.Numerics.Vector2.Distance(p, rock.Center) > reach) return false;
        foreach (var other in map.WeakRocks)
            if (other != rock && System.Numerics.Vector2.Distance(p, other.Center) < System.Numerics.Vector2.Distance(p, rock.Center)) return false;
        return true;
    }

    /// <summary>The terrain with this sealed wall standing in it (LevelMap.Sealed where it stands, the ground elsewhere), smooth.</summary>
    public static float SealHeight(LevelMap map, WeakRock rock, float x, float y) =>
        SmoothSample((i, j) => float.IsNaN(map.SealedAt(i, j)) || !OfSeal(map, rock, i, j) ? map[i, j] : map.SealedAt(i, j), x, y, map.Size);

    /// <summary>The terrain with what a long sealed wall leaves standing once its gate is open (LevelMap.SealedOpen), smooth.</summary>
    public static float RemainsHeight(LevelMap map, WeakRock rock, float x, float y) =>
        SmoothSample((i, j) => float.IsNaN(map.SealedOpenAt(i, j)) || !OfSeal(map, rock, i, j) ? map[i, j] : map.SealedOpenAt(i, j), x, y, map.Size);

    /// <summary>A long sealed wall's remains: only where they stand above the ground.</summary>
    internal static LevelShape.Surface? RemainsSurface(LevelMap map, WeakRock rock)
    {
        int reach = (int)(rock.Radius + rock.Thick) + 10;
        int x0 = Math.Max(0, (int)rock.Center.X - reach), x1 = Math.Min(map.Size, (int)rock.Center.X + reach);
        int y0 = Math.Max(0, (int)rock.Center.Y - reach), y1 = Math.Min(map.Size, (int)rock.Center.Y + reach);
        return SurfaceMesh(map.Size, (x, y) => RemainsHeight(map, rock, x, y) + 0.02f, x0, y0, x1, y1, (x, y) => RemainsHeight(map, rock, x, y) > SmoothHeight(map, x, y) + 0.04f);
    }

    /// <summary>How far the sealed wall stands over the ground at its tallest (how far it has to slide down, below its remains too).</summary>
    public static float SealDrop(LevelMap map, WeakRock rock)
    {
        float most = 0f;
        int r = (int)(rock.Radius + rock.Thick) + 10;
        for (int y = Math.Max(0, (int)rock.Center.Y - r); y <= Math.Min(map.Size, (int)rock.Center.Y + r); y++)
        for (int x = Math.Max(0, (int)rock.Center.X - r); x <= Math.Min(map.Size, (int)rock.Center.X + r); x++)
            if (!float.IsNaN(map.SealedAt(x, y)) && OfSeal(map, rock, x, y)) most = Mathf.Max(most, map.SealedAt(x, y) - map[x, y]);
        return most;
    }

    /// <summary>
    /// Where a sealed wall meets the seabed: points along its feet, on the passage floor at the foot of its faces (the
    /// silt is pushed up there as it slides down).
    /// </summary>
    public static List<Vector3> SealFoot(LevelMap map, WeakRock rock)
    {
        var feet = new List<Vector3>();
        int r = (int)(rock.Radius + rock.Thick) + 4;
        for (int y = Math.Max(1, (int)rock.Center.Y - r); y <= Math.Min(map.Size - 1, (int)rock.Center.Y + r); y++)
        for (int x = Math.Max(1, (int)rock.Center.X - r); x <= Math.Min(map.Size - 1, (int)rock.Center.X + r); x++)
        {
            float s0 = map.SealedAt(x, y);
            if (float.IsNaN(s0) || s0 - map[x, y] < 0.4f || map[x, y] > LevelMap.BlockHeight || !OfSeal(map, rock, x, y)) continue;
            // A long one goes down only at its gate.
            if (rock.Gate < rock.Radius && MathF.Abs(System.Numerics.Vector2.Dot(new System.Numerics.Vector2(x, y) - rock.Center, rock.Across)) > rock.Gate + 0.5f) continue;
            // At its edge: a neighbour on the open floor with no wall over it.
            bool edge = false;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                float sn = map.SealedAt(x + dx, y + dy);
                if ((float.IsNaN(sn) || sn - map[x + dx, y + dy] < 0.3f) && map[x + dx, y + dy] <= LevelMap.BlockHeight) edge = true;
            }
            if (edge) feet.Add(new Vector3(x, map[x, y] + 0.1f, y));
        }
        return feet;
    }

    /// <summary>A sealed wall's stretch of wall: only where it stands above the ground.</summary>
    internal static LevelShape.Surface? SealSurface(LevelMap map, WeakRock rock)
    {
        int reach = (int)(rock.Radius + rock.Thick) + 10;
        int x0 = Math.Max(0, (int)rock.Center.X - reach), x1 = Math.Min(map.Size, (int)rock.Center.X + reach);
        int y0 = Math.Max(0, (int)rock.Center.Y - reach), y1 = Math.Min(map.Size, (int)rock.Center.Y + reach);
        return SurfaceMesh(map.Size, (x, y) => SealHeight(map, rock, x, y) + 0.01f, x0, y0, x1, y1, (x, y) => SealHeight(map, rock, x, y) > SmoothHeight(map, x, y) + 0.04f);
    }

    /// <summary>
    /// A chunk of the ground. The shaft has no floor: through it, the level below shows. (An abyss reef's dropped floor is
    /// drawn all the way down, so the water's murk takes it smoothly rather than at a cut edge.)
    /// </summary>
    internal static LevelShape.Surface? ChunkSurface(LevelMap map, int x0, int y0, int x1, int y1) =>
        SurfaceMesh(map.Size, (x, y) => SmoothHeight(map, x, y), x0, y0, x1, y1,
            (x, y) => SmoothHeight(map, x, y) > LevelMap.ShaftBottom + 0.3f || map.Abyss && !map.InShaft(new System.Numerics.Vector2(x, y), 3f));


    /// <summary>How far (metres) the reef is drawn past the square on every side: wider than the view reaches.</summary>
    internal const int Skirt = 32;

    /// <summary>
    /// The reef past the square, never reached: the rim's own rock where it meets the edge, rising within a few metres
    /// into a ragged ridge at about the rim's top, so the edge reads as more reef rather than a cliff into nothing.
    /// </summary>
    internal static LevelShape.Surface? SkirtSurface(LevelMap map, int x0, int y0, int x1, int y1) =>
        SurfaceMesh(map.Size, (x, y) => SkirtHeight(map, x, y), x0, y0, x1, y1, null);

    static float SkirtHeight(LevelMap map, float x, float y)
    {
        float cx = Mathf.Clamp(x, 0f, map.Size), cy = Mathf.Clamp(y, 0f, map.Size);
        float edge = SmoothHeight(map, cx, cy);
        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        if (d <= 0f) return edge;
        // Ragged, but the same every time (it is drawn from the position alone).
        float ridge = ReefTerrain.HMax - 1f + 1.6f * Mathf.Sin(x * 0.37f + Mathf.Sin(y * 0.21f) * 2f) * Mathf.Sin(y * 0.29f + Mathf.Sin(x * 0.17f) * 2f);
        return Mathf.Lerp(edge, ridge, Mathf.SmoothStep(0f, 6f, d));
    }

    /// <summary>
    /// A cave's roof: the rock carried on over the chambers and a little past them, so the cave reads as solid reef. Its
    /// height is the mountain as it stood before the cave was hollowed out, raised wherever the rock round it stands
    /// higher (a smooth surface spanned between the heights at its edge), so it never sinks into a basin that gives the
    /// chamber away. A secret room's roof runs on over its way in to the middle of its sealed wall, meeting the wall's
    /// top, so nothing shows a passage behind it (<paramref name="opened"/>: its wall is down, and its way in lies open as
    /// any cave's). It fades like any canopy while Clementine is inside.
    /// </summary>
    internal static LevelShape.Surface? LidSurface(LevelMap map, CaveSite cave, bool opened = false)
    {
        int index = map.Caves.IndexOf(cave);
        WeakRock? seal = opened ? null : map.WeakRocks.Where(r => r.Kind == SealKind.Secret && r.Cave == index).Select(r => (WeakRock?)r).FirstOrDefault();
        var spur = map.Corridors.FirstOrDefault(c => c.Poi == cave.Poi);
        float spurHalf = (spur?.HalfWidth ?? 2f) + 4f;
        // How far along its way in the roof runs: a secret's to the middle of its wall, a shop's to its gateway's face.
        bool shop = map.Pois[cave.Poi].Kind == PoiKind.Shop;
        var gate = shop ? ShopGate(map, cave) : default;
        System.Numerics.Vector2? end = seal?.Center ?? (shop ? gate.At : null);
        float cut = seal is not null ? 0f : GateDepth * 0.5f;
        var facing = cave.Facing;
        // A shop's roof keeps the height of the walls beside its passage out to its face, well over the gateway.
        float face = 0f;
        if (shop)
        {
            var across = new System.Numerics.Vector2(-facing.Y, facing.X);
            var l = gate.At + across * spurHalf;
            var r = gate.At - across * spurHalf;
            face = MathF.Max(0.5f * (SmoothHeight(map, l.X, l.Y) + SmoothHeight(map, r.X, r.Y)), gate.Crown + 1.6f);
        }
        float Beyond(System.Numerics.Vector2 p) => end is { } e ? System.Numerics.Vector2.Dot(p - e, facing) - cut : 0f;
        var points = cave.Chambers.Select(c => c.Center).ToList();
        if (end is { } e0) points.Add(e0);
        float pad = cave.Chambers.Max(c => c.Radius) + 6f;
        int x0 = Math.Max(0, (int)(points.Min(p => p.X) - pad)), x1 = Math.Min(map.Size, (int)(points.Max(p => p.X) + pad));
        int y0 = Math.Max(0, (int)(points.Min(p => p.Y) - pad)), y1 = Math.Min(map.Size, (int)(points.Max(p => p.Y) + pad));
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        bool Under(int x, int y)
        {
            var p = new System.Numerics.Vector2(x, y);
            foreach (var (c, r) in cave.Chambers)
                if (System.Numerics.Vector2.Distance(p, c) < r + 2f) return true;
            for (int i = 1; i < cave.Chambers.Count; i++)
                if (Geo.SegmentDistance(p, cave.Chambers[i - 1].Center, cave.Chambers[i].Center) < 4f) return true;
            return end is { } e && Geo.SegmentDistance(p, cave.Chambers[0].Center, e) < spurHalf && Beyond(p) <= 0f;
        }
        // Just past a shop's face, over its passage: held at the face's height, so the roof runs level out to it.
        bool AtFace(int x, int y)
        {
            if (!shop || end is not { } e) return false;
            var p = new System.Numerics.Vector2(x, y);
            float b = Beyond(p);
            return b > 0f && b < 2.5f && Geo.SegmentDistance(p, cave.Chambers[0].Center, e + facing * 3f) < spurHalf;
        }
        // Its way in stays open (a secret's excepted): no roof over the passage past the chamber's rim.
        bool Passage(int x, int y)
        {
            if (end is not null || spur is null) return false;
            var p = new System.Numerics.Vector2(x, y);
            if (cave.Chambers.Any(c => System.Numerics.Vector2.Distance(p, c.Center) < c.Radius - 0.5f)) return false;
            for (int i = 1; i < spur.Points.Count; i++)
                if (Geo.SegmentDistance(p, spur.Points[i - 1], spur.Points[i]) < spur.HalfWidth + 1f) return true;
            return false;
        }
        // The rock round it: the terrain, and a secret's wall where it stands.
        float Around(int x, int y) => seal is { } sw && !float.IsNaN(map.SealedAt(x, y)) && OfSeal(map, sw, x, y) ? MathF.Max(map[x, y], map.SealedAt(x, y)) : map[x, y];
        var under = new bool[w * h];
        var roof = new float[w * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            int x = x0 + i, y = y0 + j, k = j * w + i;
            under[k] = i > 0 && j > 0 && i < w - 1 && j < h - 1 && Under(x, y) && !Passage(x, y);
            roof[k] = under[k] ? (float.IsNaN(map.LidAt(x, y)) ? Around(x, y) : map.LidAt(x, y)) : AtFace(x, y) ? face : Around(x, y);
        }
        // Spanned from the heights at its edge (relaxed toward their average, a few hundred passes).
        var span = (float[])roof.Clone();
        for (int pass = 0; pass < 300; pass++)
            for (int j = 1; j < h - 1; j++)
            for (int i = 1; i < w - 1; i++)
            {
                int k = j * w + i;
                if (under[k]) span[k] = 0.25f * (span[k - 1] + span[k + 1] + span[k - w] + span[k + w]);
            }
        for (int k = 0; k < roof.Length; k++)
            if (under[k]) roof[k] = MathF.Max(MathF.Max(roof[k], span[k]), shop ? gate.Crown + 1.2f : LevelMap.SwimBand + 2.5f);
        float Grid(int x, int y)
        {
            int i = x - x0, j = y - y0;
            return i >= 0 && j >= 0 && i < w && j < h && under[j * w + i] ? roof[j * w + i] : Around(x, y);
        }
        float Height(float x, float y) => SmoothSample(Grid, x, y, map.Size);
        return SurfaceMesh(map.Size, (x, y) => Height(x, y) + 0.03f, x0, y0, x1, y1, (x, y) => Height(x, y) > SmoothHeight(map, x, y) + 0.05f);
    }

    /// <summary>
    /// A shortcut tunnel's roof: the rock carried over it (<see cref="LevelMap.Roof"/>), meeting the ground at its edges,
    /// lumped like the rest of the reef's rock by its shader. It fades like any canopy while Clementine is near.
    /// </summary>
    internal static LevelShape.Surface? TunnelRoofSurface(LevelMap map, Corridor corridor)
    {
        float reach = corridor.HalfWidth + 5f;
        int x0 = Math.Max(0, (int)(corridor.Points.Min(p => p.X) - reach)), x1 = Math.Min(map.Size, (int)(corridor.Points.Max(p => p.X) + reach) + 1);
        int y0 = Math.Max(0, (int)(corridor.Points.Min(p => p.Y) - reach)), y1 = Math.Min(map.Size, (int)(corridor.Points.Max(p => p.Y) + reach) + 1);
        bool Along(float x, float y)
        {
            var q = new System.Numerics.Vector2(x, y);
            for (int i = 1; i < corridor.Points.Count; i++)
                if (Geo.SegmentDistance(q, corridor.Points[i - 1], corridor.Points[i]) < reach) return true;
            return false;
        }
        return SurfaceMesh(map.Size, (x, y) => SmoothTunnelRoof(map, x, y) + 0.03f, x0, y0, x1, y1,
            (x, y) => Along(x, y) && SmoothTunnelRoof(map, x, y) > SmoothHeight(map, x, y) + 0.05f);
    }

    /// <summary>A triangle is kept when any of its corners passes <paramref name="keep"/>.</summary>
    /// <param name="sea">An open level's chunk: its corner in the sea, coloured there (its grain the sea's own) and with no rim (its edges meet its neighbours').</param>
    static LevelShape.Surface? SurfaceMesh(int size, Func<float, float, float> height, int x0, int y0, int x1, int y1, Func<float, float, bool>? keep, Vector2? sea = null)
    {
        int w = (x1 - x0) * Sub + 1, h = (y1 - y0) * Sub + 1;
        var verts = new Vector3[w * h];
        var normals = new Vector3[w * h];
        var colors = new Color[w * h];
        const float e = 0.35f;
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            float x = x0 + i / (float)Sub, y = y0 + j / (float)Sub;
            float hgt = height(x, y);
            verts[j * w + i] = new Vector3(x, hgt, y);
            float hl = height(x - e, y), hr = height(x + e, y);
            float hd = height(x, y - e), hu = height(x, y + e);
            normals[j * w + i] = new Vector3(hl - hr, 2f * e, hd - hu).Normalized();
            colors[j * w + i] = sea is { } at ? Band(hgt, x + at.X, y + at.Y, -1) : Band(hgt, x, y, size);
        }
        var indices = new List<int>((w - 1) * (h - 1) * 6);
        for (int j = 0; j + 1 < h; j++)
        for (int i = 0; i + 1 < w; i++)
        {
            int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
            if (keep is not null && !keep(verts[a].X, verts[a].Z) && !keep(verts[b].X, verts[b].Z) && !keep(verts[c].X, verts[c].Z) && !keep(verts[d].X, verts[d].Z)) continue;
            // Clockwise seen from above (Godot's front face), split along the flatter diagonal: on a steep edge (a wall's
            // top over the abyss) the fixed split leaves a row of teeth along it.
            if (Mathf.Abs(verts[a].Y - verts[d].Y) < Mathf.Abs(verts[b].Y - verts[c].Y)) indices.AddRange(new[] { a, b, d, a, d, c });
            else indices.AddRange(new[] { a, b, c, b, d, c });
        }
        if (indices.Count == 0) return null;
        return new LevelShape.Surface(verts, normals, colors, indices.ToArray());
    }

    /// <summary>
    /// A kept surface's outline slid onto its field's zero line: each vertex outside the field that a kept square uses
    /// moves to the mean of the crossings toward its neighbours inside (the nearer side ones, else the diagonal ones), its
    /// height, normal and colour worked out again there.
    /// </summary>
    static void SnapOutline(Vector3[] verts, Vector3[] normals, Color[] colors, List<int> indices, int w, int h,
        Func<float, float, float> height, Func<float, float, float> field, int size)
    {
        var value = new float[verts.Length];
        for (int k = 0; k < verts.Length; k++) value[k] = field(verts[k].X, verts[k].Z);
        var used = new bool[verts.Length];
        foreach (int k in indices) used[k] = true;
        var moved = new Vector3[verts.Length];
        var move = new bool[verts.Length];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            int k = j * w + i;
            if (!used[k] || value[k] > 0f) continue;
            Vector2 sum = Vector2.Zero;
            int n = 0;
            for (int pass = 0; pass < 2 && n == 0; pass++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (pass == 0 && dx != 0 && dy != 0) continue;
                    if (pass == 1 && (dx == 0 || dy == 0)) continue;
                    int x = i + dx, y = j + dy;
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    int q = y * w + x;
                    if (value[q] <= 0f) continue;
                    float t = value[k] / (value[k] - value[q]);
                    sum += new Vector2(Mathf.Lerp(verts[k].X, verts[q].X, t), Mathf.Lerp(verts[k].Z, verts[q].Z, t));
                    n++;
                }
            if (n == 0) continue;
            var at = sum / n;
            moved[k] = new Vector3(at.X, height(at.X, at.Y), at.Y);
            move[k] = true;
        }
        const float e = 0.35f;
        for (int k = 0; k < verts.Length; k++)
        {
            if (!move[k]) continue;
            var p = verts[k] = moved[k];
            float hl = height(p.X - e, p.Z), hr = height(p.X + e, p.Z), hd = height(p.X, p.Z - e), hu = height(p.X, p.Z + e);
            normals[k] = new Vector3(hl - hr, 2f * e, hd - hu).Normalized();
            colors[k] = Band(p.Y, p.X, p.Z, size);
        }
    }

    // ───────────────────────── canopy ─────────────────────────

    /// <summary>A shop is never roofed over: its room shows from outside, so it is plain where it lies and how to get in.</summary>
    bool ShopRoof(Canopy c) => _map is { } map && c.Kind == CanopyKind.CaveRoof && CaveOf(c) is int cave and >= 0 && map.Pois[map.Caves[cave].Poi].Kind is PoiKind.Shop or PoiKind.CrabDeal;

    void AddCanopy(Canopy c)
    {
        // A cave's roof is the mountain itself (its lid mesh), not a separate piece; a tunnel's, the rock over it.
        if (c.Kind == CanopyKind.CaveRoof)
        {
            int cave = CaveOf(c);
            if (cave >= 0) _canopies.Add((c, _lids[cave], 1f));
            return;
        }
        if (c.Kind == CanopyKind.TunnelRoof)
        {
            if (_tunnelRoofs.TryGetValue(c.Corridor, out var roof)) _canopies.Add((c, roof, 1f));
            return;
        }
        var material = Rock(0.25f);
        if (c.Radius > 0f)
        {
            // An overhang: a lumpy shelf of rock.
            float thick = c.Top - c.Bottom;
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 28, Rings = 12 },
                Scale = new Vector3(c.Radius * 1.05f, thick * 0.6f, c.Radius * 1.05f),
                Position = new Vector3(c.Center.X, (c.Bottom + c.Top) * 0.5f, c.Center.Y),
                MaterialOverride = material,
            });
        }
        else AddChild(new MeshInstance3D { Mesh = ArchMesh(c), MaterialOverride = material });
        _canopies.Add((c, material, 1f));
    }

    // ───────────────────────── the shop's gateway ─────────────────────────

    /// <summary>Each shop's sign (its golden shells and glow) and the canopy it goes with (its cave's roof): gone while that fades.</summary>
    readonly List<(Canopy Canopy, Node3D Inlay)> _gates = new();
    static ShaderMaterial? _goldShell;
    /// <summary>The gateway: out from the chamber's rim along the passage, springing this high over her plane, this deep and thick.</summary>
    const float GateOut = 1.8f, GateSpring = 0.9f, GateDepth = 1.4f, GateThick = 0.75f;
    /// <summary>The sign's shells: this far apart, side by side.</summary>
    const float SignSpacing = 1.05f;

    /// <summary>A shop's gateway: its middle (map), its half-span (the passage's half-width and a little), its crown's height.</summary>
    static (System.Numerics.Vector2 At, float Half, float Crown) ShopGate(LevelMap map, CaveSite cave)
    {
        var spur = map.Corridors.FirstOrDefault(c => c.Poi == cave.Poi);
        float half = (spur?.HalfWidth ?? 2f) + 0.3f;
        return (cave.Mouth + cave.Facing * GateOut, half, LevelMap.SwimBand + GateSpring + half + GateThick * 0.5f);
    }

    /// <summary>
    /// A shop shows its way in (DESIGN-TOPDOWN §4.2): its roof runs on over its passage as solid rock out to a face, and
    /// in that face its doorway, a round arch of pale dressed stone on two posts from the passage floor; over the arch,
    /// on the face, its sign: three golden shells side by side, a warm glow about them.
    /// </summary>
    void AddShopGates(LevelMap map)
    {
        _gates.Clear();
        foreach (var cave in map.Caves)
        {
            if (map.Pois[cave.Poi].Kind != PoiKind.Shop) continue;
            var (at, half, crown) = ShopGate(map, cave);
            var f = cave.Facing;
            var side2 = new System.Numerics.Vector2(-f.Y, f.X);
            var footA = at - side2 * half;
            var footB = at + side2 * half;
            float floor = Mathf.Min(SmoothHeight(map, footA.X, footA.Y), SmoothHeight(map, footB.X, footB.Y)) - 0.4f;
            float spring = LevelMap.SwimBand + GateSpring;
            var centre = new Vector3(at.X, 0f, at.Y);
            var side = new Vector3(side2.X, 0f, side2.Y);
            var fwd = new Vector3(f.X, 0f, f.Y);
            var material = Rock(0.06f, new Color(1.08f, 0.98f, 0.82f));
            AddChild(new MeshInstance3D { Mesh = GateMesh(centre, side, fwd, half, floor, spring), MaterialOverride = material });

            // Its sign: three golden shells side by side on the face over the arch, the middle one a little higher and
            // larger, their coils turned out of the face and up toward the camera so they read from above.
            _goldShell ??= GoldShell();
            var inlay = new Node3D();
            AddChild(inlay);
            var toEye = new Vector3(0f, Mathf.Sin(Mathf.DegToRad(CameraRig.Tilt)), Mathf.Cos(Mathf.DegToRad(CameraRig.Tilt))).Normalized();
            var faceOut = (toEye + fwd * 0.45f).Normalized();
            for (int k = -1; k <= 1; k++)
            {
                bool middle = k == 0;
                var p = centre + Vector3.Up * (crown + (middle ? 1f : 0.8f)) + fwd * (GateDepth * 0.5f + 0.45f) + side * (k * SignSpacing);
                var shell = new MeshInstance3D { Mesh = InkDeep.Game.Fx.NautilusShell.Mesh, MaterialOverride = _goldShell, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                var x = side.Rotated(faceOut, k * 0.5f);
                var look = new Basis(x, faceOut, x.Cross(faceOut).Normalized());
                shell.Transform = new Transform3D(look.Scaled(Vector3.One * (middle ? 1.15f : 0.95f)), p);
                // (A gentler shimmer than a loose shell's, so the gold is not washed white.)
                shell.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("shimmer"), 0.2f);
                shell.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("shimmer_seed"), 0.3f * (k + 1));
                inlay.AddChild(shell);
            }
            inlay.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.78f, 0.4f), LightEnergy = 0.9f, OmniRange = 4.5f, ShadowEnabled = false, Position = centre + Vector3.Up * (crown + 0.8f) + fwd * 1.2f });

            var gate = new Canopy
            {
                Kind = CanopyKind.Arch,
                Center = at,
                Axis = side2,
                HalfLength = half + GateThick,
                HalfWidth = GateDepth * 0.5f + 0.2f,
                Bottom = spring,
                Top = spring + half + GateThick,
            };
            _canopies.Add((gate, material, 1f));
            _gates.Add((gate, inlay));
        }
    }

    // ───────────────────────── cave openings ─────────────────────────

    /// <summary>A cave opening's rock: the roof over its passage, the face its arch is cut in, and the plug that closes it.</summary>
    public sealed record DoorRock(LevelShape.Surface? Roof, LevelShape.Surface? Face, LevelShape.Surface? Plug);

    /// <summary>The opening's arch: its half-span (its jambs stand on the passage's sides) and the height its round top springs from.</summary>
    public const float DoorArchHalf = Doorway.HalfWidth + 0.15f, DoorSpring = Doorway.ArchTop - DoorArchHalf;
    /// <summary>The roof's reach beside the passage, and past its back.</summary>
    const float DoorSide = Doorway.HalfWidth + 1.6f, DoorPast = 1f;

    /// <summary>The arch's underside over the swim level at this far off its middle (only within its half-span).</summary>
    public static float DoorArch(float off) => DoorSpring + Mathf.Sqrt(Mathf.Max(DoorArchHalf * DoorArchHalf - off * off, 0f));

    /// <summary>
    /// A cave opening's rock (docs/DIVE.md §6), worked out in the opening's own frame (in along Into, off
    /// across it): its roof, the rock that stood over the passage (LevelMap.Roof) from its face back; its face, the
    /// rock standing at its threshold from the ground (or the arch) up to the roof's edge, with the round-topped
    /// arch cut in it; and its plug, rock filling the arch, for a mouth shut once its cave is sealed.
    /// </summary>
    internal static DoorRock DoorSurfaces(LevelMap map, Doorway door)
    {
        var into = door.Into;
        var across = door.Across;
        System.Numerics.Vector2 At(float u, float v) => door.At + into * u + across * v;
        float Ground(float u, float v)
        {
            var p = At(u, v);
            return SmoothHeight(map, p.X, p.Y);
        }
        float Top(float u, float v)
        {
            var p = At(u, v);
            return TopAt(map, p.X, p.Y);
        }
        var outward = new Vector3(-into.X, 0f, -into.Y);
        const float step = 0.25f;

        // The roof: a sheet over the passage, kept where there is water under it.
        int nu = (int)((Doorway.Depth + DoorPast) / step) + 1, nv = (int)(2f * DoorSide / step) + 1;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        var indices = new List<int>();
        const float e = 0.35f;
        for (int j = 0; j < nv; j++)
        for (int i = 0; i < nu; i++)
        {
            float u = i * step, v = -DoorSide + j * step;
            var p = At(u, v);
            float h = Top(u, v) + 0.03f;
            verts.Add(new Vector3(p.X, h, p.Y));
            float hx = TopAt(map, p.X - e, p.Y) - TopAt(map, p.X + e, p.Y), hz = TopAt(map, p.X, p.Y - e) - TopAt(map, p.X, p.Y + e);
            normals.Add(new Vector3(hx, 2f * e, hz).Normalized());
            colors.Add(Band(h, p.X, p.Y, map.Size));
        }
        bool Over(int k) => verts[k].Y > SmoothHeight(map, verts[k].X, verts[k].Z) + 0.08f;
        for (int j = 0; j + 1 < nv; j++)
        for (int i = 0; i + 1 < nu; i++)
        {
            int a = j * nu + i, b = a + 1, c = a + nu, d = c + 1;
            if (!Over(a) && !Over(b) && !Over(c) && !Over(d)) continue;
            Tri(verts, indices, a, b, d, Vector3.Up);
            Tri(verts, indices, a, d, c, Vector3.Up);
        }
        var roof = indices.Count > 0 ? new LevelShape.Surface(verts.ToArray(), normals.ToArray(), colors.ToArray(), indices.ToArray()) : null;

        // The face: columns across the threshold, from the arch (or the ground beside it) up to the roof's edge.
        LevelShape.Surface? Sheet(float u, float half, Func<float, float> bottom, Func<float, float> top)
        {
            var fv = new List<Vector3>();
            var fn = new List<Vector3>();
            var fc = new List<Color>();
            var fi = new List<int>();
            int columns = (int)(2f * half / 0.125f);
            for (int k = 0; k <= columns; k++)
            {
                float v = -half + k * (2f * half / columns);
                var p = At(u, v);
                float lo = bottom(v), hi = Mathf.Max(top(v), lo);
                fv.Add(new Vector3(p.X, lo, p.Y));
                fv.Add(new Vector3(p.X, hi, p.Y));
                fn.Add(outward);
                fn.Add(outward);
                fc.Add(Band(lo, p.X, p.Y, map.Size));
                fc.Add(Band(hi, p.X, p.Y, map.Size));
                if (k == 0) continue;
                int a0 = (k - 1) * 2, a1 = a0 + 1, b0 = k * 2, b1 = b0 + 1;
                if (fv[a1].Y - fv[a0].Y < 0.02f && fv[b1].Y - fv[b0].Y < 0.02f) continue;
                Tri(fv, fi, a0, a1, b1, outward);
                Tri(fv, fi, a0, b1, b0, outward);
            }
            return fi.Count > 0 ? new LevelShape.Surface(fv.ToArray(), fn.ToArray(), fc.ToArray(), fi.ToArray()) : null;
        }
        var face = Sheet(0f, DoorSide, v => Mathf.Abs(v) < DoorArchHalf ? DoorArch(v) : Ground(0f, v) - 0.4f, v => Top(0.01f, v));
        var plug = Sheet(0.3f, DoorArchHalf + 0.05f, v => Ground(0.3f, v) - 0.4f, v => (Mathf.Abs(v) < DoorArchHalf ? DoorArch(v) : DoorSpring) + 0.1f);
        return new DoorRock(roof, face, plug);
    }

    /// <summary>The rock's top at a point: a roof over it where there is one, else the ground.</summary>
    static float TopAt(LevelMap map, float x, float y) => Mathf.Max(SmoothTunnelRoof(map, x, y), SmoothHeight(map, x, y));

    /// <summary>A triangle wound to face <paramref name="toward"/> (Godot's front face: clockwise seen from that side).</summary>
    static void Tri(List<Vector3> verts, List<int> indices, int a, int b, int c, Vector3 toward)
    {
        var n = (verts[b] - verts[a]).Cross(verts[c] - verts[a]);
        if (n.Dot(toward) < 0f) indices.AddRange(new[] { a, b, c });
        else indices.AddRange(new[] { a, c, b });
    }

    /// <summary>Each region mouth's plug, by its index: shown while that mouth is shut.</summary>
    readonly List<MeshInstance3D> _doorPlugs = new();

    /// <summary>
    /// The cave openings' rock: each one's roof and face in the reef's own ground, a rough rim of rock round its arch,
    /// and (a region's mouths) its plug, hidden till it shuts.
    /// </summary>
    void AddDoors(LevelMap map, LevelShape shape)
    {
        _doorPlugs.Clear();
        var doors = map.Mouths.ToList();
        if (map.Way is { } way) doors.Add(way);
        // The ground darkens into each passage (topdown_ground's door_dark).
        var dark = new Vector4[8];
        for (int k = 0; k < doors.Count && k < dark.Length; k++) dark[k] = new Vector4(doors[k].At.X, doors[k].At.Y, doors[k].Into.X, doors[k].Into.Y);
        void SetDarkness(ShaderMaterial material)
        {
            material.SetShaderParameter("doors", dark);
            material.SetShaderParameter("door_count", Math.Min(doors.Count, dark.Length));
            material.SetShaderParameter("door_size", new Vector3(Doorway.Depth, Doorway.HalfWidth, Doorway.ArchTop));
        }
        SetDarkness(_ground);
        if (_paperGround is not null) SetDarkness(_paperGround.Material);
        for (int k = 0; k < doors.Count && k < shape.Doors.Count; k++)
        {
            var door = doors[k];
            var rock = shape.Doors[k];
            // In the reef's own ground, so the rock over it is one with the wall it is cut in.
            var skin = _ground;
            if (rock.Roof is { } roof) AddGroundPatch(roof, skin);
            if (rock.Face is { } face) AddChild(MakeSurface(face, skin));
            var at = door.At + door.Into * 0.1f;
            var side = new Vector3(door.Across.X, 0f, door.Across.Y);
            var fwd = new Vector3(door.Into.X, 0f, door.Into.Y);
            float floor = SmoothHeight(map, at.X, at.Y) - 0.4f;
            AddChild(new MeshInstance3D { Mesh = GateMesh(new Vector3(at.X, 0f, at.Y), side, fwd, DoorArchHalf + 0.1f, floor, DoorSpring), MaterialOverride = Rock(0.25f) });
            if (k >= map.Mouths.Count || rock.Plug is not { } plug) continue;
            var shut = MakeSurface(plug, skin, visible: false);
            AddChild(shut);
            while (_doorPlugs.Count < k) _doorPlugs.Add(null!);
            _doorPlugs.Add(shut);
        }
    }

    /// <summary>A region's shut mouths stand closed with rock (their plugs shown); the open ones stand open.</summary>
    public void ShutDoors(IReadOnlySet<int> shut)
    {
        for (int i = 0; i < _doorPlugs.Count; i++)
            if (_doorPlugs[i] is { } plug) plug.Visible = shut.Contains(i);
    }

    /// <summary>The nautilus coated in gold (its silver and its tarnish warmed): the shells set in a shop's gateway.</summary>
    static ShaderMaterial GoldShell()
    {
        var m = (ShaderMaterial)InkDeep.Game.Fx.NautilusShell.Material.Duplicate();
        m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("silver"), new Color(1f, 0.6f, 0.08f));
        m.SetShaderParameter(InkDeep.Game.Fx.SN.Of("tarnish"), new Color(0.38f, 0.2f, 0.04f));
        return m;
    }

    /// <summary>
    /// The gateway's stone: a band of rounded-square section along two posts up from the floor and a half-circle over the
    /// passage (its centre <paramref name="spring"/> high, radius <paramref name="half"/>), across <paramref name="side"/>.
    /// </summary>
    static ArrayMesh GateMesh(Vector3 centre, Vector3 side, Vector3 fwd, float half, float floor, float spring)
    {
        const int arcSteps = 24, postSteps = 4, around = 16;
        var path = new List<(Vector3 P, Vector3 Out)>();
        for (int i = 0; i <= postSteps; i++)
            path.Add((centre - side * half + Vector3.Up * Mathf.Lerp(floor, spring, i / (float)postSteps), -side));
        for (int i = 1; i < arcSteps; i++)
        {
            float a = Mathf.Pi * (1f - i / (float)arcSteps);
            var radial = side * Mathf.Cos(a) + Vector3.Up * Mathf.Sin(a);
            path.Add((centre + Vector3.Up * spring + radial * half, radial));
        }
        for (int i = postSteps; i >= 0; i--)
            path.Add((centre + side * half + Vector3.Up * Mathf.Lerp(floor, spring, i / (float)postSteps), side));
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        foreach (var (p, outward) in path)
            for (int j = 0; j < around; j++)
            {
                float ang = j * Mathf.Tau / around;
                float cx = Mathf.Cos(ang), cy = Mathf.Sin(ang);
                // A rounded square: dressed stone, its edges eased.
                float sx = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 0.35f), sy = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), 0.35f);
                verts.Add(p + outward * (sx * GateThick * 0.5f) + fwd * (sy * GateDepth * 0.5f));
                normals.Add((outward * cx * GateDepth + fwd * cy * GateThick).Normalized());
            }
        for (int i = 0; i + 1 < path.Count; i++)
        {
            // Wound to face out whichever way the path runs (the section turns from out to fwd: against the path, or with it).
            var along = path[i + 1].P - path[i].P;
            bool flip = path[i].Out.Cross(fwd).Dot(along) < 0f;
            for (int j = 0; j < around; j++)
            {
                int j1 = (j + 1) % around;
                int p0 = i * around + j, p1 = i * around + j1, p2 = (i + 1) * around + j, p3 = (i + 1) * around + j1;
                if (flip) indices.AddRange(new[] { p0, p1, p2, p1, p3, p2 });
                else indices.AddRange(new[] { p0, p2, p1, p1, p2, p3 });
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>
    /// An arch: a slab of the reef's own rock bridging the corridor from wall top to wall top, its top running on level
    /// with the rock it springs from (a gentle crown over the span) so the walls' tops carry straight across it in the
    /// same skin, its ends sunk into the walls, thicker at the feet; flat on top with rounded shoulders, rounded beneath.
    /// Its height span (the underside's lowest to its top) is kept for the occlusion rule.
    /// </summary>
    ArrayMesh ArchMesh(Canopy c, Func<float, float, float>? ground = null)
    {
        const int along = 48, around = 20;
        var a = c.EndA;
        var b = c.EndB;
        ground ??= (x, y) => SmoothHeight(_map, x, y);
        float topA = ground(a.X, a.Y), topB = ground(b.X, b.Y);
        var side = new Vector3(-c.Axis.Y, 0f, c.Axis.X);
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        float lo = float.MaxValue, hi = float.MinValue;
        // Its line runs on past each footing, diving into the wall.
        const float sink = 0.15f;
        float Top(float t)
        {
            float u = Mathf.Clamp(t, 0f, 1f);
            float y = Mathf.Lerp(topA, topB, Mathf.SmoothStep(0f, 1f, u)) + 0.3f * Mathf.Sin(u * Mathf.Pi);
            // Over the corridor never so low that its underside crowds her plane; at its feet, on the rock it springs from.
            float span = Mathf.SmoothStep(0f, 0.2f, Mathf.Min(u, 1f - u));
            y = Mathf.Max(y, Mathf.Lerp(y, LevelMap.SwimBand + ArchClear + ArchThick, span));
            return y - 20f * Mathf.Max(Mathf.Max(-t, t - 1f), 0f);
        }
        Vector3 Line(float t)
        {
            var p = System.Numerics.Vector2.Lerp(a, b, t);
            return new Vector3(p.X, Top(t), p.Y);
        }
        for (int i = 0; i <= along; i++)
        {
            float t = Mathf.Lerp(-sink, 1f + sink, i / (float)along);
            var p = Line(t);
            var tangent = (Line(t + 0.01f) - Line(t - 0.01f)).Normalized();
            // Its side taken so that tangent × side is up: the rings then wind facing out whichever way it runs.
            var across = tangent.Cross(side).Y < 0f ? -side : side;
            var up = tangent.Cross(across).Normalized();
            float feet = 1f - Mathf.SmoothStep(0f, 0.3f, Mathf.Min(Mathf.Abs(t), Mathf.Abs(1f - t)));
            // A little ragged along it, as rock is.
            float wobble = 1f + 0.1f * Mathf.Sin(t * 9f + c.Center.X) + 0.05f * Mathf.Sin(t * 23f + c.Center.Y);
            float w = c.HalfWidth * (1f + 0.5f * feet) * wobble, thick = ArchThick * (1f + 0.9f * feet);
            // The section hangs from the top: its middle half its thickness down.
            var mid = p - up * (thick * 0.5f);
            float half = thick * 0.5f;
            for (int j = 0; j < around; j++)
            {
                float ang = j * Mathf.Tau / around;
                float cx = Mathf.Cos(ang), cy = Mathf.Sin(ang);
                // Flat on top with rounded shoulders (a squarer superellipse above), rounder beneath.
                float e = cy > 0f ? 0.3f : 0.75f;
                float sx = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), e), sy = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), e);
                var v = mid + across * (sx * w) + up * (sy * half);
                verts.Add(v);
                normals.Add((across * cx * half + up * cy * w).Normalized());
                if (t >= 0f && t <= 1f)
                {
                    lo = Mathf.Min(lo, v.Y);
                    hi = Mathf.Max(hi, v.Y);
                }
            }
        }
        for (int i = 0; i < along; i++)
        for (int j = 0; j < around; j++)
        {
            int j1 = (j + 1) % around;
            int p0 = i * around + j, p1 = i * around + j1, p2 = (i + 1) * around + j, p3 = (i + 1) * around + j1;
            indices.AddRange(new[] { p0, p2, p1, p1, p2, p3 });
        }
        // Its ends capped (buried in the wall as a rule, but closed where the wall falls away).
        foreach (int i in new[] { 0, along })
        {
            var centre = Vector3.Zero;
            for (int j = 0; j < around; j++) centre += verts[i * around + j];
            centre /= around;
            int ci = verts.Count;
            verts.Add(centre);
            normals.Add((Line(i == 0 ? -sink : 1f + sink) - Line(i == 0 ? 0f : 1f)).Normalized());
            for (int j = 0; j < around; j++)
            {
                int j1 = (j + 1) % around;
                if (i == 0) indices.AddRange(new[] { ci, j, j1 });
                else indices.AddRange(new[] { ci, i * around + j1, i * around + j });
            }
        }
        _spans[c] = (lo, hi);
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>An arch's slab: its thickness over the span (more at its feet), and the least room under it above her plane.</summary>
    const float ArchThick = 1.5f, ArchClear = 1.6f;
    /// <summary>The heights a canopy's rock really spans, where its mesh is not the map's Bottom–Top (an arch).</summary>
    readonly Dictionary<Canopy, (float Lo, float Hi)> _spans = new();

    /// <summary>
    /// The occlusion rule (DESIGN-TOPDOWN §3): she is always seen. Any canopy (arch, cave roof, tunnel roof, overhang)
    /// that stands over Clementine, or between her and the camera, dissolves, and returns once it no longer does: her
    /// line of sight to the camera is followed up through each canopy's height, and a canopy within OcclusionMargin of
    /// it (her bell and the strands under it) fades. One she only swims beside stays whole. A cave's roof, and a
    /// tunnel's, fade whole.
    /// </summary>
    public void UpdateCanopy(System.Numerics.Vector2 player, float dt, Vector3 camera)
    {
        var her = new Vector3(player.X, LevelMap.SwimBand, player.Y);
        var sight = (camera - her).Normalized();
        var hiddenCaves = new HashSet<int>();
        var hiddenTunnels = new HashSet<int>();
        var hide = new bool[_canopies.Count];
        for (int i = 0; i < _canopies.Count; i++)
        {
            var c = _canopies[i].Canopy;
            // A sealed secret's roof stays: she cannot be in there, and it must not show there is a chamber under it.
            if (c.Kind == CanopyKind.CaveRoof && _sealedCaves.Contains(CaveOf(c))) continue;
            var (lo, hi) = _spans.TryGetValue(c, out var span) ? span : (c.Bottom, c.Top);
            if (!Blocks(c, lo, hi, her, sight) && !ShopRoof(c)) continue;
            hide[i] = true;
            if (c.Kind == CanopyKind.CaveRoof && CaveOf(c) is int cave and >= 0) hiddenCaves.Add(cave);
            if (c.Kind == CanopyKind.TunnelRoof) hiddenTunnels.Add(c.Corridor);
        }
        for (int i = 0; i < _canopies.Count; i++)
        {
            var (c, material, alpha) = _canopies[i];
            bool gone = hide[i] || (c.Kind == CanopyKind.CaveRoof && hiddenCaves.Contains(CaveOf(c)))
                || (c.Kind == CanopyKind.TunnelRoof && hiddenTunnels.Contains(c.Corridor));
            // Quick to clear the way, gentle to come back; cleared, gone whole (no dithered ghost of it left over her).
            alpha = Mathf.MoveToward(alpha, gone ? Cleared : 1f, dt * (gone ? 7f : 3f));
            // Verification: --dbg-nocanopy keeps every canopy gone.
            if (_noCanopy || CameraRig.Tilt >= 89.5f && !(c.Kind == CanopyKind.CaveRoof && _sealedCaves.Contains(CaveOf(c))))
                alpha = 0f;
            // A dithered dissolve: the rock stays opaque, so the depth focus still blurs it like other high rock.
            material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), alpha);
            // A shop's gateway: its golden shells and glow go with it.
            foreach (var (gate, inlay) in _gates)
                if (gate == c) inlay.Visible = alpha > 0.5f;
            _canopies[i] = (c, material, alpha);
        }
    }

    /// <summary>How near (metres) her line of sight may pass a canopy's footprint before it fades, and how much of it stays then (none).</summary>
    const float OcclusionMargin = 1f, Cleared = 0f;
    static readonly bool _noCanopy = OS.GetCmdlineUserArgs().Contains("--dbg-nocanopy");

    /// <summary>Whether a canopy stands in (or within OcclusionMargin of) her line of sight to the camera, over its height (bottom–top).</summary>
    static bool Blocks(Canopy c, float bottom, float top, Vector3 her, Vector3 sight)
    {
        float lo = Mathf.Max(bottom - 0.5f, her.Y), hi = top + 0.5f;
        if (sight.Y <= 1e-3f) return Near(c, new System.Numerics.Vector2(her.X, her.Z));
        for (float h = lo; h <= hi + 1e-3f; h += 0.75f)
        {
            var at = her + sight * ((h - her.Y) / sight.Y);
            if (Near(c, new System.Numerics.Vector2(at.X, at.Z))) return true;
        }
        // And straight over her, too.
        return Near(c, new System.Numerics.Vector2(her.X, her.Z));
    }

    static bool Near(Canopy c, System.Numerics.Vector2 p)
    {
        var d = p - c.Center;
        if (c.Radius > 0f) return d.LengthSquared() <= (c.Radius + OcclusionMargin) * (c.Radius + OcclusionMargin);
        float along = System.Numerics.Vector2.Dot(d, c.Axis);
        float across = System.Numerics.Vector2.Dot(d, new System.Numerics.Vector2(-c.Axis.Y, c.Axis.X));
        return MathF.Abs(along) <= c.HalfLength + OcclusionMargin && MathF.Abs(across) <= c.HalfWidth + OcclusionMargin;
    }

    int CaveOf(Canopy roof)
    {
        for (int i = 0; i < _map.Caves.Count; i++)
            if (_map.Caves[i].Chambers.Any(ch => ch.Center == roof.Center)) return i;
        return -1;
    }

    // ───────────────────────── the Crack ─────────────────────────

    /// <summary>
    /// The Crack in the rift's arena: a flat rift flush with the floor, holding the next depth's water (crack_rift.gdshader),
    /// that water's light spilling over the arena floor, and bubbles rising out of it in a slow updraft — a doorway, not a
    /// wound.
    /// </summary>
    void ShowCrack(LevelMap map)
    {
        // A blue hole is plain water; only a boss level's exit is the Crack.
        if (!map.HasBoss || map.FinalArena) return;
        var rift = map.Exit.Position;
        var floor = new Vector3(rift.X, -6f, rift.Y);
        AddChild(_crackLight = new OmniLight3D
        {
            Position = floor + Vector3.Up * 2.5f,
            LightColor = ReefLook.For(map.Depth + 1).WaterDeep,
            LightEnergy = CrackLight,
            OmniRange = 13f,
            OmniAttenuation = 1.6f,
            // Shadowed, so the fissure's lips and whatever stands at the Crack throw shadows up the arena.
            ShadowEnabled = InkDeep.Game.Settings.ViewOptions.Shadows,
            OmniShadowMode = OmniLight3D.ShadowMode.DualParaboloid,
            ShadowBias = 0.08f,
            ShadowBlur = 2f,
        });
        var bubble = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/plane_bubble.gdshader") };
        AddChild(_crackBubbles = new CpuParticles3D
        {
            Position = floor,
            Amount = 36,
            Lifetime = 5f,
            Preprocess = 5f,
            Mesh = new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 8, Rings = 4, Material = bubble },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(5f, 0.3f, 5f),
            Direction = Vector3.Up,
            Spread = 12f,
            Gravity = new Vector3(0f, 0.6f, 0f),
            InitialVelocityMin = 0.6f,
            InitialVelocityMax = 1.4f,
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.6f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        ApplyCrack();
    }

    OmniLight3D? _crackLight;
    CpuParticles3D? _crackBubbles;
    MeshInstance3D? _cover, _rift;
    /// <summary>The sand over each of the reef's holes (by index; null for a boss's Crack, which has its own), and its material.</summary>
    readonly List<(MeshInstance3D Sheet, ShaderMaterial Material)?> _holeCovers = new();

    /// <summary>
    /// The reef's holes shut under their leaks (docs/ADVENTURE.md §1): each lies under sand like the floor round it, as
    /// the Crack does, till its leak is sealed and the sand drains away into it (SetHoleOpen). A boss's Crack has its own.
    /// </summary>
    void ShowHoleCovers(LevelMap map)
    {
        _holeCovers.Clear();
        if (map.DiveAnywhere) return;
        foreach (var hole in map.Holes)
        {
            var sh = hole.Shaft;
            if (map.HasBoss && (sh.Center - map.Shaft.Center).Length() < 0.5f)
            {
                _holeCovers.Add(null);
                continue;
            }
            var sheet = CoverSheet(map, sh, out float mean);
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/crack_cover.gdshader") };
            material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("cover_center"), new Vector2(sh.Center.X, sh.Center.Y));
            material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("drop"), mean - LevelMap.ShaftBottom + 1f);
            Track(material);
            var cover = new MeshInstance3D { Mesh = sheet, MaterialOverride = material };
            AddChild(cover);
            AddCoverCanvas(cover, sheet, material);
            _holeCovers.Add((cover, material));
        }
    }

    /// <summary>A hole of the reef opening (0 shut under its sand → 1 open): its sand sags, turns and drains down into it.</summary>
    public void SetHoleOpen(int hole, float t)
    {
        if (hole < 0 || hole >= _holeCovers.Count || _holeCovers[hole] is not { } cover) return;
        cover.Material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("sink"), Mathf.Clamp(t, 0f, 1f));
        cover.Sheet.Visible = t < 1f;
    }
    ShaderMaterial? _coverMat, _riftMat;
    /// <summary>The light the open Crack's water spills.</summary>
    const float CrackLight = 1.4f;
    const float RiftLift = 0.25f;
    CpuParticles3D? _sandFall;
    /// <summary>How far the Crack has opened (0 sealed under sand → 1 open), and the dive's fade of it (1 → 0).</summary>
    float _crackOpen, _crackFade = 1f;

    /// <summary>The Crack's water, light and bubbles: they come up as the last of the sand drains away.</summary>
    float CrackGlow => Mathf.SmoothStep(0.45f, 1f, _crackOpen) * _crackFade;

    /// <summary>
    /// The dive through the Crack: its water, its light and its rising bubbles fade together (1 full, 0 gone), so
    /// nothing of it is switched off when this level is let go.
    /// </summary>
    public void FadeCrack(float k)
    {
        _crackFade = k;
        ApplyCrack();
    }

    /// <summary>
    /// The Crack opening (0 sealed → 1 open): the sand over it sags, turns and drains down into it, grains pouring
    /// off its rim, and then the Crack's water, light and bubbles come up from below.
    /// </summary>
    public void SetCrackOpen(float t)
    {
        _crackOpen = Mathf.Clamp(t, 0f, 1f);
        ApplyCrack();
    }

    void ApplyCrack()
    {
        if (_map is null || !_map.HasBoss) return;
        float k = CrackGlow;
        _riftMat?.SetShaderParameter(InkDeep.Game.Fx.SN.Of("open"), k);
        if (_rift is not null) _rift.Visible = k > 0f;
        if (_crackLight is not null) _crackLight.LightEnergy = CrackLight * k;
        if (_crackBubbles is not null)
        {
            _crackBubbles.SetInstanceShaderParameter(InkDeep.Game.Fx.SN.Of("fade"), k);
            _crackBubbles.Emitting = k > 0.01f;
        }
        _coverMat?.SetShaderParameter(InkDeep.Game.Fx.SN.Of("sink"), _crackOpen);
        if (_cover is not null) _cover.Visible = _crackOpen < 1f;
        if (_sandFall is not null) _sandFall.Emitting = _crackOpen > 0f && _crackOpen < 0.85f;
    }

    /// <summary>
    /// The sand sealing a boss level's Crack: a cap over the shaft (a little past its rim), each rim point at the
    /// ground's own height there and the middle at their average, so it meets the arena floor without a seam. The open
    /// rift is the same sheet: it lies flush with the floor over the shaft, hiding the drop.
    /// </summary>
    /// <summary>
    /// A cap of sand over a shaft (a little past its rim), each rim point at the ground's own height there and the middle
    /// at their average, so it meets the floor without a seam (crack_cover.gdshader drains it away); and that average.
    /// </summary>
    static ArrayMesh CoverSheet(LevelMap map, Shaft sh, out float mean)
    {
        var across = new System.Numerics.Vector2(-sh.Axis.Y, sh.Axis.X);
        const float grow = 0.8f;
        const int rings = 14, segments = 64;
        System.Numerics.Vector2 At(float r, float a, float extra) =>
            sh.Center + sh.Axis * (Mathf.Cos(a) * (sh.HalfLength + grow + extra) * r) + across * (Mathf.Sin(a) * (sh.HalfWidth + grow + extra) * r);
        var rim = new float[segments];
        mean = 0f;
        for (int j = 0; j < segments; j++)
        {
            rim[j] = map.HeightAt(At(1f, j * Mathf.Tau / segments, 0.6f));
            mean += rim[j] / segments;
        }
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetNormal(Vector3.Up);
        st.SetUV(new Vector2(0f, 0f));
        st.AddVertex(new Vector3(sh.Center.X, mean + 0.03f, sh.Center.Y));
        for (int i = 1; i <= rings; i++)
        for (int j = 0; j < segments; j++)
        {
            float r = i / (float)rings, a = j * Mathf.Tau / segments;
            var p = At(r, a, 0f);
            st.SetNormal(Vector3.Up);
            st.SetUV(new Vector2(r, 0f));
            st.AddVertex(new Vector3(p.X, Mathf.Lerp(mean, rim[j], r * r) + 0.03f, p.Y));
        }
        int Index(int ring, int seg) => ring == 0 ? 0 : 1 + (ring - 1) * segments + (seg % segments);
        for (int j = 0; j < segments; j++)
        {
            // Clockwise seen from above (Godot's front face).
            st.AddIndex(0);
            st.AddIndex(Index(1, j));
            st.AddIndex(Index(1, j + 1));
        }
        for (int i = 1; i < rings; i++)
        for (int j = 0; j < segments; j++)
        {
            int a0 = Index(i, j), a1 = Index(i, j + 1), b0 = Index(i + 1, j), b1 = Index(i + 1, j + 1);
            st.AddIndex(a0);
            st.AddIndex(b0);
            st.AddIndex(a1);
            st.AddIndex(a1);
            st.AddIndex(b0);
            st.AddIndex(b1);
        }
        return st.Commit();
    }

    void ShowCover(LevelMap map)
    {
        var sh = map.Shaft;
        var sheet = CoverSheet(map, sh, out float mean);
        _coverMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/crack_cover.gdshader") };
        _coverMat.SetShaderParameter(InkDeep.Game.Fx.SN.Of("cover_center"), new Vector2(sh.Center.X, sh.Center.Y));
        _coverMat.SetShaderParameter(InkDeep.Game.Fx.SN.Of("drop"), mean - LevelMap.ShaftBottom + 1f);
        Track(_coverMat);
        AddChild(_cover = new MeshInstance3D { Mesh = sheet, MaterialOverride = _coverMat });
        AddCoverCanvas(_cover, sheet, _coverMat);
        _riftMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/crack_rift.gdshader") };
        _riftMat.SetShaderParameter(InkDeep.Game.Fx.SN.Of("water"), ReefLook.For(map.Depth + 1).WaterDeep);
        Track(_riftMat);
        // A little over the floor, so its soft edge melts over the ground rather than being cut by it.
        AddChild(_rift = new MeshInstance3D { Mesh = sheet, MaterialOverride = _riftMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Position = Vector3.Up * RiftLift });

        // Grains pouring off the cover's rim into the dark as it drains.
        var grain = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.78f, 0.7f, 0.52f),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        };
        AddChild(_sandFall = new CpuParticles3D
        {
            Position = new Vector3(sh.Center.X, mean + 0.2f, sh.Center.Y),
            Emitting = false,
            Amount = 220,
            Lifetime = 1.6f,
            Mesh = new QuadMesh { Size = new Vector2(0.07f, 0.07f), Material = grain },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = Mathf.Max(sh.HalfLength, sh.HalfWidth) * 0.8f,
            Direction = Vector3.Down,
            Spread = 25f,
            Gravity = new Vector3(0f, -7f, 0f),
            InitialVelocityMin = 0.2f,
            InitialVelocityMax = 1.2f,
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.6f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    void AddCoverCanvas(MeshInstance3D cover, ArrayMesh mesh, ShaderMaterial material)
    {
        if (_paperGround is null) return;
        using var arrays = mesh.SurfaceGetArrays(0);
        var surface = new LevelShape.Surface(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(),
            arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(), Array.Empty<Color>(), arrays[(int)Mesh.ArrayType.Index].AsInt32Array());
        var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        AddSheet(new PaperLevelSheet(new[] { surface }, new[] { cover }, PaperLevelSheet.SurfaceKind.Cover, material, uv), cover);
    }

    // ───────────────────────── places ─────────────────────────

    /// <summary>The place's name, as the HUD shows it when Clementine enters.</summary>
    public static string PlaceName(PoiKind kind) => kind switch
    {
        PoiKind.ShellCache => "Shell cache",
        PoiKind.TreasureCave => "Clam",
        PoiKind.CurseDen => "Curse den",
        PoiKind.CrabDeal => "Crab's Deal",
        PoiKind.Nest => "Elite's nest",
        PoiKind.Shrine => "Light shrine",
        PoiKind.Exit or PoiKind.Hole => "Blue hole",
        _ => kind.ToString(),
    };

    /// <summary>A place's name on this level: a boss level's exit is the Crack; the open reef's exits and starts have their own.</summary>
    public static string PlaceName(LevelMap map, PoiKind kind) => kind switch
    {
        PoiKind.Exit when map.FinalArena => InkDeep.Core.Bosses.HollowMoonBoss.Name,
        PoiKind.Exit when map.HasBoss => "The Crack",
        _ => PlaceName(kind),
    };

    // ───────────────────────── decoration ─────────────────────────

    void ShowDecor(LevelShape shape)
    {
        AddChild(Instances(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 18, Rings = 9 }, Rock(0.22f), shape.Rocks));
        if (shape.Glows.Count > 0)
            AddChild(Instances(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 8, Rings = 4 },
                new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 1f, 0.9f), EmissionEnabled = true, Emission = new Color(0.4f, 1f, 0.9f), EmissionEnergyMultiplier = 2f }, shape.Glows, shadow: false));
    }

    /// <summary>The decoration's Poisson spacings for coral heads and the smaller growth.</summary>
    internal const float BigSpacing = 3.5f, MidSpacing = 1.6f;
    /// <summary>The coral gardens' small growth's spacing (packed close, as a garden is; their big heads MidSpacing apart).</summary>
    internal const float GardenSpacing = 1f;

    /// <summary>A point's own random numbers (k: which), from where it is and its ground's seed.</summary>
    internal static float DecorHash(uint seed, float x, float y, int k)
    {
        uint h = unchecked((uint)((int)MathF.Floor(x * 10f) * 73856093) ^ (uint)((int)MathF.Floor(y * 10f) * 19349663) ^ (uint)(k * 83492791) ^ seed);
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995u);
        h ^= h >> 15;
        return (h & 0xFFFFFF) / 16777216f;
    }

    /// <summary>One mesh many times; it casts shadows (the boulders) unless it is light itself (the glows).</summary>
    static MultiMeshInstance3D Instances(Mesh mesh, Material material, List<Transform3D> transforms, bool shadow = true)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = transforms.Count };
        for (int i = 0; i < transforms.Count; i++) mm.SetInstanceTransform(i, transforms[i]);
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
    }
}
