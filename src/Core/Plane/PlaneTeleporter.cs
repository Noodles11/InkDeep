using System;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Plane;

public static class TeleporterTuning
{
    public const float SpawnShare = 0.20f, HitChance = 0.50f;
    public const float VanishSeconds = 0.25f, TransitSeconds = 0.34f;
    public const int AppearTicks = 33, RecoveryTicks = 3 * PlaneWorld.TickRate / 2;
    public const float Near = 2.8f, Far = 4.2f;
}

public sealed partial class PlaneWorld
{
    // Discrete hits can trigger a phase shift. Continuous beam wear is handled by CorruptionMeter.Sear.
    bool HitMurkling(Murkling murk, float light)
    {
        if (!murk.Present || murk.Corruption.Empty || light <= 0f) return false;
        if (murk.Corruption.Hit(light)) return true;
        EliteStruck(murk);
        ProvokeMurkling(murk);
        TryHitTeleport(murk);
        return false;
    }

    void TryHitTeleport(Murkling murk)
    {
        if (murk.Kind == MurkKind.Teleporter && murk.Present && Tick >= murk.TeleportReadyTick
            && _blightRng.NextFloat() < TeleporterTuning.HitChance)
            BeginMurklingTeleport(murk);
    }

    bool BeginMurklingTeleport(Murkling murk)
    {
        if (Defeated || !murk.Present || Tick < murk.TeleportReadyTick) return false;
        WakeOnPlayer(murk);
        murk.Bud = 0f;
        murk.Draw = null;
        murk.TeleportOpened = true;
        murk.TeleportTime = TeleporterTuning.TransitSeconds;
        murk.Clinging = false;
        murk.Shaken = 0f;
        murk.Velocity = murk.Knock = Vector2.Zero;
        bool visible = MurklingShellLit(murk);
        murk.Illuminated = false;
        Events.Add(new PlaneEvent(PlaneEventType.MurklingVanished, murk.Position, Vector2.Zero, murk.Radius, Visible: visible));
        return true;
    }

    void StepMurklingTeleport(Murkling murk)
    {
        murk.TeleportTime = MathF.Max(0f, murk.TeleportTime - Dt);
        if (murk.Phasing || Defeated) return;

        var her = Player.Position;
        var landing = TeleporterLanding(murk, her);
        murk.Position = landing ?? murk.Position;
        murk.Target = her;
        murk.Aim = SafeNormalize(her - murk.Position);
        murk.Illuminated = IlluminatingMurkling(murk) is not null;
        murk.TeleportFullTick = Tick + TeleporterTuning.AppearTicks;
        murk.TeleportReadyTick = murk.TeleportFullTick + TeleporterTuning.RecoveryTicks;
        Events.Add(new PlaneEvent(PlaneEventType.MurklingReappeared, murk.Position, murk.Aim, murk.Radius, Visible: !Options.RubyMurklings || murk.Illuminated));
    }

    Vector2? TeleporterLanding(Murkling murk, Vector2 her)
    {
        float start = _blightRng.Range(0f, MathF.Tau);
        float gap = murk.Radius + Radius;
        float near = MathF.Max(TeleporterTuning.Near, gap + 1.1f);
        float far = MathF.Max(TeleporterTuning.Far, near + 0.8f);
        const int bearings = 16;
        for (int ring = 0; ring < 3; ring++)
        {
            float distance = ring == 0 ? far : ring == 1 ? near : gap + 0.7f;
            for (int i = 0; i < bearings; i++)
            {
                float angle = start + (i + ring * 0.5f) * MathF.Tau / bearings;
                var at = her + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                if (!Clear(at, murk.Body) || !LineOfSight(at, her) || OverlapsMurkling(at)) continue;
                // (0.251.0) It comes back only in the dark: her beam and any other light (not her glow) fence it out.
                if (InClearWater(at, murk.Body) || LightQuery.Total(Lights.All.Where(l => l != Aura), at, Sight) > DangerTuning.Dark) continue;
                return at;
            }
        }
        return null;

        bool OverlapsMurkling(Vector2 at)
        {
            foreach (var other in Murklings)
            {
                if (other == murk || !other.Present) continue;
                float clearance = murk.Body + other.Body;
                if (Vector2.DistanceSquared(at, other.Position) < clearance * clearance) return true;
            }
            return false;
        }
    }
}
