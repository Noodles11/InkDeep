using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>A small thing on the floor near a place (sea metres): whose it is, how it lies, and its size (1: as its kind is).</summary>
public readonly record struct PlaceClue(PoiKind Place, Vector2 At, float Turn, float Size);

public sealed partial class FiniteReef
{
    /// <summary>How far through the water from a place its clues lie (metres; a shop's from the mouth of its tunnel).</summary>
    public const float ClueReach = 14f;

    /// <summary>
    /// (0.432.0) What tells her in the water that a place is near: flecks of nacre by the clam, scattered shells before a shop,
    /// ink stains round an elite's nest, scratches and empty shells by the crab. They thicken toward the place and lie only
    /// where she can swim to it from, so none points through a wall. (A spring has its plankton, a secret its crack.)
    /// </summary>
    public IReadOnlyList<PlaceClue> Clues(int band)
    {
        var clues = new List<PlaceClue>();
        int y = band * Steps, most = (int)(ClueReach / ReefField.Cell);
        foreach (var place in _places[band])
        {
            if (place.Kind is not (PoiKind.TreasureCave or PoiKind.Shop or PoiKind.Nest or PoiKind.CrabDeal)) continue;
            var dice = new Rng(_seed).Stream($"clues {band} {place.Kind}");
            var steps = new Dictionary<Vector2, int>();
            // (Nearest first; the shop's own chamber and tunnel are no way at all.)
            var next = new PriorityQueue<Vector2, int>();
            next.Enqueue(Snap(Cell(place.At)), 0);
            while (next.TryDequeue(out var cell, out int step))
            {
                if (step > most || !Water(cell, y) || !steps.TryAdd(cell, step)) continue;
                foreach (var (dx, dz) in Cardinal)
                {
                    var to = cell + new Vector2(dx, dz);
                    if (InLattice((long)to.X, (long)to.Y, y)) next.Enqueue(to, place.Kind == PoiKind.Shop && _keep[At(to, y)] ? step : step + 1);
                }
            }
            foreach (var (cell, step) in steps.OrderBy(s => s.Key.Y).ThenBy(s => s.Key.X))
            {
                float chance = 1.1f * (1f - step / (most + 1f)), roll = dice.NextFloat();
                var at = Meters(cell + new Vector2(dice.Range(-0.35f, 0.35f), dice.Range(-0.35f, 0.35f)));
                float turn = dice.Range(0f, MathF.Tau), size = dice.Range(0.75f, 1.25f);
                if (roll < chance && !_keep[At(cell, y)] && Vector2.Distance(at, place.At) > place.Radius) clues.Add(new PlaceClue(place.Kind, at, turn, size));
            }
        }
        return clues;
    }
}
