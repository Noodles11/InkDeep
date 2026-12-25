using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// Her active pearls (docs/PEARLS.md, "Active"): one carried at a time, each use paid in lumens (ActiveSheet; no recharge),
/// refused when it would take her last spark. Maelstrom is in PlaneWhirl.cs, Tide Pulse in PlanePushWave.cs, Prism Pearl
/// in PlanePrism.cs.
/// </summary>
public sealed partial class PlaneWorld
{
    /// <summary>What a use of the pearl she carries is (null: none).</summary>
    public ActiveSheet? Use => ActiveSheet.Of(Run.Loadout);

    void StepActive(in PlaneInput input)
    {
        var p = Player;
        p.ShieldTimer -= Dt;
        StepDawn();
        if (Marking > 0f)
        {
            Marking = MathF.Max(0f, Marking - Dt);
            foreach (var m in Murklings) m.Marked = MathF.Max(0f, m.Marked - Dt);
        }
        if (p.ShieldTimer > 0f && Use is { Throws: true }) ThrowOff();
        if (!input.UseActive || Run.Active?.Active is not { } spec || Use is not { } use) return;
        if (!ActiveAffordable)
        {
            Events.Add(new PlaneEvent(PlaneEventType.ActiveNotReady, p.Position, Vector2.Zero));
            return;
        }
        switch (spec.Action)
        {
            case ActiveAction.Whirl:
                if (PearlWhirls) return;
                BeginWhirl(use.Time);
                break;
            case ActiveAction.BubbleShield:
                p.ShieldTimer = use.Time;
                break;
            case ActiveAction.Prism:
                p.PrismShare = use.Share;
                BeginPrism(use.Time);
                break;
            case ActiveAction.PushWave:
                BeginPushWave(use.Time, use.Reach);
                break;
            case ActiveAction.Daybreak:
                BeginDawn(use);
                break;
            case ActiveAction.Sounding:
                Sound(use);
                break;
        }
        Spend(use.Cost, LightUse.Pearl);
        Events.Add(new PlaneEvent(PlaneEventType.ActiveUsed, p.Position, Vector2.Zero));
    }

    /// <summary>Bubble Shield keeps her own shots in (Open Bubble does not).</summary>
    bool ShutIn => Player.ShieldTimer > 0f && Use is not { Shoots: true };

    /// <summary>Springy Film: every Murkling at the bubble is thrown off it, dazed.</summary>
    void ThrowOff()
    {
        foreach (var m in Murklings)
        {
            var off = m.Position - Player.Position;
            if (m.Present && !m.Clinging && TouchesHer(m, off.Length())) FlingOff(m, off);
        }
    }

    /// <summary>Daybreak's light, while everything it reached stands still (null: none); the sleepers it will wake.</summary>
    public LeftLight? Dawn { get; private set; }
    public float DawnReach { get; private set; }
    readonly List<Murkling> _dawnWakes = new();

    void BeginDawn(ActiveSheet use)
    {
        if (Dawn?.Emitter is { } old) Lights.Remove(old);
        var at = Player.Position;
        DawnReach = use.Reach;
        Dawn = new LeftLight { Position = at, Life = use.Time };
        Dawn.Emitter = Lights.Add(new LightEmitter { Owner = Dawn, Position = at, Range = use.Reach, Intensity = LightTuning.BeamIntensity, Drinkable = false, Wakes = 0f });
        Still(at, use.Reach, use.Time);
        _dawnWakes.Clear();
        if (!use.Quiet)
            foreach (var m in Murklings)
                if (m.Present && !m.Activated && Vector2.Distance(m.Position, at) <= use.Reach + m.ShellRadius) _dawnWakes.Add(m);
        Events.Add(new PlaneEvent(PlaneEventType.DayBroke, at, Vector2.Zero, use.Reach));
    }

    void StepDawn()
    {
        if (Dawn is not { } it) return;
        it.Age += Dt;
        // (Bright at first, dimming as its hold runs out.)
        if (it.Emitter is { } light) light.Intensity = LightTuning.BeamIntensity * (1f - it.Age / it.Life);
        if (it.Age < it.Life) return;
        if (it.Emitter is { } spent) Lights.Remove(spent);
        Dawn = null;
        foreach (var m in _dawnWakes)
            if (m.Present && !m.Activated && Murklings.Contains(m)) WakeOnPlayer(m);
        _dawnWakes.Clear();
    }

    /// <summary>How long creatures still stay on the map (Sounding's Marked).</summary>
    public float Marking { get; private set; }

    /// <summary>A ping: the reef round her is charted (the game draws it, by the event's reach), its hidden room too, and hunters near turn to her.</summary>
    void Sound(ActiveSheet use)
    {
        var at = Player.Position;
        if (Map.SecretChamber is not { } room || Vector2.Distance(room.Centre - Map.SeaOrigin, at) <= use.Reach) Map.SecretCharted = true;
        Marking = MathF.Max(Marking, use.Marks);
        foreach (var m in Murklings)
        {
            float far = Vector2.Distance(m.Position, at) - m.ShellRadius;
            if (!m.Present || far > use.Reach) continue;
            m.Marked = MathF.Max(m.Marked, use.Marks);
            if (!use.Quiet && m.Hunter && !m.Activated && far <= ActivePearls.PingHeard) WakeOnPlayer(m);
        }
        Events.Add(new PlaneEvent(PlaneEventType.Sounded, at, Vector2.Zero, use.Reach));
    }
}
