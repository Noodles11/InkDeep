using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Run;

/// <summary>
/// The crossover (docs/proposals/CROSSOVER.md): the game's one mode, a room-and-template roguelite built out of the
/// dive. Its depths, counted continuously over the dive graph's cycles, and its approach and finale.
/// </summary>
public static class Crossover
{
    public const int ApproachDepth = 10, FinalDepth = 11;
    const int DepthsPerCycle = LevelPlan.Depths;

    public static readonly LevelId FinalReef = AtDepth(FinalDepth);

    /// <summary>The crossover counts depths continuously, while the graph and saved seeds keep their cycle IDs.</summary>
    public static int DepthOf(LevelId id) => (id.Cycle - 1) * DepthsPerCycle + id.Depth;

    public static bool IsApproach(LevelId id) => !id.Haven && DepthOf(id) == ApproachDepth;
    public static bool IsFinale(LevelId id) => !id.Haven && DepthOf(id) >= FinalDepth;

    public static LevelId Normalize(LevelId id) => IsFinale(id) ? FinalReef
        : IsApproach(id) ? id with { Level = 1, Lane = 0, Branch = 0 } : id with { Level = 1, Lane = 0 };

    public static LevelId AtDepth(int depth) => new((depth - 1) / DepthsPerCycle + 1,
        (depth - 1) % DepthsPerCycle + 1, 1);

    public static string Where(LevelId id) => $"Depth {DepthOf(Normalize(id))}";
}
