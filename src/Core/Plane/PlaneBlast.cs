using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// An underwater blast's flash (docs/superpowers/specs/2026-12-10-underwater-blast-design.md): her grenades and her
/// cavitation light everything round them for a moment, as a bubble of hot air swells (Grow), holds, and is crushed by
/// the water (Pop to Out), its light shrinking with it and gone. Reach is × the blast's radius. At most MostFlashes at
/// once: a blast within Merge × its radius of a young one (younger than Grow) brightens that one instead.
/// </summary>
public static class BlastTuning
{
    public const float Grow = 0.09f, Pop = 0.2f, Out = 0.26f;
    public const float Reach = 1.5f, Intensity = 1.3f, Merge = 0.75f;
    public const int MostFlashes = 4;

    /// <summary>The bubble's size against its radius this long after the blast (0 once crushed), for the light and the view.</summary>
    public static float Bubble(float age)
    {
        if (age < 0f || age >= Out) return 0f;
        if (age < Grow)
        {
            float g = 1f - age / Grow;
            return 1f - g * g * g;
        }
        if (age < Pop) return 1f;
        float c = (age - Pop) / (Out - Pop);
        return 1f - c * c;
    }
}

/// <summary>A blast's flash: a light (not hers, not to be drunk) while its bubble lasts.</summary>
public sealed class BlastFlash : ILightOwner
{
    public Vector2 At;
    public float Radius, Age;
    public LightEmitter? Emitter { get; internal set; }
    float ILightOwner.Energy => Age < BlastTuning.Out ? 1f : 0f;
    float ILightOwner.Absorb(float amount) => 0f;
}

public sealed partial class PlaneWorld
{
    /// <summary>The blasts' flashes shining now (BlastTuning).</summary>
    public List<BlastFlash> Flashes { get; } = new();

    /// <summary>A blast here, this wide: its flash lights the water round it, as any light does, till the pop.</summary>
    public void FlashBlast(Vector2 at, float radius)
    {
        foreach (var f in Flashes)
            if (f.Age < BlastTuning.Grow && Vector2.Distance(f.At, at) < BlastTuning.Merge * MathF.Max(f.Radius, radius))
            {
                f.Radius = MathF.Max(f.Radius, radius);
                Shine(f);
                return;
            }
        // (Past the cap the blast still bursts; it only lights nothing of its own: the others are lighting it.)
        if (Flashes.Count >= BlastTuning.MostFlashes) return;
        var flash = new BlastFlash { At = at, Radius = radius };
        flash.Emitter = Lights.Add(new LightEmitter
        {
            Owner = flash, Position = at, Intensity = BlastTuning.Intensity, Drinkable = false,
            Colour = new Vector3(1f, 0.88f, 0.62f),
        });
        Shine(flash);
        Flashes.Add(flash);
    }

    static void Shine(BlastFlash f)
    {
        if (f.Emitter is { } e) e.Range = f.Radius * BlastTuning.Reach * (f.Age < BlastTuning.Pop ? 1f : MathF.Max(BlastTuning.Bubble(f.Age), 0.15f));
    }

    void StepFlashes()
    {
        for (int i = Flashes.Count - 1; i >= 0; i--)
        {
            var f = Flashes[i];
            f.Age += Dt;
            if (f.Age >= BlastTuning.Out)
            {
                if (f.Emitter is { } e) Lights.Remove(e);
                Flashes.RemoveAt(i);
            }
            else Shine(f);
        }
    }
}
