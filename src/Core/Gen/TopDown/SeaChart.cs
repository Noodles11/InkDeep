using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;

namespace OctoShoots.Core.Gen.TopDown;

public readonly record struct SeaPoint(float X, float Z)
{
    public SeaPoint(Vector2 at) : this(at.X, at.Y) { }
    [JsonIgnore] public Vector2 Position => new(X, Z);
}

public readonly record struct ChartCell(int X, int Z)
{
    public static ChartCell Of(Vector2 at) => new((int)MathF.Floor(at.X / SeaChart.Cell), (int)MathF.Floor(at.Y / SeaChart.Cell));
    [JsonIgnore] public Vector2 Centre => new((X + 0.5f) * SeaChart.Cell, (Z + 0.5f) * SeaChart.Cell);
}

public readonly record struct ChartSounding(ChartCell Cell, byte Mask);
public enum ChartPlace { Arrival, Spring, GuardedPearl, Treasure, Cache, Shop, Shrine, Crab, Arena, LightRoom, Dive, HabitatSite, SecretChamber }
public readonly record struct ChartMark(SeaPoint Point, ChartPlace Place, bool Complete = false, bool Lead = false, string? Name = null);

/// <summary>Save data for one depth. Its coordinates are independent of the simulation window.</summary>
public sealed class SeaChartState
{
    public SeaPoint Window { get; set; }
    public List<ChartSounding> Soundings { get; set; } = new();
    public List<ChartMark> Marks { get; set; } = new();
    public List<SeaPoint> Trail { get; set; } = new();
    public ChartMark? Pin { get; set; }
}

public sealed record ChartRoute(List<Vector2> Points, float Distance, bool ReachesDestination);

public sealed class SeaChart
{
    public const float Cell = 2f, RevealRadius = 16f;
    public const byte Water = 1;
    static readonly (int X, int Z)[] Steps = { (1, 0), (0, 1), (-1, 0), (0, -1) };

    readonly Dictionary<ChartCell, byte> _water = new();
    readonly Dictionary<(SeaPoint, ChartPlace), ChartMark> _marks = new();
    readonly List<SeaPoint> _trail = new();
    public IReadOnlyDictionary<ChartCell, byte> Soundings => _water;
    public IEnumerable<ChartMark> Marks => _marks.Values;
    public IReadOnlyList<SeaPoint> Trail => _trail;
    public ChartMark? Pin { get; private set; }

    public void Observe(Vector2 player, Func<Vector2, bool> clear, float radius = RevealRadius)
    {
        var lo = ChartCell.Of(player - new Vector2(radius));
        var hi = ChartCell.Of(player + new Vector2(radius));
        for (int z = lo.Z; z <= hi.Z; z++)
        for (int x = lo.X; x <= hi.X; x++)
        {
            var cell = new ChartCell(x, z);
            var centre = cell.Centre;
            if (Vector2.DistanceSquared(centre, player) > radius * radius) continue;
            byte mask = 0;
            if (clear(centre))
            {
                mask = Water;
                for (int i = 0; i < Steps.Length; i++)
                {
                    var step = new Vector2(Steps[i].X, Steps[i].Z);
                    if (clear(centre + step * 0.5f) && clear(centre + step) && clear(centre + step * 1.5f)) mask |= Edge(i);
                }
            }
            _water[cell] = mask;
        }
    }

    public void Follow(Vector2 player)
    {
        if (_trail.Count == 0 || Vector2.DistanceSquared(_trail[^1].Position, player) >= 3f * 3f)
            _trail.Add(new SeaPoint(player));
    }

    public void Mark(Vector2 at, ChartPlace place, bool complete = false, bool lead = false, string? name = null)
    {
        var point = new SeaPoint(MathF.Round(at.X * 4f) / 4f, MathF.Round(at.Y * 4f) / 4f);
        var mark = new ChartMark(point, place, complete, lead, name);
        _marks[(point, place)] = mark;
        if (Pin is { } pin && pin.Point == point && pin.Place == place) Pin = complete ? null : mark;
    }

    public void PinTo(ChartMark? mark) => Pin = mark is { Complete: false } ? mark : null;

    public SeaChartState Save(Vector2 window) => new()
    {
        Window = new SeaPoint(window), Soundings = _water.Select(kv => new ChartSounding(kv.Key, kv.Value)).ToList(),
        Marks = _marks.Values.ToList(), Trail = new List<SeaPoint>(_trail), Pin = Pin,
    };

    public void Load(SeaChartState saved)
    {
        _water.Clear();
        foreach (var sample in saved.Soundings) _water[sample.Cell] = sample.Mask;
        _marks.Clear();
        foreach (var mark in saved.Marks) _marks[(mark.Point, mark.Place)] = mark;
        _trail.Clear();
        _trail.AddRange(saved.Trail);
        PinTo(saved.Pin is { } pin && _marks.TryGetValue((pin.Point, pin.Place), out var known) ? known : null);
    }

    static byte Edge(int direction) => (byte)(2 << direction);

    public ChartRoute Route(Vector2 from, Vector2 to)
    {
        var start = ChartCell.Of(from);
        var goal = ChartCell.Of(to);
        if (!_water.TryGetValue(start, out byte first) || (first & Water) == 0) return new(new(), 0f, false);
        var distance = new Dictionary<ChartCell, int> { [start] = 0 };
        var previous = new Dictionary<ChartCell, ChartCell>();
        var queue = new PriorityQueue<ChartCell, float>();
        queue.Enqueue(start, 0f);
        var settled = new HashSet<ChartCell>();
        var nearest = start;
        float remaining = Vector2.DistanceSquared(start.Centre, to);
        while (queue.TryDequeue(out var here, out _))
        {
            if (!settled.Add(here)) continue;
            float left = Vector2.DistanceSquared(here.Centre, to);
            if (left < remaining) { nearest = here; remaining = left; }
            if (here == goal) { nearest = here; break; }
            for (int i = 0; i < Steps.Length; i++)
            {
                var (dx, dz) = Steps[i];
                var next = new ChartCell(here.X + dx, here.Z + dz);
                if ((_water[here] & Edge(i)) == 0 || !_water.TryGetValue(next, out byte mask) || (mask & Edge((i + 2) % 4)) == 0) continue;
                int cost = distance[here] + 1;
                if (distance.TryGetValue(next, out int best) && best <= cost) continue;
                distance[next] = cost;
                previous[next] = here;
                float estimate = Math.Abs(next.X - goal.X) + Math.Abs(next.Z - goal.Z);
                queue.Enqueue(next, cost + estimate);
            }
        }
        var points = new List<Vector2>();
        for (var point = nearest; point != start; point = previous[point]) points.Add(point.Centre);
        points.Add(start.Centre);
        points.Reverse();
        bool reached = nearest == goal;
        if (reached && points[^1] != to) points.Add(to);
        return new(points, distance[nearest] * Cell + (reached ? Vector2.Distance(nearest.Centre, to) : 0f), reached);
    }
}
