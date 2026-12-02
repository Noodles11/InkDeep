using System;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Bosses;

/// <summary>The final boss and the arm paths shared by its contact tests and its rig.</summary>
public static class BedrockBoss
{
    public const string Id = "bedrock_leviathan", Name = "The Bedrock Leviathan";
    public const float Health = 3200f, RiseSeconds = 1.6f;
    public const int Arms = 8, Segments = 14, HitHalves = 2;

    public static BossSpec Spec(ulong seed, float menace) => new()
    {
        Seed = seed, Cycle = Crossover.FinalReef.Cycle, Depth = Crossover.FinalDepth, Menace = menace,
        Name = Name, Tier = BossTier.Legendary, Plan = BodyPlan.Cephalopod, Form = BodyForm.BedrockLeviathan,
        Radius = 3.1f, Count = Arms, TrueScale = 1f, Mutation = 1f,
        TrueColor = new Vector3(0.25f, 0.23f, 0.32f), Accent = new Vector3(0.44f, 0.31f, 0.34f),
        Exposure = Exposure.MovingWindow, Pearl = new BodySite(0f, 0.7f, 1f, false), PearlRadius = 1.55f,
        Hp = Health, Move = BossMove.Hold,
    };

    public static Vector2 Point(int arm, float along, float seconds)
    {
        float heading = MathF.Tau * (arm + 0.5f) / Arms;
        float phase = seconds * 1.8f - along * 5.2f + arm * 1.7f;
        float reach = 20.5f - (arm % 3) * 0.8f;
        float angle = heading + 0.23f * along * MathF.Sin(phase);
        float radius = 1.35f + along * (reach - 1.35f) + 0.45f * along * MathF.Cos(phase);
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
    }

    public static float Thickness(float along) => 0.92f * (1f - along) + 0.075f;
}
