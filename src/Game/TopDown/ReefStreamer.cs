using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;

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
    /// <summary>The view round her plane (metres above and below), as reef_view.</summary>
    public const float ViewAbove = 16f, ViewBelow = 18f;
    /// <summary>The prototype's streaming: margin past the view, look-ahead in her heading, the dive's speed (m/s) for priorities.</summary>
    const float StreamMargin = 28f, LookAhead = 116f, DepthSpeed = 13f;
    const int MaxJobs = 3, UploadsPerFrame = 2;
    /// <summary>The camera's tilt (a band's height projects onto the ground by its tangent).</summary>
    static float Slope => Mathf.Tan(Mathf.DegToRad(Mathf.Min(CameraRig.Tilt, 89f)));

    long _seed;
    double _cutoff;
    int _slice;
    bool _reset;
    Func<long, long, long, IReadOnlyList<ReefField.Nudge>> _nudges = (_, _, _) => Array.Empty<ReefField.Nudge>();
    ShaderMaterial? _material;
    float _lastDepth;

    sealed record Built(ReefTile Tile, Vector3[] Vertices, Vector3[] Normals, Color[] Colors, int[] Indices, byte[] Density, double Ms);
    sealed record Job((int X, int Z, int Band) Key, int Version, Task<Built> Work);

    readonly Dictionary<(int X, int Z, int Band), (ReefTile Tile, MeshInstance3D Node, ShaderMaterial Material)> _tiles = new();
    readonly Dictionary<(int X, int Z, int Band), Job> _jobs = new();
    readonly HashSet<(int X, int Z)> _columns = new();
    readonly Dictionary<(int X, int Z, int Band), float> _desired = new();
    readonly List<(int X, int Z, int Band)> _queue = new();
    /// <summary>Tiles shown but to be built again (their places' nudges changed with the level: Rebase).</summary>
    readonly HashSet<(int X, int Z, int Band)> _stale = new();
    int _version;

    /// <summary>How far (metres, 0 to ReefField.Band) the cut has swept below her slice's plane: the dive's.</summary>
    public float Depth { get; set; }

    /// <summary>Verification (--dbg-perf): each tile's build time printed (SPAN tile build) as it is uploaded.</summary>
    public bool Perf;

    /// <summary>A tile uploaded (its mesh shown, its density at hand).</summary>
    public event Action<ReefTile>? Uploaded;

    public IEnumerable<ReefTile> Tiles => _tiles.Values.Select(t => t.Tile);

    /// <summary>Every tile's own copy of the level's ground material (LevelView passes them its frame's parameters).</summary>
    public IEnumerable<ShaderMaterial> Materials => _tiles.Values.Select(t => t.Material);

    public ReefTile? TileAt(int x, int z, int band) => _tiles.TryGetValue((x, z, band), out var t) ? t.Tile : null;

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
                node.MaterialOverride = m;
                _tiles[key] = (tile, node, m);
            }
        }
    }

    /// <summary>
    /// The run's reef and the level's slice. All tiles are dropped for another reef or cutoff, or a slice more than one
    /// band away; else as Rebase. <paramref name="nudges"/>: the places' water nudges for a tile (its x0, z0 in cells, its band).
    /// </summary>
    public void Reset(long reefSeed, double cutoff, Func<long, long, long, IReadOnlyList<ReefField.Nudge>> nudges, int slice)
    {
        _nudges = nudges;
        if (!_reset || reefSeed != _seed || cutoff != _cutoff || Math.Abs(slice - _slice) > 1)
        {
            foreach (var t in _tiles.Values) t.Node.QueueFree();
            _tiles.Clear();
            _stale.Clear();
            _version++;
            _seed = reefSeed;
            _cutoff = cutoff;
            _reset = true;
            _slice = slice;
            Depth = _lastDepth = 0f;
            return;
        }
        Rebase(slice);
    }

    /// <summary>The level's slice is now <paramref name="slice"/> (a dive landed): the tiles kept, moved up a band, the cut back at her plane; those of her new plane's bands built again with its places' nudges.</summary>
    public void Rebase(int slice)
    {
        if (slice == _slice) return;
        _slice = slice;
        Depth = _lastDepth = 0f;
        foreach (var (key, t) in _tiles)
        {
            t.Node.Position = PositionOf(key);
            if (key.Band == slice || key.Band == slice - 1) _stale.Add(key);
        }
        _version++;
    }

    Vector3 PositionOf((int X, int Z, int Band) k) =>
        new(k.X * ReefField.Tile, LevelMap.SwimBand - (k.Band - _slice) * ReefField.Band, k.Z * ReefField.Tile);

    /// <summary>
    /// Once a frame: the tiles wanted round her (sea metres), her heading (a unit vector or zero) and speed (m/s), and the
    /// camera's half view on her plane (metres across, and up and down the screen); finished builds uploaded, new ones
    /// launched.
    /// </summary>
    public void Step(System.Numerics.Vector2 herSea, System.Numerics.Vector2 heading, float speed, float viewHalfX, float viewHalfZ)
    {
        if (!_reset || _material is null) return;
        Plan(new Vector2(herSea.X, herSea.Y), new Vector2(heading.X, heading.Y), speed, new Vector2(viewHalfX, viewHalfZ));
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

    void Plan(Vector2 her, Vector2 heading, float speed, Vector2 view)
    {
        float depthVelocity = (Depth - _lastDepth) / Mathf.Max((float)GetProcessDeltaTime(), 1e-3f);
        _lastDepth = Depth;
        int depthDirection = Math.Sign(depthVelocity);
        var (highest, lowest) = Visible();
        // (Dives only go down: no band over the view is preloaded, the one under it is.)
        int first = highest, last = lowest + 1;
        var apron = view + Vector2.One * StreamMargin;
        var ahead = heading * LookAhead;
        var velocity = heading * speed;
        _desired.Clear();
        var outer = new Vector4I(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        for (int band = first; band <= last; band++)
        {
            // (Her plane is the top of band 0, at -Depth in the cut's frame.)
            float top = -band * ReefField.Band + Depth;
            float high = Mathf.Clamp(top, -ViewBelow, ViewAbove), low = Mathf.Clamp(top - ReefField.Band, -ViewBelow, ViewAbove);
            var projection = new Vector2(((high + low) * 0.5f - LevelMap.SwimBand) / Slope, (high - low) * 0.5f / Slope);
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
            var bandVelocity = visibleDepth ? velocity + new Vector2(0f, depthVelocity / Slope) : velocity;
            for (int z = b.Y; z <= b.W; z++)
            for (int x = b.X; x <= b.Z; x++)
            {
                var offset = (new Vector2(x, z) + Vector2.One * 0.5f) * ReefField.Tile - bandCenter;
                float timeXY = TimeUntilVisible(offset, reach, bandVelocity);
                _desired[(x, z, _slice + band)] = Mathf.Max(timeXY, timeY) + 0.1f * (timeXY + timeY) + offset.Length() * 0.0007f;
            }
        }
        // A one-tile apron kept, so the view reversing near an edge rebuilds nothing.
        foreach (var key in _tiles.Keys.ToList())
        {
            int x = key.X, z = key.Z;
            if (x < outer.X - 1 || x > outer.Z + 1 || z < outer.Y - 1 || z > outer.W + 1 || key.Band < _slice + first - 1 || key.Band > _slice + last + 1)
            {
                _tiles[key].Node.QueueFree();
                _tiles.Remove(key);
                _stale.Remove(key);
            }
        }
        foreach (var (key, t) in _tiles) t.Node.Visible = key.Band - _slice >= highest && key.Band - _slice <= lowest;
        _queue.Clear();
        _queue.AddRange(_desired.Keys.Where(k => !_tiles.ContainsKey(k) || _stale.Contains(k)));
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
            if (_jobs.ContainsKey(key) || _columns.Contains((key.X, key.Z))) continue;
            // (The bands over and under it share their boundary planes with it: copied, not sampled again.)
            float[]? Shared((int X, int Z, int Band) k) => _tiles.TryGetValue(k, out var t) && !_stale.Contains(k) ? t.Tile.Density : null;
            float[]? above = Shared((key.X, key.Z, key.Band - 1)), below = Shared((key.X, key.Z, key.Band + 1));
            long seed = _seed;
            double cutoff = _cutoff;
            var nudges = _nudges;
            _jobs[key] = new Job(key, _version, Task.Run(() => Build(key, seed, cutoff, nudges, above, below)));
            _columns.Add((key.X, key.Z));
        }
    }

    /// <summary>A tile built and readied for upload (its mesh's arrays, its density's bytes), on a worker.</summary>
    static Built Build((int X, int Z, int Band) key, long seed, double cutoff, Func<long, long, long, IReadOnlyList<ReefField.Nudge>> nudges,
        float[]? above, float[]? below)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var tile = ReefMesher.Build(key.X, key.Z, key.Band, seed, cutoff,
            nudges((long)key.X * ReefField.TileCells, (long)key.Z * ReefField.TileCells, key.Band), above, below);
        int n = tile.Vertices.Length, cap = n - 4;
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
            colors[i] = i >= cap ? new Color(0f, 0f, 1f, 0.5f) : new Color(0f, 0f, 0f, 1f);
        }
        var density = new byte[tile.Density.Length * 4];
        Buffer.BlockCopy(tile.Density, 0, density, 0, density.Length);
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        return new Built(tile, vertices, normals, colors, tile.Indices, density, ms);
    }

    void Accept()
    {
        int uploads = 0;
        foreach (var (key, job) in _jobs.ToList())
        {
            if (!job.Work.IsCompleted) continue;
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

    void Attach((int X, int Z, int Band) key, Built built)
    {
        if (Perf) GD.Print($"SPAN tile build {built.Ms:0.0} ms");
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = built.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = built.Normals;
        arrays[(int)Mesh.ArrayType.Color] = built.Colors;
        arrays[(int)Mesh.ArrayType.Index] = built.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var image = Image.CreateFromData(ReefMesher.Row, ReefMesher.Row * (ReefField.Steps + 3), false, Image.Format.Rf, built.Density);
        var material = (ShaderMaterial)_material!.Duplicate();
        material.SetShaderParameter(OctoShoots.Game.Fx.SN.Of("density_field"), ImageTexture.CreateFromImage(image));
        var node = new MeshInstance3D
        {
            Mesh = mesh, MaterialOverride = material, Position = PositionOf(key),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(0f, -ReefField.Band, 0f), new Vector3(ReefField.Tile, ReefField.Band, ReefField.Tile)),
        };
        var (highest, lowest) = Visible();
        node.Visible = key.Band - _slice >= highest && key.Band - _slice <= lowest;
        AddChild(node);
        if (_tiles.Remove(key, out var old)) old.Node.QueueFree();
        _stale.Remove(key);
        _tiles[key] = (built.Tile, node, material);
        if (Perf) GD.Print($"SPAN tile upload {(System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
        Uploaded?.Invoke(built.Tile);
    }
}
