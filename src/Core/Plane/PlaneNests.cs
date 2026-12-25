using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>An elite's nest (0.432.0): one in a large room of every depth from the second to the tenth.</summary>
public sealed class EliteNest
{
    public required int Poi { get; init; }
    /// <summary>The elite that sleeps in it; another takes its place where it swam out of the sim with the window.</summary>
    public Murkling? Guard;
    /// <summary>She broke its elite: it stays empty.</summary>
    public bool Cleared;
}

public sealed partial class PlaneWorld
{
    public List<EliteNest> Nests { get; } = new();
    /// <summary>Set while a nest's own comes out: it is elite for certain.</summary>
    bool _nestling;

    void StepNests()
    {
        foreach (var nest in Nests)
        {
            if (nest.Guard is { Alive: false }) nest.Cleared = true;
            if (nest.Cleared || nest.Guard is { } guard && Murklings.Contains(guard)) continue;
            var at = Map.Pois[nest.Poi].Position;
            // (Wholly inside the window: past its edge the sim takes all for rock.)
            if (at.X < 4f || at.Y < 4f || at.X > Map.Size - 4f || at.Y > Map.Size - 4f || !Clear(at, BlightTuning.MurkRadius)) continue;
            _nestling = true;
            nest.Guard = Hatch(at, MurkGrade.Regular, MurkHabitat.Chamber);
            _nestling = false;
            if (nest.Guard is { } made) made.Home = made.Haunt = at;
        }
    }
}
