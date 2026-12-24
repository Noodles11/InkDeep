using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>
/// (0.424.0) The way down: from anywhere in a level's water, the shortest way round the rock to the nearest of its dive
/// funnels that keeps to the middle of its passages. Every cell's way is found at once, outward from the funnels
/// (Dijkstra; a step costs more the nearer the rock), so ways that meet run on together. Pure: any thread.
/// </summary>
public sealed class WayDown
{
    /// <summary>A cell (m), the least water between the way and the rock, and how much dearer a step beside the rock is.</summary>
    public const float Cell = 0.5f, Clearance = 0.65f;
    const float Middle = 4f;
    /// <summary>How far off the way's water she may be and still be shown it (cells; a wide body in a nook), and how many cells
    /// either side a point of the way is averaged over, to round the grid's corners.</summary>
    const int Near = 8, Smooth = 6;

    readonly Vector2 _corner;
    readonly int _w, _h;
    readonly float[] _clear, _cost;
    readonly int[] _next;

    /// <param name="rock">Whether a point (sea metres) is rock.</param>
    public WayDown(Func<Vector2, bool> rock, Vector2 corner, int width, int height, IEnumerable<Vector2> goals)
    {
        (_corner, _w, _h) = (corner, width, height);
        _clear = new float[_w * _h];
        for (int i = 0; i < _clear.Length; i++) _clear[i] = rock(Centre(i)) ? 0f : float.PositiveInfinity;
        Clear();
        _cost = new float[_w * _h];
        _next = new int[_w * _h];
        Array.Fill(_cost, float.PositiveInfinity);
        Array.Fill(_next, -1);
        var queue = new PriorityQueue<int, float>();
        foreach (var goal in goals)
            if (Nearest(goal, i => Open(i)) is >= 0 and var g)
            {
                _cost[g] = 0f;
                queue.Enqueue(g, 0f);
            }
        while (queue.TryDequeue(out int i, out float d))
        {
            if (d > _cost[i]) continue;
            foreach (var (j, step) in Around(i))
            {
                if (!Open(j)) continue;
                // (No squeezing diagonally between two walls.)
                if (step > 1f && (!Open(i / _w * _w + j % _w) || !Open(j / _w * _w + i % _w))) continue;
                float cost = d + step * (1f + Middle / (_clear[j] + 0.5f));
                if (cost >= _cost[j]) continue;
                _cost[j] = cost;
                _next[j] = i;
                queue.Enqueue(j, cost);
            }
        }
    }

    /// <summary>A reef depth's: its rock by its line as drawn (<paramref name="secretFound"/>: her secret room's walls down).</summary>
    public static WayDown For(FiniteReef reef, int band, bool secretFound = false)
    {
        var contour = reef.Contour(band);
        const int across = (int)(ReefField.Cell / Cell);
        return new WayDown(at => contour.At(at, secretFound) >= 0f, new Vector2(FiniteReef.MinCellX, FiniteReef.MinCellZ) * ReefField.Cell,
            (FiniteReef.MaxCellX - FiniteReef.MinCellX) * across, (FiniteReef.MaxCellZ - FiniteReef.MinCellZ) * across, reef.DiveSites(band));
    }

    /// <summary>The way from a point to its funnel, a point a cell (none: no water joins them).</summary>
    public List<Vector2> From(Vector2 at)
    {
        var cells = new List<int>();
        for (int i = Nearest(at, k => float.IsFinite(_cost[k])); i >= 0; i = _next[i]) cells.Add(i);
        var way = new List<Vector2>(cells.Count);
        for (int k = 0; k < cells.Count; k++)
        {
            // (As many cells on either side: its two ends stay where they are.)
            int r = Math.Min(Smooth, Math.Min(k, cells.Count - 1 - k));
            var sum = Vector2.Zero;
            for (int n = k - r; n <= k + r; n++) sum += Centre(cells[n]);
            var point = sum / (2 * r + 1);
            way.Add(Index(point) is >= 0 and var i && Open(i) ? point : Centre(cells[k]));
        }
        return way;
    }

    /// <summary>Points along a way this far apart, counted back from its funnel.</summary>
    public static List<Vector2> Crumbs(List<Vector2> way, float apart)
    {
        var crumbs = new List<Vector2>();
        float left = apart;
        for (int k = way.Count - 1; k > 0; k--)
        {
            Vector2 a = way[k], b = way[k - 1];
            float d = Vector2.Distance(a, b), gone = 0f;
            for (; d - gone >= left; left = apart)
            {
                gone += left;
                crumbs.Add(Vector2.Lerp(a, b, gone / d));
            }
            left -= d - gone;
        }
        return crumbs;
    }

    /// <summary>The water between a point and the nearest rock, by the grid (m).</summary>
    public float ClearAt(Vector2 at) => Index(at) is >= 0 and var i ? _clear[i] : 0f;

    bool Open(int i) => _clear[i] > Clearance;
    Vector2 Centre(int i) => _corner + new Vector2(i % _w + 0.5f, i / _w + 0.5f) * Cell;

    int Index(Vector2 at)
    {
        var c = (at - _corner) / Cell;
        int x = (int)MathF.Floor(c.X), y = (int)MathF.Floor(c.Y);
        return x < 0 || y < 0 || x >= _w || y >= _h ? -1 : y * _w + x;
    }

    /// <summary>The nearest such cell to a point, within Near cells of it (-1 none).</summary>
    int Nearest(Vector2 at, Func<int, bool> such)
    {
        int best = -1;
        float least = float.PositiveInfinity;
        for (int dy = -Near; dy <= Near; dy++)
        for (int dx = -Near; dx <= Near; dx++)
        {
            int i = Index(at + new Vector2(dx, dy) * Cell);
            if (i < 0 || !such(i) || Vector2.DistanceSquared(Centre(i), at) is var d && d >= least) continue;
            (best, least) = (i, d);
        }
        return best;
    }

    IEnumerable<(int Cell, float Step)> Around(int i)
    {
        int x = i % _w, y = i / _w;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
            if ((dx != 0 || dy != 0) && x + dx >= 0 && y + dy >= 0 && x + dx < _w && y + dy < _h)
                yield return ((y + dy) * _w + x + dx, dx != 0 && dy != 0 ? 1.41421356f : 1f);
    }

    /// <summary>Each water cell's distance to the nearest rock cell (m), in two sweeps, less half a cell: to its edge.</summary>
    void Clear()
    {
        void At(int x, int y, int side)
        {
            int i = y * _w + x;
            float c = _clear[i];
            void From(int dx, int dy, float step)
            {
                if (x + dx < 0 || x + dx >= _w || y + dy < 0 || y + dy >= _h) c = MathF.Min(c, 1f);
                else c = MathF.Min(c, _clear[(y + dy) * _w + x + dx] + step);
            }
            From(-side, 0, 1f);
            From(0, -side, 1f);
            From(-side, -side, 1.41421356f);
            From(side, -side, 1.41421356f);
            _clear[i] = c;
        }
        for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++) At(x, y, 1);
        for (int y = _h - 1; y >= 0; y--) for (int x = _w - 1; x >= 0; x--) At(x, y, -1);
        for (int i = 0; i < _clear.Length; i++) _clear[i] = MathF.Max(0f, (_clear[i] - 0.5f) * Cell);
    }
}
