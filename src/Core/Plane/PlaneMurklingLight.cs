using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

public sealed partial class PlaneWorld
{
    public const int MurklingWakeTicks = 2 * TickRate;
    public const int MurklingCalmTicks = 3 * TickRate;
    /// <summary>How near (metres past her body and its shell) she counts as touching a murkling.</summary>
    public const float MurklingTouch = 0.1f;

    void UpdateMurklingLight(Murkling murk)
    {
        // (0.289.0) Touched, it wakes, lit or not: her body against its shell.
        // (Not in her Ember Glass's light with its Deep Sleep.)
        if (!murk.Activated && !(Beams.DeepSleep && BeamOn) && Vector2.Distance(murk.Position, Player.Position) <= Radius + HullOf(murk) + MurklingTouch)
            WakeOnPlayer(murk);
        // (0.433.0) One lying in the kelp wakes as she comes by with her light on, lit or not.
        if (!murk.Activated && BeamOn && !Beams.Ember && Vector2.Distance(murk.Position, Player.Position) < HabitatTuning.KelpAmbush && InKelp(murk.Position))
            WakeOnPlayer(murk);
        if (Options.BeamOnly && murk.Activated && !murk.Provoked && murk.LockedLight?.Owner != Her)
            CalmMurkling(murk);
        var source = IlluminatingMurkling(murk, out float wakes);
        bool herLight = source is not null && IsClementinesLight(source);
        murk.Illuminated = source is not null;
        bool staysAlert = Options.BeamOnly ? herLight || murk.Dividing : murk.Illuminated;
        // (0.359.0) A hunter does not lose her when her light leaves it: only once she is far off a while (PlaneHunters.cs).
        bool hunts = Options.Hunters && murk.Hunter;
        bool losing = hunts
            ? murk.Activated && Vector2.Distance(murk.Position, Player.Position) > murk.Sense * HunterTuning.LoseAt
            : murk.Activated && !murk.Provoked && !staysAlert;
        // (0.433.0) Dark among the kelp, she is lost to it soon, however it hunts her, unless it is right beside her.
        bool lost = murk.Activated && DarkInKelp && Vector2.Distance(murk.Position, Player.Position) > HabitatTuning.KelpNear;
        murk.UnlitTicks = losing || lost ? murk.UnlitTicks + 1 : 0;
        int calm = hunts ? (int)(HunterTuning.LoseSeconds * TickRate) : MurklingCalmTicks;
        if (murk.UnlitTicks >= (lost ? Math.Min(calm, (int)(HabitatTuning.KelpLose * TickRate)) : calm)) CalmMurkling(murk);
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
            else if (ReadyToTrigger(murk, herLight, wakes)) WakeOnPlayer(murk);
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

    /// <param name="wakes">How fast this light wakes it (LightEmitter.Wakes): at 0.6 it counts three steps in five.</param>
    bool ReadyToTrigger(Murkling murk, bool lit, float wakes = 1f)
    {
        // (0.259.0) A harder one wakes sooner (its threat band's wake time).
        // (The Lighthouse build: a beam that turns by itself wakes at once whatever it passes over.)
        int wake = Player.Lighthouse > 0f ? 1 : WakeTicksFor(murk);
        int counts = (int)((double)Tick * wakes) - (int)((double)(Tick - 1) * wakes);
        murk.IlluminationTicks = lit && wakes > 0f ? Math.Min(murk.IlluminationTicks + counts, wake) : 0;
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
            Worth: MurkThreatTuning.Reward[(int)murk.Threat] * (1 + murk.EliteTier), ReleasedCore: defeated && Options.RubyMurklings && !murk.Brood));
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

    /// <summary>A bang wakes every sleeper this near it, rock between or not.</summary>
    void WakeWithin(Vector2 at, float reach)
    {
        if (!Options.RubyMurklings) return;
        foreach (var m in Murklings)
            if (m.Present && !m.Activated && Vector2.Distance(m.Position, at) <= reach + m.ShellRadius) WakeOnPlayer(m);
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

    LightEmitter? IlluminatingMurkling(Murkling murk) => IlluminatingMurkling(murk, out _);

    /// <param name="wakes">How fast the light on it wakes it: the most of any on it.</param>
    LightEmitter? IlluminatingMurkling(Murkling murk, out float wakes)
    {
        wakes = Options.BeamOnly ? 0f : 1f;
        LightEmitter? best = null;
        float brightest = 0f;
        float shell = murk.ShellRadius;
        foreach (var source in Lights.All)
        {
            if (!source.Shining) continue;
            // (0.361.0) Only her light shows a Murkling (her glow, beam and shots): a lumen's, a plant's or a crystal's does not.
            if (Options.BeamOnly && !IsClementinesLight(source)) continue;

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
            // Her light first: any of it on the creature is the light it is in.
            if (strength > 0f && Options.BeamOnly)
            {
                best ??= source;
                wakes = MathF.Max(wakes, source.Wakes);
                if (wakes >= 1f) return best;
                continue;
            }
            if (strength <= brightest) continue;
            best = source;
            brightest = strength;
        }
        return best;
    }

    /// <summary>Her glow and beams, her shots' light, (0.361.0) her blasts' flashes (her grenades, bombs and bursts), her Afterglow's pools and her cast-off double.</summary>
    bool IsClementinesLight(LightEmitter source) => source.Owner == Her || source.Owner is BlastFlash or LingerPool or LeftLight || EmittingShot(source) is not null;
}
