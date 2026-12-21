using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>
/// (0.359.0) Woken Murklings hunt her (PlaneOptions.Hunters): they no longer fall back asleep when her light leaves
/// them, only once she is far gone; and while her beam shines they circle at the edge of her glow to the side it does
/// not face, then strike the way their kind does.
/// </summary>
public static class HunterTuning
{
    /// <summary>It sleeps again once she is LoseAt × its Sense away for LoseSeconds.</summary>
    public const float LoseAt = 2f, LoseSeconds = 5f;
    /// <summary>It circles Edge m past her aura's reach (at least Ring m) at StalkPace × its swim speed; out of her beam's
    /// front half (Behind: the cosine from her beam, past which it is at her side or back) it commits for Commit s.</summary>
    public const float Edge = 0.8f, Ring = 3f, StalkPace = 0.75f, Behind = -0.17f, Commit = 2f;
    /// <summary>(0.400.0) The share of budded Murklings that hunt; the rest fall back asleep as before.</summary>
    public const float Share = 0.5f;
}

public sealed partial class PlaneWorld
{
    /// <summary>
    /// A woken hunter in front of her shining beam keeps out of it: it circles at the edge of her glow toward her back.
    /// False when it should strike the way its kind does (her beam off, at her side or back, or committed).
    /// </summary>
    bool StepStalk(Murkling m)
    {
        if (!Options.Hunters || !m.Hunter || m.LockedLight?.Owner != Her || m.Prime || m.Fish is not null || m.Clinging
            || m.Kind is MurkKind.Backwake or MurkKind.Teleporter || m.Windup > 0f || m.Dash > 0f) return false;
        if (m.StalkCommit > 0f)
        {
            m.StalkCommit -= Dt;
            return false;
        }
        if (!BeamOn) return false;
        var p = Player;
        var off = m.Position - p.Position;
        float d = off.Length();
        var from = d > 1e-4f ? off / d : -Beam.Direction;
        float facing = Vector2.Dot(Beam.Direction, from);
        if (facing <= HunterTuning.Behind)
        {
            m.StalkCommit = HunterTuning.Commit;
            return false;
        }
        // Round her the short way to her back (away from where her beam points), held at the ring.
        float side = Beam.Direction.X * from.Y - Beam.Direction.Y * from.X >= 0f ? 1f : -1f;
        var round = new Vector2(-from.Y, from.X) * side;
        float ring = MathF.Max(Aura.Range, HunterTuning.Ring) + HunterTuning.Edge;
        var wish = round + from * Math.Clamp((ring - d) * 0.8f, -1f, 1f);
        if (m.IsRam) m.HopTime = m.HopRest = 0f;
        m.Magnet?.Rest();
        m.Target = p.Position;
        m.Velocity = MoveToward(m.Velocity, SafeNormalize(wish) * MurkSwimSpeed(m) * HunterTuning.StalkPace, BlightTuning.MurkAcceleration * Dt);
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        return true;
    }
}
