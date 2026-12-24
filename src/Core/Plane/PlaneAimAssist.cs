using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

public sealed partial class PlaneWorld
{
    const float AssistAngle = 9f * MathUtil.Deg2Rad;
    const float AssistLimit = 2.5f * MathUtil.Deg2Rad;
    const float AssistReach = 12f;

    /// <summary>A small correction to manual aim toward a visible target with a clear line from her lamp.</summary>
    public Vector2 AssistAim(Vector2 aim, float strength, bool includeClinging = false)
    {
        if (strength <= 0f || aim.LengthSquared() <= 1e-6f) return aim;

        var from = Player.Position;
        var unit = Vector2.Normalize(aim);
        float minDot = MathF.Cos(AssistAngle);
        float bestScore = float.MaxValue;
        float correction = 0f;

        foreach (var (kin, at) in CorruptedNow(includeClinging))
        {
            if (Options.RubyMurklings && kin is Murkling { Illuminated: false, Clinging: false }) continue;
            float radius = kin switch
            {
                Murkling m => m.Body,
                Inkwarden => WardenTuning.Radius,
                Blotter => BlotterTuning.Radius,
                Thumpsquirt => ThumpTuning.Body,
                Lashjaw => LashTuning.Head,
                _ => BlightTuning.MurkRadius,
            };
            bool needsLight = kin is not Murkling || !Options.RubyMurklings && kin is not Murkling { Clinging: true };
            Consider(kin, at, radius, needsLight);
        }
        foreach (var m in Mobs)
            if (m.Alive) Consider(m, m.Position, m.Radius);
        foreach (var root in Blightroots)
            if (root.Alive) Consider(root, root.Position, BlightTuning.SacRadius, needsLight: true);
        foreach (var flounder in Flounders)
            if (flounder.Corrupted && !flounder.Freed && !flounder.Gone)
                Consider(flounder, FlounderSeen(flounder), FlounderTuning.Radius, needsLight: true);

        if (Boss is { Stage: BossStage.Fight, Aloft: false, Hidden: false } boss)
        {
            if (boss.Open) Consider(boss, boss.LightAt, boss.LightReach);
            foreach (var sac in boss.Sacs)
                if (sac.Alive) Consider(boss, boss.SacAt(sac), PlaneBossTuning.SacRadius * (0.6f + sac.Site.Size));
        }

        return correction == 0f ? aim : Rotate(unit, correction * MathF.Min(strength, 1f));

        void Consider(object target, Vector2 at, float radius, bool needsLight = false)
        {
            var to = at - from;
            float distance = to.Length();
            float minDistance = target is Murkling { Clinging: true } ? 0.05f : 0.8f;
            if (distance <= minDistance || distance >= AssistReach) return;
            var dir = to / distance;
            float dot = Vector2.Dot(unit, dir);
            if (dot <= minDot) return;
            float angle = MathF.Atan2(Cross(unit, dir), dot);
            float error = MathF.Abs(angle) / AssistAngle;
            float score = error + 0.15f * distance / AssistReach;
            if (score >= bestScore || !LineOfSight(from, at) || BodyInTheWay(from, at, radius, target)) return;
            if (needsLight && !CoreLit(target, at) && !InHerLight(target)) return;
            if (OpticWalls.Count != 0 || Vases.Count != 0)
                for (float along = 0.35f; along < distance - radius; along += 0.35f)
                    if (Stops(from + dir * along)) return;

            bestScore = score;
            float angularWeight = 1f - MathUtil.Smoothstep((error - 0.4f) / 0.6f);
            float rangeWeight = 1f - MathUtil.Smoothstep((distance - 8f) / (AssistReach - 8f));
            correction = Math.Clamp(angle * 0.65f, -AssistLimit, AssistLimit) * angularWeight * rangeWeight;
        }
    }
}
