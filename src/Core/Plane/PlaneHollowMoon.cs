using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Saves;

namespace OctoShoots.Core.Plane;

public enum HollowMoonAttack { Volley, Summon, Recall, MirrorVolley, MirrorSnap }

public sealed class HollowMoonState
{
    public float BodyScale = 1f;
    public int Encounter;
    public readonly List<string> Pearls = new();
    public Vector2 Velocity, Aim = Vector2.UnitY;
    public Vector2 WaveOrigin { get; internal set; }
    public HollowMoonAttack Attack;
    public float WaveRadius = -1f, TimeLeft, SnapFlash;
    public bool Illuminated;
    public readonly List<List<Vector2>> Paths = new();
    internal float OrbitSign = 1f, ReverseAfter, CircleTime;
    internal int CircleSign;
    internal bool WaveHit, MirrorArm;
    internal int MirrorCount = 1, LastVolley = 1;
    internal long PhaseChanged = -1;
    internal ShotSpec Shot = new();
    internal float Rate = 1f, ShotSpeed = 1f, ShotDamage = 1f, ShotRange = 1f, ShotSize = 1f;
}

public sealed class HollowMoonInk
{
    internal List<Vector2>? Path;
    internal int ReturnIndex, Bounces;
    internal bool Returning, Homing, Wave, Grow;
    public float Age { get; internal set; }
    internal float Radius, Turn;
    internal Vector2 Heading;
}

public sealed partial class PlaneBoss
{
    public HollowMoonState? HollowMoon { get; internal set; }
}

public sealed partial class PlaneWorld
{
    // Treasure pearls whose effects transfer to an ink projectile or its volley.
    static readonly string[] HollowMoonPearlPool =
    {
        "plankton_swarm", "pufferfish_pout", "mirror_scale", "anglerfish_lure",
        "double_helix", "triple_tentacle", "starfish_arm", "deep_lens",
    };

    public void BeginHollowMoonEncounter(Profile profile, int previousEncounter)
    {
        if (Boss?.HollowMoon is not { Encounter: 0 } moon) return;
        if (previousEncounter > 0) moon.Encounter = previousEncounter;
        else
        {
            moon.Encounter = ++profile.HollowMoonEncounters;
            if (moon.Encounter > 1 && Run.Catalog is { } catalog)
            {
                var candidates = HollowMoonPearlPool.Where(id => catalog.TryGet(id, out var item)
                    && ItemPools.IsUnlocked(item, Run.Unlocked) && !profile.HollowMoonPearls.Contains(id)).ToList();
                if (candidates.Count > 0) profile.HollowMoonPearls.Add(candidates[_bossRng.Int(candidates.Count)]);
            }
        }
        moon.Pearls.AddRange(profile.HollowMoonPearls.Take(moon.Encounter - 1));
        var build = Loadout.Build(Run.Catalog, moon.Pearls, Tuning);
        var plain = Loadout.Empty(Tuning).Stats;
        moon.Shot = build.Shot;
        moon.Rate = StatRatio(Stat.FireRate, 0.85f, 1.45f);
        moon.ShotSpeed = StatRatio(Stat.ShotSpeed, 0.8f, 1.25f);
        moon.ShotDamage = StatRatio(Stat.Damage, 0.9f, 1.55f);
        moon.ShotRange = StatRatio(Stat.Range, 0.85f, 1.45f);
        moon.ShotSize = StatRatio(Stat.ShotSize, 0.75f, 1.55f);

        float StatRatio(Stat stat, float least, float most) => Math.Clamp(build.Stats[stat] / MathF.Max(plain[stat], 0.05f), least, most);
    }

    void LightHollowMoon(PlaneBoss boss, HollowMoonState moon)
    {
        if (boss.Freed) return;
        moon.Illuminated = false;
        foreach (var light in Lights.All)
        {
            if (!light.Shining) continue;
            if (light.Shape == LightShape.Cone)
            {
                if (CreatureBeamLight(light, boss.Position, 0f, boss.Radius, boss) <= 0f) continue;
            }
            else
            {
                var edge = boss.Position + SafeNormalize(light.Position - boss.Position)
                    * MathF.Min(boss.Radius, Vector2.Distance(light.Position, boss.Position));
                if (LightQuery.Brightness(light, edge) <= 0f || !LineOfSight(light.Position, edge)) continue;
            }
            moon.Illuminated = true;
            if (boss.Stage == BossStage.Waiting && Options.BeamOnly && !IsClementinesLight(light)) continue;
            WakeHollowMoon(boss);
            return;
        }
    }

    void WakeHollowMoon(PlaneBoss boss)
    {
        if (boss.Stage != BossStage.Waiting) return;
        boss.Stage = BossStage.Drop;
        boss.StageTime = 0f;
        BossBattle = true;
        Events.Add(new PlaneEvent(PlaneEventType.BattleBegan, boss.Position, Vector2.Zero));
    }

    void StepHollowMoon(PlaneBoss boss, HollowMoonState moon)
    {
        if (boss.Freed || Defeated) return;
        KeepHollowMoonSolid(boss);
        if (boss.Stage == BossStage.Waiting) return;
        if (boss.Stage == BossStage.Drop)
        {
            if (boss.StageTime < HollowMoonBoss.WakeSeconds) return;
            boss.Stage = BossStage.Fight;
            boss.StageTime = 0f;
            SetHollowMoonAct(boss, moon, BossAct.Window, 0.55f);
            Events.Add(new PlaneEvent(PlaneEventType.BossLanded, boss.Position, Vector2.Zero));
        }
        StepHollowMoonWave(moon);
        moon.SnapFlash = MathF.Max(0f, moon.SnapFlash - Dt);

        if (boss.Act == BossAct.Telegraph && (moon.Attack is HollowMoonAttack.Summon or HollowMoonAttack.Recall
            or HollowMoonAttack.MirrorSnap or HollowMoonAttack.MirrorVolley))
            moon.Velocity = Vector2.Zero;
        else OrbitHollowMoon(boss, moon);

        moon.TimeLeft -= Dt;
        boss.ActTime += Dt;
        if (moon.TimeLeft > 0f) return;
        if (boss.Act == BossAct.Telegraph)
        {
            switch (moon.Attack)
            {
                case HollowMoonAttack.Summon:
                    SummonHollowMoonBrood(boss, moon);
                    break;
                case HollowMoonAttack.Recall:
                    RecallHollowMoonInk(moon);
                    break;
                case HollowMoonAttack.MirrorSnap:
                    SnapHollowMoon(boss, moon);
                    break;
                default:
                    ThrowHollowMoonInk(boss, moon);
                    break;
            }
            float opening = moon.Attack is HollowMoonAttack.MirrorSnap or HollowMoonAttack.MirrorVolley ? 1.8f
                : moon.Attack == HollowMoonAttack.Recall ? 1.25f : 0.85f / moon.Rate;
            SetHollowMoonAct(boss, moon, BossAct.Window, opening);
            return;
        }

        moon.Attack = boss.Phase switch
        {
            2 when !Murklings.Exists(m => m.Alive && m.SummonedByHollowMoon) => HollowMoonAttack.Summon,
            3 when moon.Paths.Exists(path => path.Count > 1) => HollowMoonAttack.Recall,
            4 when moon.MirrorArm => HollowMoonAttack.MirrorSnap,
            4 => HollowMoonAttack.MirrorVolley,
            _ => HollowMoonAttack.Volley,
        };
        moon.MirrorCount = moon.LastVolley;
        moon.Aim = SafeNormalize(Player.Position - boss.Position);
        if (moon.Aim == Vector2.Zero) moon.Aim = boss.Facing;
        if (moon.Attack == HollowMoonAttack.Recall)
            MurkShots.RemoveAll(s => s.HollowMoon is { Returning: false });
        if (moon.Attack == HollowMoonAttack.Summon) moon.Velocity = Vector2.Zero;
        boss.TelegraphLength = moon.Attack == HollowMoonAttack.Summon ? HollowMoonBoss.SummonSeconds : HollowMoonBoss.WarningSeconds;
        SetHollowMoonAct(boss, moon, BossAct.Telegraph, boss.TelegraphLength);
    }

    static void SetHollowMoonAct(PlaneBoss boss, HollowMoonState moon, BossAct act, float seconds)
    {
        boss.Act = act;
        boss.ActTime = 0f;
        moon.TimeLeft = seconds;
    }

    void KeepHollowMoonSolid(PlaneBoss boss)
    {
        var offset = Player.Position - boss.Position;
        float limit = boss.Radius + Radius;
        if (offset.LengthSquared() >= limit * limit) return;
        var outward = offset.LengthSquared() > 1e-6f ? Vector2.Normalize(offset) : boss.Facing;
        Player.Position = boss.Position + outward * limit;
        float inward = Vector2.Dot(Player.Velocity, outward);
        if (inward < 0f) Player.Velocity -= outward * inward;
        WakeHollowMoon(boss);
    }

    void OrbitHollowMoon(PlaneBoss boss, HollowMoonState moon)
    {
        var offset = boss.Position - Player.Position;
        float distance = offset.Length();
        var radial = distance > 0.01f ? offset / distance : boss.Facing;
        var tangent = new Vector2(-radial.Y, radial.X);
        moon.ReverseAfter -= Dt;
        float across = Vector2.Dot(Player.Velocity, tangent);
        int circle = MathF.Abs(across) > 1.5f ? Math.Sign(across) : 0;
        moon.CircleTime = circle != 0 && circle == moon.CircleSign ? moon.CircleTime + Dt : 0f;
        moon.CircleSign = circle;
        if (moon.ReverseAfter <= 0f && moon.CircleTime > 0.38f)
        {
            moon.OrbitSign *= -1f;
            moon.ReverseAfter = 2.4f;
            moon.CircleTime = 0f;
        }
        float radius = MathF.Max(7f, boss.Radius + Radius + 3f);
        var wish = tangent * (2.65f * moon.OrbitSign) + radial * Math.Clamp((radius - distance) * 0.8f, -2.4f, 2.4f);
        var centre = ArenaCenter - boss.Position;
        float rim = ArenaRadius - boss.Radius - 3f;
        if (centre.LengthSquared() > rim * rim) wish += SafeNormalize(centre) * 3f;
        moon.Velocity = MoveToward(moon.Velocity, wish, Dt * 3.2f);
        Move(ref boss.Position, ref moon.Velocity, boss.Radius, report: false);
        if (boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Volley) moon.Aim = -radial;
        if (moon.Velocity.LengthSquared() > 0.1f) boss.Facing = SafeNormalize(moon.Velocity);
    }

    void DamageHollowMoon(PlaneBoss boss, HollowMoonState moon, float damage, Vector2 direction, bool quiet)
    {
        bool exposed = boss.Act == BossAct.Window || boss.Act == BossAct.Telegraph && moon.Attack == HollowMoonAttack.Summon;
        float next = boss.MaxHp * (4 - boss.Phase) / 4f;
        float amount = Math.Clamp(damage * (exposed ? 1f : 0.45f), 0f, MathF.Max(0f, boss.Hp - next));
        if (amount <= 0f || moon.PhaseChanged == Tick) return;
        boss.Hp -= amount;
        if (!quiet) Events.Add(new PlaneEvent(PlaneEventType.BossHit, boss.Position, direction, amount, Visible: moon.Illuminated));
        if (boss.Hp > next) return;
        if (boss.Phase == 4)
        {
            FreeBoss(boss);
            return;
        }
        boss.Phase++;
        moon.PhaseChanged = Tick;
        moon.Paths.Clear();
        SetHollowMoonAct(boss, moon, BossAct.Window, 0.75f);
        Events.Add(new PlaneEvent(PlaneEventType.BossMutates, boss.Position, Vector2.Zero, boss.Phase));
    }

    void SummonHollowMoonBrood(PlaneBoss boss, HollowMoonState moon)
    {
        float start = _bossRng.Range(0f, MathF.Tau);
        int spawned = 0;
        const int slots = 12;
        for (int i = 0; i < slots && spawned < HollowMoonBoss.SummonCount; i++)
        {
            float angle = start + (i * 5 % slots) * MathF.Tau / slots;
            var spot = boss.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (boss.Radius + 3.1f);
            if (Vector2.DistanceSquared(spot, Player.Position) < (Radius + 2.5f) * (Radius + 2.5f)) continue;
            if (Bud(spot, -1, drink: false, born: true, fit: true) is not { } m) continue;
            m.SummonedByHollowMoon = true;
            if (m.Kind == MurkKind.Shoal) m.Kind = MurkKind.Basic;
            WakeOnPlayer(m);
            spawned++;
        }
        moon.WaveRadius = 0f;
        moon.WaveOrigin = boss.Position;
        moon.WaveHit = false;
        Events.Add(new PlaneEvent(PlaneEventType.HollowMoonWave, boss.Position, Vector2.Zero, HollowMoonBoss.WaveReach));
    }

    void StepHollowMoonWave(HollowMoonState moon)
    {
        if (moon.WaveRadius < 0f) return;
        float previous = moon.WaveRadius;
        moon.WaveRadius += HollowMoonBoss.WaveReach * Dt / HollowMoonBoss.WaveSeconds;
        var away = Player.Position - moon.WaveOrigin;
        float distance = away.Length();
        if (!moon.WaveHit && distance + Radius >= previous && distance - Radius <= moon.WaveRadius)
        {
            moon.WaveHit = true;
            if (Player.DashInvulnerableTimer <= 0f) Player.Velocity += SafeNormalize(away) * 14f;
        }
        if (moon.WaveRadius >= HollowMoonBoss.WaveReach) moon.WaveRadius = -1f;
    }

    void ThrowHollowMoonInk(PlaneBoss boss, HollowMoonState moon)
    {
        int count = Math.Clamp(Math.Max(moon.Attack == HollowMoonAttack.MirrorVolley ? moon.MirrorCount : 1, moon.Shot.Multishot), 1, HollowMoonBoss.MaxVolley);
        float speed = BlightTuning.ThrowSpeed * moon.ShotSpeed * 1.18f;
        float damage = 8f * HollowMoonInkDamage(moon);
        float radius = HollowMoonInkRadius(moon);
        float spread = Math.Clamp(moon.Shot.SpreadDeg, 6f, 12f) * MathUtil.Deg2Rad;
        moon.Paths.Clear();
        for (int i = 0; i < count; i++)
        {
            var heading = Rotate(moon.Aim, (i - (count - 1) * 0.5f) * spread);
            var from = boss.Position + heading * boss.Radius * 0.84f;
            var path = boss.Phase == 3 ? new List<Vector2> { from } : null;
            if (path is not null) moon.Paths.Add(path);
            MurkShots.Add(new MurkShot
            {
                Position = from, From = from, Velocity = heading * speed, Radius = radius, Damage = damage,
                Life = 2.4f * moon.ShotRange,
                HollowMoon = new HollowMoonInk
                {
                    Path = path, Heading = heading, Bounces = Math.Min(1, moon.Shot.Bounces), Homing = moon.Shot.Homing,
                    Wave = moon.Shot.Wave, Turn = i * MathF.PI, Grow = moon.Shot.Grow, Radius = radius,
                },
            });
        }
        Events.Add(new PlaneEvent(PlaneEventType.BossVolley, boss.Position, moon.Aim, count));
    }

    void RecallHollowMoonInk(HollowMoonState moon)
    {
        foreach (var path in moon.Paths)
        {
            if (path.Count < 2) continue;
            var from = path[^1];
            MurkShots.Add(new MurkShot
            {
                Position = from, From = from, Radius = HollowMoonInkRadius(moon),
                Damage = 10f * HollowMoonInkDamage(moon), Life = 3f,
                HollowMoon = new HollowMoonInk
                {
                    Path = path, Returning = true, ReturnIndex = path.Count - 1,
                    Grow = moon.Shot.Grow, Radius = HollowMoonInkRadius(moon),
                },
            });
        }
        moon.Paths.Clear();
    }

    static float HollowMoonInkDamage(HollowMoonState moon) =>
        moon.ShotDamage * Math.Clamp(moon.Shot.DamageMult, 0.7f, 1.4f);

    static float HollowMoonInkRadius(HollowMoonState moon) =>
        BlightTuning.ThrowRadius * 1.8f * moon.ShotSize * Math.Clamp(moon.Shot.SizeMult, 0.65f, 1.5f);

    void StepHollowMoonInk(MurkShot shot, HollowMoonInk ink)
    {
        shot.Life -= Dt;
        if (shot.Life <= 0f) return;
        ink.Age += Dt;
        var before = shot.Position;
        if (ink.Returning && ink.Path is { } path)
        {
            if (ink.ReturnIndex <= 0) { shot.Life = 0f; return; }
            shot.Position = path[--ink.ReturnIndex];
            shot.Velocity = (shot.Position - before) / Dt;
            if (ink.Grow) shot.Radius = ink.Radius * (1f + 0.6f * Math.Clamp(ink.ReturnIndex * Dt, 0f, 1f));
        }
        else
        {
            float speed = shot.Velocity.Length();
            if (ink.Homing && Vector2.DistanceSquared(shot.Position, Player.Position) > 9f)
            {
                var target = SafeNormalize(Player.Position - shot.Position);
                ink.Heading = SafeNormalize(Vector2.Lerp(ink.Heading, target, 0.8f * Dt));
            }
            var direction = ink.Wave ? Rotate(ink.Heading, 0.22f * MathF.Sin(12f * ink.Age + ink.Turn)) : ink.Heading;
            shot.Velocity = direction * speed;
            shot.Position += shot.Velocity * Dt;
            if (ink.Grow) shot.Radius = ink.Radius * (1f + 0.6f * Math.Clamp(ink.Age, 0f, 1f));
            if (!Map.IsOpen(shot.Position))
            {
                if (ink.Bounces-- <= 0) { shot.Life = 0f; return; }
                var inward = SafeNormalize(ArenaCenter - before);
                ink.Heading = Vector2.Reflect(ink.Heading, inward);
                shot.Position = before;
            }
            ink.Path?.Add(shot.Position);
        }
        if (ReachesHer(shot.Position, shot.Radius, out var struck))
        {
            shot.Life = 0f;
            HurtPlayer(shot.Damage, SafeNormalize(shot.Velocity), DamageSource.HollowMoon, struck);
        }
    }

    void SnapHollowMoon(PlaneBoss boss, HollowMoonState moon)
    {
        moon.SnapFlash = 0.24f;
        var tip = boss.Position + moon.Aim * HollowMoonBoss.SnapReach;
        if (Geo.SegmentDistance(Player.Position, boss.Position, tip) < Radius + 0.4f)
        {
            var away = SafeNormalize(Player.Position - boss.Position);
            if (HurtPlayer(12f, away, DamageSource.HollowMoon)) Player.Velocity += away * 8f;
        }
        Events.Add(new PlaneEvent(PlaneEventType.HollowMoonSnap, boss.Position, moon.Aim, HollowMoonBoss.SnapReach));
    }

    void RememberHollowMoonAttacks()
    {
        if (Boss?.HollowMoon is not { } moon) return;
        foreach (var e in Events)
        {
            if (e.Type == PlaneEventType.Shot)
            {
                moon.MirrorArm = false;
                moon.LastVolley = Math.Clamp((int)e.Size, 1, HollowMoonBoss.MaxVolley);
            }
            else if (e.Type == PlaneEventType.OralArmSnapped) moon.MirrorArm = true;
        }
    }
}
