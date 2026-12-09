using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Bosses;

public static class HollowMoonBoss
{
    public const string Id = "hollow_moon", Name = "The Hollow Moon";
    public const float Health = 3200f, WakeSeconds = 1.6f, Scale = 2f, SummonSeconds = 3f;
    public const float WarningSeconds = 0.85f, WaveReach = 10f, WaveSeconds = 0.48f, SnapReach = 8f;
    public const int SummonCount = 3, MaxVolley = 5;

    public static BossSpec Spec(ulong seed, float menace, float radius) => new()
    {
        Seed = seed, Cycle = Crossover.FinalReef.Cycle, Depth = Crossover.FinalDepth, Menace = menace,
        Name = Name, Tier = BossTier.Legendary, Plan = BodyPlan.Cnidarian, Form = BodyForm.HollowMoon,
        Radius = radius * Scale, TrueScale = 1f, TrueColor = new Vector3(0.01f), Accent = new Vector3(1f, 0.06f, 0.1f),
        Hp = Health, Exposure = Exposure.Whole,
    };
}
