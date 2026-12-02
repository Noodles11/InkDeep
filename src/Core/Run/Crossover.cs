using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Run;

/// <summary>
/// The crossover (docs/proposals/CROSSOVER.md): the room-and-template roguelite the `inkdeep-crossover` branch is
/// building out of the dive. While it is being built, the systems it cuts are shelved rather than deleted
/// (CROSSOVER.md §11): havens, leak caves and curse dens, requests and chains, skill points, the chart.
/// <para>
/// The game runs with <see cref="On"/>. The sim's own rules take the switch as a parameter instead
/// (<c>LevelPlan.For</c>, <c>TopDownGenerator.Generate</c>: <c>crossover</c>), defaulting to the dive's rules, so
/// the existing tests keep testing the dive and the crossover's tests ask for it by name.
/// </para>
/// </summary>
public static class Crossover
{
    /// <summary>The game plays the crossover's rules.</summary>
    public static bool On => true;

    public const int ApproachDepth = 10, FinalDepth = 11;
    const int DepthsPerCycle = LevelPlan.Depths - LevelPlan.Tutorial;

    public static readonly LevelId FinalReef = AtDepth(FinalDepth);

    /// <summary>The crossover counts depths continuously, while the graph and saved seeds keep their cycle IDs.</summary>
    public static int DepthOf(LevelId id) => id.IsTutorial ? 0 : (id.Cycle - 1) * DepthsPerCycle + id.ShownDepth;

    public static bool IsApproach(LevelId id) => !id.Haven && DepthOf(id) == ApproachDepth;
    public static bool IsFinale(LevelId id) => !id.Haven && DepthOf(id) >= FinalDepth;

    public static LevelId Normalize(LevelId id) => IsFinale(id) ? FinalReef
        : IsApproach(id) ? id with { Level = 1, Lane = 0, Branch = 0 } : id;

    public static LevelId AtDepth(int depth) => new((depth - 1) / DepthsPerCycle + 1,
        (depth - 1) % DepthsPerCycle + LevelPlan.Tutorial + 1, 1);

    public static string Where(LevelId id) => !On || id.Haven ? id.ToString()
        : IsApproach(id) || IsFinale(id) ? $"Depth {DepthOf(Normalize(id))}" : $"Depth {DepthOf(id)} · Level {id.Level}";
}
