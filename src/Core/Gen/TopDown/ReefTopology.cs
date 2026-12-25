using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>
/// A depth's water read as rooms: each spreads from where it is widest to the necks it shares with its neighbours. The
/// places are set by it (stage 4 of docs/superpowers/specs/2026-12-24-ink-deep-v2-plan.md). All lengths are the map's own
/// cells.
/// </summary>
public sealed class ReefTopology
{
    /// <summary>A room ends where the water narrows to this share of its own half width; one with fewer cells joins a neighbour.</summary>
    const float NeckShare = 0.72f;
    const int Least = 16;
    /// <summary>How far from its middle a room reaches (its half width × Long, and Past more): a long channel or cleft is several.</summary>
    const float Long = 1.3f, Past = 4f;

    /// <summary>
    /// A room: its middle (the point farthest from rock) and how far that is, its cells, how far it lies from the nearest of
    /// her landings by water, and the rooms it opens on.
    /// </summary>
    public sealed record Room(int Id, Vector2 Centre, float Radius, int Cells, float Far, IReadOnlyList<int> Exits)
    {
        public bool DeadEnd => Exits.Count == 1;
        public bool Junction => Exits.Count >= 3;
    }

    readonly int _width;
    readonly int[] _room;

    public IReadOnlyList<Room> Rooms { get; }
    /// <summary>How many ways go round.</summary>
    public int Loops { get; }

    /// <summary>`water` row by row, `width` cells to the row, its outermost cells rock; all of it one piece that holds the `landings`.</summary>
    public ReefTopology(bool[] water, int width, params Vector2[] landings)
    {
        _width = width;
        var half = Distances(water, width);
        var order = Enumerable.Range(0, water.Length).Where(i => water[i]).OrderByDescending(i => half[i]).ToArray();
        var label = Enumerable.Repeat(-1, water.Length).ToArray();
        // Water falls into rooms from the widest cell down: a cell beside no room begins one, a cell between two is a neck
        // of theirs, or the two are one where it is hardly narrower than the lesser.
        var into = new List<int>();
        var peak = new List<int>();
        var cells = new List<int>();
        int Root(int r) => into[r] == r ? r : into[r] = Root(into[r]);
        void Join(int a, int b)
        {
            if (half[peak[a]] < half[peak[b]]) (a, b) = (b, a);
            into[b] = a;
            cells[a] += cells[b];
        }
        bool Holds(int r, int c) => Vector2.Distance(Point(peak[r]), Point(c)) <= Long * half[peak[r]] + Past;
        foreach (int c in order)
        {
            var beside = Around(c).Where(n => label[n] >= 0).Select(n => Root(label[n])).Distinct().Where(r => Holds(r, c))
                .OrderByDescending(r => half[peak[r]]).ToArray();
            if (beside.Length == 0)
            {
                label[c] = into.Count;
                into.Add(into.Count);
                peak.Add(c);
                cells.Add(1);
                continue;
            }
            label[c] = beside[0];
            cells[beside[0]]++;
            foreach (int other in beside.Skip(1))
                if (half[c] >= NeckShare * half[peak[other]] && Holds(Root(beside[0]), peak[other])) Join(Root(beside[0]), other);
        }
        // What is too small to be a room is part of the neighbour it opens on widest.
        while (true)
        {
            var small = Enumerable.Range(0, into.Count).Where(r => Root(r) == r && cells[r] < Least).OrderBy(r => cells[r]).ToArray();
            var widest = new Dictionary<int, (float Half, int Other)>();
            if (small.Length > 0)
                foreach (int c in order)
                    if (Root(label[c]) is var mine && cells[mine] < Least)
                        foreach (int n in Around(c))
                            if (water[n] && Root(label[n]) is var other && other != mine && (!widest.TryGetValue(mine, out var so) || half[c] > so.Half))
                                widest[mine] = (half[c], other);
            if (widest.Count == 0) break;
            int least = small.First(widest.ContainsKey);
            Join(least, widest[least].Other);
        }

        var ids = Enumerable.Range(0, into.Count).Where(r => Root(r) == r).ToArray();
        var number = new Dictionary<int, int>();
        foreach (int r in ids) number[r] = number.Count;
        _room = label.Select(l => l < 0 ? -1 : number[Root(l)]).ToArray();
        var exits = ids.Select(_ => new SortedSet<int>()).ToArray();
        foreach (int c in order)
            foreach (int n in new[] { c + 1, c + width })
                if (water[n] && _room[n] != _room[c])
                {
                    exits[_room[c]].Add(_room[n]);
                    exits[_room[n]].Add(_room[c]);
                }
        var far = Far(water, landings.Select(l => (int)MathF.Round(l.Y) * width + (int)MathF.Round(l.X)));
        Rooms = ids.Select((r, id) => new Room(id, Point(peak[r]), half[peak[r]], cells[r], far[peak[r]], exits[id].ToArray())).ToArray();
        Loops = exits.Sum(e => e.Count) / 2 - ids.Length + 1;
    }

    /// <summary>The room a cell lies in; null in rock.</summary>
    public Room? RoomAt(Vector2 cell)
    {
        int x = (int)MathF.Round(cell.X), z = (int)MathF.Round(cell.Y), i = z * _width + x;
        return x < 0 || z < 0 || x >= _width || i >= _room.Length || _room[i] < 0 ? null : Rooms[_room[i]];
    }

    /// <summary>The rooms with water within `reach` of a point.</summary>
    public IReadOnlyList<Room> RoomsNear(Vector2 at, float reach)
    {
        var near = new SortedSet<int>();
        int r = (int)MathF.Ceiling(reach);
        for (int z = -r; z <= r; z++)
        for (int x = -r; x <= r; x++)
            if (x * x + z * z <= reach * reach && RoomAt(at + new Vector2(x, z)) is { } room) near.Add(room.Id);
        return near.Select(id => Rooms[id]).ToArray();
    }

    Vector2 Point(int i) => new(i % _width, i / _width);

    IEnumerable<int> Around(int c)
    {
        yield return c - 1; yield return c + 1; yield return c - _width; yield return c + _width;
        yield return c - _width - 1; yield return c - _width + 1; yield return c + _width - 1; yield return c + _width + 1;
    }

    /// <summary>How far each cell is from the nearest landing by water.</summary>
    float[] Far(bool[] water, IEnumerable<int> landings)
    {
        var far = Enumerable.Repeat(float.PositiveInfinity, water.Length).ToArray();
        var queue = new PriorityQueue<int, float>();
        foreach (int landing in landings)
        {
            far[landing] = 0f;
            queue.Enqueue(landing, 0f);
        }
        while (queue.TryDequeue(out int c, out float so))
        {
            if (so > far[c]) continue;
            foreach (int n in Around(c))
            {
                float next = so + (n == c - 1 || n == c + 1 || n == c - _width || n == c + _width ? 1f : 1.4142f);
                if (!water[n] || next >= far[n]) continue;
                far[n] = next;
                queue.Enqueue(n, next);
            }
        }
        return far;
    }

    /// <summary>How far each cell that is open is from the nearest that is not (steps of 1 and √2).</summary>
    static float[] Distances(bool[] open, int width)
    {
        var far = open.Select(o => o ? 1e6f : 0f).ToArray();
        BiomeStructure.Spread(far, width, 1f);
        return far;
    }
}
