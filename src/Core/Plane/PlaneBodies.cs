using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// Bodies that never pass through each other (0.230.0, docs/CORRUPTION.md): hers and each murkling's shell as it is
/// seen. A murkling touches her (to cling, ram or hurt) only as far as their shells meet (Touching); murklings push
/// each other apart without harm.
/// </summary>
public static class BodyTuning
{
    /// <summary>A faceted (ram) shell is a tetrahedron: its body is this share of its shell's reach.</summary>
    public const float RamShell = 0.8f;
    /// <summary>How near past meeting still counts as touching (m), so two bodies held apart still touch.</summary>
    public const float Slack = 0.05f;
    /// <summary>(0.404.0) Her bell's radius as drawn (BellView.BellRadius, × her body's scale): murklings keep outside it.</summary>
    public const float Bell = 0.55f;
}

public sealed partial class PlaneWorld
{
    /// <summary>A murkling's body as it is seen: its shell's radius (a faceted shell's a little less).</summary>
    public float HullOf(Murkling m) => m.Hull;

    /// <summary>(0.404.0) Her bell as drawn: what a murkling's shell meets.</summary>
    public float Bell => BodyTuning.Bell * BodyScale;

    /// <summary>How near a murkling's middle comes to hers: its whole shell (a faceted one's corners too) against her bell.</summary>
    public float OffHer(Murkling m) => m.ShellRadius + Bell;

    /// <summary>How near this murkling's middle is to hers when their bodies meet (with the slack).</summary>
    float Touching(Murkling m) => OffHer(m) + BodyTuning.Slack;

    /// <summary>Whether this murkling, this far from her, touches her: their bodies meet, or it was pressed against her last step.</summary>
    bool TouchesHer(Murkling m, float distance) => m.AgainstHer || distance < Touching(m) || PrismOpen >= 0.5f && TouchesPart(m);

    /// <summary>While her light is split: it is at the deep or the pale one's bell.</summary>
    bool TouchesPart(Murkling m)
    {
        foreach (var part in PrismParts)
            if (Vector2.Distance(m.Position, part.Position) < m.ShellRadius + Bell * PrismTuning.Size + BodyTuning.Slack) return true;
        return false;
    }

    /// <summary>A murkling that has a body here: out (not budding, dividing or between places) and not clinging to her.</summary>
    static bool Solid(Murkling m) => m.Present && !m.Budding && !m.Dividing && !m.Clinging;

    /// <summary>
    /// After everything has moved: her body and the murklings' shells pushed apart where they overlap, each by its share
    /// (the smaller moves more), and their closing speed taken off, so neither passes through the other. Nothing is hurt.
    /// </summary>
    void StepBodies()
    {
        var p = Player;
        // (Slipstream: while a dash keeps her untouchable she goes through them.)
        bool her = !Defeated && !(Run.Body.Through && p.DashInvulnerableTimer > 0f);
        for (int i = 0; i < Murklings.Count; i++)
        {
            var a = Murklings[i];
            a.AgainstHer = false;
            if (!Solid(a)) continue;
            float ra = HullOf(a);
            if (her) a.AgainstHer = OffBell(a);
            for (int j = i + 1; j < Murklings.Count; j++)
            {
                var b = Murklings[j];
                if (Solid(b)) _ = Part(ref a.Position, ref a.Velocity, ra, ref b.Position, ref b.Velocity, HullOf(b), her: false);
            }
        }
        // (The crowd's pushes can press one back onto her: once more, each kept off her bell.)
        if (her)
            foreach (var m in Murklings)
                if (Solid(m) && OffBell(m)) m.AgainstHer = true;
        // (A push must not carry one into a shining spring: they keep it out again.)
        WardSprings();
    }

    /// <summary>A murkling's shell and her bell pushed apart (her own body's radius for the rock).</summary>
    bool OffBell(Murkling m) =>
        Part(ref Player.Position, ref Player.Velocity, Bell, ref m.Position, ref m.Velocity, m.ShellRadius, her: true, moveA: Radius);

    /// <summary>Two round bodies pushed apart along the line between them, the lighter (by area) further; through Move, so neither is pushed into rock.</summary>
    /// <returns>Whether they met (were pushed apart).</returns>
    bool Part(ref Vector2 pa, ref Vector2 va, float ra, ref Vector2 pb, ref Vector2 vb, float rb, bool her, float moveA = 0f)
    {
        var d = pb - pa;
        float reach = ra + rb, dist = d.Length();
        if (dist >= reach) return false;
        var n = dist > 1e-5f ? d / dist : new Vector2(1f, 0f);
        float overlap = reach - dist, ma = ra * ra, mb = rb * rb;
        var stepA = -n * overlap * mb / (ma + mb) / Dt;
        var stepB = n * overlap * ma / (ma + mb) / Dt;
        Move(ref pa, ref stepA, moveA > 0f ? moveA : ra, report: false, her: her);
        Move(ref pb, ref stepB, rb, report: false);
        // (Their closing speed along that line is gone; moving apart is left.)
        float closing = Vector2.Dot(va - vb, n);
        if (closing > 0f)
        {
            va -= n * closing * mb / (ma + mb);
            vb += n * closing * ma / (ma + mb);
        }
        return true;
    }
}
