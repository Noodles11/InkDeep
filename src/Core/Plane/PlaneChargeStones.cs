using System;
using System.Collections.Generic;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

/// <summary>
/// The reef's charge stones (docs/LIGHT-AND-GRAPH.md §2.5): small clusters of coloured crystal shards set in the walls,
/// each its own colour. Since 0.159.0 they glow on their own, always: light sources she charges her lumens in
/// (PlaneLumens.cs). Its light is round it, as her glow is, fainter, and harms nothing; it shows the murklings in it as
/// her glow does (ChargeStoneSees). Her beam on one lends it her light's colour.
/// </summary>
public static class ChargeStoneTuning
{
    /// <summary>Seconds of glow a full charge holds; seconds of glow a second of her beam gives at one shot's light.</summary>
    public const float MaxGlow = 14f, ChargeRate = 5f;
    /// <summary>It is full bright while it holds more than FadeSeconds of glow, dimming to nothing over them.</summary>
    public const float FadeSeconds = 5f;
    /// <summary>Its light at full: fainter than her aura (1), as far as a murkling may see it; drawn round it to ShownReach.</summary>
    public const float Bright = 0.5f, Reach = 7f, ShownReach = 4.5f;
    /// <summary>How many to a reef, how far apart, how far from her start.</summary>
    public const int Count = 40;
    public const float Apart = 7f, FromStart = 8f;
    public const int StudyCount = 16;
    public const float StudyApart = 9f;
    /// <summary>The reach of her beam's light that charges it (round the point in the water before its face).</summary>
    public const float Radius = 0.6f;
    /// <summary>
    /// Any harm shatters it (0.255.0): a shot (hers or a creature's) within HitRadius of it, or any blast
    /// reaching it. It leaves 0 to MostShells shells, each as likely, the whole range shifted up one per whole point of her
    /// luck (0.262.0: 0–5, 1–6, 2–7…).
    /// </summary>
    public const float HitRadius = 0.7f;
    public const int MostShells = 5;

    public static (int Least, int Most) ShellRange(float luck)
    {
        int shift = Math.Max(0, (int)MathF.Floor(luck));
        return (shift, shift + MostShells);
    }

    /// <summary>The charge stones' colours (linear RGB): cyan, magenta, amber, lime, violet, ice blue.</summary>
    public static readonly Vector3[] Colours =
    {
        new(0.25f, 0.95f, 1f), new(1f, 0.3f, 0.85f), new(1f, 0.72f, 0.2f), new(0.55f, 1f, 0.3f), new(0.65f, 0.4f, 1f), new(0.7f, 0.9f, 1f),
    };
}

/// <summary>A charge stone in a wall: where it is set (Face), the water before it its light shines from (Position), its colour, its charge.</summary>
public sealed class ChargeStone : ILightOwner
{
    public Vector2 Position, Face;
    /// <summary>The way out of the wall it faces.</summary>
    public Vector2 Out;
    public int Colour;
    /// <summary>Seconds of glow it holds (0: dark).</summary>
    public float Charge;
    /// <summary>The colour of her light that last charged it (her pearls'): it glows in it and lends it to what is in its light.</summary>
    public LightHue Lent;
    public LightEmitter Light = null!;
    public float Seed;
    /// <summary>Lit for good: once any light has charged it, it glows on forever, its place kept shown (nothing drinks it).</summary>
    public bool Kept;
    /// <summary>One of a secret chamber's crystals (0.263.0): dark till the chamber is opened.</summary>
    public bool Vault;

    /// <summary>How bright it glows (0 dark, 1 full).</summary>
    public float Glow => Kept ? 1f : Charge <= 0f ? 0f : MathF.Min(1f, Charge / ChargeStoneTuning.FadeSeconds);

    float ILightOwner.Energy => Kept ? ChargeStoneTuning.MaxGlow : Charge;

    internal void KeepFull(LightRegistry lights)
    {
        Kept = true;
        Charge = ChargeStoneTuning.MaxGlow;
        Light ??= new LightEmitter { Owner = this, Position = Position, Colour = ChargeStoneTuning.Colours[Colour] };
        Light.Active = true;
        Light.Intensity = ChargeStoneTuning.Bright;
        Light.Range = ChargeStoneTuning.Reach;
        Light.Drinkable = false;
        lights.Add(Light);
    }

    /// <summary>A murkling drinking it drinks its glow away (but not one lit for good).</summary>
    float ILightOwner.Absorb(float amount)
    {
        if (Kept) return 0f;
        float taken = MathF.Min(MathF.Max(amount, 0f), Charge);
        Charge -= taken;
        return taken;
    }
}

public sealed partial class PlaneWorld
{
    public List<ChargeStone> ChargeStones { get; } = new();

    /// <summary>The charge stones set in the walls: at the swim plane's edge of the rock, apart, from the level's own dice.</summary>
    int ChargeStoneCount => Options.SwitchableLight ? ChargeStoneTuning.StudyCount : ChargeStoneTuning.Count;

    void PlaceChargeStones()
    {
        var rng = new Rng(Map.Seed ^ 0xC2757A15UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 30) ^ ((ulong)Map.Id.Lane << 40) ^ ((ulong)Map.Attempt << 50));
        PlaceChargeStones(new Vector2(6f), new Vector2(Map.Size - 6f), ChargeStoneCount - ChargeStones.Count, 3000, rng);
    }

    /// <summary>Up to <paramref name="want"/> charge stones set in the walls between lo and hi.</summary>
    void PlaceChargeStones(Vector2 lo, Vector2 hi, int want, int tries, Rng rng)
    {
        float apart = Options.SwitchableLight ? ChargeStoneTuning.StudyApart : ChargeStoneTuning.Apart;
        for (int placed = 0; tries > 0 && placed < want; tries--)
        {
            var p = new Vector2(rng.Range(lo.X, hi.X), rng.Range(lo.Y, hi.Y));
            if (Map.ReservesSecret(p) || !Map.IsOpen(p) || Map.InShaft(p, 4f) || Vector2.Distance(p, FeatureStart) < ChargeStoneTuning.FromStart) continue;
            // A wall just beside it, at her plane: the charge stone is set in its face.
            float a = rng.Range(0f, MathF.Tau);
            Vector2? into = null;
            for (int k = 0; k < 12 && into is null; k++)
            {
                var d = new Vector2(MathF.Cos(a + k * MathF.Tau / 12f), MathF.Sin(a + k * MathF.Tau / 12f));
                if (Map.HeightAt(p + d * 1.1f) > LevelMap.SwimBand + 0.4f) into = d;
            }
            if (into is not { } dir) continue;
            if (ChargeStones.Exists(c => Vector2.Distance(c.Position, p) < apart)) continue;
            // (0.159.0: they glow on their own, always: a light source she charges her lumens in; nothing drinks them.)
            var crystal = new ChargeStone
            {
                Position = p, Face = p + dir * 0.75f, Out = -dir, Colour = rng.Int(ChargeStoneTuning.Colours.Length), Seed = rng.NextFloat(),
            };
            crystal.KeepFull(Lights);
            ChargeStones.Add(crystal);
            placed++;
        }
    }

    /// <summary>
    /// How much a lit charge stone shows of a creature at this spot (0 none, 1 fully), as her glow shows what is near her: full
    /// within most of its drawn light (ShownReach), thinning at its edge, as bright as the charge stone glows; not round rock.
    /// </summary>
    public float ChargeStoneSees(Vector2 at, float radius)
    {
        float seen = 0f;
        foreach (var c in ChargeStones)
        {
            if (c.Glow <= seen) continue;
            float d = Vector2.Distance(at, c.Position) - radius;
            float inner = ChargeStoneTuning.ShownReach * 0.75f, outer = ChargeStoneTuning.ShownReach;
            if (d >= outer) continue;
            float t = Math.Clamp((d - inner) / (outer - inner), 0f, 1f);
            float s = c.Glow * (1f - t * t * (3f - 2f * t));
            if (s > seen && LineOfSight(c.Position, at)) seen = s;
        }
        return seen;
    }

    /// <summary>
    /// Whether light falls on a hidden creature's core (its middle), so the whole of it shows: within her glow's reach of
    /// her, under a beam of hers that gets to it (no body in the way), or in a lit charge stone's light.
    /// </summary>
    public bool CoreLit(object kin, Vector2 at)
    {
        if (!Options.SwitchableLight && Aura.Shining && Vector2.Distance(at, Aura.Position) < Aura.Range && LineOfSight(Aura.Position, at)) return true;
        foreach (var (beam, _) in HerLights)
            if (BeamLight(beam, at, 0f, 0.2f, kin) > 0f) return true;
        return ChargeStoneSees(at, 0f) > 0.5f;
    }

    Rng? _shatterRng;

    /// <summary>A crystal shatters (ChargeStoneTuning.HitRadius): its light goes out, its shards fly along dir, 0–5 shells (+ her luck).</summary>
    void ShatterChargeStone(ChargeStone c, Vector2 dir)
    {
        if (!ChargeStones.Remove(c)) return;
        Lights.Remove(c.Light);
        Events.Add(new PlaneEvent(PlaneEventType.ChargeStoneShattered, c.Position, SafeNormalize(dir), c.Colour));
        _shatterRng ??= new Rng(Map.Seed ^ 0x5A77E2UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 30) ^ ((ulong)Map.Attempt << 46));
        var (least, most) = ChargeStoneTuning.ShellRange(Run.Loadout.Stats.Luck);
        int count = least + _shatterRng.Int(most - least + 1);
        for (int i = 0; i < count; i++) Shells.Add(FoundShell(c.Position, ShellWorth.Pot, Fling(2f, 4f)));
    }

    /// <summary>A shot that reaches a crystal shatters it, and stops there.</summary>
    bool ShatterChargeStoneHitBy(PlaneShot shot)
    {
        foreach (var c in ChargeStones)
            if (Reaches(shot, c.Position, ChargeStoneTuning.HitRadius))
            {
                ShatterChargeStone(c, shot.Velocity);
                return true;
            }
        return false;
    }

    /// <summary>A blast shatters every crystal it reaches (blocked: walls shelter).</summary>
    void ShatterChargeStones(Vector2 at, float reach, bool blocked)
    {
        for (int i = ChargeStones.Count - 1; i >= 0; i--)
        {
            var c = ChargeStones[i];
            if (Vector2.Distance(c.Position, at) < reach + ChargeStoneTuning.HitRadius && (!blocked || BlastPathOpen(at, c.Position)))
                ShatterChargeStone(c, c.Position - at);
        }
    }

    /// <summary>The charge stones glow on their own (0.159.0); one her beam falls on glows in the colour of her light.</summary>
    void StepChargeStones()
    {
        if (Defeated) return;
        foreach (var c in ChargeStones)
        {
            var hue = LightHue.None;
            foreach (var (beam, _) in HerLights)
                if (BeamLight(beam, c.Position, 0f, ChargeStoneTuning.Radius, c) > 0f) hue |= RayHue(beam);
            if (hue != LightHue.None) c.Lent = hue;
        }
    }
}
