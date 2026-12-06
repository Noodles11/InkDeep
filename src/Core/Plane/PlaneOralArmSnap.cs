using System;
using System.Numerics;
using OctoShoots.Core.Bosses;

namespace OctoShoots.Core.Plane;

public static class OralArmSnapTuning
{
    public const int ArmCount = 3;
    public const float Windup = 0.05f, Extension = 0.10f, Recovery = 0.30f, Flick = 0.16f;
    public const float ReachShare = 0.94f, TipRadius = 0.10f, Damage = 2f, Knock = 3.2f, Stagger = 0.14f;

    static readonly float[] LengthShares = { 1f, 0.82f, 0.94f };
    public static float ArmLength(float length, int arm) => length * LengthShares[arm];
}

public readonly record struct OralArmPose(int Arm, Vector2 Direction, float Reach, float Weight, bool Throwing);

public sealed partial class PlaneWorld
{
    enum OralArmPhase { Ready, Windup, Throw, Recoil }

    OralArmPhase _oralArmPhase;
    Vector2 _oralArmAim, _oralFlickAim;
    bool _oralFlickQueued;
    int _oralArmIndex;
    float _oralArmTime, _oralArmReach, _oralFlickTime;

    public OralArmPose SnapPose { get; private set; }
    public OralArmPose PreviousSnapPose { get; private set; }

    void StepOralArmSnap(in PlaneInput input)
    {
        if (Defeated || RunWon) return;
        PreviousSnapPose = SnapPose;
        if (input.SnapArm)
        {
            var aim = input.SnapArmAim == Vector2.Zero ? Player.Aim : SafeNormalize(input.SnapArmAim);
            if (_oralArmPhase == OralArmPhase.Ready)
            {
                _oralArmPhase = OralArmPhase.Windup;
                _oralArmIndex = Math.Clamp(input.SnapArmIndex, 0, OralArmSnapTuning.ArmCount - 1);
                _oralArmAim = aim;
                _oralArmTime = 0f;
            }
            else if (_oralFlickTime <= 0f)
            {
                _oralFlickAim = aim;
                _oralFlickQueued = true;
            }
        }

        float length = OralArmSnapTuning.ArmLength(Options.Adventure ? ArmLength : AdventureTuning.ArmBase, _oralArmIndex);
        _oralArmTime += Dt;
        switch (_oralArmPhase)
        {
            case OralArmPhase.Ready:
                return;
            case OralArmPhase.Windup:
            {
                float t = ArmEase(_oralArmTime / OralArmSnapTuning.Windup);
                float foldedReach = OralArmContact(HerBody, _oralArmAim, length * 0.13f).Distance;
                SnapPose = new(_oralArmIndex, _oralArmAim, foldedReach, t * 0.64f, false);
                if (_oralArmTime >= OralArmSnapTuning.Windup)
                {
                    _oralArmTime = 0f;
                    _oralArmPhase = OralArmPhase.Throw;
                }
                break;
            }
            case OralArmPhase.Throw:
            {
                float t = Math.Min(1f, _oralArmTime / OralArmSnapTuning.Extension);
                float travel = t * t * (0.65f + 0.35f * t);
                float reach = length * (0.13f + (OralArmSnapTuning.ReachShare - 0.13f) * travel);
                var from = HerBody;
                var (distance, target, blocked) = OralArmContact(from, _oralArmAim, reach);
                SnapPose = new(_oralArmIndex, _oralArmAim, distance, blocked ? 1f : Math.Min(1f, 0.64f + t * 1.15f), true);
                if (!blocked && t < 1f) break;

                var at = from + _oralArmAim * distance;
                Events.Add(new PlaneEvent(PlaneEventType.OralArmSnapped, at, _oralArmAim, distance));
                StrikeWithOralArm(target, _oralArmAim);
                _oralArmReach = distance;
                _oralArmTime = 0f;
                _oralArmPhase = OralArmPhase.Recoil;
                break;
            }
            case OralArmPhase.Recoil:
            {
                float t = ArmEase(_oralArmTime / OralArmSnapTuning.Recovery);
                float reach = _oralArmReach * (1f - 0.86f * t);
                float weight = 1f - t;
                var aim = _oralArmAim;
                if (_oralFlickQueued && _oralArmTime >= 0.065f)
                {
                    _oralFlickQueued = false;
                    _oralFlickTime = OralArmSnapTuning.Flick;
                }
                if (_oralFlickTime > 0f)
                {
                    _oralFlickTime = Math.Max(0f, _oralFlickTime - Dt);
                    float flick = MathF.Sin(MathF.PI * _oralFlickTime / OralArmSnapTuning.Flick);
                    float angle = MathF.Atan2(Cross(aim, _oralFlickAim), Vector2.Dot(aim, _oralFlickAim));
                    aim = Rotate(aim, angle * flick);
                    reach += Math.Max(0f, length * 0.64f - reach) * flick;
                    weight += Math.Max(0f, 0.85f - weight) * flick;
                }
                if (weight <= 0f && !_oralFlickQueued && _oralFlickTime <= 0f)
                {
                    _oralArmPhase = OralArmPhase.Ready;
                    SnapPose = default;
                    break;
                }
                reach = OralArmContact(HerBody, aim, reach).Distance;
                SnapPose = new(_oralArmIndex, aim, reach, weight, false);
                break;
            }
        }
    }

    static float ArmEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    (float Distance, object? Target, bool Blocked) OralArmContact(Vector2 from, Vector2 dir, float reach)
    {
        var to = from + dir * reach;
        // The small steps and final bisection let the tip meet rock without crossing thin seals or optics.
        float distance = reach;
        object? target = null;
        bool blocked = false;
        int samples = Math.Max(1, (int)MathF.Ceiling(reach / OralArmSnapTuning.TipRadius));
        for (int i = 1; i <= samples; i++)
        {
            float high = reach * i / samples;
            if (!ShotBlocked(from + dir * high, OralArmSnapTuning.TipRadius)) continue;
            float low = reach * (i - 1) / samples;
            for (int n = 0; n < 6; n++)
            {
                float mid = (low + high) * 0.5f;
                if (ShotBlocked(from + dir * mid, OralArmSnapTuning.TipRadius)) high = mid;
                else low = mid;
            }
            distance = low;
            blocked = true;
            break;
        }
        if (OpticWalls.Count > 0 && OpticCrossed(from, to, out var crossing) is not null)
        {
            distance = Math.Min(distance, Vector2.Distance(from, crossing));
            blocked = true;
        }

        foreach (var vault in Vaults)
            if (!vault.Burst && vault.Reachable) Consider(vault, vault.Position, vault.Radius);
        foreach (var shot in Shots)
            if (shot.Life > 0f && !shot.Fast && !shot.IsGrenade && !shot.Needle && !shot.BossPearl && !shot.Royal)
                Consider(shot, shot.Position, shot.Radius);
        foreach (var mob in Mobs)
            if (mob.Alive) Consider(mob, mob.Position, mob.Radius);
        foreach (var (kin, at) in CorruptedNow(includeClinging: true))
            Consider(kin, at, kin switch
            {
                Murkling m => m.Body,
                Inkwarden => WardenTuning.Radius,
                Blotter => BlotterTuning.Radius,
                Thumpsquirt => ThumpTuning.Body,
                Lashjaw => LashTuning.Head,
                _ => BlightTuning.MurkRadius,
            });
        foreach (var root in Blightroots)
            if (root.Alive) Consider(root, root.Position, BlightTuning.SacRadius);
        foreach (var fish in Flounders)
            if (fish.Corrupted && !fish.Freed && !fish.Gone) Consider(fish, FlounderSeen(fish), FlounderTuning.Radius);

        if (Boss is { Stage: BossStage.Fight, Aloft: false } boss)
        {
            bool shielded = boss.Spec.Shielded && boss.Act != BossAct.Window
                && Vector2.Dot(dir, SafeNormalize(boss.PearlAt - boss.Position)) > 0.3f;
            if (boss.Open && !boss.Hidden && !shielded)
                Consider(boss, boss.LightAt, boss.LightReach);
            foreach (var sac in boss.Sacs)
                if (sac.Alive) Consider(sac, boss.SacAt(sac), PlaneBossTuning.SacRadius * (0.6f + sac.Site.Size));
            if (boss.Hidden || shielded || !boss.Open && boss.Spec.Exposure != Exposure.CoaxOut)
                Consider(null, boss.Position, boss.Radius);
        }
        return (distance, target, blocked);

        void Consider(object? body, Vector2 at, float radius)
        {
            // An overlapping body behind the bell cannot stop an arm pointing away from it.
            if (Vector2.Dot(at - from, dir) < -OralArmSnapTuning.TipRadius) return;
            if (ContactAlong(from, to, at, radius + OralArmSnapTuning.TipRadius) is not { } entry) return;
            float along = reach * entry;
            if (along > distance || blocked && along >= distance) return;
            distance = along;
            target = body;
            blocked = true;
        }
    }

    void StrikeWithOralArm(object? target, Vector2 dir)
    {
        float damage = PlaneCombatTuning.ShotDamage * DamageScale * OralArmSnapTuning.Damage;
        float knock = OralArmSnapTuning.Knock;
        switch (target)
        {
            case PlaneVault vault:
                BurstVault(vault);
                break;
            case PlaneShot shot:
                Pop(shot, -dir);
                break;
            case PlaneMob mob:
                DamageMob(mob, damage, dir, knockScale: knock);
                break;
            case Murkling m:
                if (Options.RubyMurklings && !m.Activated)
                {
                    m.Activated = true;
                    m.LockedLight = m.Light = Aura;
                    m.IlluminationTicks = MurklingWakeTicks;
                    m.ThrowTimer = 0f;
                }
                if (m.Clinging || m.Feeding is not null)
                {
                    m.Clinging = false;
                    m.Feeding = m.Light = null;
                    m.Shaken = Math.Max(m.Shaken, BlightTuning.ShakeSeconds);
                }
                m.Shaken = Math.Max(m.Shaken, OralArmSnapTuning.Stagger);
                m.Velocity = Vector2.Zero;
                Shove(ref m.Knock, dir, m.Body, knock);
                if (StrikeMeter(m.Corruption, m.Position, Ward(m, m.Position, damage))) BurstMurkling(m, ember: true);
                break;
            case Inkwarden w:
                Shove(ref w.Knock, dir, WardenTuning.Radius, knock);
                if (StrikeMeter(w.Corruption, w.Position, damage)) FreeWarden(w);
                break;
            case Blotter b:
                Shove(ref b.Knock, dir, BlotterTuning.Radius, knock);
                b.SinceStruck = 0f;
                if (StrikeMeter(b.Corruption, b.Position, Ward(b, b.Position, damage)) && Corruption is { } field) BurstBlotter(b, field);
                break;
            case Thumpsquirt t:
                Shove(ref t.Knock, dir, ThumpTuning.Body, knock);
                if (StrikeMeter(t.Corruption, t.Position, Ward(t, t.Position, damage))) BurstThump(t);
                break;
            case Lashjaw l:
                if (StrikeMeter(l.Corruption, l.Position, Ward(l, l.Position, damage), finishes: l.Phase == 2)) BreakLashjaw(l);
                break;
            case Blightroot root:
                StrikeMeter(root.Corruption, root.Position, Ward(root, root.Position, damage), finishes: false);
                break;
            case PlaneFlounder fish:
                Shove(ref fish.Knock, dir, FlounderTuning.Radius, knock);
                HitFlounder(fish, Ward(fish, fish.Position, damage), dir);
                break;
            case PlaneBoss boss:
                DamageBoss(boss, damage * (1f - 0.17f * boss.Crust), dir);
                break;
            case BossSac sac when Boss is { } boss:
                DamageSac(boss, sac, damage, dir);
                break;
        }

        bool StrikeMeter(CorruptionMeter meter, Vector2 at, float amount, bool finishes = true)
        {
            bool emptied = amount > 0f && meter.Hit(amount);
            Events.Add(new PlaneEvent(emptied && finishes ? PlaneEventType.MobDefeated : PlaneEventType.MobHit, at, dir, amount, Health: meter.Max));
            return emptied;
        }
    }
}
