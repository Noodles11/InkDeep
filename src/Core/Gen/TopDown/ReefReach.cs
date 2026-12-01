using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// Keeps Clementine out of closed pockets of water: from a point, floods the 2 m water lattice and finds the nearest
/// diveable cell that open water connects to.
/// </summary>
public static class ReefReach
{
    /// <summary>
    /// The centre (sea metres) of the nearest diveable cell reachable through water from the cell of
    /// <paramref name="from"/>, or null when none lies within <paramref name="reach"/> cells. Water components are
    /// tried nearest first (the start cell's own, or when it is rock or a dead pocket, the next nearest outside those
    /// already flooded), each flooded 4-neighbour within the square of <paramref name="reach"/> cells round the start
    /// cell. Cell (x, z) covers sea metres [2x, 2x+2). The caller's <paramref name="diveable"/> holds any clearance.
    /// </summary>
    public static Vector2? Nearest(Vector2 from, Func<long, long, bool> water, Func<long, long, bool> diveable, int reach = 48)
    {
        long fx = (long)Math.Floor(from.X / ReefField.Cell), fz = (long)Math.Floor(from.Y / ReefField.Cell);
        var starts = new List<(long x, long z)>();
        for (long z = fz - reach; z <= fz + reach; z++)
            for (long x = fx - reach; x <= fx + reach; x++)
                if (water(x, z)) starts.Add((x, z));
        starts.Sort((a, b) => Dist2(a.x, a.z, fx, fz).CompareTo(Dist2(b.x, b.z, fx, fz)));

        var seen = new HashSet<(long, long)>();
        var queue = new Queue<(long x, long z)>();
        foreach (var start in starts)
        {
            if (!seen.Add(start)) continue;
            queue.Enqueue(start);
            Vector2? best = null;
            float bestD = float.MaxValue;
            while (queue.Count > 0)
            {
                var (x, z) = queue.Dequeue();
                if (diveable(x, z))
                {
                    var c = new Vector2((x + 0.5f) * ReefField.Cell, (z + 0.5f) * ReefField.Cell);
                    float d = Vector2.DistanceSquared(c, from);
                    if (d < bestD) { bestD = d; best = c; }
                }
                foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                    if (Math.Abs(nx - fx) <= reach && Math.Abs(nz - fz) <= reach && water(nx, nz) && seen.Add((nx, nz)))
                        queue.Enqueue((nx, nz));
            }
            if (best != null) return best;
        }
        return null;
    }

    static long Dist2(long x, long z, long fx, long fz) => (x - fx) * (x - fx) + (z - fz) * (z - fz);
}
