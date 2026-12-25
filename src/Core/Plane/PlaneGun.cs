using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// Her shots as a gun (PlaneOptions.Gun), with her light as its ammunition: each shot flies straight and fast to its
/// range and goes out there (no easing, no hovering, no merging), shoves what it hits hard (Knock × the creature's own
/// shove) and kicks her back against her aim (Recoil m/s for a plain shot). Her pearls set how it fires:
/// <list type="bullet">
/// <item>a plain shot: a pistol;</item>
/// <item>more shots a throw (Multishot, a cone): a <b>shotgun</b>, its pellets scattered a little (Scatter degrees, speeds
/// ± Jitter), short (ShotgunRange of the range), the kick ShotgunKick × a plain shot's;</item>
/// <item>a pellet shotgun (Hammerhead: ShotSpec.Pellets): 10–16 pellets at random within ± PelletSpreadDeg, shorter still
/// (PelletRange of the range), and a real kick: PelletKick m/s back against her aim, past RecoilMost;</item>
/// <item>a charged throw (Pearl Diver): a <b>rifle</b> round, faster and farther (× 1 + RifleBoost × the charge), shoving
/// harder (× 1 + RifleKnock × the charge), through what it hits once fully charged, the kick × 1 + RifleKick × the charge;</item>
/// <item>the stream (Sardine Run): a <b>machine gun</b>, each shot's kick MachineKick of a plain shot's.</item>
/// </list>
/// </summary>
public static class GunTuning
{
    /// <summary>A shot's speed and range against the light bubbles' (ShotSpeed, her throw reach).</summary>
    public const float Speed = 2.3f, Range = 1.6f;
    public const float FastSpeed = 3.2f, FastRange = 2.5f;
    /// <summary>
    /// Its shove on a creature (× the bubbles' KnockFor), its kick back on her (m/s, a plain shot), and the most any
    /// volley kicks her (barely felt, however strong it is).
    /// </summary>
    public const float Knock = 4f, Recoil = 0.2f, RecoilMost = 0.5f;
    public const float Scatter = 4f, Jitter = 0.12f, ShotgunRange = 0.55f, ShotgunKick = 2.2f;
    public const float RifleBoost = 0.8f, RifleKnock = 2f, RifleKick = 2.5f;
    public const float MachineKick = 0.35f;
    public const float PelletSpreadDeg = 14f, PelletRange = 0.4f, PelletKick = 6f;
    /// <summary>(0.356.0) Every kick of her guns summed (machine gun, grenades, pellets, a charged rifle): at most
    /// KickMost m/s at once (one pellet volley's, about 0.35 m to a stop), coming back at KickBack m/s a second.</summary>
    public const float KickMost = 6f, KickBack = 3f;
}

public sealed partial class PlaneWorld
{
    /// <summary>A gun's volley (PlaneOptions.Gun): each shot shaped by how it fires, and the kick back on her for the whole volley.</summary>
    void ShapeGunVolley(int first, Vector2 aim, float charge)
    {
        if (!Options.Gun || first >= Shots.Count) return;
        int count = Shots.Count - first;
        bool pellets = Run.Loadout.Shot.Pellets > 0 && count > 1;
        bool shotgun = pellets || count > 1 && !Run.Loadout.Shot.Wave, rifle = charge > 0.05f, machine = Run.Loadout.Flags.Contains("minigun");
        for (int i = first; i < Shots.Count; i++)
        {
            var s = Shots[i];
            float speed = s.Speed0 * GunTuning.Speed, range = s.Range * GunTuning.Range;
            var dir = s.Velocity.LengthSquared() > 1e-8f ? Vector2.Normalize(s.Velocity) : aim;
            if (shotgun)
            {
                float a = _bubbleRng.Range(-1f, 1f) * GunTuning.Scatter * MathF.PI / 180f;
                dir = new Vector2(dir.X * MathF.Cos(a) - dir.Y * MathF.Sin(a), dir.X * MathF.Sin(a) + dir.Y * MathF.Cos(a));
                speed *= 1f + _bubbleRng.Range(-1f, 1f) * GunTuning.Jitter;
                range *= pellets ? GunTuning.PelletRange : GunTuning.ShotgunRange;
            }
            if (rifle)
            {
                speed *= 1f + GunTuning.RifleBoost * charge;
                range *= 1f + GunTuning.RifleBoost * charge;
                if (charge >= 0.999f + Boosted(Items.Boost.PierceCharge) && s.Hit is null)
                {
                    s.Pierce = true;
                    s.Hit = new System.Collections.Generic.HashSet<PlaneMob>();
                }
            }
            s.Gun = true;
            s.Fast = Options.FastShots && !s.Wave;
            if (s.Fast)
            {
                speed *= GunTuning.FastSpeed;
                range *= GunTuning.FastRange;
            }
            s.Speed0 = speed;
            s.Range = range;
            s.Velocity = dir * speed;
            // (Piercing Rounds' price: they push nothing.)
            s.Knock = Run.Loadout.Shot.Pierce ? 0f : GunTuning.Knock * (1f + GunTuning.RifleKnock * charge);
            s.Hover = 0f;
        }
        float kick = GunTuning.Recoil * (shotgun ? GunTuning.ShotgunKick : 1f) * (1f + GunTuning.RifleKick * charge) * (machine ? GunTuning.MachineKick : 1f);
        // (A pellet shotgun kicks like one: PelletKick, past the cap the others keep to.)
        Kick(-(aim * (pellets ? GunTuning.PelletKick * (1f + GunTuning.RifleKick * charge) : MathF.Min(kick, GunTuning.RecoilMost))));
    }

    /// <summary>How much of KickMost her guns have spent (StepKicks gives it back).</summary>
    float _kickSpent;

    /// <summary>A gun's kick on her, cut to what is left of KickMost.</summary>
    void Kick(Vector2 by)
    {
        float want = by.Length(), k = MathF.Min(want, GunTuning.KickMost - _kickSpent);
        if (k <= 0f) return;
        _kickSpent += k;
        Push(by * (k / want));
    }

    void StepKicks() => _kickSpent = MathF.Max(0f, _kickSpent - GunTuning.KickBack * Dt);
}
