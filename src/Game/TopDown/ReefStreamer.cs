using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The open sea's reef volume streamed round her (docs/STREAMING.md), as the Reef Survey prototype does it
/// (maps/reef_world.gd: plan_stream, time_until_visible, want_chunk, launch_jobs, accept_finished_jobs, attach_chunk):
/// tiles of ReefField.Tile metres in depth bands of ReefField.Band, wanted by how soon each comes into view (her heading
/// looked ahead, the band below preloaded for a dive), built on workers (ReefMesher, at most MaxJobs, one a column) and
/// uploaded at most UploadsPerFrame a frame, a one-tile apron kept round what is wanted. Tiles lie in sea metres (its
/// parent moves with the sim's window); her slice's band has its top at her plane (LevelMap.SwimBand), each band
/// deeper ReefField.Band lower. One streamer serves the run's levels: a dive keeps its tiles (Rebase).
/// </summary>
public partial class ReefStreamer : Node3D
{
    /// <summary>The view round her plane (metres above and below): the shaders' reef_view (set as an open level is entered).</summary>
    public const float ViewAbove = 0.35f, ViewBelow = 18f;
    /// <summary>The prototype's streaming: margin past the view, look-ahead in her heading, the dive's speed (m/s) for priorities.</summary>
    const float StreamMargin = 28f, LookAhead = 116f, DepthSpeed = 13f;
    const int MaxJobs = 3, UploadsPerFrame = 2;
    /// <summary>The camera's tilt (a band's height projects onto the ground by its tangent).</summary>
    static float Slope => Mathf.Tan(Mathf.DegToRad(Mathf.Min(CameraRig.Tilt, 89f)));

    long _seed;
    double _cutoff;
    FiniteReef? _finite;
    int _slice;
    bool _reset;
    Func<long, long, long, IReadOnlyList<ReefField.Nudge>> _nudges = (_, _, _) => Array.Empty<ReefField.Nudge>();
    ShaderMaterial? _material;
    readonly bool _meshComparison = OS.GetCmdlineUserArgs().Contains("--paper-mesh");
    readonly bool _spatialPaper = OS.GetCmdlineUserArgs().Contains("--paper-spatial");
    PaperSeaCanvas? _canvas;
    bool _canvasActive, _nativeTerrain;
    public bool ReducedParallax { get; set; }
    public float SecretCoverY { get; set; } = -1000f;
    readonly Dictionary<MeshInstance3D, Mesh> _canvasTiles = new();
    float _lastDepth;

    public override void _Process(double delta)
    {
        if (_canvas is null || GetViewport().GetCamera3D() is not { } camera) return;
        bool active = IsVisibleInTree() && PaperCameraFrame.Supports(camera)
            && _material!.GetShaderParameter("portal").AsVector4().W < 0.5f;
        _canvas.SecretY = SecretCoverY;
        _canvas.Frame(camera, active, _slice, Depth, !ReducedParallax);
        bool native = _canvas.NativeTerrainActive;
        if (active == _canvasActive && native == _nativeTerrain) return;
        (_canvasActive, _nativeTerrain) = (active, native);
        foreach (var (tile, mesh) in _canvasTiles) SetPaperPasses(tile, mesh);
    }

    void SetPaperPasses(MeshInstance3D tile, Mesh mesh)
    {
        var cut = tile.GetChild<MeshInstance3D>(0);
        tile.Mesh = _nativeTerrain ? null : mesh;
        cut.Visible = !_nativeTerrain;
        tile.SetInstanceShaderParameter("paper_canvas", _canvasActive);
        cut.SetInstanceShaderParameter("paper_canvas", _canvasActive);
    }

    sealed record Built(ReefTile Tile, Vector3[] Vertices, Vector3[] Normals, Color[] Colors, int[] Indices,
        byte[] Density, Image.Format DensityFormat, bool Paper, bool FullSheets, double Ms);
    sealed record Job((int X, int Z, int Band) Key, int Version, Task<Built> Work);

    readonly Dictionary<(int X, int Z, int Band), (ReefTile Tile, MeshInstance3D Node, ShaderMaterial Material)> _tiles = new();
    readonly Dictionary<(int X, int Z, int Band), Job> _jobs = new();
    readonly HashSet<(int X, int Z)> _columns = new();
    readonly Dictionary<(int X, int Z, int Band), float> _desired = new();
    /// <summary>The wanted tiles in view now (at once visible were their band at her plane's depth).</summary>
    readonly HashSet<(int X, int Z, int Band)> _inView = new();
    readonly List<(int X, int Z, int Band)> _queue = new();
    /// <summary>Tiles shown but to be built again (their places' nudges changed with the level: Rebase).</summary>
    readonly HashSet<(int X, int Z, int Band)> _stale = new();
    /// <summary>Each tile's decoration (her band's, and during a dive the band below's: ShowDecor), freed with its tile.</summary>
    readonly Dictionary<(int X, int Z, int Band), Node3D> _decor = new();
    Vector4 _decorPortal;
    static readonly StringName FoliagePortal = "foliage_portal";
    readonly List<(int X, int Z, int Band)> _drop = new();
    int _version;
    /// <summary>What the last plan was made for (the prototype's: replanned only when it changes, or after a rebase).</summary>
    readonly List<Vector4I> _lastBounds = new(), _bounds = new();
    Vector2 _lastHeading;
    float _lastSpeed;
    int _lastDirection;
    bool _dirty = true;

    /// <summary>How far (metres, 0 to ReefField.Band) the cut has swept below her slice's plane: the dive's. The reef rises by as much past her plane.</summary>
    public float Depth
    {
        get => _depth;
        set => Position = new Vector3(0f, _depth = value, 0f);
    }
    float _depth;

    /// <summary>Verification (--dbg-perf): each tile's build time printed (SPAN tile build) as it is uploaded.</summary>
    public bool Perf;

    /// <summary>A tile uploaded (its mesh shown, its density at hand).</summary>
    public event Action<ReefTile>? Uploaded;

    public IEnumerable<ReefTile> Tiles => _tiles.Values.Select(t => t.Tile);
    public bool HasTiles => _tiles.Count != 0;
    public bool ViewReady
    {
        get
        {
            var (highest, lowest) = Visible();
            for (int band = highest; band <= lowest; band++)
                if (!BandReady(_slice + band)) return false;
            return true;
        }
    }

    /// <summary>Every tile's own copy of the level's ground material (LevelView passes them its frame's parameters).</summary>
    public IEnumerable<ShaderMaterial> Materials => _tiles.Values.Select(t => t.Material);

    /// <summary>A tile, if streamed and not waiting to be built again (a stale one lacks its level's nudges).</summary>
    public ReefTile? TileAt(int x, int z, int band) => !_stale.Contains((x, z, band)) && _tiles.TryGetValue((x, z, band), out var t) ? t.Tile : null;

    /// <summary>Whether every wanted tile of a band in view is uploaded (not stale), as of the last plan: a dive may sweep into it.</summary>
    public bool BandReady(int band)
    {
        if (_dirty) return false;
        bool any = false;
        foreach (var key in _inView)
        {
            if (key.Band != band) continue;
            if (!_tiles.ContainsKey(key) || _stale.Contains(key)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>
    /// A tile's decoration (in sea metres, grown for its band as her plane's), kept while the tile is; freed at once if the
    /// tile is gone. Shown on her band and on the band below (grown during a dive, so it is already there as the cut
    /// reaches that band and when she lands on it: PlaceDecor).
    /// </summary>
    public void ShowDecor(ReefTile t, Node3D decor)
    {
        var key = (t.X, t.Z, t.Band);
        if (!_tiles.ContainsKey(key) || _decor.ContainsKey(key))
        {
            decor.QueueFree();
            return;
        }
        PlaceDecor(key, decor);
        AddChild(decor);
        if (_decorPortal.W > 0.5f) SetDecorPortal(decor);
        _decor[key] = decor;
    }

    public void SetDecorPortal(Vector4 portal)
    {
        if (!ArtLook.IsMinimal || _decorPortal == portal) return;
        _decorPortal = portal;
        foreach (var decor in _decor.Values) SetDecorPortal(decor);
    }

    void SetDecorPortal(Node3D decor)
    {
        // The foliage's material is shared, so the active cut belongs to the tile's instances.
        foreach (Node child in decor.GetChildren())
            if (child is MultiMeshInstance3D { MaterialOverride: ShaderMaterial { Shader.ResourcePath: "res://assets/shaders/reef_life_paper.gdshader" } } part)
                part.SetInstanceShaderParameter(FoliagePortal, _decorPortal);
    }

    void PlaceDecor((int X, int Z, int Band) key, Node3D decor)
    {
        decor.Position = new Vector3(0f, -(key.Band - _slice) * ReefField.Band, 0f);
        decor.Visible = key.Band - _slice is 0 or 1 && key.Band - _slice <= Visible().Lowest;
    }

    /// <summary>Whether every tile of this band in view has its decoration shown (none yet in view: false).</summary>
    public bool DecorReady(int band)
    {
        if (!LevelView.DrawStreamedDecor) return true;
        bool any = false;
        foreach (var key in _inView)
        {
            if (key.Band != band) continue;
            if (!_decor.ContainsKey(key)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Whether a tile's decoration is shown.</summary>
    public bool HasDecor(ReefTile t) => _decor.ContainsKey((t.X, t.Z, t.Band));

    void Drop((int X, int Z, int Band) key)
    {
        if (_tiles.Remove(key, out var t))
        {
            _canvasTiles.Remove(t.Node);
            _canvas?.RemoveTile(key);
            t.Node.QueueFree();
        }
        if (_decor.Remove(key, out var d)) d.QueueFree();
        _stale.Remove(key);
    }

    /// <summary>The level's ground material: each tile draws with its own copy, its density_field its own (set again on a level's change).</summary>
    public ShaderMaterial Material
    {
        set
        {
            _material = value;
            foreach (var key in _tiles.Keys.ToList())
            {
                var (tile, node, old) = _tiles[key];
                var m = (ShaderMaterial)value.Duplicate();
                m.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field"), old.GetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field")));
                m.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("paper_sheets"), old.GetShaderParameter(OctoShoots.Game.Fx.SN.Of("paper_sheets")));
                node.MaterialOverride = m;
                _tiles[key] = (tile, node, m);
            }
        }
    }

    /// <summary>
    /// The run's reef and the level's slice. All tiles are dropped for another reef or cutoff, or a slice more than one
    /// band away; else as Rebase. <paramref name="nudges"/>: the places' water nudges for a tile (its x0, z0 in cells, its band).
    /// </summary>
    public void Reset(long reefSeed, double cutoff, Func<long, long, long, IReadOnlyList<ReefField.Nudge>> nudges, int slice,
        FiniteReef? finite = null)
    {
        _nudges = nudges;
        if (!_reset || reefSeed != _seed || cutoff != _cutoff || !ReferenceEquals(_finite, finite) || Math.Abs(slice - _slice) > 1)
        {
            foreach (var key in _tiles.Keys.ToList()) Drop(key);
            _version++;
            _dirty = true;
            _seed = reefSeed;
            _cutoff = cutoff;
            _finite = finite;
            _reset = true;
            _slice = slice;
            Depth = _lastDepth = 0f;
            return;
        }
        Rebase(slice);
    }

    /// <summary>The level's slice is now <paramref name="slice"/> (a dive landed): the tiles kept, moved up a band, the cut back at her plane; those of the bands round her new plane (the one under it too, and the one two above, whose plane the band above copies) built again with its places' nudges.</summary>
    public void Rebase(int slice)
    {
        if (slice == _slice) return;
        _slice = slice;
        Depth = _lastDepth = 0f;
        foreach (var (key, t) in _tiles)
        {
            t.Node.Position = PositionOf(key);
            // (The band two above too: the one above copies its shared plane from it, and that plane still holds the
            // level above's nudges.)
            if (_finite is null && key.Band - slice is >= -2 and <= 1) _stale.Add(key);
        }
        foreach (var (key, d) in _decor) PlaceDecor(key, d);
        if (_finite is null) _version++;
        _dirty = true;
    }

    Vector3 PositionOf((int X, int Z, int Band) k) =>
        new(k.X * ReefField.Tile, LevelMap.SwimBand - (k.Band - _slice) * ReefField.Band, k.Z * ReefField.Tile);

    /// <summary>
    /// Once a frame: the tiles wanted round her (sea metres), her heading (a unit vector or zero) and speed (m/s), and the
    /// camera's half view on her plane (metres across, and up and down the screen); finished builds uploaded, new ones
    /// launched.
    /// </summary>
    public void Step(System.Numerics.Vector2 herSea, System.Numerics.Vector2 heading, float speed, Vector2 view, Vector2 reserve, float size)
    {
        if (!_reset || _material is null) return;
        Plan(new Vector2(herSea.X, herSea.Y), new Vector2(heading.X, heading.Y), speed, view, reserve, size);
        Accept();
        Launch();
    }

    /// <summary>The bands in view (relative to her slice), as the prototype's highest and lowest visible levels: never above her slice's band over her.</summary>
    (int Highest, int Lowest) Visible() =>
        ((int)Mathf.Floor((-ViewAbove + Depth) / ReefField.Band), (int)Mathf.Floor((ViewBelow + Depth) / ReefField.Band));

    static Vector4I Bounds(Vector2 center, Vector2 extent, Vector2 ahead)
    {
        var start = ((center - extent + ahead.Min(Vector2.Zero)) / ReefField.Tile).Floor();
        var end = ((center + extent + ahead.Max(Vector2.Zero)) / ReefField.Tile).Floor();
        return new Vector4I((int)start.X, (int)start.Y, (int)end.X, (int)end.Y);
    }

    void Plan(Vector2 her, Vector2 heading, float speed, Vector2 view, Vector2 reserve, float size)
    {
        float depthVelocity = (Depth - _lastDepth) / Mathf.Max((float)GetProcessDeltaTime(), 1e-3f);
        _lastDepth = Depth;
        int depthDirection = Math.Sign(depthVelocity);
        var (highest, lowest) = Visible();
        // (Dives only go down: no band over the view is preloaded, the one under it is.)
        int first = highest, last = lowest + 1;
        float growth = Mathf.Max(0f, size - 1f);
        var apron = reserve + Vector2.One * (StreamMargin + 24f * growth);
        var ahead = heading * (LookAhead + 32f * growth);
        var velocity = heading * speed;
        // (Replanned only when what is wanted can have changed, as the prototype's plan_stream.)
        _bounds.Clear();
        _bounds.Add(new Vector4I(highest, lowest, 0, 0));
        for (int band = first; band <= last; band++)
        {
            float top = -band * ReefField.Band + Depth;
            float high = Mathf.Clamp(top, -ViewBelow, ViewAbove), low = Mathf.Clamp(top - ReefField.Band, -ViewBelow, ViewAbove);
            var center = her + new Vector2(0f, (high + low) * 0.5f / Slope);
            var extent = new Vector2(0f, (high - low) * 0.5f / Slope);
            _bounds.Add(Bounds(center, apron + extent, ahead));
            _bounds.Add(Bounds(center, view + extent, Vector2.Zero));
            _bounds.Add(Bounds(center, reserve + extent, Vector2.Zero));
        }
        if (!_dirty && heading == _lastHeading && depthDirection == _lastDirection && Mathf.Abs(speed - _lastSpeed) < 10f && _bounds.SequenceEqual(_lastBounds)) return;
        _dirty = false;
        _lastHeading = heading;
        _lastDirection = depthDirection;
        _lastSpeed = speed;
        _lastBounds.Clear();
        _lastBounds.AddRange(_bounds);
        _desired.Clear();
        _inView.Clear();
        var outer = new Vector4I(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        for (int band = first; band <= last; band++)
        {
            // (Her plane is the top of band 0, at -Depth in the cut's frame.)
            float top = -band * ReefField.Band + Depth;
            float high = Mathf.Clamp(top, -ViewBelow, ViewAbove), low = Mathf.Clamp(top - ReefField.Band, -ViewBelow, ViewAbove);
            var projection = new Vector2((high + low) * 0.5f / Slope, (high - low) * 0.5f / Slope);
            float distanceUp = top - ReefField.Band - ViewAbove, distanceDown = -ViewBelow - top;
            bool visibleDepth = band >= highest && band <= lowest;
            int preferred = distanceUp > distanceDown ? -1 : 1;
            float reversal = depthDirection != 0 && preferred != depthDirection ? 0.38f : 0f;
            float timeY = Mathf.Max(Mathf.Max(distanceUp, distanceDown), 0f) / DepthSpeed + (visibleDepth ? 0f : reversal);
            var bandCenter = her + new Vector2(0f, projection.X);
            var bandExtent = new Vector2(0f, projection.Y);
            var b = Bounds(bandCenter, apron + bandExtent, ahead);
            outer = new Vector4I(Math.Min(outer.X, b.X), Math.Min(outer.Y, b.Y), Math.Max(outer.Z, b.Z), Math.Max(outer.W, b.W));
            var reach = view + bandExtent + Vector2.One * ReefField.Tile * 0.5f;
            var earlyReach = reserve + bandExtent + Vector2.One * ReefField.Tile * 0.5f;
            var bandVelocity = visibleDepth ? velocity + new Vector2(0f, depthVelocity / Slope) : velocity;
            for (int z = b.Y; z <= b.W; z++)
            for (int x = b.X; x <= b.Z; x++)
            {
                var offset = (new Vector2(x, z) + Vector2.One * 0.5f) * ReefField.Tile - bandCenter;
                bool inView = Mathf.Abs(offset.X) <= reach.X && Mathf.Abs(offset.Y) <= reach.Y;
                if (inView) _inView.Add((x, z, _slice + band));
                float soon = TimeUntilVisible(offset, earlyReach, bandVelocity);
                float priority = inView && visibleDepth ? 0f : 0.25f + Mathf.Max(soon, timeY) + 0.1f * (soon + timeY);
                _desired[(x, z, _slice + band)] = priority + offset.Length() * 0.0007f;
            }
        }
        // A one-tile apron kept, so the view reversing near an edge rebuilds nothing.
        _drop.Clear();
        foreach (var key in _tiles.Keys)
            if (key.X < outer.X - 1 || key.X > outer.Z + 1 || key.Z < outer.Y - 1 || key.Z > outer.W + 1 || key.Band < _slice + first - 1 || key.Band > _slice + last + 1)
                _drop.Add(key);
        foreach (var key in _drop) Drop(key);
        foreach (var (key, t) in _tiles) t.Node.Visible = key.Band - _slice >= highest && key.Band - _slice <= lowest;
        foreach (var (key, d) in _decor) PlaceDecor(key, d);
        _queue.Clear();
        foreach (var k in _desired.Keys)
            if (!_tiles.ContainsKey(k) || _stale.Contains(k)) _queue.Add(k);
        _queue.Sort((a, c) => _desired[a].CompareTo(_desired[c]));
    }

    /// <summary>How soon a tile (its middle offset from the view's) comes into a view of the reach given moving at velocity (the prototype's).</summary>
    static float TimeUntilVisible(Vector2 offset, Vector2 reach, Vector2 velocity)
    {
        float enter = 0f, leave = float.PositiveInfinity;
        float fallback = 0.7f + (offset.Abs() - reach).Max(Vector2.Zero).Length() / 52f;
        for (int axis = 0; axis < 2; axis++)
        {
            if (Mathf.IsZeroApprox(velocity[axis]))
            {
                if (Mathf.Abs(offset[axis]) > reach[axis]) return fallback;
                continue;
            }
            float a = (offset[axis] - reach[axis]) / velocity[axis], b = (offset[axis] + reach[axis]) / velocity[axis];
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            leave = Mathf.Min(leave, Mathf.Max(a, b));
        }
        return enter <= leave ? enter : fallback;
    }

    void Launch()
    {
        foreach (var key in _queue)
        {
            if (_jobs.Count >= MaxJobs) break;
            if (_jobs.ContainsKey(key) || _columns.Contains((key.X, key.Z)) || _tiles.ContainsKey(key) && !_stale.Contains(key)) continue;
            // (The bands over and under it share their boundary planes with it: copied, not sampled again.)
            float[]? Shared((int X, int Z, int Band) k) => _tiles.TryGetValue(k, out var t) && !_stale.Contains(k) ? t.Tile.Density : null;
            float[]? above = Shared((key.X, key.Z, key.Band - 1)), below = Shared((key.X, key.Z, key.Band + 1));
            long seed = _seed;
            double cutoff = _cutoff;
            var nudges = _nudges;
            var finite = _finite;
            bool paper = OctoShoots.Game.Fx.ArtLook.IsMinimal && !_meshComparison;
            _jobs[key] = new Job(key, _version, Task.Run(() => Build(key, seed, cutoff, nudges, above, below, finite, paper)));
            _columns.Add((key.X, key.Z));
        }
    }

    /// <summary>A tile built and readied for upload (its mesh's arrays, its density's bytes), on a worker.</summary>
    static Built Build((int X, int Z, int Band) key, long seed, double cutoff, Func<long, long, long, IReadOnlyList<ReefField.Nudge>> nudges,
        float[]? above, float[]? below, FiniteReef? finite, bool paper)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var tile = ReefMesher.Build(key.X, key.Z, key.Band, seed, cutoff,
            nudges((long)key.X * ReefField.TileCells, (long)key.Z * ReefField.TileCells, key.Band), above, below, finite: finite, buildWalls: !paper);
        int n = paper ? 0 : tile.Vertices.Length, cap = n - 4;
        var vertices = new Vector3[n];
        var normals = new Vector3[n];
        var colors = new Color[n];
        for (int i = 0; i < n; i++)
        {
            var v = tile.Vertices[i];
            var q = tile.Normals[i];
            vertices[i] = new Vector3(v.X, v.Y, v.Z);
            normals[i] = new Vector3(q.X, q.Y, q.Z);
            // (topdown_ground's marks: alpha 0.5 and blue 1 the volume's cap, the rock plain.)
            colors[i] = i >= cap ? new Color(0f, 0f, 1f, 0.5f) : new Color(0f, tile.Colors[i].Y, 0f, 1f);
        }
        var cover = finite?.SecretCoverDensity(tile);
        var field = cover ?? tile.Density;
        var density = new byte[field.Length * sizeof(float)];
        Buffer.BlockCopy(field, 0, density, 0, density.Length);
        var paperMask = paper && cover is null ? PaperReefMask.Bake(tile.Density) : null;
        int[] indices = tile.Indices;
        if (paperMask is not null)
            (vertices, normals, colors, indices) = PaperGeometry(PaperReefMask.Patches(paperMask));
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        return new Built(tile, vertices, normals, colors, indices, density, cover is null ? Image.Format.Rf : Image.Format.Rgf, paper, paper && paperMask is null, ms);
    }

    void Accept()
    {
        int uploads = 0;
        _drop.Clear();
        foreach (var (key, job) in _jobs)
            if (job.Work.IsCompleted) _drop.Add(key);
        foreach (var key in _drop)
        {
            var job = _jobs[key];
            bool valid = job.Version == _version && _desired.ContainsKey(key) && !job.Work.IsFaulted;
            if (valid && uploads == UploadsPerFrame) continue;
            _jobs.Remove(key);
            _columns.Remove((key.X, key.Z));
            if (job.Work.IsFaulted) GD.PushError(job.Work.Exception?.ToString());
            if (!valid) continue;
            Attach(key, job.Work.Result);
            uploads++;
        }
    }

    static Shader? _capShader;
    static Shader CapShader => _capShader ??= GD.Load<Shader>("res://assets/shaders/reef_plane_cap.gdshader");
    static ArrayMesh? _capQuad;
    static Shader? _lineShader;
    static Shader LineShader => _lineShader ??= GD.Load<Shader>("res://assets/shaders/reef_plane_line.gdshader");
    /// <summary>A tile's flat quad (tile metres, 0 to Tile), laid at her plane by its shader.</summary>
    static ArrayMesh CapQuad
    {
        get
        {
            if (_capQuad is not null) return _capQuad;
            const float T = ReefField.Tile;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector3(0f, 0f, 0f), new Vector3(T, 0f, 0f), new Vector3(T, 0f, T), new Vector3(0f, 0f, T) };
            arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
            arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
            _capQuad = new ArrayMesh();
            _capQuad.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return _capQuad;
        }
    }

    // Secret covers can change while a tile is on screen, so those tiles keep full sheets.
    static ArrayMesh? _paperSheets;
    static Vector3[] _fullVertices = Array.Empty<Vector3>();
    static Color[] _fullColors = Array.Empty<Color>();
    static ArrayMesh PaperSheets()
    {
        if (_paperSheets is not null) return _paperSheets;
        var patches = Enumerable.Range(0, PaperReefMask.Sheets)
            .Select(i => new PaperReefMask.Patch(0, 0, ReefField.TileCells, ReefField.TileCells, i, false)).ToList();
        var (vertices, normals, colors, indices) = PaperGeometry(patches);
        _fullVertices = vertices;
        _fullColors = colors;
        return _paperSheets = MakeMesh(vertices, normals, colors, indices);
    }

    static (Vector3[], Vector3[], Color[], int[]) PaperGeometry(List<PaperReefMask.Patch> patches)
    {
        // The last quad is the cap, positioned continuously by the shader during a dive.
        int count = patches.Count + 1;
        var vertices = new Vector3[count * 4];
        var normals = new Vector3[count * 4];
        var colors = new Color[count * 4];
        var indices = new int[count * 6];
        for (int i = 0; i < count; i++)
        {
            bool cap = i == patches.Count;
            var p = cap ? new PaperReefMask.Patch(0, 0, ReefField.TileCells, ReefField.TileCells, 0, false) : patches[i];
            float x = p.X * ReefField.Cell, z = p.Z * ReefField.Cell;
            float right = x + p.Width * ReefField.Cell, bottom = z + p.Height * ReefField.Cell;
            float y = -p.Sheet * (ReefField.Band / (float)PaperReefMask.Sheets);
            int v = i * 4, k = i * 6;
            vertices[v] = new Vector3(x, y, z);
            vertices[v + 1] = new Vector3(right, y, z);
            vertices[v + 2] = new Vector3(right, y, bottom);
            vertices[v + 3] = new Vector3(x, y, bottom);
            Array.Fill(normals, Vector3.Up, v, 4);
            Array.Fill(colors, cap ? new Color(0, 0, 1, 0.5f) : new Color(p.Solid ? 1f : 0f, 0, 0, 1), v, 4);
            indices[k] = indices[k + 3] = v;
            indices[k + 1] = v + 1;
            indices[k + 2] = indices[k + 4] = v + 2;
            indices[k + 5] = v + 3;
        }
        return (vertices, normals, colors, indices);
    }

    static ArrayMesh MakeMesh(Vector3[] vertices, Vector3[] normals, Color[] colors, int[] indices)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    void Attach((int X, int Z, int Band) key, Built built)
    {
        if (Perf) GD.Print($"SPAN tile build {built.Ms:0.0} ms");
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var mesh = built.FullSheets ? PaperSheets() : MakeMesh(built.Vertices, built.Normals, built.Colors, built.Indices);
        using var image = Image.CreateFromData(ReefMesher.Row, ReefMesher.Row * (ReefField.Steps + 3), false, built.DensityFormat, built.Density);
        var material = (ShaderMaterial)_material!.Duplicate();
        material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("paper_sheets"), built.Paper);
        var density = ImageTexture.CreateFromImage(image);
        material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field"), density);
        var node = new MeshInstance3D
        {
            Mesh = mesh, MaterialOverride = material, Position = PositionOf(key),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(0f, -ReefField.Band, 0f), new Vector3(ReefField.Tile, ReefField.Band, ReefField.Tile)),
            // (Seen as she dives in, before the level's life: CameraRig.DiveLayer.)
            Layers = 1u | CameraRig.DiveLayer,
        };
        // The cut at her plane (reef_plane_cap.gdshader): the rock's hatched inside where the rock over her plane is hidden.
        var cap = new ShaderMaterial { Shader = CapShader };
        cap.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field"), material.GetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field")));
        // Its boundary over everything (reef_plane_line.gdshader): faint in the dark, bold in her light.
        var line = new ShaderMaterial { Shader = LineShader, RenderPriority = 1 };
        line.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field"), material.GetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field")));
        cap.NextPass = line;
        node.AddChild(new MeshInstance3D { Mesh = CapQuad, MaterialOverride = cap, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = node.CustomAabb, Layers = node.Layers });
        var (highest, lowest) = Visible();
        node.Visible = key.Band - _slice >= highest && key.Band - _slice <= lowest;
        AddChild(node);
        if (_tiles.Remove(key, out var old))
        {
            _canvasTiles.Remove(old.Node);
            _canvas?.RemoveTile(key);
            old.Node.QueueFree();
        }
        if (built.Paper && !_spatialPaper && OctoShoots.Game.Fx.VisualStudy.Active)
        {
            if (_canvas is null)
            {
                _canvas = new PaperSeaCanvas();
                AddChild(_canvas);
                ProcessPriority = 50;
            }
            _canvas.AddTile(key, built.FullSheets ? _fullVertices : built.Vertices, built.FullSheets ? _fullColors : built.Colors, density);
            _canvasTiles.Add(node, mesh);
            SetPaperPasses(node, mesh);
        }
        _stale.Remove(key);
        _tiles[key] = (built.Tile, node, material);
        if (Perf) GD.Print($"SPAN tile upload {(System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
        Uploaded?.Invoke(built.Tile);
    }
}
