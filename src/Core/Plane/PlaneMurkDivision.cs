using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

public static class MurkDivisionTuning
{
    public const float LumensToDivide = 0.04f;
    public const int DivisionTicks = 3 * PlaneWorld.TickRate / 2;
    public const float DaughterSpacing = 1.12f;
}

public sealed partial class PlaneWorld
{
    void GrowSucker(Murkling murk, float stolenHp)
    {
        if (!Options.RubyMurklings || !murk.IsSucker || Defeated) return;
        const float needed = MurkDivisionTuning.LumensToDivide * LumenTuning.Hp;
        murk.DrainedForDivision = MathF.Min(needed, murk.DrainedForDivision + stolenHp);
        murk.Radius = murk.Body = murk.GrownRadius * MurkSizeTuning.BodyShare;
        if (murk.DrainedForDivision < needed || !TrySetDivisionAxis(murk)) return;

        murk.DivisionTicksLeft = MurkDivisionTuning.DivisionTicks;
        murk.Clinging = false;
        murk.Windup = murk.Dash = 0f;
        murk.Knock = murk.Velocity = Vector2.Zero;
    }

    bool TrySetDivisionAxis(Murkling murk)
    {
        var toward = SafeNormalize(Player.Position - murk.Position);
        if (toward == Vector2.Zero) toward = Vector2.UnitX;
        const int bearings = 12;
        // Make room for the visible shells where possible. The old spacing still works in narrow water.
        ReadOnlySpan<float> scales = [MurkSizeTuning.ShellScale, 1f];
        foreach (float scale in scales)
        {
            float radius = murk.Full * MurkSizeTuning.BodyShare * scale;
            float side = radius * MurkDivisionTuning.DaughterSpacing;
            for (int i = 0; i < bearings; i++)
            {
                var axis = Rotate(toward, MathF.PI * i / bearings);
                var offset = axis * side;
                if (!Clear(murk.Position - offset, radius) || !Clear(murk.Position + offset, radius)
                    || !LineOfSight(murk.Position - offset, murk.Position + offset)) continue;
                murk.DivisionAxis = axis;
                murk.OffspringSpacing = side;
                return true;
            }
        }
        return false;
    }

    void StepSuckerDivision(Murkling parent)
    {
        if (Defeated || --parent.DivisionTicksLeft > 0) return;
        var centre = parent.Position;
        var offset = parent.DivisionAxis * parent.DivisionHalfSpacing;

        // Share the remaining shell and what it holds between the two cores.
        var meter = parent.Corruption;
        // (A grazing one splits in its sleep: both stay dormant.)
        bool awake = parent.Activated;
        meter.Max *= 0.5f;
        meter.Value *= 0.5f;
        meter.LastHit *= 0.5f;
        parent.AppliedThreat *= 0.5f;
        parent.Specks *= 0.5f;
        parent.Matter *= 0.5f;

        var daughter = new Murkling
        {
            Position = centre + offset,
            Full = parent.Full, Radius = parent.Full * MurkSizeTuning.BodyShare, Body = parent.Full * MurkSizeTuning.BodyShare,
            Grade = parent.Grade, Kind = parent.Kind, Bud = 0f,
            Seed = _blightRng.Range(0f, 100f), ClingDrain = parent.ClingDrain,
            NerveCooldown = parent.NerveCooldown, Provoked = parent.Provoked,
            Area = parent.Area, Guarding = parent.Guarding, Home = parent.Home, HomeRadius = parent.HomeRadius,
            Brood = parent.Brood, Habitat = parent.Habitat, SummonedByHollowMoon = parent.SummonedByHollowMoon,
            Trait = parent.Trait, Ward = parent.Ward, Shell = parent.Shell,
            Corruption = new CorruptionMeter(meter.Max) { Value = meter.Value, Since = meter.Since, LastHit = meter.LastHit },
            AppliedThreat = parent.AppliedThreat, Specks = parent.Specks, Matter = parent.Matter,
            DivisionAxis = -parent.DivisionAxis,
        };
        parent.Position = centre - offset;
        parent.DrainedForDivision = 0f;
        parent.Radius = parent.Body = parent.Full * MurkSizeTuning.BodyShare;
        parent.Knock = parent.Velocity = Vector2.Zero;
        if (awake)
        {
            WakeOnPlayer(parent);
            WakeOnPlayer(daughter);
        }
        parent.Illuminated = IlluminatingMurkling(parent) is not null;
        daughter.Illuminated = IlluminatingMurkling(daughter) is not null;
        _madeLater.Add(daughter);
    }
}
