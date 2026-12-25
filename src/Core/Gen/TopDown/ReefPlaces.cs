using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>A place in the open sea (sea metres): its kind, its middle and its radius.</summary>
public sealed record ReefPlace(PoiKind Kind, Vector2 At, float Radius)
{
    /// <summary>A carved chamber's outward direction toward its entrance.</summary>
    public Vector2? Facing { get; init; }
    /// <summary>Where its rule let it stand (0.432.0): 0 as the rule says, 1 by the looser rule, 2 wherever there was room.</summary>
    public int Loose { get; init; }
}

/// <summary>
/// A slice's boss arena (sea metres): a clear disc of Radius round At, a rock ring ReefPlaces.RingWidth wide round it,
/// one door in the ring toward Door (a unit vector from At), and a water corridor from the door out to Outside,
/// reachable diveable water past the ring.
/// </summary>
public sealed record ReefArena(Vector2 At, float Radius, Vector2 Door, Vector2 Outside);

/// <summary>
/// Where the open sea's places lie on one slice of the reef volume, and its boss arena: the sea is split into
/// Region-metre regions, where each kind of OpenSea.PlaceRules rolls on its own (at 4 / OnceIn) for a candidate at the
/// best of Spots hashed spots, moved to the nearest diveable water its own water reaches. A valid candidate (still in its
/// region, Home or more from the origin, Apart or more from the arena's ring) is kept when no valid one within Apart of
/// it, of any kind or region, rolls higher, so the answer is the same from any region asked first. Pure and cached; any
/// thread.
/// </summary>
public sealed class ReefPlaces
{
    /// <summary>A region's side, the least distance between two places (and from the arena's ring), metres; how many spots a region tries.</summary>
    public const float Region = 72f, Apart = 36f;
    const int Spots = 16;
    /// <summary>No place lies this near the sea's origin (metres).</summary>
    const float Home = 54f;
    /// <summary>A place's radius (metres, as a level's clearing) and how far the arena lies from the origin.</summary>
    public const float Radius = 6f, ArenaOut = 90f;
    /// <summary>
    /// The arena's rock ring (metres past its disc). A line of rock nudges spills rock some 6.5 m either side of itself
    /// (ReefField.Sample's fade, summed over its neighbours): with its line mid-ring, the spill stays off the disc and
    /// inside the ring.
    /// </summary>
    public const float RingWidth = 16f;
    /// <summary>How far past the ring the arena's corridor may run to diveable water (metres), and how many directions it tries for one that near.</summary>
    const float CorridorMax = 24f;
    const int ArenaTries = 12;
    /// <summary>The ring is left open this far (metres) past either side of the door, so the rock's spill closes it to about the door's width.</summary>
    const float DoorSpill = 4f;
    /// <summary>How far (cells) a place's own reach check floods.</summary>
    const int PlaceReach = 24;

    readonly ulong _seed;
    readonly long _reef;
    readonly int _slice;
    readonly double _cutoff;
    readonly bool _arena;
    readonly IReadOnlyList<ReefPlace>? _planned;
    readonly ConcurrentDictionary<(long, long), ReefPlace[]> _candidates = new(), _kept = new();

    public ReefPlaces(ulong seed, long reefSeed, int slice, double cutoff, bool arena = true)
    {
        _seed = seed;
        _reef = reefSeed;
        _slice = slice;
        _cutoff = cutoff;
        _arena = arena;
    }

    /// <summary>The sites already carved into a finite reef's shared density field, and its depth's arena (0.288.0).</summary>
    public ReefPlaces(IReadOnlyList<ReefPlace> planned, ReefArena? arena = null)
    {
        _planned = planned;
        _plannedArena = arena;
    }

    readonly ReefArena? _plannedArena;

    /// <summary>This slice's boss arena (ArenaOf, or a finite reef's own), or null when the places were made without one.</summary>
    public ReefArena? Arena => _planned is not null ? _plannedArena : _arena ? ArenaOf(_reef, _slice, _cutoff) : null;

    static readonly ConcurrentDictionary<(long, int, double), Lazy<ReefArena>> Arenas = new();
    static readonly ConcurrentDictionary<(ReefArena, int), ReefField.Nudge[]> ArenaNudges = new();

    /// <summary>
    /// A slice's boss arena, seeded by the reef and the slice alone (so the level above knows the arena it lands by):
    /// ArenaOut from the origin in a seeded direction, its door toward the nearest diveable water past its ring
    /// (Reachable with the arena); the first direction whose water lies within CorridorMax of the ring, else the
    /// nearest. Cached; any thread.
    /// </summary>
    public static ReefArena ArenaOf(long reefSeed, int slice, double cutoff) =>
        Arenas.GetOrAdd((reefSeed, slice, cutoff), k => new Lazy<ReefArena>(() => MakeArena(k.Item1, k.Item2, k.Item3))).Value;

    static ReefArena MakeArena(long reefSeed, int slice, double cutoff)
    {
        const float R = CaveLayout.ArenaRadius;
        const int Reach = (int)((R + RingWidth + CorridorMax) / ReefField.Cell) + 1;
        float a0 = OpenSea.Unit(OpenSea.Mix((ulong)reefSeed, (ulong)slice, 0xA7E4A)) * MathF.Tau;
        ReefArena? best = null;
        float bestOut = float.MaxValue;
        for (int k = 0; k < ArenaTries; k++)
        {
            // (The golden angle: each try a fresh direction, never near the last.)
            float a = a0 + k * 2.39996f;
            var at = OnLattice(new Vector2(MathF.Cos(a), MathF.Sin(a)) * ArenaOut);
            var shape = new ReefArena(at, R, Vector2.UnitX, at);
            if (Reachable(at, reefSeed, slice, cutoff, Reach, arena: shape) is not { } outside) continue;
            float past = Vector2.Distance(outside, at) - R - RingWidth;
            if (past < bestOut) { bestOut = past; best = shape with { Door = Vector2.Normalize(outside - at), Outside = outside }; }
            if (past <= CorridorMax) break;
        }
        if (best is not null) return best;
        // (No water near the ring in any direction: the first, its door toward water as far as Settle finds it, its
        // corridor carved at least through the ring.)
        var first = OnLattice(new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * ArenaOut);
        var far = Settle(first, reefSeed, slice, cutoff, Reach, new ReefArena(first, R, Vector2.UnitX, first));
        var door = Vector2.Distance(far, first) > 1e-3f ? Vector2.Normalize(far - first) : Vector2.UnitX;
        if (Vector2.Distance(far, first) <= R + RingWidth + 2f) far = first + door * (R + RingWidth + 2f);
        return new ReefArena(first, R, door, far);
    }

    /// <summary>A point snapped to the lattice, so the arena's disc nudge sits on its middle.</summary>
    static Vector2 OnLattice(Vector2 p) => new(MathF.Round(p.X / ReefField.Cell) * ReefField.Cell, MathF.Round(p.Y / ReefField.Cell) * ReefField.Cell);

    /// <summary>The seal's half-width across the door: the whole gap left in the ring's nudges and SealPast more (what
    /// lies past the opening sits in ring rock), so no strip at the door's sides is left open where the field is water.</summary>
    public const float SealHalf = CaveLayout.ArenaDoor / 2f + DoorSpill + TopDownGenerator.SealPast;

    /// <summary>The door's boss seal (sea metres): a sealed wall across the door, mid-ring, facing out.</summary>
    public static WeakRock SealOf(ReefArena a) =>
        new(a.At + a.Door * (a.Radius + RingWidth / 2f), SealHalf, -1, a.Door, TopDownGenerator.SealThick, SealKind.Boss);

    /// <summary>
    /// The arena's nudges at its slice's plane (lattice cells): water over its disc (full to Radius), rock round the ring's
    /// line every cell but over the door and DoorSpill either side, water every cell from the disc's rim to Outside.
    /// </summary>
    static ReefField.Nudge[] NudgesOf(ReefArena a, int slice) => ArenaNudges.GetOrAdd((a, slice), _ =>
    {
        long y = (long)slice * ReefField.Steps;
        ReefField.Nudge At(Vector2 p, float radius, float sign) =>
            new((long)MathF.Round(p.X / ReefField.Cell), (long)MathF.Round(p.Y / ReefField.Cell), y, radius, sign);
        // (A nudge is full to its radius and 1.5 cells more.)
        var nudges = new List<ReefField.Nudge> { At(a.At, a.Radius / ReefField.Cell - 1.5f, -1f) };
        float line = a.Radius + RingWidth / 2f;
        int around = (int)MathF.Ceiling(MathF.Tau * line / ReefField.Cell);
        for (int i = 0; i < around; i++)
        {
            float t = i * MathF.Tau / around;
            var dir = new Vector2(MathF.Cos(t), MathF.Sin(t));
            if (Vector2.Dot(dir, a.Door) > 0f && MathF.Abs(dir.X * a.Door.Y - dir.Y * a.Door.X) * line < CaveLayout.ArenaDoor / 2f + DoorSpill) continue;
            nudges.Add(At(a.At + dir * line, 0f, 1f));
        }
        var from = a.At + a.Door * a.Radius;
        int steps = (int)MathF.Ceiling(Vector2.Distance(from, a.Outside) / ReefField.Cell);
        for (int i = 0; i <= steps; i++) nudges.Add(At(Vector2.Lerp(from, a.Outside, steps == 0 ? 0f : (float)i / steps), 0f, -1f));
        return nudges.ToArray();
    });

    /// <summary>The places whose middle lies in [min, max).</summary>
    public IReadOnlyList<ReefPlace> In(Vector2 min, Vector2 max)
    {
        var found = new List<ReefPlace>();
        bool InBounds(ReefPlace p) => p.At.X >= min.X && p.At.Y >= min.Y && p.At.X < max.X && p.At.Y < max.Y;
        if (_planned is not null)
        {
            foreach (var p in _planned)
                if (InBounds(p)) found.Add(p);
            return found;
        }
        for (long z = (long)MathF.Floor(min.Y / Region); z <= (long)MathF.Floor(max.Y / Region); z++)
            for (long x = (long)MathF.Floor(min.X / Region); x <= (long)MathF.Floor(max.X / Region); x++)
                foreach (var p in Kept(x, z))
                    if (InBounds(p)) found.Add(p);
        return found;
    }

    /// <summary>The nudges touching the tile of ReefField.TileCells cells from (x0, z0) and reach cells round it: each
    /// place's water (Radius / 2 cells at her plane) and the arena's (NudgesOf).</summary>
    public List<ReefField.Nudge> Nudges(long x0, long z0, long reach)
    {
        if (_planned is not null) return new List<ReefField.Nudge>();
        float r = Radius / ReefField.Cell, past = (reach + r + 4f) * ReefField.Cell;
        var min = new Vector2(x0, z0) * ReefField.Cell - new Vector2(past);
        var max = new Vector2(x0 + ReefField.TileCells, z0 + ReefField.TileCells) * ReefField.Cell + new Vector2(past);
        var nudges = new List<ReefField.Nudge>();
        foreach (var p in In(min, max)) nudges.Add(NudgeOf(p));
        if (Arena is { } a)
            foreach (var n in NudgesOf(a, _slice))
            {
                // (A nudge reaches its radius and 4 cells more.)
                long pad = reach + (long)MathF.Ceiling(n.Radius) + 4;
                if (n.X + pad >= x0 && n.X - pad <= x0 + ReefField.TileCells && n.Z + pad >= z0 && n.Z - pad <= z0 + ReefField.TileCells) nudges.Add(n);
            }
        return nudges;
    }

    ReefField.Nudge NudgeOf(ReefPlace p) => new((long)MathF.Floor(p.At.X / ReefField.Cell), (long)MathF.Floor(p.At.Y / ReefField.Cell),
        (long)_slice * ReefField.Steps, p.Radius / ReefField.Cell, -1f);

    /// <summary>A region's valid candidates, each kept unless a valid one within Apart rolls higher.</summary>
    ReefPlace[] Kept(long rx, long rz) => _kept.GetOrAdd((rx, rz), _ =>
    {
        var kept = new List<ReefPlace>();
        foreach (var mine in Candidates(rx, rz))
        {
            var rank = Rank(rx, rz, mine);
            bool beaten = false;
            // (A candidate lies in its region, and Apart is under a region: only those touching it can be that near.)
            for (long z = rz - 1; z <= rz + 1 && !beaten; z++)
                for (long x = rx - 1; x <= rx + 1 && !beaten; x++)
                    foreach (var other in Candidates(x, z))
                        if (other != mine && Vector2.Distance(other.At, mine.At) < Apart && Rank(x, z, other).CompareTo(rank) > 0)
                            beaten = true;
            if (!beaten) kept.Add(mine);
        }
        return kept.ToArray();
    });

    /// <summary>A candidate's roll against those near it (ties broken by region and kind).</summary>
    (float, long, long, int) Rank(long rx, long rz, ReefPlace p) =>
        (OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, (ulong)p.Kind, 0x5ACE)), rx, rz, (int)p.Kind);

    /// <summary>The region's valid candidates: each kind that rolls, at its best spot moved to reachable water, if that
    /// stays in the region, Home from the origin and Apart from the arena's ring.</summary>
    ReefPlace[] Candidates(long rx, long rz) => _candidates.GetOrAdd((rx, rz), _ =>
    {
        var found = new List<ReefPlace>();
        var arena = Arena;
        var corner = new Vector2(rx, rz) * Region;
        var middle = corner + new Vector2(Region / 2f);
        var water = new Dictionary<(long, long), bool>();
        foreach (var rule in OpenSea.PlaceRules)
        {
            ulong salt = rule.Salt;
            if (OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, salt, 0x9A1CE)) >= 4f / rule.OnceIn) continue;
            Vector2 best = middle;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < Spots; i++)
            {
                var spot = corner + new Vector2(OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, salt, (ulong)i, 0x5907)),
                    OpenSea.Unit(OpenSea.Mix(_seed, (ulong)rx, (ulong)rz, salt, (ulong)i, 0x5908))) * Region;
                // (As the prototype's place_pois: the deepest water, near the middle.)
                float score = -Raw(spot, _slice) - 0.23f * Vector2.Distance(spot, middle) / Apart;
                if (score > bestScore) { bestScore = score; best = spot; }
            }
            if (Reachable(best, _reef, _slice, _cutoff, PlaceReach, water, arena) is not { } at) continue;
            var rel = at - corner;
            if (rel.X is >= 0f and < Region && rel.Y is >= 0f and < Region && at.Length() >= Home
                && (arena is null || Vector2.Distance(at, arena.At) >= Apart + arena.Radius + RingWidth))
                found.Add(new ReefPlace(rule.Kind, at, Radius));
        }
        return found.ToArray();
    });

    float Raw(Vector2 p, int slice) => (float)(ReefField.Density((long)MathF.Floor(p.X / ReefField.Cell), (long)MathF.Floor(p.Y / ReefField.Cell), (long)slice * ReefField.Steps, _reef) - _cutoff);

    /// <summary>
    /// ReefReach.Nearest over the raw field (nudges only add water, so what it reaches stays reachable): water at the
    /// slice's plane, diveable where its four neighbours and its far corner (x + 1, z + 1) are water (so a sample at its
    /// centre, interpolated as the window does, is water) and the next slice's plane is open (under -0.05).
    /// <paramref name="water"/> memoises the plane's water (one per slice and seed). With <paramref name="arena"/>, cells
    /// within its Radius + RingWidth of its middle are not water (its ring adds rock, which the raw field does not show).
    /// </summary>
    public static Vector2? Reachable(Vector2 from, long reefSeed, int slice, double cutoff, int reach, Dictionary<(long, long), bool>? water = null, ReefArena? arena = null)
    {
        long y = (long)slice * ReefField.Steps;
        water ??= new Dictionary<(long, long), bool>();
        float keep = arena is null ? 0f : arena.Radius + RingWidth;
        bool Water(long x, long z)
        {
            if (arena is not null && Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f) * ReefField.Cell, arena.At) < keep) return false;
            if (!water.TryGetValue((x, z), out bool w)) water[(x, z)] = w = ReefField.Density(x, z, y, reefSeed) - cutoff < 0.0;
            return w;
        }
        bool Diveable(long x, long z) => Water(x, z) && ReefField.Density(x, z, y + ReefField.Steps, reefSeed) - cutoff < -0.05
            && Water(x + 1, z) && Water(x - 1, z) && Water(x, z + 1) && Water(x, z - 1) && Water(x + 1, z + 1);
        return ReefReach.Nearest(from, Water, Diveable, reach);
    }

    /// <summary>Reachable, never null: the reach widened twofold up to four times, then from itself.</summary>
    public static Vector2 Settle(Vector2 from, long reefSeed, int slice, double cutoff, int reach = 48, ReefArena? arena = null)
    {
        for (int i = 0; i <= 4; i++, reach *= 2)
            if (Reachable(from, reefSeed, slice, cutoff, reach, arena: arena) is { } at) return at;
        return from;
    }
}
