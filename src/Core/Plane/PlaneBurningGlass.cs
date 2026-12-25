using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// Burning Glass (docs/PEARLS.md, "Optics"): her beam held on one creature gathers to a point (BeamSheet.BurnFocus) and
/// burns its corruption away, up to a share of it, for the lumens shots of the same damage cost. It wakes at once.
/// </summary>
public sealed partial class PlaneWorld
{
    /// <summary>The creature her beam is held on, how long (s), and how long it has been off it.</summary>
    public object? BurnOn { get; private set; }
    public float BurnHeld { get; private set; }
    float _burnOff;

    /// <summary>How far her focus has gathered (0..1: it burns).</summary>
    public float BurnGathered => BurnOn is null || Beams.BurnFocus <= 0f ? 0f : MathF.Min(1f, BurnHeld / Beams.BurnFocus);

    void StepBurningGlass()
    {
        var sheet = Beams;
        if (sheet.BurnFocus <= 0f || !BeamOn || Defeated)
        {
            (BurnOn, BurnHeld, _burnOff) = (null, 0f, 0f);
            return;
        }
        object? on = null;
        Vector2 at = default;
        float nearest = float.MaxValue;
        foreach (var (kin, where) in CorruptedNow())
        {
            var meter = MeterOf(kin);
            if (meter is null || meter.Empty || meter.Burnt >= sheet.BurnMost * meter.Max || CreatureBeamLight(Beam, where, 0f, 0.3f, kin) <= 0f) continue;
            // (The one it is on already, else the nearest to the middle of her beam.)
            var to = where - Beam.Position;
            float off = kin == BurnOn ? -1f : MathF.Abs(to.X * Beam.Direction.Y - to.Y * Beam.Direction.X);
            if (off < nearest) (nearest, on, at) = (off, kin, where);
        }
        if (on is null || on != BurnOn)
        {
            // (Off it a moment, a steady hand keeps its focus.)
            _burnOff += Dt;
            if (BurnOn is not null && _burnOff <= sheet.BurnKeep) return;
            (BurnOn, BurnHeld) = (on, 0f);
        }
        _burnOff = 0f;
        if (on is null || (BurnHeld += Dt) < sheet.BurnFocus || Guarded(at)) return;
        if (on is Murkling m) ProvokeMurkling(m);
        var burnt = MeterOf(on)!;
        float light = MathF.Min(sheet.BurnRate * burnt.Max * Dt, MathF.Min(burnt.Value, sheet.BurnMost * burnt.Max - burnt.Burnt));
        burnt.Burnt += light;
        BeamBurns = true;
        Spend(light / PlaneCombatTuning.ShotDamage * LumenTuning.Shot, LightUse.Beam);
        if (SearBy(burnt, light, 1f, at)) FreeBurnt(on, light);
    }

    static CorruptionMeter? MeterOf(object kin) => kin switch
    {
        Murkling m => m.Corruption,
        Inkwarden w => w.Corruption,
        Blotter b => b.Corruption,
        Thumpsquirt t => t.Corruption,
        Lashjaw l => l.Corruption,
        _ => null,
    };

    /// <summary>Where a corrupted creature is (null: none).</summary>
    public static Vector2? PlaceOf(object? kin) => kin switch
    {
        Murkling m => m.Position,
        Inkwarden w => w.Position,
        Blotter b => b.Position,
        Thumpsquirt t => t.Position,
        Lashjaw l => l.Position,
        _ => null,
    };

    /// <summary>A creature whose last corruption her beam burned away.</summary>
    void FreeBurnt(object kin, float burn)
    {
        switch (kin)
        {
            case Murkling m:
                ReportMurklingHit(m, true, Vector2.Zero, burn);
                BurstMurkling(m, ember: true);
                break;
            case Inkwarden w:
                Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, w.Position, Vector2.Zero, burn, Health: w.Corruption.Max));
                FreeWarden(w);
                break;
            case Blotter b when Corruption is { } field:
                Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, b.Position, Vector2.Zero, burn, Health: b.Corruption.Max));
                BurstBlotter(b, field);
                break;
            case Thumpsquirt t:
                Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, t.Position, Vector2.Zero, burn, Health: t.Corruption.Max));
                BurstThump(t);
                break;
            case Lashjaw l:
                if (l.Phase == 2) Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, l.Position, Vector2.Zero, burn, Health: l.Corruption.Max));
                BreakLashjaw(l);
                break;
        }
    }
}
