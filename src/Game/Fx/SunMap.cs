using System;
using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.Fx;

/// <summary>
/// Where the sun reaches into the water (sunlight.gdshaderinc's sun_shadow): for every point of the sea surface, the height
/// at which its ray of sunlight (along the sun's direction) first meets the reef — the terrain, a cave's roof, or an
/// arch or overhang. A point below that is in shade. Worked out once per level, off the main thread (about two million
/// steps): until it is ready the sun's shade is off. Diving, the level below's map is cast ahead (Prepare) and the dive
/// waits on it, so the level below shows shaded as she sinks to it and is shaded from the moment she is down. God rays end at the rock that cuts them, light falls through the
/// holes in arches, and the caustics on creatures, flora and drifting snow stop where the reef shades them.
/// </summary>
public static class SunMap
{
    /// <summary>Texels across the level's square (a texel about 0.75 m).</summary>
    public const int Size = 200;
    /// <summary>The sea surface the map is cast from (ReefLook.SetDrop with no drop).</summary>
    public const float Surface = 18f;

    static ImageTexture? _texture;
    static Image? _image;
    static System.Threading.Tasks.Task<byte[]>? _pending;
    static LevelMap? _pendingFor;
    static bool _wanted;
    /// <summary>The level whose map is in place now.</summary>
    static LevelMap? _shown;
    /// <summary>The level below's map, cast ahead while she waits at the lip of a dive (Prepare).</summary>
    static System.Threading.Tasks.Task<byte[]>? _next;
    static LevelMap? _nextFor;

    /// <summary>
    /// Casts the level below's map ahead, on a worker, leaving this level's in place (the dive waits on it: a level is
    /// entered whole, its shade with it, never lit bright and then shaded once it is down).
    /// </summary>
    public static void Prepare(LevelMap map, Vector3 sunDir)
    {
        if (ReferenceEquals(_nextFor, map) || ReferenceEquals(_shown, map)) return;
        _nextFor = map;
        _next = System.Threading.Tasks.Task.Run(() => Cast(map, sunDir));
    }

    /// <summary>The level's map is ready (cast ahead, or in place already).</summary>
    public static bool Ready(LevelMap map) => ReferenceEquals(_shown, map) && _pending is null || ReferenceEquals(_nextFor, map) && _next is { IsCompleted: true };

    /// <summary>
    /// The level below's map put in place now (the dive, once the level below is what shows), its lookups shifted by where
    /// that level lies (<paramref name="offset"/>, world metres; zero once she is down and it is the level).
    /// </summary>
    public static bool ShowAhead(LevelMap map, Vector3 offset)
    {
        if (!ReferenceEquals(_nextFor, map) || _next is not { IsCompleted: true } task || task.IsFaulted) return false;
        Install(task.Result, map);
        SetOffset(offset);
        return true;
    }

    /// <summary>Where the map's level lies (world metres): its lookups are made from there (and from its margin's corner, a wide map's).</summary>
    public static void SetOffset(Vector3 offset)
    {
        _offset = offset;
        RenderingServer.GlobalShaderParameterSet(SN.Of("sun_offset"), offset - new Vector3(_margin, 0f, _margin));
    }

    static Vector3 _offset;
    /// <summary>How far the map in place reaches past its level's square on every side (an open level's: Wide).</summary>
    static float _margin;

    /// <summary>
    /// An open level's: the sea round the window, past it by a margin on every side (made from the chunks there), so the
    /// sun's map reaches past what the screen shows and its edge, on the window's edge (a chunk's), never shows as a line
    /// across the reef's relief. Null on any other level. Called on the main thread; the map it gives is built on the
    /// cast's worker (0.389.0: building it on the main thread was a hitch each time the window moved).
    /// </summary>
    public static System.Func<(System.Func<LevelMap> Map, float Margin)>? Wide;

    static void Install(byte[] bytes, LevelMap map, float margin = 0f, int extent = 0)
    {
        int texels = (int)MathF.Round(MathF.Sqrt(bytes.Length / 4f));
        if (_image is null || _texture is null || _image.GetWidth() != texels)
        {
            _image = Image.CreateFromData(texels, texels, false, Image.Format.Rf, bytes);
            _texture = ImageTexture.CreateFromImage(_image);
        }
        else
        {
            _image.SetData(texels, texels, false, Image.Format.Rf, bytes);
            _texture.Update(_image);
        }
        // (What the map covers: the level's square, or a wide map's, past it by its margin.)
        _margin = margin;
        float covers = extent > 0 ? extent : map.Size;
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_extent"), new Vector2(covers, covers));
        SetOffset(_offset);
        RenderingServer.GlobalShaderParameterSet(SN.Of("sun_shadow"), _texture);
        _shown = map;
        _pending = null;
        _wanted = true;
        Apply();
    }

    /// <summary>Starts casting the level's sun map on a worker; <see cref="Poll"/> puts it in place when it is done.</summary>
    public static void Build(LevelMap map, Vector3 sunDir)
    {
        _since = Vector3.Zero;
        _recast = null;
        SetOffset(Vector3.Zero);
        // (Cast ahead for this level, as she dived to it: in place at once, or as soon as it is done.)
        if (ReferenceEquals(_shown, map) && _pending is null)
        {
            Enable(true);
            return;
        }
        if (ReferenceEquals(_nextFor, map) && _next is { } ahead)
        {
            _next = null;
            _nextFor = null;
            if (ahead.IsCompleted && !ahead.IsFaulted)
            {
                Install(ahead.Result, map);
                return;
            }
            Enable(false);
            _pendingFor = map;
            _pending = ahead;
            return;
        }
        Enable(false);
        _pendingFor = map;
        _pending = System.Threading.Tasks.Task.Run(() => Cast(map, sunDir));
    }

    /// <summary>Once a frame: a finished map goes to the shaders (if it is still this level's) and the shade turns on.</summary>
    /// <summary>How far an open level's window has moved since the map in place was cast, and its recast (on a copy of the window as it was).</summary>
    static Vector3 _since, _recastAt;
    static System.Threading.Tasks.Task<(byte[] Bytes, int Size)>? _recast;
    static bool _stale;

    /// <summary>
    /// An open level's window moved on (OpenSea): the map in place is looked up from where it now lies until the window
    /// is cast again, on a worker, from a copy of its heights (at most one cast at a time; a move meanwhile casts again).
    /// </summary>
    public static void Shifted(LevelMap map, Vector3 sunDir, Vector3 by)
    {
        _since += by;
        SetOffset(-_since);
        if (_recast is not null)
        {
            _stale = true;
            return;
        }
        Recast(map, sunDir);
    }

    static void Recast(LevelMap map, Vector3 sunDir)
    {
        System.Func<LevelMap> copy;
        if (Wide?.Invoke() is { } wide)
        {
            copy = wide.Map;
            _recastMargin = wide.Margin;
        }
        else
        {
            var heights = new LevelMap(map.Size);
            System.Array.Copy(map.Heights, heights.Heights, map.Heights.Length);
            copy = () => heights;
            _recastMargin = 0f;
        }
        _recastAt = _since;
        _stale = false;
        // (It supersedes a first cast still running: that one's window is narrower.)
        _pending = null;
        _recast = System.Threading.Tasks.Task.Run(() =>
        {
            var cast = copy();
            return (Cast(cast, sunDir), cast.Size);
        });
    }

    static float _recastMargin;

    public static void Poll(LevelMap current)
    {
        if (_recast is { IsCompleted: true } recast)
        {
            _recast = null;
            if (!recast.IsFaulted)
            {
                Install(recast.Result.Bytes, current, _recastMargin, recast.Result.Size);
                _since -= _recastAt;
                SetOffset(-_since);
            }
            if (_stale) Recast(current, SunLight.Direction);
        }
        if (_pending is not { IsCompleted: true } task) return;
        _pending = null;
        if (task.IsFaulted || _pendingFor != current)
        {
            if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
            return;
        }
        Install(task.Result, current);
    }

    static byte[] Cast(LevelMap map, Vector3 sunDir)
    {
        int n = map.Samples;
        // What overhangs each metre of the reef: a cave roof (its old mountain), a tunnel's roof, or an arch or overhang's span.
        var roof = new float[n * n];
        var canopyBottom = new float[n * n];
        var canopyTop = new float[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = y * n + x;
            roof[i] = float.IsNaN(map.LidAt(x, y)) ? map.RoofAt(x, y) : map.LidAt(x, y);
            canopyBottom[i] = float.PositiveInfinity;
            canopyTop[i] = float.NegativeInfinity;
        }
        foreach (var c in map.Canopies)
        {
            if (c.Kind is CanopyKind.CaveRoof or CanopyKind.TunnelRoof) continue;
            float reach = c.Radius > 0f ? c.Radius : MathF.Sqrt(c.HalfLength * c.HalfLength + c.HalfWidth * c.HalfWidth);
            int x0 = Math.Max(0, (int)(c.Center.X - reach)), x1 = Math.Min(n - 1, (int)(c.Center.X + reach) + 1);
            int y0 = Math.Max(0, (int)(c.Center.Y - reach)), y1 = Math.Min(n - 1, (int)(c.Center.Y + reach) + 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (!c.Contains(new System.Numerics.Vector2(x, y))) continue;
                int i = y * n + x;
                canopyBottom[i] = MathF.Min(canopyBottom[i], c.Bottom);
                canopyTop[i] = MathF.Max(canopyTop[i], c.Top);
            }
        }

        var l = sunDir.Normalized();
        float step = 0.5f;
        float extent = map.Size;
        // (A wide map has as many texels to the metre as a level's.)
        int texels = Math.Max(Size, (int)MathF.Round(Size * extent / LevelMap.Seeded));
        var data = new float[texels * texels];
        for (int v = 0; v < texels; v++)
        for (int u = 0; u < texels; u++)
        {
            // Where this ray enters at the surface (texel centre), then down along the sun.
            float ex = (u + 0.5f) / texels * extent, ez = (v + 0.5f) / texels * extent;
            float hit = -100f;
            for (float t = 0f; t < 80f; t += step)
            {
                float px = ex + l.X * t, py = Surface + l.Y * t, pz = ez + l.Z * t;
                if (py < -12f) break;
                if (px < 0f || pz < 0f || px > extent || pz > extent) continue;
                if (py <= Height(map.Heights, px, pz))
                {
                    hit = py;
                    break;
                }
                int i = Math.Min(n - 1, (int)(pz + 0.5f)) * n + Math.Min(n - 1, (int)(px + 0.5f));
                if (!float.IsNaN(roof[i]) && py <= roof[i] || py >= canopyBottom[i] && py <= canopyTop[i])
                {
                    hit = py;
                    break;
                }
            }
            data[v * texels + u] = hit;
        }

        var bytes = new byte[data.Length * 4];
        Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>The terrain's height at (x, z): bilinear on the grid, read directly.</summary>
    static float Height(float[] heights, float x, float z)
    {
        int n = (int)MathF.Round(MathF.Sqrt(heights.Length));
        x = Math.Clamp(x, 0f, n - 1.0001f);
        z = Math.Clamp(z, 0f, n - 1.0001f);
        int ix = (int)x, iz = (int)z;
        float tx = x - ix, tz = z - iz;
        int i = iz * n + ix;
        return (heights[i] + (heights[i + 1] - heights[i]) * tx) * (1f - tz) + (heights[i + n] + (heights[i + n + 1] - heights[i + n]) * tx) * tz;
    }

    /// <summary>The sun's shade on or off (off while the dive moves the sea surface between levels).</summary>
    public static void Enable(bool on)
    {
        _wanted = on;
        Apply();
    }

    static void Apply() => RenderingServer.GlobalShaderParameterSet(SN.Of("sun_has_shadow"), _wanted && _texture is not null && _pending is null && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-nosunmap") < 0 ? 1f : 0f);
}
