using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

public enum SeaRouteKind { Spring, GuardedPearl }

public readonly record struct SeaRoute(SeaRouteKind Kind, Vector2 At, float Floor);

/// <summary>Two leads laid in reachable water around the actual arrival, in the sea's fixed coordinates.</summary>
public static class SeaRoutes
{
    public static SeaRoute[] Choose(LevelMap map, Vector2 origin, Vector2 start, ulong seed,
        IReadOnlyList<ReefPlace> places, ReefArena? arena, bool guardedPearl = true)
    {
        bool InArena(Vector2 at) => arena is { } a && Vector2.DistanceSquared(at + origin, a.At) < (a.Radius + 5f) * (a.Radius + 5f);
        var distances = LevelValidator.Distances(map, start, clearance: 0.65f, blocked: InArena);
        var options = new List<(Vector2 At, float Distance, float Space)>();
        var rng = new Rng(seed ^ 0xA7C0A2UL);
        float heading = rng.Range(0f, MathF.Tau);
        var firstBearing = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        // Odd half-metres agree with the distance grid and stay off its cell boundaries.
        for (int z = 4; z < map.Size - 4; z += 2)
        for (int x = 4; x < map.Size - 4; x += 2)
        {
            var at = new Vector2(x + 0.5f, z + 0.5f);
            float distance = distances[z * map.Size + x];
            if (distance is < 9f or > 92f || Vector2.DistanceSquared(at, start) < 64f) continue;
            if (places.Any(p => Vector2.DistanceSquared(p.At, at + origin) < (p.Radius + 6f) * (p.Radius + 6f))) continue;
            float space = 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.Tau / 8f;
                if (map.IsOpen(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 3f)) space += 1f;
            }
            options.Add((at, distance, space));
        }
        if (options.Count == 0) return Array.Empty<SeaRoute>();
        var spring = options.MinBy(p => Score(p, firstBearing, 39f));
        if (!guardedPearl) return new[] { new SeaRoute(SeaRouteKind.Spring, spring.At + origin, map.HeightAt(spring.At)) };
        var routes = new List<SeaRoute> { new(SeaRouteKind.Spring, spring.At + origin, map.HeightAt(spring.At)) };
        var opposite = -Vector2.Normalize(spring.At - start);
        var pearl = options.Where(p => Vector2.DistanceSquared(p.At, spring.At) >= 12f * 12f)
            .OrderBy(p => Score(p, opposite, 60f)).Select(p => (Vector2?)p.At).FirstOrDefault();
        if (pearl is { } atPearl) routes.Add(new SeaRoute(SeaRouteKind.GuardedPearl, atPearl + origin, map.HeightAt(atPearl)));
        return routes.ToArray();

        float Score((Vector2 At, float Distance, float Space) p, Vector2 bearing, float target) =>
            MathF.Abs(p.Distance - target) - p.Space * 3f - Vector2.Dot(Vector2.Normalize(p.At - start), bearing) * 17f;
    }
}
