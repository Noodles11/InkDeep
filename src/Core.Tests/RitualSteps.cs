using InkDeep.Core.Plane;

namespace InkDeep.Core.Tests;

/// <summary>Pearls are absorbed only when their ritual completes: steps a world through one.</summary>
static class RitualSteps
{
    public static void StepRitual(this PlaneWorld w)
    {
        for (int i = 0; i < (int)((PearlRitual.Stay + PearlRitual.Total) / PlaneWorld.Dt) + 3; i++) w.Step(default);
    }
}
