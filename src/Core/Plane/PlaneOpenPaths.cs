using System;
using System.Collections.Generic;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>Light left where a beam of hers ended (BeamSheet.PoolLife): how close together, and how many at most.</summary>
public static class PoolTuning
{
    public const float Spacing = 0.55f, Share = 0.35f;
    public const int Most = 90;
}

/// <summary>A pool of her light left where a beam of hers ended: where, how old, how strong at first.</summary>
public sealed class LingerPool : ILightOwner
{
    public Vector2 At;
    public float Age, Life, Reach, Worth;
    internal LightEmitter? Emitter;
    /// <summary>0..1: how much of its light is left.</summary>
    public float Left => Life <= 0f ? 0f : Math.Clamp(1f - Age / Life, 0f, 1f);
    float ILightOwner.Energy => Left;

    float ILightOwner.Absorb(float amount)
    {
        float taken = MathF.Min(MathF.Max(amount, 0f), Left);
        Age += taken * Life;
        return taken;
    }
}

public sealed partial class PlaneWorld
{
    /// <summary>Her pools of light, oldest first.</summary>
    public List<LingerPool> Pools { get; } = new();

    /// <summary>
    /// Her light's step, the bodies gathered: a pool where each of her own beams ends, spaced along what she sweeps; the
    /// pools age and go.
    /// </summary>
    void StepPools()
    {
        for (int i = Pools.Count - 1; i >= 0; i--)
        {
            var pool = Pools[i];
            pool.Age += Dt;
            if (pool.Left <= 0f) RemovePool(i);
            else if (pool.Emitter is { } emitter)
            {
                emitter.Position = pool.At;
                emitter.Intensity = pool.Worth * pool.Left;
            }
        }
        var sheet = Beams;
        if (sheet.PoolLife <= 0f || !BeamOn || Defeated) return;
        foreach (var (ray, worth) in HerBeams)
        {
            if (!ray.Shining || BornOf(ray) is not null) continue;
            var end = BeamStop(ray);
            // (Just short of the rock it lands on.)
            var at = end - ray.Direction * 0.2f;
            bool near = false;
            foreach (var p in Pools)
                if (p.Age < sheet.PoolLife * 0.5f && Vector2.DistanceSquared(p.At, at) < PoolTuning.Spacing * PoolTuning.Spacing)
                {
                    near = true;
                    break;
                }
            if (near) continue;
            float light = BeamFalloff(ray, Vector2.Distance(ray.Position, end));
            var pool = new LingerPool { At = at, Life = sheet.PoolLife, Reach = sheet.PoolReach, Worth = worth * light * PoolTuning.Share };
            if (Options.RubyMurklings)
                pool.Emitter = Lights.Add(new LightEmitter { Owner = pool, Position = at, Range = pool.Reach, Intensity = pool.Worth, Wakes = 0f });
            Pools.Add(pool);
            if (Pools.Count > PoolTuning.Most) RemovePool(0);
        }
    }

    void RemovePool(int index)
    {
        if (Pools[index].Emitter is { } emitter) Lights.Remove(emitter);
        Pools.RemoveAt(index);
    }

    /// <summary>What her pools burn on a creature here (shots' worth).</summary>
    float PoolsOn(Vector2 at, float radius)
    {
        float n = 0f;
        foreach (var p in Pools)
            if (Vector2.DistanceSquared(p.At, at) <= (p.Reach + radius) * (p.Reach + radius)) n += p.Worth * p.Left;
        return n;
    }

    /// <summary>Whether one of her pools lights a creature here (it shows in it).</summary>
    public bool PoolSees(Vector2 at, float radius)
    {
        foreach (var p in Pools)
            if (Vector2.DistanceSquared(p.At, at) <= (p.Reach + radius) * (p.Reach + radius)) return true;
        return false;
    }
}
