using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    void StepBedrockBoss(PlaneBoss boss)
    {
        if (boss.Stage == BossStage.Waiting)
        {
            boss.Stage = BossStage.Drop;
            boss.StageTime = 0f;
            BossBattle = true;
            Events.Add(new PlaneEvent(PlaneEventType.BattleBegan, boss.Position, Vector2.Zero));
        }
        else if (boss.Stage == BossStage.Drop && boss.StageTime >= BedrockBoss.RiseSeconds)
        {
            boss.Stage = BossStage.Fight;
            boss.StageTime = 0f;
            Events.Add(new PlaneEvent(PlaneEventType.BossLanded, boss.Position, Vector2.Zero));
        }
        else if (boss.Stage == BossStage.Fight)
        {
            var offset = Player.Position - boss.Position;
            if (offset.LengthSquared() <= (boss.Radius + Radius) * (boss.Radius + Radius))
            {
                var outward = offset.LengthSquared() > 1e-6f ? Vector2.Normalize(offset) : boss.Facing;
                Player.Position = boss.Position + outward * (boss.Radius + Radius);
                float inward = Vector2.Dot(Player.Velocity, outward);
                if (inward < 0f) Player.Velocity -= outward * inward;
            }
            if (Player.HurtTimer > 0f || Player.DashInvulnerableTimer > 0f) return;
            for (int arm = 0; arm < BedrockBoss.Arms; arm++)
            {
                var previous = BedrockBoss.Point(arm, 0f, boss.StageTime);
                for (int segment = 1; segment <= BedrockBoss.Segments; segment++)
                {
                    float along = (float)segment / BedrockBoss.Segments;
                    var end = BedrockBoss.Point(arm, along, boss.StageTime);
                    float reach = Radius + BedrockBoss.Thickness((segment - 0.5f) / BedrockBoss.Segments);
                    if (Geo.SegmentDistance(Player.Position - boss.Position, previous, end) <= reach)
                    {
                        var outward = SafeNormalize(Player.Position - boss.Position);
                        HurtPlayer(BedrockBoss.HitHalves * LightPips.Half, outward, DamageSource.BossTentacle, pipHalves: BedrockBoss.HitHalves);
                        return;
                    }
                    previous = end;
                }
            }
        }
    }
}
