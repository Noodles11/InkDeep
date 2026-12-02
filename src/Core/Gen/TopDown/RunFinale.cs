using System;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Gen.TopDown;

public static class RunFinale
{
    public const float DiveBands = 3f;
    public const float Drop = DiveBands * ReefField.Band;
    public const float Radius = 27f, Floor = -2.4f;

    public static LevelMap Arena(SeedCode seed)
    {
        var id = Crossover.FinalReef;
        var map = new LevelMap(72)
        {
            Id = id, Seed = seed.Value, HasBoss = true, FinalArena = true,
            Biome = Biomes.Of(id), Menace = LevelPlan.MenaceOf(id),
            Shaft = new Shaft(new Vector2(-100f), Vector2.UnitX, 0.01f, 0.01f),
        };
        var centre = new Vector2(map.Size / 2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = centre + Vector2.UnitY * 23f, Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = centre, Radius = Radius });
        for (int z = 0; z < map.Samples; z++)
        for (int x = 0; x < map.Samples; x++)
        {
            var offset = new Vector2(x, z) - centre;
            float angle = MathF.Atan2(offset.Y, offset.X);
            float rim = Radius + 0.7f * MathF.Sin(5f * angle) + 0.45f * MathF.Cos(9f * angle);
            float wall = Math.Clamp((offset.Length() - rim + 1.1f) / 3.2f, 0f, 1f);
            map.Heights[z * map.Samples + x] = Floor + (7f - Floor) * wall * wall;
        }
        return map;
    }
}
