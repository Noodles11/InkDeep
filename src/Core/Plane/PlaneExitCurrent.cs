using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

/// <summary>The water's slow draw toward the nearest open way down (DESIGN-TOPDOWN §4.7): first guesses, tuned in play.</summary>
public static class ExitCurrentTuning
{
    /// <summary>Its flow (m/s; her cruise is 6) far out and at a funnel, and the distance over which it rises (m).</summary>
    public const float Far = 0.2f, Near = 0.8f, Reach = 30f;
    /// <summary>It settles to nothing over this last stretch to a funnel's middle (m), so she comes to rest in it.</summary>
    public const float Settle = 1.5f;
    /// <summary>It carries her only once she has held still this long (s), easing in over Ease s.</summary>
    public const float Still = 0.3f, Ease = 0.8f;
}

public sealed partial class PlaneWorld
{
    /// <summary>The nearest funnel she could dive through (level metres): a planned shaft of the reef, or an open hole that is not a Crack.</summary>
    public bool NearestExit(Vector2 point, out Vector2 exit)
    {
        exit = default;
        float best = float.MaxValue;
        if (!Map.FinalArena && Map.Reef is { } reef)
            foreach (var shaft in reef.DiveSites(Map.ReefBand))
                Consider(shaft - Map.SeaOrigin, ref exit);
        for (int i = 0; i < Map.Holes.Count; i++)
            if (!IsCrack(i) && HoleOpen(i)) Consider(Map.Holes[i].Shaft.Center, ref exit);
        return best < float.MaxValue;

        void Consider(Vector2 at, ref Vector2 found)
        {
            float d = Vector2.DistanceSquared(at, point);
            if (d < best) { best = d; found = at; }
        }
    }

    /// <summary>The water's draw on her toward the nearest funnel: only while she holds completely still, in a run (not the test sandboxes).</summary>
    void StepExitCurrent(bool still)
    {
        var p = Player;
        if (!still || !Options.Adventure || p.Velocity.LengthSquared() > 0.01f || !NearestExit(p.Position, out var exit)) return;
        Vector2 to = exit - p.Position;
        float dist = to.Length();
        if (dist < 1e-3f) return;
        float near = 1f - MathUtil.Smoothstep(dist / ExitCurrentTuning.Reach);
        float speed = MathUtil.Lerp(ExitCurrentTuning.Far, ExitCurrentTuning.Near, near)
            * MathUtil.Smoothstep(dist / ExitCurrentTuning.Settle)
            * MathUtil.Clamp01((p.IdleTime - ExitCurrentTuning.Still) / ExitCurrentTuning.Ease);
        if (speed <= 0f) return;
        var flow = to / dist * speed;
        Move(ref p.Position, ref flow, Radius, report: false, soft: true);
    }
}
