using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>A place in the open sea (sea metres): its kind, its middle and its radius.</summary>
public sealed record ReefPlace(PoiKind Kind, Vector2 At, float Radius);

/// <summary>
/// Where the open sea's places lie on one slice of the reef volume, and its lair: the sea is split into Region-metre
/// regions, each rolling at most one candidate (the first kind of OpenSea.PlaceRules that rolls, at 4 / OnceIn) at the
/// best of Spots hashed spots, moved to the nearest diveable water its own water reaches. A candidate is kept when none
/// within Apart of it rolls higher, so the answer is the same from any region asked first. Pure and cached; any thread.
/// </summary>
public sealed class ReefPlaces
{
    /// <summary>A region's side, the least distance between two places (and from the lair), metres; how many spots a region tries.</summary>
    public const float Region = 72f, Apart = 36f;
    const int Spots = 16;
    /// <summary>Regions this near the origin's (either way) hold none.</summary>
    const int Home = 3;
    /// <summary>A place's radius (metres, as a level's clearing) and how far the lair lies from the origin.</summary>
    public const float Radius = 6f, LairOut = 90f;
    /// <summary>How far (cells) a place's own reach check floods.</summary>
    const int PlaceReach = 24;

    readonly ulong _seed;
    readonly long _reef;
    readonly int _slice;
    readonly double _cutoff;
    readonly ConcurrentDictionary<(long, long), ReefPlace?> _candidates = new(), _kept = new();
    readonly Lazy<ReefPlace> _lair;

    public ReefPlaces(ulong seed, long reefSeed, int slice, double cutoff)
    {
        _seed = seed;
        _reef = reefSeed;
        _slice = slice;
        _cutoff = cutoff;
        _lair = new Lazy<ReefPlace>(() =>
        {
            float a = OpenSea.Mix(seed, 0x1A12) % 3600 / 3600f * MathF.Tau;
            var at = Settle(new Vector2(MathF.Cos(a), MathF.Sin(a)) * LairOut, reefSeed, slice, cutoff, PlaceReach);
            return new ReefPlace(PoiKind.Hole, at, Radius);
        });
    }

    /// <summary>The level's one way to its boss: a hole LairOut from the origin in the seed's direction, in reachable water.</summary>
    public ReefPlace Lair => _lair.Value;

    /// <summary>The places (not the lair) whose middle lies in [min, max).</summary>
    public IReadOnlyList<ReefPlace> In(Vector2 min, Vector2 max)
    {
        var found = new List<ReefPlace>();
        for (long z = (long)MathF.Floor(min.Y / Region); z <= (long)MathF.Floor(max.Y / Region); z++)
            for (long x = (long)MathF.Floor(min.X / Region); x <= (long)MathF.Floor(max.X / Region); x++)
                if (Kept(x, z) is { } p && p.At.X >= min.X && p.At.Y >= min.Y && p.At.X < max.X && p.At.Y < max.Y)
                    found.Add(p);
        return found;
    }

    /// <summary>The water nudges (each place's and the lair's, Radius / 2 cells at her plane) touching the tile of
    /// ReefField.TileCells cells from (x0, z0) and reach cells round it.</summary>
    public List<ReefField.Nudge> Nudges(long x0, long z0, long reach)
    {
        float r = Radius / ReefField.Cell, past = (reach + r + 4f) * ReefField.Cell;
        var min = new Vector2(x0, z0) * ReefField.Cell - new Vector2(past);
        var max = new Vector2(x0 + ReefField.TileCells, z0 + ReefField.TileCells) * ReefField.Cell + new Vector2(past);
        var nudges = new List<ReefField.Nudge>();
        foreach (var p in In(min, max)) nudges.Add(NudgeOf(p));
        if (Lair.At.X >= min.X && Lair.At.Y >= min.Y && Lair.At.X < max.X && Lair.At.Y < max.Y) nudges.Add(NudgeOf(Lair));
        return nudges;
    }

    ReefField.Nudge NudgeOf(ReefPlace p) => new((long)MathF.Floor(p.At.X / ReefField.Cell), (long)MathF.Floor(p.At.Y / ReefField.Cell),
        (long)_slice * ReefField.Steps, p.Radius / ReefField.Cell, -1f);

    /// <summary>A region's candidate, kept unless one within Apart rolls higher or the lair is that near.</summary>
    ReefPlace? Kept(long rx, long rz) => _kept.GetOrAdd((rx, rz), k =>
    {
        if (Candidate(k.Item1, k.Item2) is not { } mine || Vector2.Distance(mine.At, Lair.At) < Apart) return null;
        float roll = Roll(k.Item1, k.Item2);
        // (A candidate lies in its region, and Apart is under a region: only those touching it can be that near.)
        for (long z = rz - 1; z <= rz + 1; z++)
            for (long x = rx - 1; x <= rx + 1; x++)
                if ((x, z) != k && Candidate(x, z) is { } other && Vector2.Distance(other.At, mine.At) < Apart
                    && (Roll(x, z), x, z).CompareTo((roll, rx, rz)) > 0)
                    return null;
        return mine;
    });

    float Roll(long rx, long rz) => OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, 0x5ACE));

    /// <summary>The region's own candidate: its kind, at its best spot moved to reachable water, if that stays in the region.</summary>
    ReefPlace? Candidate(long rx, long rz) => _candidates.GetOrAdd((rx, rz), k =>
    {
        if (Math.Max(Math.Abs(rx), Math.Abs(rz)) <= Home) return null;
        PoiKind? kind = null;
        for (int r = 0; r < OpenSea.PlaceRules.Count && kind is null; r++)
            if (OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, (ulong)r, 0x9A1CE)) < 4f / OpenSea.PlaceRules[r].OnceIn)
                kind = OpenSea.PlaceRules[r].Kind;
        if (kind is null) return null;
        var corner = new Vector2(rx, rz) * Region;
        var middle = corner + new Vector2(Region / 2f);
        Vector2 best = middle;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < Spots; i++)
        {
            var spot = corner + new Vector2(OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, (ulong)i, 0x5907)),
                OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, (ulong)i, 0x5908))) * Region;
            // (As the prototype's place_pois: the deepest water, near the middle.)
            float score = -Raw(spot, _slice) - 0.23f * Vector2.Distance(spot, middle) / Apart;
            if (score > bestScore) { bestScore = score; best = spot; }
        }
        if (Reachable(best, _reef, _slice, _cutoff, PlaceReach) is not { } at) return null;
        var rel = at - corner;
        return rel.X is >= 0f and < Region && rel.Y is >= 0f and < Region ? new ReefPlace(kind.Value, at, Radius) : null;
    });

    float Raw(Vector2 p, int slice) => (float)(ReefField.Density((long)MathF.Floor(p.X / ReefField.Cell), (long)MathF.Floor(p.Y / ReefField.Cell), (long)slice * ReefField.Steps, _reef) - _cutoff);

    /// <summary>
    /// ReefReach.Nearest over the raw field (nudges only add water, so what it reaches stays reachable): water at the
    /// slice's plane, diveable where its four neighbours are water and the next slice's plane is open (under -0.05).
    /// </summary>
    public static Vector2? Reachable(Vector2 from, long reefSeed, int slice, double cutoff, int reach)
    {
        long y = (long)slice * ReefField.Steps;
        var water = new Dictionary<(long, long), bool>();
        bool Water(long x, long z)
        {
            if (!water.TryGetValue((x, z), out bool w)) water[(x, z)] = w = ReefField.Density(x, z, y, reefSeed) - cutoff < 0.0;
            return w;
        }
        bool Diveable(long x, long z) => Water(x, z) && ReefField.Density(x, z, y + ReefField.Steps, reefSeed) - cutoff < -0.05
            && Water(x + 1, z) && Water(x - 1, z) && Water(x, z + 1) && Water(x, z - 1);
        return ReefReach.Nearest(from, Water, Diveable, reach);
    }

    /// <summary>Reachable, never null: the reach widened twofold up to four times, then from itself.</summary>
    public static Vector2 Settle(Vector2 from, long reefSeed, int slice, double cutoff, int reach = 48)
    {
        for (int i = 0; i <= 4; i++, reach *= 2)
            if (Reachable(from, reefSeed, slice, cutoff, reach) is { } at) return at;
        return from;
    }
}
