using System;
using System.Collections.Generic;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// An open level (docs/GAME.md §5, Open levels): one slice of the run's reef volume (ReefField, the Reef Survey
/// prototype's field), meshed tile by tile as she swims (ReefMesher, streamed by the game). This is
/// the level's own part of it: its places and boss arena (ReefPlaces), where she starts and lands (Start, Landing), and the
/// sim's window, filled from the density at her plane (Fill). Pure: any thread.
/// </summary>
public sealed class OpenSea
{
    /// <summary>The sim's window moves on in steps of this many metres (a template level's cell).</summary>
    public const int Cell = CaveTemplates.Cell;

    /// <summary>
    /// Which kinds of place lie in the sea, and about how rare each is (ReefPlaces rolls each region for each kind at
    /// 4 / OnceIn).
    /// </summary>
    public static readonly IReadOnlyList<PlaceRule> PlaceRules = new PlaceRule[]
    {
        new(PoiKind.Shop, 8, 0),
        new(PoiKind.TreasureCave, 8, 1),
        new(PoiKind.ShellCache, 9, 2),
        new(PoiKind.Relic, 35, 5),
    };

    /// <summary>One kind of place's rule (see PlaceRules).</summary>
    public sealed record PlaceRule(PoiKind Kind, int OnceIn, ulong Salt);

    /// <summary>The window's height on rock (a wall over her plane).</summary>
    public const float Top = 3f;
    /// <summary>How much of the sea is rock (over many seeds): the field's calibrated cutoff.</summary>
    const double RockFraction = 0.34;

    public readonly ulong Seed;
    public readonly OctoShoots.Core.Run.Biome Biome;
    /// <summary>The reef's seed, and this level's slice of it.</summary>
    public readonly ulong ReefSeed;
    public readonly int Slice;
    public FiniteReef? Finite { get; }
    public IReadOnlyList<Vector2> DiveSites => Finite?.DiveSites(Slice) ?? Array.Empty<Vector2>();
    public Vector2? BossCenter => Finite is not null && Slice == Crossover.FinalDepth ? Finite.Boss : null;
    readonly double _cutoff;
    readonly bool _barren;

    /// <param name="reef">The reef's own seed (the run's: every level's reef one volume), its own seed if none.</param>
    /// <param name="slice">Which slice of that volume this level's reef is (her plane at ReefField y slice × Steps).</param>
    /// <param name="arena">Whether its slice holds a boss arena (ReefPlaces.Arena).</param>
    /// <param name="finite">The run's planned volume. Older runs can still use their original reef field.</param>
    public OpenSea(ulong seed, Biome biome, ulong? reef = null, int slice = 0, bool arena = true, bool barren = false, FiniteReef? finite = null)
    {
        Seed = seed;
        Biome = biome;
        ReefSeed = reef ?? seed;
        Slice = slice;
        Finite = finite;
        _barren = barren;
        if (finite is not null)
        {
            if (slice is < 1 or > Crossover.FinalDepth) throw new ArgumentOutOfRangeException(nameof(slice));
            Places = new ReefPlaces(finite.Places(slice), finite.Arena(slice));
            return;
        }
        _cutoff = ReefField.Cutoff(ReefField.Calibration((long)ReefSeed), RockFraction);
        Places = new ReefPlaces(seed, (long)ReefSeed, slice, _cutoff, arena);
    }

    /// <summary>How far (metres) a dive's landing may lie from where she dives (she drifts there during the sweep).</summary>
    public const float DiveReach = 12f;

    const int DiveCells = (int)(DiveReach / ReefField.Cell);
    /// <summary>How near Clementine must swim to a planned shaft before diving, in metres: its whole funnel (0.246.0; 2 m
    /// before, a third of the funnel drawn round it).</summary>
    public const float ShaftUseRadius = 6f;

    /// <summary>
    /// Whether she may dive at a point (sea metres): her landing (Landing's first, narrowest search, cheap enough for
    /// every frame) lies within DiveReach. (The next slice merely open under her is not enough: its nearest landing can
    /// lie farther.)
    /// </summary>
    public bool CanDive(Vector2 p) => DiveLanding(p) is not null;

    /// <summary>Her landing from a point if she may dive there (CanDive), else null: the very spot Landing gives.</summary>
    public Vector2? DiveLanding(Vector2 p)
    {
        if (Finite is not null)
            return NearestDive(p) is { } shaft && Vector2.DistanceSquared(shaft, p) <= ShaftUseRadius * ShaftUseRadius ? shaft : null;
        return ReefPlaces.Reachable(p, (long)ReefSeed, Slice + 1, _cutoff, DiveCells, arena: ArenaBelow) is { } at
            && Vector2.Distance(at, p) <= DiveReach ? at : null;
    }

    public Vector2? NearestDive(Vector2 p)
    {
        Vector2? nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var shaft in DiveSites)
        {
            float next = Vector2.DistanceSquared(p, shaft);
            if (next >= distance) continue;
            nearest = shaft;
            distance = next;
        }
        return nearest;
    }

    /// <summary>The reef's calibrated cutoff (the field past it is rock), and this level's places and arena on its slice.</summary>
    public double Cutoff => _cutoff;
    public readonly ReefPlaces Places;
    /// <summary>This level's boss arena (null on a level without one).</summary>
    public ReefArena? Arena => Places.Arena;

    /// <summary>Her start near a point: the nearest diveable water its own water reaches at her plane (ReefPlaces.Settle).</summary>
    public Vector2 Start(Vector2 near)
    {
        if (Finite is not { } finite)
            return ReefPlaces.Settle(near, (long)ReefSeed, Slice, _cutoff, arena: _barren ? null : ReefPlaces.ArenaOf((long)ReefSeed, Slice, _cutoff));
        if (Slice > 1)
            foreach (var arrival in finite.DiveSites(Slice - 1))
                if (Vector2.DistanceSquared(near, arrival) < 0.01f) return arrival;
        return finite.Start(Slice);
    }

    /// <summary>Where a dive from a point lands: as Start, on the level below, its search begun within DiveReach (as CanDive's).</summary>
    public Vector2 Landing(Vector2 from) => Finite is not null ? NearestDive(from) ?? from
        : ReefPlaces.Settle(from, (long)ReefSeed, Slice + 1, _cutoff, DiveCells, ArenaBelow);

    public Biome BiomeAt(Vector2 p) => Finite?.BiomeAt(p, Slice) ?? Biome;
    public BiomeBlend? BiomeBlendAt(Vector2 p) => Finite?.BiomeBlendAt(p, Slice);

    /// <summary>The next slice's arena (whether or not its level has one: a landing keeps out of it all the same).</summary>
    ReefArena? ArenaBelow => Slice + 1 == OctoShoots.Core.Run.Crossover.ApproachDepth ? null : ReefPlaces.ArenaOf((long)ReefSeed, Slice + 1, _cutoff);

    /// <summary>
    /// Which of <paramref name="ways"/> ways down (a fork to the biomes below) a dive from a point (sea metres) takes: the
    /// sea round the slice's origin cut into that many equal sectors, turned by an angle seeded by the reef and the slice.
    /// </summary>
    public int WayDown(Vector2 p, int ways)
    {
        if (ways <= 1) return 0;
        float a = MathF.Atan2(p.Y, p.X) - ForkBearing;
        a = (a % MathF.Tau + MathF.Tau) % MathF.Tau;
        return Math.Min(ways - 1, (int)(a / (MathF.Tau / ways)));
    }

    public float ForkBearing => new Rng(ReefSeed ^ ((ulong)(uint)Slice * 0x9E3779B97F4A7C15UL) ^ 0x5EC7095UL).Range(0f, MathF.Tau);

    public IReadOnlyList<ReefField.Nudge> Nudges(long x, long z, long reach) =>
        Finite is not null || _barren ? Array.Empty<ReefField.Nudge>() : Places.Nudges(x, z, reach);

    public ReefTile BuildTile(int tx, int tz, int band, float[]? above = null, float[]? below = null) =>
        ReefMesher.Build(tx, tz, band, (long)ReefSeed, _cutoff, Nudges((long)tx * ReefField.TileCells, (long)tz * ReefField.TileCells, 1), above, below, Finite);

    static int FloorDiv(int v, int by) => v >= 0 ? v / by : -((-v + by - 1) / by);

    // ───────────────────────── a window of the sea for the sim ─────────────────────────

    /// <summary>
    /// The sea as a level's map round a point (its window: <paramref name="origin"/> its corner, in whole metres), from
    /// the reef volume at her plane: each 1 m sample interpolated over the lattice's tetrahedra (ReefMesher.Interpolate),
    /// rock a wall (Top), water just under her plane where the plane a step down is rock there, else deeper. With
    /// <paramref name="only"/> (a tile of her band, just built), only the samples in that tile are filled, from its
    /// density; else every tile of the window is filled, from the tile <paramref name="tiles"/> gives for it or, where it
    /// gives none, from the field. Shaft eligibility and landings come from the sea's world coordinates.
    /// </summary>
    public void Fill(LevelMap map, Vector2 origin, ReefTile? only = null, Func<int, int, ReefTile?>? tiles = null)
    {
        const int Cells = ReefField.TileCells, Tile = (int)ReefField.Tile;
        map.Reef = Finite;
        map.ReefBand = Slice;
        map.SeaOrigin = origin;
        int n = map.Samples, ox = (int)origin.X, oy = (int)origin.Y;
        if (only is null) map.Kelp.Clear();
        for (int tz = FloorDiv(oy, Tile); tz <= FloorDiv(oy + n - 1, Tile); tz++)
        for (int tx = FloorDiv(ox, Tile); tx <= FloorDiv(ox + n - 1, Tile); tx++)
        {
            if (only is not null && (only.X, only.Z) != (tx, tz)) continue;
            var tile = only ?? tiles?.Invoke(tx, tz);
            var density = tile?.Density ?? PlaneDensity(tx, tz);
            int x0 = Math.Max(tx * Tile, ox), x1 = Math.Min(tx * Tile + Tile, ox + n), y0 = Math.Max(tz * Tile, oy), y1 = Math.Min(tz * Tile + Tile, oy + n);
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                var g = new Vector3(x / 2f - tx * Cells, 0f, y / 2f - tz * Cells);
                map.Heights[(y - oy) * n + x - ox] = ReefMesher.Interpolate(density, g) >= 0f ? Top
                    : ReefMesher.Interpolate(density, g + Vector3.UnitY) >= 0f ? -0.3f : -2.3f;
            }
        }
        // The simulation's template shafts stay off the map. The sea handles dives in world coordinates.
        map.Holes.Clear();
        map.Shaft = new Shaft(new Vector2(-100f, -100f), Vector2.UnitX, 0.01f, 0.01f);
    }

    /// <summary>A tile's field at her plane and the one a step down (as ReefTile.Density holds them, the places' nudges in).</summary>
    float[] PlaneDensity(int tx, int tz)
    {
        const int Cells = ReefField.TileCells;
        long x0 = (long)tx * Cells, z0 = (long)tz * Cells, y0 = (long)Slice * ReefField.Steps;
        var density = new float[ReefMesher.Points];
        var patches = Finite is null ? ReefField.Patches(x0, z0, y0, (long)ReefSeed, 1) : null;
        var nudges = Nudges(x0, z0, 1);
        for (int y = 0; y <= 1; y++)
        for (int j = 0; j <= Cells; j++)
        for (int i = 0; i <= Cells; i++)
            density[ReefMesher.Index(i, j, y)] = Finite is { } finite ? finite.Sample(x0 + i, z0 + j, y0 + y)
                : ReefField.Sample(x0 + i, z0 + j, y0 + y, (long)ReefSeed, _cutoff, nudges, patches);
        return density;
    }

    // ───────────────────────── helpers ─────────────────────────

    internal static float Unit(ulong h) => (h >> 40) * (1f / 16777216f);

    internal static ulong Mix(ulong seed, params ulong[] parts)
    {
        ulong h = seed ^ 0x9E3779B97F4A7C15UL;
        foreach (var p in parts)
        {
            h ^= p + 0x9E3779B97F4A7C15UL + (h << 6) + (h >> 2);
            h ^= h >> 31;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 29;
        }
        return h;
    }
}
