using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Plane;

namespace InkDeep.Core.Gen.TopDown;

public enum SeaRouteKind { Spring, GuardedPearl, CrabDeal }

public readonly record struct SeaRoute(SeaRouteKind Kind, Vector2 At, float Floor);

/// <summary>Places laid in reachable water around the actual arrival, in the sea's fixed coordinates.</summary>
public static class SeaRoutes
{
    public static SeaRoute[] Choose(LevelMap map, Vector2 origin, Vector2 start, ulong seed,
        IReadOnlyList<ReefPlace> places, ReefArena? arena, bool crabDeal = false, bool guardedPearl = true, Vector2? spring = null)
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
        var routes = new List<SeaRoute>();
        // Every level's one spring (0.288.0): (0.420.0) a reef level's in its own cave (FiniteReef.Well); else, a tight
        // arrival still has it, in the reachable water nearest a 39 m swim.
        var springAt = spring - origin ?? (options.Count > 0 ? options.MinBy(p => Score(p, firstBearing, 39f)).At
            : Reachable().Where(p => p.Distance > 0f).OrderBy(p => MathF.Abs(p.Distance - 39f)).Select(p => (Vector2?)p.At).FirstOrDefault() ?? start);
        Add(SeaRouteKind.Spring, springAt);
        var opposite = springAt == start ? -firstBearing : -Vector2.Normalize(springAt - start);
        // (A seeded reef keeps its own guarded pearl: then none is laid here.)
        if (guardedPearl)
        {
            var pearl = options.Where(p => Apart(p.At, 12f))
                .OrderBy(p => Score(p, opposite, 60f)).Select(p => (Vector2?)p.At).FirstOrDefault();
            // A tight arrival can rule out the preferred spacing. Keep the pearl in reachable water anyway.
            Add(SeaRouteKind.GuardedPearl, pearl ?? Reachable().Where(p => Apart(p.At, 4f))
                .OrderBy(p => MathF.Abs(p.Distance - 20f)).Select(p => (Vector2?)p.At).FirstOrDefault() ?? start);
        }
        if (crabDeal)
        {
            var bearing = new Vector2(-opposite.Y, opposite.X);
            bool Room(Vector2 at) =>
                map.IsOpen(at - Vector2.UnitX * CrabTuning.Slot) &&
                map.IsOpen(at + Vector2.UnitX * CrabTuning.Slot) &&
                map.IsOpen(at - Vector2.UnitY * CrabTuning.Back);
            var crab = options.Where(p => Apart(p.At, 12f) && Room(p.At))
                .OrderBy(p => Score(p, bearing, 48f)).Select(p => (Vector2?)p.At).FirstOrDefault()
                ?? Reachable().Where(p => Apart(p.At, 6f) && Room(p.At))
                .OrderBy(p => MathF.Abs(p.Distance - 24f)).Select(p => (Vector2?)p.At).FirstOrDefault();
            if (crab is { } at) Add(SeaRouteKind.CrabDeal, at);
        }
        return routes.ToArray();

        void Add(SeaRouteKind kind, Vector2 at) => routes.Add(new SeaRoute(kind, at + origin, map.HeightAt(at)));

        bool Apart(Vector2 at, float gap) => routes.All(r => Vector2.DistanceSquared(r.At, at + origin) >= gap * gap);

        IEnumerable<(Vector2 At, float Distance)> Reachable()
        {
            for (int z = 2; z < map.Size - 2; z++)
            for (int x = 2; x < map.Size - 2; x++)
            {
                float distance = distances[z * map.Size + x];
                if (float.IsFinite(distance)) yield return (new Vector2(x + 0.5f, z + 0.5f), distance);
            }
        }

        float Score((Vector2 At, float Distance, float Space) p, Vector2 bearing, float target) =>
            MathF.Abs(p.Distance - target) - p.Space * 3f - Vector2.Dot(Vector2.Normalize(p.At - start), bearing) * 17f;
    }
}
