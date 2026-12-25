using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;

namespace InkDeep.Core.Plane;

/// <summary>
/// A level's loose lumens (0.256.0): the reef is made whole as the dive starts, so as she lands each level lays out a
/// fixed set of lone lumens through the water she can reach (more the deeper; a whole run's add up to RunWorth, 1.5
/// lumens, beside her own 0.5 and creatures' drops), kept for the whole level: the window brings in
/// those it covers and lets go of those it leaves, which wait where they were. The exit funnel shows how many are still
/// trapped; gathering all of them earns shells on the next level (TopDownMain). Creatures' drops are not among them.
/// </summary>
public static class LevelLumenTuning
{
    /// <summary>A level's loose lumens: Base + depth; all of a run's (Depths 1 to the approach) worth RunWorth together, shared evenly.</summary>
    public const int Base = 3;
    public const float RunWorth = 1.5f;
    /// <summary>Shells for gathering all of a level's, paid on the next level: RewardBase + RewardPerDepth × depth.</summary>
    public const int RewardBase = 10, RewardPerDepth = 5;
    /// <summary>None this close to her landing, nor to another (m), so they are spread through the level.</summary>
    public const float FromStart = 8f, Apart = 16f;

    public static int Count(int depth) => Base + Math.Max(1, depth);
    /// <summary>What each loose lumen is worth: the run's RunWorth over all of its levels' (85 of them, ≈0.018 each).</summary>
    public static readonly float Each = RunWorth / Enumerable.Range(1, InkDeep.Core.Run.Crossover.ApproachDepth).Sum(Count);
    public static int Reward(int depth) => RewardBase + RewardPerDepth * Math.Max(1, depth);
}

/// <summary>One of a level's loose lumens: where it lies in the sea, its worth, and whether it is gathered (or drunk), or out in the window now.</summary>
public sealed class PlannedLumen
{
    public Vector2 At;
    public float Worth;
    public bool Done, Live, Passed;
}

public sealed partial class PlaneWorld
{
    readonly List<PlannedLumen> _plannedLumens = new();
    public int PlannedLumens => _plannedLumens.Count;
    public IReadOnlyList<PlannedLumen> LevelLumens => _plannedLumens;
    /// <summary>Of the level's loose lumens, those not yet gathered (none drunk by a creature count).</summary>
    public int TrappedLumens => _plannedLumens.Count(p => !p.Done);

    /// <summary>Lays out the level's loose lumens through the reef water reachable from her landing (only on the reef's levels).</summary>
    void PlanLevelLumens()
    {
        if (Map.FinalArena) return;
        var spots = ReachableReefSpots(LevelLumenTuning.FromStart);
        if (spots.Count == 0) return;
        var rng = SpeckRng.Stream("level lumens");
        int want = LevelLumenTuning.Count(Map.Depth);
        // Lone ones, kept apart where the water allows (the spacing gives way after many tries, so the count always holds).
        for (int tries = 0; _plannedLumens.Count < want; tries++)
        {
            var at = spots[rng.Int(spots.Count)];
            if (tries < 400 && _plannedLumens.Exists(p => Vector2.Distance(p.At, at) < LevelLumenTuning.Apart)) continue;
            _plannedLumens.Add(new PlannedLumen { At = at, Worth = LevelLumenTuning.Each });
        }
    }

    /// <summary>
    /// The middles of the reef's open water cells on her band she can reach from her landing (a flood from it), at least
    /// <paramref name="fromStart"/> from it and outside a secret chamber, in the sea's metres (none off the reef).
    /// </summary>
    List<Vector2> ReachableReefSpots(float fromStart)
    {
        if (Map.Reef is not { } reef) return new();
        long y = (long)Map.ReefBand * InkDeep.Core.Gen.TopDown.ReefField.Steps;
        const float Cell = InkDeep.Core.Gen.TopDown.ReefField.Cell;
        bool Water(int x, int z) => reef.Sample(x, z, y) < 0f;
        bool Clear(int x, int z) => Water(x, z) && Water(x + 1, z) && Water(x - 1, z) && Water(x, z + 1) && Water(x, z - 1);
        var start = Map.Start.Position + Map.SeaOrigin;
        var from = ((int)MathF.Floor(start.X / Cell), (int)MathF.Floor(start.Y / Cell));
        // The water she can reach: a flood over the band's water cells from her landing.
        var reached = new HashSet<(int, int)>();
        var open = new Queue<(int, int)>();
        if (Water(from.Item1, from.Item2)) { reached.Add(from); open.Enqueue(from); }
        while (open.Count > 0)
        {
            var (x, z) = open.Dequeue();
            foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                if (nx >= FiniteReef.MinCellX && nx <= FiniteReef.MaxCellX && nz >= FiniteReef.MinCellZ && nz <= FiniteReef.MaxCellZ
                    && Water(nx, nz) && reached.Add((nx, nz))) open.Enqueue((nx, nz));
        }
        return reached.Where(c => Clear(c.Item1, c.Item2)).Select(c => new Vector2(c.Item1 + 0.5f, c.Item2 + 0.5f) * Cell)
            .Where(at => Vector2.Distance(at, start) >= fromStart && Map.SecretChamber?.Reserves(at) != true).OrderBy(at => at.X).ThenBy(at => at.Y).ToList();
    }

    /// <summary>Brings into the window each of the level's loose lumens it now covers (one stuck in rock here is let go: it could never be gathered).</summary>
    public void SpawnPlannedLumens()
    {
        float lo = LevelMap.RimWidth + 0.5f, hi = Map.Size - lo;
        for (int i = 0; i < _plannedLumens.Count; i++)
        {
            var p = _plannedLumens[i];
            if (p.Done || p.Live) continue;
            var at = p.At - Map.SeaOrigin;
            if (at.X < lo || at.Y < lo || at.X > hi || at.Y > hi) continue;
            if (!Clear(at, SpeckTuning.Clearance))
            {
                Vector2? near = null;
                for (int k = 1; k <= 12 && near is null; k++)
                {
                    float a = k * 2.4f, r = 0.25f * k;
                    var q = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                    if (Clear(q, SpeckTuning.Clearance)) near = q;
                }
                if (near is not { } free) { p.Done = true; continue; }
                at = free;
            }
            var speck = AddSpeck(at, p.Worth, Vector2.Zero);
            speck.Plan = i;
            speck.Passed = p.Passed;
            p.Live = true;
        }
    }

    /// <summary>(0.427.0) The drops the window has left behind, where they lie in the sea.</summary>
    readonly List<LightSpeck> _leftSpecks = new();

    /// <summary>Brings back each drop left behind that the window covers again.</summary>
    void ReturnLeftSpecks()
    {
        for (int i = _leftSpecks.Count - 1; i >= 0; i--)
        {
            var s = _leftSpecks[i];
            var at = s.Position - Map.SeaOrigin;
            if (at.X < 0f || at.Y < 0f || at.X > Map.Size || at.Y > Map.Size) continue;
            _leftSpecks.RemoveAt(i);
            s.Position = s.Home = s.Light.Position = at;
            Lights.Add(s.Light);
            Specks.Add(s);
        }
    }

    /// <summary>The lumens she came by with no room for them and has not taken yet, in the sea's metres.</summary>
    public IEnumerable<Vector2> MarkedLumens()
    {
        foreach (var s in Specks) if (s.Passed && !s.Gone) yield return s.Position + Map.SeaOrigin;
        foreach (var s in _leftSpecks) if (s.Passed) yield return s.Position;
        foreach (var p in _plannedLumens) if (p.Passed && !p.Live && !p.Done) yield return p.At;
    }

    /// <summary>A speck leaving the sim: gathered or drunk (gone), or only out of the window, where it waits.</summary>
    void SpeckLeft(LightSpeck s, bool gone)
    {
        if (s.Plan < 0 || s.Plan >= _plannedLumens.Count)
        {
            if (gone || s.Gone || s.Fades > 0f) return;
            s.Position += Map.SeaOrigin;
            s.Velocity = Vector2.Zero;
            // (What her magnet had drawn out of it goes back to its place in the cloud.)
            for (int k = 0; k < (s.Motes?.Length ?? 0); k++) s.Motes![k].Free = false;
            _leftSpecks.Add(s);
            return;
        }
        _plannedLumens[s.Plan].Live = false;
        _plannedLumens[s.Plan].Passed = s.Passed;
        // Out of the window with some of its particles gathered: it comes back with what is left.
        _plannedLumens[s.Plan].Worth = s.Value;
        if (gone) _plannedLumens[s.Plan].Done = true;
    }
}
