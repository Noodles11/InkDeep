using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Underwater blasts (docs/superpowers/specs/2026-12-10-underwater-blast-design.md, 0.240.0): a pressure ring running
/// FarReach × its radius and, as the water rushes back at the pop, a rebound ring. No bubble since 0.245.0 (neither
/// the hot-air lens nor the fizz). Her blasts' light is the sim's (PlaneWorld.FlashBlast); an ink blast has none. A
/// Tiny one (the Starburst's, a small creature's) draws nothing. At most Most at once: one near a young one joins it;
/// past the cap the oldest goes.
/// </summary>
public sealed class BlastView
{
    public const int Most = 8;
    public const float FarReach = 4.5f, FarMost = 18f, FarStrength = 1.6f, FarLife = 0.8f;
    public enum Kind { Light, Ink, Tiny }

    sealed class Blast
    {
        public SVec At;
        public float Radius, Age;
        public bool Popped;
    }

    readonly List<Blast> _blasts = new();

    public void Add(SVec at, float radius, Kind kind, WaterSwells? swells)
    {
        if (kind == Kind.Tiny) return;
        foreach (var b in _blasts)
            if (b.Age < BlastTuning.Grow && SVec.Distance(b.At, at) < BlastTuning.Merge * Mathf.Max(b.Radius, radius))
            {
                b.Radius = Mathf.Max(b.Radius, radius);
                return;
            }
        if (_blasts.Count >= Most) _blasts.RemoveAt(0);
        var blast = new Blast { At = at, Radius = radius };
        _blasts.Add(blast);
        swells?.AddRing(new Vector2(at.X, at.Y), FarStrength, Mathf.Min(radius * FarReach, FarMost) / 2.6f, FarLife, snap: 5f);
    }

    public void Step(float dt, WaterSwells? swells)
    {
        for (int i = _blasts.Count - 1; i >= 0; i--)
        {
            var b = _blasts[i];
            b.Age += dt;
            if (!b.Popped && b.Age >= BlastTuning.Pop)
            {
                b.Popped = true;
                // The water rushing back: it overshoots and rings out once more.
                swells?.AddRing(new Vector2(b.At.X, b.At.Y), 0.9f, b.Radius * 0.8f / 2.6f, 0.45f, snap: 3f);
            }
            if (b.Age >= BlastTuning.Out) _blasts.RemoveAt(i);
        }
    }
}
