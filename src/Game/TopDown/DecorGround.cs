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

    public Vector2 Gradient(Vector2 p)
    {
        const float e = 0.5f;
        return new Vector2(Height(p + new Vector2(e, 0f)) - Height(p - new Vector2(e, 0f)), Height(p + new Vector2(0f, e)) - Height(p - new Vector2(0f, e))) / (2f * e);
    }

    /// <summary>The same ground, with its decoration kept only where keep holds.</summary>
    public DecorGround Keeping(Func<Vector2, bool> keep)
    {
        var blocked = Blocked;
        return new DecorGround { Height = Height, Blocked = (p, m) => !keep(p) || blocked(p, m), Places = Places, Lo = Lo, Hi = Hi, Salt = Salt, Biome = Biome };
    }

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
    /// An open level's tile (of her band): its ground the reef volume's density at her plane, risen into a wall where it
    /// is rock (as the sim's window, OpenSea.Fill, but smooth), off the boss arena's disc, the places in it its places.
    /// </summary>
    public static DecorGround Of(OpenSea sea, ReefTile t)
    {
        var min = new Vector2(t.X, t.Z) * ReefField.Tile;
        var max = min + new Vector2(ReefField.Tile);
        float Height(Vector2 p)
        {
            var g = new System.Numerics.Vector3(Math.Clamp((p.X - min.X) / ReefField.Cell, 0f, ReefField.TileCells), 0f, Math.Clamp((p.Y - min.Y) / ReefField.Cell, 0f, ReefField.TileCells));
            return Math.Clamp(ReefMesher.Interpolate(t.Density, g) * TileRise, TileLow, TileHigh);
        }
        var arena = sea.Arena;
        return new DecorGround
        {
            Height = Height,
            Blocked = (p, m) => arena is not null && Vector2.Distance(arena.At, p) < arena.Radius + m,
            Places = sea.Places.In(min - new Vector2(8f), max + new Vector2(8f)).Select(q => (q.At, q.Radius)).ToList(),
            Lo = min,
            Hi = max,
            Salt = unchecked((uint)(sea.Seed ^ (sea.Seed >> 32))),
            Biome = sea.Biome,
        };
    }
}
