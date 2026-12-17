using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// A freed murkling's core (docs/LIGHT-AND-GRAPH.md §4.2): when its meter runs out, its ink shell splashes apart
/// and the light it had drunk hangs where it was, fading over Life seconds. Touching it (within Reach of her) gives her
/// Light HP (PrimeLight for a prime's, LesserLight for a turned fish's), even above her refill limit in a dive.
/// Her Remora Sucker (the
/// magnet) draws cores to her from as far as it draws shells.
/// </summary>
public static class CoreTuning
{
    public const float Life = 1f, Reach = 0.9f;
    public const float ShellBurstSeconds = 0.34f;
    public const float Light = 4f, PrimeLight = 20f, LesserLight = 2f;
    public const float StandardRadius = 0.9f;
}

/// <summary>A freed murkling's light, hanging a moment where it was freed.</summary>
public sealed class PlaneCore
{
    public Vector2 Position, Velocity;
    public float Age, Light;
    /// <summary>Its colour once it is loot (0.296.0): red, green or blue alike.</summary>
    public LightHue Hue = LightHue.White;
    public bool Taken;
    /// <summary>A released ruby core stays at its drop point until collected.</summary>
    public bool Settled, Triggered;
    public CoreMotePose? MainPose, OtherPolePose;
    /// <summary>Gather (Lamprey Mouth): flying to her at once, through anything, never fading on the way.</summary>
    public bool Rush;
    /// <summary>How much of its time is gone (0 new, 1 gone).</summary>
    public float Fade => Math.Clamp(Age / CoreTuning.Life, 0f, 1f);
}

public readonly record struct MurklingDefeat(Murkling Mob, PlaneCore? Core, bool Visible, int Ripple);
public readonly record struct CoreMotePose(Vector2 Offset, float Y, float Red, float Radius, float Light, float Clip, float Indigo);

public sealed partial class PlaneWorld
{
    /// <summary>Freed murklings' cores, hanging until she takes them or they fade.</summary>
    public List<PlaneCore> Cores { get; } = new();
    [field: NonSerialized] public List<MurklingDefeat> MurklingDefeats { get; } = new();

    /// <summary>A freed murkling leaves its core (Drippus Prime's brood, born of its body, leaves none).</summary>
    PlaneCore? LeaveCore(Murkling m)
    {
        if (m.Brood) return null;
        float light = m.Prime ? CoreTuning.PrimeLight : m.Lesser ? CoreTuning.LesserLight : CoreTuning.Light;
        light *= m.Sized ? m.Full / CoreTuning.StandardRadius : MathF.Max(1f, m.FixedGrowth);
        if (Options.RubyMurklings && Options.Specks)
        {
            // (0.312.0) Its loot is a lumen cloud bursting out where its shell shatters, worth what its core was: no core left.
            var drop = AddSpeck(m.Position, LumenTuning.Of(light), Vector2.Zero);
            drop.Hue = CreatureHue();
            drop.Spread = SpeckTuning.DropSpread;
            Events.Add(new PlaneEvent(PlaneEventType.SpecksDropped, m.Position, Vector2.Zero, drop.Value));
            return null;
        }
        var core = new PlaneCore { Position = m.Position, Light = light, Settled = Options.RubyMurklings, Triggered = m.Activated, Hue = CreatureHue() };
        Cores.Add(core);
        return core;
    }

    /// <summary>Her cores: drawn in by the magnet, taken on touch (healing her), gone once faded.</summary>
    void StepCores(float magnet)
    {
        if (Cores.Count == 0) return;
        var p = Player;
        foreach (var core in Cores)
        {
            core.Age += Dt;
            if (!core.Settled && core.Age >= CoreTuning.Life || Defeated)
            {
                core.Taken = true;
                continue;
            }
            if (core.Settled)
            {
                if (core.Age < CoreTuning.ShellBurstSeconds) continue;
                // (0.291.0) A dropped lumen is gathered as a loose one is: drawn to her when she is near and has room.
                var to = p.Position - core.Position;
                float d = to.Length();
                if (Options.LumenGrowth && Run.Carry - Lumens > 1e-4f && d <= SpeckTuning.Draw && d > 1e-4f)
                {
                    var next = core.Position + to / d * MathF.Min(SpeckTuning.DrawSpeed * Dt, d);
                    if (Map.IsOpen(next)) core.Position = next;
                }
            }
            else
            {
                Vector2 to = p.Position - core.Position;
                float d = to.Length();
                if (core.Rush && d > 1e-4f)
                {
                    core.Age = 0f;
                    core.Position += to / d * MathF.Min(EchoTuning.GatherSpeed * Dt, d);
                }
                else if (magnet > 0f && d < Radius + magnet && d > 1e-4f) core.Velocity = to / d * PlaneEconomyTuning.ShellMagnetSpeed;
                else core.Velocity *= MathF.Exp(-4f * Dt);
                var next = core.Position + core.Velocity * Dt;
                if (Map.IsOpen(next)) core.Position = next;
                else core.Velocity = Vector2.Zero;
            }
            if (Vector2.Distance(core.Position, p.Position) > Radius + CoreTuning.Reach) continue;
            float worth = LumenTuning.Of(core.Light);
            if (core.Settled && Options.LumenGrowth)
            {
                worth = MathF.Min(worth, MathF.Max(0f, Run.Carry - Lumens));
                if (worth <= 1e-4f) continue;
                GatherLight(worth, core.Position);
            }
            float before = p.Hp;
            Gain(worth, pastMax: Options.LumenGrowth);
            core.Light = MathF.Max(0f, core.Light - worth * LumenTuning.Hp);
            core.Taken = core.Light <= 0.0001f;
            if (core.Taken) Stats.CoresTaken++;
            Events.Add(new PlaneEvent(PlaneEventType.CoreTaken, core.Position, Vector2.Zero, p.Hp - before));
            // (Its flash and shine, as a loose lumen's.)
            if (core.Settled) Events.Add(new PlaneEvent(PlaneEventType.SpeckGathered, core.Position, Vector2.Zero, worth, Hue: core.Hue));
        }
        Cores.RemoveAll(c => c.Taken);
    }
}
