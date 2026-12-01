using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// An open level (docs/GAME.md §5, Open levels): one slice of the run's reef volume (ReefField, the Reef Survey
/// prototype's field), endless round her, meshed tile by tile as she swims (ReefMesher, streamed by the game). This is
/// the level's own part of it: its places and lair (ReefPlaces), where she starts and lands (Start, Landing), and the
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
        new(PoiKind.Shop, 8),
        new(PoiKind.TreasureCave, 8),
        new(PoiKind.ShellCache, 9),
        new(PoiKind.Shrine, 12),
        new(PoiKind.CrabDeal, 15),
        new(PoiKind.Relic, 35),
    };

    /// <summary>One kind of place's rule (see PlaceRules).</summary>
    public sealed record PlaceRule(PoiKind Kind, int OnceIn);

    /// <summary>The window's height on rock (a wall over her plane).</summary>
    const float Top = 3f;
    /// <summary>A hole: its opening, its slope, its sag at the rim, its lip.</summary>
    const float HoleOpening = 2.4f, HoleSlope = 3f, HoleSag = 1.2f, HoleLip = 1.4f;
    /// <summary>How much of the sea is rock (over many seeds): the field's calibrated cutoff.</summary>
    const double RockFraction = 0.34;

    public readonly ulong Seed;
    public readonly OctoShoots.Core.Run.Biome Biome;
    /// <summary>The reef's seed, and this level's slice of it.</summary>
    public readonly ulong ReefSeed;
    public readonly int Slice;
    readonly double _cutoff;

    /// <param name="reef">The reef's own seed (the run's: every level's reef one volume), its own seed if none.</param>
    /// <param name="slice">Which slice of that volume this level's reef is (her plane at ReefField y slice × Steps).</param>
    public OpenSea(ulong seed, OctoShoots.Core.Run.Biome biome, ulong? reef = null, int slice = 0)
    {
        Seed = seed;
        Biome = biome;
        ReefSeed = reef ?? seed;
        Slice = slice;
        _cutoff = ReefField.Cutoff(ReefField.Calibration((long)ReefSeed), RockFraction);
        Places = new ReefPlaces(seed, (long)ReefSeed, slice, _cutoff);
    }

    /// <summary>How far (metres) a dive's landing may lie from where she dives (she drifts there during the sweep).</summary>
    public const float DiveReach = 12f;

    const int DiveCells = (int)(DiveReach / ReefField.Cell);

    /// <summary>
    /// Whether she may dive at a point (sea metres): her landing (Landing's first, narrowest search, cheap enough for
    /// every frame) lies within DiveReach. (The next slice merely open under her is not enough: its nearest landing can
    /// lie farther.)
    /// </summary>
    public bool CanDive(Vector2 p) => DiveLanding(p) is not null;

    /// <summary>Her landing from a point if she may dive there (CanDive), else null: the very spot Landing gives.</summary>
    public Vector2? DiveLanding(Vector2 p) =>
        ReefPlaces.Reachable(p, (long)ReefSeed, Slice + 1, _cutoff, DiveCells) is { } at && Vector2.Distance(at, p) <= DiveReach ? at : null;

    /// <summary>The reef's calibrated cutoff (the field past it is rock), and this level's places and lair on its slice.</summary>
    public double Cutoff => _cutoff;
    public readonly ReefPlaces Places;

    /// <summary>Her start near a point: the nearest diveable water its own water reaches at her plane (ReefPlaces.Settle).</summary>
    public Vector2 Start(Vector2 near) => ReefPlaces.Settle(near, (long)ReefSeed, Slice, _cutoff);

    /// <summary>Where a dive from a point lands: as Start, on the level below, its search begun within DiveReach (as CanDive's).</summary>
    public Vector2 Landing(Vector2 from) => ReefPlaces.Settle(from, (long)ReefSeed, Slice + 1, _cutoff, DiveCells);

    static int FloorDiv(int v, int by) => v >= 0 ? v / by : -((-v + by - 1) / by);

    /// <summary>A hole down (as a template level's, TopDownGenerator.OpenHoles) dug in a grid of heights (row stride, its first sample at origin), only its samples in [i0, i1) × [j0, j1): the floor sags into it, its rim wavering, its lip rounding over into the drop.</summary>
    static void DigHole(float[] heights, int stride, Vector2 origin, Vector2 c, Rng rng, int i0, int j0, int i1, int j1)
    {
        float p1 = rng.Range(0f, MathF.Tau), p2 = rng.Range(0f, MathF.Tau), stretch = rng.Range(0.08f, 0.16f);
        float Rim(float a) => HoleOpening * (1f + stretch * MathF.Sin(2f * a + p1) + 0.07f * MathF.Sin(3f * a + p2));
        for (int j = j0; j < j1; j++)
        for (int i = i0; i < i1; i++)
        {
            int k = j * stride + i;
            float hgt = heights[k];
            if (hgt > 0f) continue;
            var d = origin + new Vector2(i, j) - c;
            float beyond = d.Length() - Rim(MathF.Atan2(d.Y, d.X));
            if (beyond > HoleSlope) continue;
            float sag = hgt - HoleSag * Square(1f - Smooth(0f, HoleSlope, beyond));
            float drop = 1f - Smooth(-HoleLip, 0.4f, beyond);
            heights[k] = MathF.Min(hgt, sag + (LevelMap.ShaftBottom + 0.8f - sag) * drop);
        }
    }

    // ───────────────────────── a window of the sea for the sim ─────────────────────────

    /// <summary>
    /// The sea as a level's map round a point (its window: <paramref name="origin"/> its corner, in whole metres), from
    /// the reef volume at her plane: each 1 m sample interpolated over the lattice's tetrahedra (ReefMesher.Interpolate),
    /// rock a wall (Top), water just under her plane where the plane a step down is rock there, else deeper; the lair's
    /// hole dug in it. With <paramref name="only"/> (a tile of her band, just built), only the samples in that tile are
    /// filled, from its density; else every tile of the window is filled, from the tile
    /// <paramref name="tiles"/> gives for it or, where it gives none, from the field. The holes
    /// are always taken afresh.
    /// </summary>
    public void Fill(LevelMap map, Vector2 origin, ReefTile? only = null, Func<int, int, ReefTile?>? tiles = null)
    {
        const int Cells = ReefField.TileCells, Tile = (int)ReefField.Tile;
        int n = map.Samples, ox = (int)origin.X, oy = (int)origin.Y;
        var lair = Places.Lair.At;
        bool lairIn = lair.X - ox is > 4f and < LevelMap.Seeded - 4f && lair.Y - oy is > 4f and < LevelMap.Seeded - 4f;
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
            if (lairIn) DigHole(map.Heights, n, new Vector2(ox, oy), lair, new Rng(Mix(Seed, 0x1A13)), x0 - ox, y0 - oy, x1 - ox, y1 - oy);
        }
        map.Holes.Clear();
        if (lairIn) map.Holes.Add(new MapHole { Shaft = new Shaft(lair - origin, Vector2.UnitX, 3f, 3f), Kind = OctoShoots.Core.Run.ReefKind.Boss });
        map.Shaft = map.Holes.Count > 0 ? map.Holes[0].Shaft : new Shaft(new Vector2(-100f, -100f), Vector2.UnitX, 0.01f, 0.01f);
    }

    /// <summary>A tile's field at her plane and the one a step down (as ReefTile.Density holds them, the places' nudges in).</summary>
    float[] PlaneDensity(int tx, int tz)
    {
        const int Cells = ReefField.TileCells;
        long x0 = (long)tx * Cells, z0 = (long)tz * Cells, y0 = (long)Slice * ReefField.Steps;
        var density = new float[ReefMesher.Points];
        var patches = ReefField.Patches(x0, z0, y0, (long)ReefSeed, 1);
        var nudges = Places.Nudges(x0, z0, 1);
        for (int y = 0; y <= 1; y++)
        for (int j = 0; j <= Cells; j++)
        for (int i = 0; i <= Cells; i++)
            density[ReefMesher.Index(i, j, y)] = ReefField.Sample(x0 + i, z0 + j, y0 + y, (long)ReefSeed, _cutoff, nudges, patches);
        return density;
    }

    // ───────────────────────── helpers ─────────────────────────

    static float Smooth(float a, float b, float x) => MathUtil.Smoothstep(MathUtil.Clamp01((x - a) / (b - a)));
    static float Square(float x) => x * x;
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
