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

        var source = IlluminatingMurkling(murk);
        if (source is null)
        {
            murk.IlluminationTicks = 0;
            return;
        }
        murk.IlluminationTicks = Math.Min(murk.IlluminationTicks + 1, MurklingWakeTicks);
        if (murk.IlluminationTicks < MurklingWakeTicks) return;

        if (!murk.Activated) murk.ThrowTimer = 0f;
        murk.Activated = true;
        // The light has already been on it through the wake-up. A fresh dazzle needs a later break in illumination.
        if (!_glare.TryGetValue(murk, out var glare)) _glare[murk] = glare = new Glare();
        glare.Dark = 0f;
        glare.Seen = Tick;
        // Her rays and aura are the same moving source, even if the activating ray is later removed.
        murk.LockedLight = murk.Light = source.Owner == Her ? Aura : source;
    }

    /// <summary>
    /// (0.153.0) A dormant murkling (its light not yet woken): it wanders as a lumen does (Wander), and its core looks
    /// like one. Swum into blind (not lit first), it wakes on her at once and strikes her: DashDamage, knocked away as a
    /// regular one's dash knocks her (by its size), and it bounces off.
    /// </summary>
    void StepDormant(Murkling murk)
    {
        murk.Target = murk.Position;
        murk.Haunt ??= murk.Position;
        var wish = Wander(murk.Position, murk.Haunt.Value, murk.Seed, murk.Turn);
        var was = murk.Position;
        float meant;
        if (murk.IsMagnet)
        {
            var motion = murk.Magnet ??= new MagnetMotion();
            motion.Form(false);
            meant = MoveMagnet(murk, motion, wish);
        }
        else
        {
            murk.Velocity += (wish - murk.Velocity) * MathF.Min(1f, SpeckTuning.Drag * Dt);
            meant = murk.Velocity.Length() * Dt;
            Move(ref murk.Position, ref murk.Velocity, murk.Body, report: false);
        }
        // (Met rock: it turns about, as a lumen does.)
        if (meant > 1e-4f && Vector2.Distance(was, murk.Position) < meant * 0.5f) murk.Turn += MathF.PI;
        var p = Player;
        var to = p.Position - murk.Position;
        float d = to.Length();
        if (d >= murk.Radius + Radius) return;
        var dir = SafeNormalize(to);
        murk.IlluminationTicks = MurklingWakeTicks;
        murk.Activated = true;
        murk.LockedLight = murk.Light = Aura;
        if (HurtPlayer(MurkStrikeTuning.DashDamage * MurklingDamageScale(murk), dir, DamageSource.Murkling)) p.Velocity += dir * MurkStrikeTuning.Knock * murk.Radius;
        murk.Velocity = -dir * MurkStrikeTuning.Bounce;
        Events.Add(new PlaneEvent(PlaneEventType.MurklingDash, murk.Position, dir));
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
                strength = CreatureBeamLight(source, murk.Position, 0f, murk.Radius, murk) * source.Intensity;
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
