using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    public const int MurklingWakeTicks = 2 * TickRate;
    public const int MurklingCalmTicks = 3 * TickRate;
    /// <summary>How near (metres past her body and its shell) she counts as touching a murkling.</summary>
    public const float MurklingTouch = 0.1f;

    void UpdateMurklingLight(Murkling murk)
    {
        // (0.289.0) Touched, it wakes, lit or not: her body against its shell.
        if (!murk.Activated && Vector2.Distance(murk.Position, Player.Position) <= Radius + HullOf(murk) + MurklingTouch)
            WakeOnPlayer(murk);
        if (Options.BeamOnly && murk.Activated && !murk.Provoked && murk.LockedLight?.Owner != Her)
            CalmMurkling(murk);
        var source = IlluminatingMurkling(murk);
        bool herLight = source is not null && IsClementinesLight(source);
        murk.Illuminated = source is not null;
        bool staysAlert = Options.BeamOnly ? herLight || murk.Dividing : murk.Illuminated;
        murk.UnlitTicks = murk.Activated && !murk.Provoked && !staysAlert ? murk.UnlitTicks + 1 : 0;
        if (murk.UnlitTicks >= MurklingCalmTicks) CalmMurkling(murk);
        if (!murk.Activated)
        {
            murk.LockedLight = murk.Light = murk.Feeding = null;
            murk.Clinging = false;
        }

        if (Options.BeamOnly)
        {
            if (murk.Activated)
            {
                // A direct hit still gives a hostile creature a stable target.
                if (murk.LockedLight?.Owner != Her) WakeOnPlayer(murk);
            }
            else if (ReadyToTrigger(murk, herLight)) WakeOnPlayer(murk);
            return;
        }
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

        if (!ReadyToTrigger(murk, murk.Illuminated) || source is null) return;

        if (!murk.Activated)
        {
            murk.ThrowTimer = 0f;
            Events.Add(new PlaneEvent(PlaneEventType.MurklingWoke, murk.Position, Vector2.Zero));
        }
        murk.Activated = true;
        // The light has already been on it through the wake-up. A fresh dazzle needs a later break in illumination.
        if (!_glare.TryGetValue(murk, out var glare)) _glare[murk] = glare = new Glare();
        glare.Dark = 0f;
        glare.Seen = Tick;
        // Her rays and aura are the same moving source, even if the activating ray is later removed.
        murk.LockedLight = murk.Light = source.Owner == Her ? Aura : source;
    }

    static bool ReadyToTrigger(Murkling murk, bool lit)
    {
        // (0.259.0) A harder one wakes sooner (its threat band's wake time).
        int wake = WakeTicksFor(murk);
        murk.IlluminationTicks = lit ? Math.Min(murk.IlluminationTicks + 1, wake) : 0;
        return murk.IlluminationTicks >= wake;
    }

    void ProvokeMurkling(Murkling murk)
    {
        if (!Options.RubyMurklings) return;
        murk.Provoked = true;
        if (!murk.Activated || murk.LockedLight?.Owner != Her) WakeOnPlayer(murk);
    }

    bool MurklingShellLit(Murkling murk) => !Options.RubyMurklings || IlluminatingMurkling(murk) is not null;

    void ReportMurklingHit(Murkling murk, bool defeated, Vector2 direction, float damage)
    {
        Events.Add(new PlaneEvent(defeated ? PlaneEventType.MobDefeated : PlaneEventType.MobHit,
            murk.Position, direction, damage, Source: DamageSource.Murkling, Health: murk.Corruption.Max, Visible: MurklingShellLit(murk),
            Worth: MurkThreatTuning.Reward[(int)murk.Threat], ReleasedCore: defeated && Options.RubyMurklings && !murk.Brood));
    }

    static void CalmMurkling(Murkling murk)
    {
        murk.Activated = murk.Clinging = murk.Sucking = murk.TeleportOpened = false;
        murk.UnlitTicks = murk.IlluminationTicks = 0;
        murk.LockedLight = murk.Light = murk.Feeding = null;
        murk.Windup = murk.Dash = murk.Shaken = murk.HopTime = murk.HopRest = 0f;
        murk.Haunt = murk.Target = murk.Position;
        murk.Knock = murk.Velocity = Vector2.Zero;
        murk.Backwake?.Interrupt();
        murk.Magnet?.Rest();
    }

    void WakeOnPlayer(Murkling murk)
    {
        if (!murk.Activated) Events.Add(new PlaneEvent(PlaneEventType.MurklingWoke, murk.Position, Vector2.Zero));
        murk.Activated = true;
        murk.IlluminationTicks = WakeTicksFor(murk);
        murk.UnlitTicks = 0;
        // The dormant aura still gives her body a stable position to track when the beam goes out.
        murk.LockedLight = murk.Light = Aura;
        murk.Feeding = null;
        murk.Target = Player.Position;
        murk.Windup = murk.Dash = murk.ThrowTimer = 0f;
        murk.HopTime = murk.HopRest = 0f;
        murk.Backwake?.Interrupt();
        // The revealing light gives it a target immediately. Later exposures can still dazzle it.
        if (!_glare.TryGetValue(murk, out var glare)) _glare[murk] = glare = new Glare();
        glare.Dark = glare.Frozen = 0f;
        glare.Seen = Tick;
    }

    /// <summary>A dormant Murkling drifts like the lumen its core resembles.</summary>
    void StepDormant(Murkling murk)
    {
        murk.Target = murk.Position;
        murk.Haunt ??= murk.Position;
        if (StepDormantHabitat(murk)) return;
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
    }

    LightEmitter? IlluminatingMurkling(Murkling murk)
    {
        LightEmitter? best = null;
        float brightest = 0f;
        float shell = murk.ShellRadius;
        foreach (var source in Lights.All)
        {
            if (!source.Shining) continue;

            float strength;
            // Only a registered aura can be in this list. Accessing Aura here can add it during iteration.
            if (source.Shape == LightShape.Cone || Options.SwitchableLight && source == _aura)
                strength = CreatureBeamLight(source, murk.Position, 0f, shell, murk) * source.Intensity;
            else
            {
                // An emitter can touch the near surface before its light reaches the center.
                var offset = murk.Position - source.Position;
                float distance = offset.Length();
                if (distance >= source.Range + shell) continue;
                var surface = distance > shell ? source.Position + offset * (1f - shell / distance) : source.Position;
                strength = LightQuery.Brightness(source, surface);
                if (strength > 0f && !LineOfSight(source.Position, surface)) strength = 0f;
            }
            // A dormant creature may be in both kinds of light. Give her light priority over any brighter lamp.
            if (strength > 0f && Options.BeamOnly && IsClementinesLight(source)) return source;
            if (strength <= brightest) continue;
            best = source;
            brightest = strength;
        }
        return best;
    }

    bool IsClementinesLight(LightEmitter source) => source.Owner == Her || EmittingShot(source) is not null;
}
