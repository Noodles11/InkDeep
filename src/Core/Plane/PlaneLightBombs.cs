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
}

/// <summary>A light bomb she dropped, ticking where it lies.</summary>
public sealed class LightBomb
{
    public Vector2 Position;
    /// <summary>Since it was dropped (s): it bursts at LightBombTuning.Fuse.</summary>
    public float Age;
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
        foreach (var bomb in LightBombs)
        {
            bomb.Age += Dt;
            if (bomb.Age >= LightBombTuning.Fuse) BurstLightBomb(bomb.Position);
        }
        LightBombs.RemoveAll(b => b.Age >= LightBombTuning.Fuse);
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
        // She is not spared: in its reach it hurts her and throws her out of it.
        if (RadialStrength(at, Player.Position, Radius, reach) is > 0f and var strength)
        {
            var away = Player.Position - at;
            away = away.LengthSquared() > 1e-6f ? Vector2.Normalize(away) : Player.Aim;
            if (HurtPlayer(LightBombTuning.SelfDamage * (LightBombTuning.EdgeDamage + (1f - LightBombTuning.EdgeDamage) * strength), away, DamageSource.LightBomb))
                Push(away * LightBombTuning.Knock * (0.25f + 0.75f * strength));
        }
        // (The view draws it as her other blasts: GrenadeBurst, Size its reach.)
        Events.Add(new PlaneEvent(PlaneEventType.GrenadeBurst, at, Vector2.Zero, reach));
        FlashBlast(at, reach);
    }
}
