using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>Her light bombs (0.247.0): dropped where she is, each bursts with her light when its fuse runs out (hurting her too if she is in it, 0.248.0).</summary>
public static class LightBombTuning
{
    /// <summary>How many she starts each dive with; a shop's stand sells this many for this many shells.</summary>
    public const int Start = 3, Pack = 2, Price = 12;
    /// <summary>The fuse (s); the burst's reach (m), its damage (times a shot's, full at the middle, EdgeDamage at the edge) and its knock.</summary>
    public const float Fuse = 3f, Radius = 4.5f, Damage = 8f, EdgeDamage = 0.35f, Knock = 10f;
    /// <summary>What it takes off her if she is in it (HP at its middle, EdgeDamage of it at the edge; 0.248.0).</summary>
    public const float SelfDamage = 20f;
    /// <summary>How near a shot must pass to set one off (m; 0.250.0).</summary>
    public const float HitRadius = 0.3f;
    /// <summary>
    /// Dormant ones lying on a reef level (0.265.0): DormantBase × the Menace's factor of them (2 on Depth 1, 7 on Depth
    /// 11), none within DormantFromStart of her landing nor DormantApart of each other; the light on one that wakes it.
    /// </summary>
    public const float DormantBase = 2f, DormantFromStart = 12f, DormantApart = 10f, DormantTouch = 0.12f;

    public static int DormantCount(float menace) => (int)MathF.Round(DormantBase * PlaneWorld.MenaceScaleOf(menace));
}

/// <summary>A light bomb she dropped, ticking where it lies.</summary>
public sealed class LightBomb
{
    public Vector2 Position;
    /// <summary>Since it was dropped (s): it bursts at LightBombTuning.Fuse.</summary>
    public float Age;
    /// <summary>Her own shots set it off only once she has left it (she drops it under herself, where her shots start).</summary>
    public bool Armed;
    public bool Burst;
    /// <summary>Lying on the level unlit (0.265.0): its fuse waits until light touches it, then runs as a dropped one's.</summary>
    public bool Dormant;
}

public sealed partial class PlaneWorld
{
    // shortcut: live bombs are not in the Snapshot, so a level resumed mid-fuse loses them; save them if that matters.
    public List<LightBomb> LightBombs { get; } = new();

    void StepLightBombs(bool drop)
    {
        if (drop && Run.LightBombs > 0 && !Defeated)
        {
            Run.LightBombs--;
            LightBombs.Add(new LightBomb { Position = Player.Position });
        }
        // By index: a burst may set off others (SetOffLightBombs); one already passed bursts next step.
        for (int i = 0; i < LightBombs.Count; i++)
        {
            var bomb = LightBombs[i];
            if (bomb.Dormant)
            {
                if (LightAt(bomb.Position) < LightBombTuning.DormantTouch) continue;
                bomb.Dormant = false;
                Events.Add(new PlaneEvent(PlaneEventType.LightBombWoke, bomb.Position, Vector2.Zero));
            }
            bomb.Age += Dt;
            bomb.Armed |= Vector2.Distance(bomb.Position, Player.Position) > LightBombTuning.HitRadius + Radius;
            if (bomb.Age < LightBombTuning.Fuse || bomb.Burst) continue;
            bomb.Burst = true;
            BurstLightBomb(bomb.Position);
        }
        LightBombs.RemoveAll(b => b.Burst);
    }

    /// <summary>Any blast that reaches a bomb sets it off at once (0.250.0).</summary>
    void SetOffLightBombs(Vector2 at, float reach, bool blocked)
    {
        foreach (var bomb in LightBombs)
            if (Vector2.Distance(bomb.Position, at) < reach + LightBombTuning.HitRadius && (!blocked || BlastPathOpen(at, bomb.Position)))
            {
                bomb.Age = MathF.Max(bomb.Age, LightBombTuning.Fuse);
                bomb.Dormant = false;
            }
    }

    /// <summary>A shot that reaches a bomb sets it off at once (hers once she has left it; 0.250.0).</summary>
    bool SetOffLightBombHitBy(PlaneShot shot)
    {
        foreach (var bomb in LightBombs)
            // (A dormant one is woken by a shot's light, not set off by it.)
            if (!bomb.Dormant && bomb.Age < LightBombTuning.Fuse && (bomb.Armed || !shot.FromPlayer) && Reaches(shot, bomb.Position, LightBombTuning.HitRadius))
            {
                bomb.Age = LightBombTuning.Fuse;
                return true;
            }
        return false;
    }

    /// <summary>Lays the level's dormant bombs through the reef water she can reach (only on the reef's levels; PlaneLevelLumens.cs).</summary>
    void PlaceDormantBombs()
    {
        if (Map.FinalArena) return;
        var spots = ReachableReefSpots(LightBombTuning.DormantFromStart);
        if (spots.Count == 0) return;
        var rng = new Rng(Map.Seed ^ ((ulong)Map.Depth << 28) ^ 0xB0B0_D0E5UL);
        var laid = new List<Vector2>();
        int want = LightBombTuning.DormantCount(Map.Menace);
        // Kept apart where the water allows (the spacing gives way after many tries, so the count always holds).
        for (int tries = 0; laid.Count < want; tries++)
        {
            var at = spots[rng.Int(spots.Count)];
            if (tries < 400 && laid.Exists(p => Vector2.Distance(p, at) < LightBombTuning.DormantApart)) continue;
            laid.Add(at);
            LightBombs.Add(new LightBomb { Position = at - Map.SeaOrigin, Dormant = true, Armed = true });
        }
    }

    /// <summary>A grenade's burst, bigger: her light out at a point, hurting and shoving what it reaches (walls shelter).</summary>
    void BurstLightBomb(Vector2 at)
    {
        const float reach = LightBombTuning.Radius;
        float full = PlaneCombatTuning.ShotDamage * LightBombTuning.Damage * DamageScale;
        float DamageAt(object target, Vector2 center, float size)
        {
            float fraction = RadialStrength(at, center, size, reach);
            return fraction <= 0f ? 0f : full * (LightBombTuning.EdgeDamage + (1f - LightBombTuning.EdgeDamage) * fraction);
        }
        ShoveWave(at, reach, LightBombTuning.Knock);
        BurstOnCorruption(at, reach, full, cleanse: false, damageAt: DamageAt);
        foreach (var mob in Mobs)
            if (mob.Alive && DamageAt(mob, mob.Position, mob.Radius) is > 0f and var damage)
                DamageMob(mob, damage, Vector2.Zero);
        BlastBoss(at, reach, full, DamageAt);
        BlastVases(at, reach, blocked: true);
        BreakSecretSeal(at, reach);
        // She is not spared: in its reach it hurts her and throws her out of it.
        if (RadialStrength(at, Player.Position, Radius, reach) is > 0f and var strength)
        {
            var away = Player.Position - at;
            away = away.LengthSquared() > 1e-6f ? Vector2.Normalize(away) : Player.Aim;
            if (HurtPlayer(LightBombTuning.SelfDamage * (LightBombTuning.EdgeDamage + (1f - LightBombTuning.EdgeDamage) * strength), away, DamageSource.LightBomb))
                Push(away * LightBombTuning.Knock * PressureShove(strength));
        }
        // (The view draws it as her other blasts: GrenadeBurst, Size its reach.)
        Events.Add(new PlaneEvent(PlaneEventType.GrenadeBurst, at, Vector2.Zero, reach));
        FlashBlast(at, reach);
    }
}
