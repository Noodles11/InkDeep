using System;
using System.Collections.Generic;
using System.Linq;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;
using Vector2 = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The ground the reef's decoration grows on (LevelView's flora, BiomePropView's things): a template level's square, or
/// an open level's tile (in sea metres, so it grows the same on every visit and meets its neighbours'). Pure: any thread.
/// </summary>
internal sealed class DecorGround
{
    public required Func<Vector2, float> Height;
    /// <summary>No decoration within this margin of here (a shaft or a hole; a sealed wall).</summary>
    public required Func<Vector2, float, bool> Blocked;
    /// <summary>The places (and her start) things keep off: where, and how far.</summary>
    public required List<(Vector2 At, float Radius)> Places;
    public Vector2 Lo, Hi;
    /// <summary>Its own seed (each scatter mixes in its own).</summary>
    public uint Salt;
    public Biome Biome;
    public BiomeLayout? Habitats;
    public int Band;

    public BiomeDecoration? DecorationAt(Vector2 point, float blendRoll, float kindRoll)
    {
        if (Habitats is not { } layout)
            return Biome switch
            {
                Biome.Shipwreck => BiomeDecoration.ShipTimbers,
                Biome.SunkenRuins or Biome.DrownedTemple or Biome.Atlantis => BiomeDecoration.RuinPillars,
                _ => null,
            };
        var blend = layout.At(point, Band);
        var pool = (blendRoll < blend.SecondWeight ? blend.Second : blend.First).Decoration;
        float weight = 0f;
        foreach (var item in pool) weight += item.Weight;
        float pick = kindRoll * weight;
        foreach (var item in pool)
        {
            pick -= item.Weight;
            if (pick < 0f) return item.Kind;
        }
        return pool.Count == 0 ? null : pool[^1].Kind;
    }

    public Vector2 Gradient(Vector2 p)
    {
        const float e = 0.5f;
        return new Vector2(Height(p + new Vector2(e, 0f)) - Height(p - new Vector2(e, 0f)), Height(p + new Vector2(0f, e)) - Height(p - new Vector2(0f, e))) / (2f * e);
    }

    /// <summary>The same ground, with its decoration kept only where keep holds.</summary>
    public DecorGround Keeping(Func<Vector2, bool> keep)
    {
        var blocked = Blocked;
        return new DecorGround { Height = Height, Blocked = (p, m) => !keep(p) || blocked(p, m), Places = Places, Lo = Lo, Hi = Hi, Salt = Salt, Biome = Biome, Habitats = Habitats, Band = Band };
    }

    /// <summary>The same ground with another height (the surface read exactly where a thing stands).</summary>
    public DecorGround WithHeight(Func<Vector2, float> height) =>
        new() { Height = height, Blocked = Blocked, Places = Places, Lo = Lo, Hi = Hi, Salt = Salt, Biome = Biome, Habitats = Habitats, Band = Band };

    public bool NearPlace(Vector2 p, float more) => Places.Exists(q => Vector2.Distance(q.At, p) < q.Radius + more);

    /// <summary>A level's square: inside its rim, off its shafts (and a boss level's rift), its POIs its places.</summary>
    public static DecorGround Of(LevelMap map) => new()
    {
        Height = map.HeightAt,
        Blocked = (p, m) => map.InShaft(p, m) || map.HasBoss && Vector2.Distance(p, map.Exit.Position) < map.Exit.Radius * 0.6f,
        Places = map.Pois.ConvertAll(q => (q.Position, q.Radius)),
        Lo = new Vector2(LevelMap.RimWidth + 1f),
        Hi = new Vector2(map.Size - LevelMap.RimWidth - 1f),
        Salt = unchecked((uint)(map.Seed ^ (map.Seed >> 32)) ^ (uint)(map.Level * 7919 + map.Depth * 104729 + map.Cycle * 15485863 + map.Id.Branch * 977)),
        Biome = map.Templated ? map.Biome : Biome.SunlitReef,
    };

    /// <summary>How steeply the ground rises with the volume's density at her plane (metres a unit), and its least and most height.</summary>
    const float TileRise = 12f, TileLow = -2.3f, TileHigh = 3f;

    /// <summary>
    /// An open level's tile (of her band) at her plane: its ground the reef volume's density there, risen into a wall
    /// where it is rock (as the sim's window, OpenSea.Fill, but smooth). For the flora on the walls where they break her plane.
    /// </summary>
    public static DecorGround Plane(OpenSea sea, ReefTile t)
    {
        var min = new Vector2(t.X, t.Z) * ReefField.Tile;
        return Tile(sea, t, p =>
        {
            var g = new System.Numerics.Vector3(Math.Clamp((p.X - min.X) / ReefField.Cell, 0f, ReefField.TileCells), 0f, Math.Clamp((p.Y - min.Y) / ReefField.Cell, 0f, ReefField.TileCells));
            return Math.Clamp(ReefMesher.Interpolate(t.Density, g) * TileRise, TileLow, TileHigh);
        });
    }

    /// <summary>An open tile's surface heights' spacing (metres), and how many of them reach past its edges (the lattice's halo).</summary>
    const float Sample = 0.5f;
    const int Reach = 4;

    /// <summary>
    /// An open level's tile (of her band): its ground the reef's surface as the camera sees it, sampled every half metre:
    /// the rock's top below her plane (ReefSurface.Height); where her plane is rock, the wall's top (ReefSurface.WallTop,
    /// from <paramref name="above"/>, the band above's lattice), or <paramref name="cap"/> where the rock reaches the view's
    /// cap (ReefSurface.Top with no band above); off the boss arena's disc, the places in it its places.
    /// </summary>
    public static DecorGround Of(OpenSea sea, ReefTile t, float[]? above = null, float cap = 0f)
    {
        var min = new Vector2(t.X, t.Z) * ReefField.Tile;
        const int n = (int)(ReefField.Tile / Sample) + 2 * Reach + 1;
        var heights = new float[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                heights[j * n + i] = ReefSurface.Seen(t.Density, above, (i - Reach) * Sample, (j - Reach) * Sample, cap);
        return Tile(sea, t, p => Bilinear(heights, n, (p - min) / Sample + new Vector2(Reach)));
    }

    /// <summary>A square grid of n by n values read between its points (q in grid units, held inside it).</summary>
    static float Bilinear(float[] grid, int n, Vector2 q)
    {
        q = Vector2.Clamp(q, Vector2.Zero, new Vector2(n - 1.001f));
        int i = (int)q.X, j = (int)q.Y;
        float fx = q.X - i, fy = q.Y - j;
        float Row(int r) => grid[r * n + i] * (1f - fx) + grid[r * n + i + 1] * fx;
        return Row(j) * (1f - fy) + Row(j + 1) * fy;
    }

    internal static DecorGround Tile(OpenSea sea, ReefTile t, Func<Vector2, float> height)
    {
        var min = new Vector2(t.X, t.Z) * ReefField.Tile;
        var max = min + new Vector2(ReefField.Tile);
        var arena = sea.Arena;
        var places = sea.Places.In(min - new Vector2(8f), max + new Vector2(8f)).Select(q => (q.At, q.Radius)).ToList();
        if (sea.Finite is { } reef)
            foreach (var site in reef.BiomeLandmarks(t.Band))
                places.Add((site.At, site.Definition.Radius));
        return new DecorGround
        {
            Height = height,
            Blocked = (p, m) => arena is not null && Vector2.Distance(arena.At, p) < arena.Radius + m
                || sea.DiveSites.Any(at => Vector2.Distance(at, p) < OpenSea.ShaftUseRadius + 1f + m),
            Places = places,
            Lo = min,
            Hi = max,
            Salt = unchecked((uint)(sea.Seed ^ (sea.Seed >> 32))),
            Biome = sea.BiomeAt((min + max) * 0.5f),
            Habitats = sea.Finite?.Layout,
            Band = t.Band,
        };
    }

    /// <summary>
    /// The same ground read against its own floor nearby (its height averaged within <paramref name="radius"/>), its rise
    /// over that floor scaled by <paramref name="scale"/>, less <paramref name="sink"/>: the scatters' thresholds, made for
    /// a template level's floor just under her plane, find an open level's rock tops and walls' feet at any depth. What
    /// grows on it is set back on the true ground (lifted by the true height less this one where it stands).
    /// </summary>
    public DecorGround Relative(float radius, float scale, float sink)
    {
        const float step = 2f;
        var lo = Lo - new Vector2(radius + 2f * step);
        int n = (int)MathF.Ceiling((Hi.X - Lo.X + 2f * radius + 4f * step) / step) + 1, r = (int)MathF.Round(radius / step);
        var raw = new float[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                // (A wall counts as her plane's rock, not its top: the floor by a tall wall is not read as deep.)
                raw[j * n + i] = MathF.Min(Height(lo + new Vector2(i, j) * step), ReefSurface.Top);
        var floor = new float[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int count = 0;
                for (int b = Math.Max(0, j - r); b <= Math.Min(n - 1, j + r); b++)
                    for (int a = Math.Max(0, i - r); a <= Math.Min(n - 1, i + r); a++, count++)
                        sum += raw[b * n + a];
                floor[j * n + i] = sum / count;
            }
        var height = Height;
        return new DecorGround
        {
            Height = p => (height(p) - Bilinear(floor, n, (p - lo) / step)) * scale - sink,
            Blocked = Blocked, Places = Places, Lo = Lo, Hi = Hi, Salt = Salt, Biome = Biome,
            Habitats = Habitats, Band = Band,
        };
    }
}
