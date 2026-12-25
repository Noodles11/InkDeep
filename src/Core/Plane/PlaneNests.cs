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

/// <summary>A spot an ordinary Murkling lies at, dormant (0.433.0): in the kelp's groves, by the shoals' finds. As a nest's elite,
/// it is back with the window until she breaks it.</summary>
public sealed class MurkPost
{
    public Vector2 At;
    public Murkling? Guard;
    public bool Cleared;
}

public sealed partial class PlaneWorld
{
    public List<EliteNest> Nests { get; } = new();
    public List<MurkPost> Posts { get; } = new();
    /// <summary>Set while a nest's own comes out: it is elite for certain.</summary>
    bool _nestling;

    void StepNests()
    {
        foreach (var nest in Nests) Keep(ref nest.Guard, ref nest.Cleared, Map.Pois[nest.Poi].Position, elite: true);
        foreach (var post in Posts) Keep(ref post.Guard, ref post.Cleared, post.At, elite: false);

        void Keep(ref Murkling? guard, ref bool cleared, Vector2 at, bool elite)
        {
            if (guard is { Alive: false }) cleared = true;
            if (cleared || guard is { } there && Murklings.Contains(there)) return;
            // (Wholly inside the window: past its edge the sim takes all for rock.)
            if (at.X < 4f || at.Y < 4f || at.X > Map.Size - 4f || at.Y > Map.Size - 4f || !Clear(at, BlightTuning.MurkRadius)) return;
            _nestling = elite;
            guard = Hatch(at, MurkGrade.Regular, MurkHabitat.Chamber);
            _nestling = false;
            if (guard is { } made) made.Home = made.Haunt = at;
        }
    }
}
