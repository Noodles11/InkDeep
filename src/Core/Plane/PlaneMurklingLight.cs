using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    public const int MurklingWakeTicks = TickRate;

    void UpdateMurklingLight(Murkling murk)
    {
        if (murk.LockedLight is { } target)
        {
            // Turning a lamp off does not remove its owner. A spent or despawned light has no target left.
            if (target.Id != 0 && target.Owner.Energy > 0f) return;
            murk.LockedLight = null;
            murk.IlluminationTicks = 0;
        }

        // An old save can have an attachment without an activation lock.
        murk.Light = murk.Feeding = null;
        murk.Clinging = false;
        murk.Windup = 0f;
        murk.WindupPrey = null;

        var source = IlluminatingMurkling(murk);
        if (source is null)
        {
            murk.IlluminationTicks = 0;
            return;
        }
        murk.IlluminationTicks = Math.Min(murk.IlluminationTicks + 1, MurklingWakeTicks);
        if (murk.IlluminationTicks < MurklingWakeTicks) return;

        murk.Activated = true;
        // Her rays and aura are the same moving source, even if the activating ray is later removed.
        murk.LockedLight = murk.Light = source.Owner == Her ? Aura : source;
    }

    LightEmitter? IlluminatingMurkling(Murkling murk)
    {
        LightEmitter? best = null;
        float brightest = 0f;
        foreach (var source in Lights.All)
        {
            if (!source.Shining) continue;

            float strength;
            if (source.Shape == LightShape.Cone || Options.SwitchableLight && source == Aura)
                strength = BeamLight(source, murk.Position, 0f, murk.Radius, murk) * source.Intensity;
            else
            {
                // An emitter can touch the near surface before its light reaches the center.
                var offset = murk.Position - source.Position;
                float distance = offset.Length();
                if (distance >= source.Range + murk.Radius) continue;
                var surface = distance > murk.Radius ? source.Position + offset * (1f - murk.Radius / distance) : source.Position;
                strength = LightQuery.Brightness(source, surface);
                if (strength > 0f && !LineOfSight(source.Position, surface)) strength = 0f;
            }
            if (strength <= brightest) continue;
            best = source;
            brightest = strength;
        }
        return best;
    }
}
