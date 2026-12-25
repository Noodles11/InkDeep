using System;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// Lumens, her one resource (0.159.0): she is made of light, so everything she does is paid from one pool, her health,
/// counted in lumens on the HUD (a lumen is <see cref="Hp"/> of health). She starts a dive with half a lumen.
/// Her beam draws from it above its protected reserve while it lights a corrupted creature (0.204.0), each shot costs it, and an active pearl costs a good part of it;
/// swimming and dashing are free. Specks add to it past her max up to her carry (<see cref="LumenCarryTuning"/>); since
/// 0.263.0 nothing else gives her light (a light source no longer charges her). (tune)
/// </summary>
public static class LumenTuning
{
    /// <summary>One lumen of her health (a 100 HP of hits, and the rest for her light and shots).</summary>
    public const float Hp = 150f;
    public const float Start = 0.5f;
    /// <summary>Whole increments are incorporated into her body. The remainder is shown in purple.</summary>
    public const float SizeStep = 0.2f;
    /// <summary>The camera draws back (or in) only once per CameraStep lumens (0.195.0), her body's size at that step.</summary>
    public const float CameraStep = 0.5f;
    const float SizeStepHp = SizeStep * Hp;
    /// <summary>Her glow's drink and her beam's (twice the glow's), lumens a second.</summary>
    public const float Glow = 0.00005f, Beam = 0.0001f;
    /// <summary>The beam fades from full power at BeamDimStart to BeamReserveStrength at BeamReserve.</summary>
    public const float BeamReserve = 0.05f, BeamDimStart = 0.15f, BeamReserveStrength = 0.12f;
    /// <summary>(0.427.0) Her last spark, in health: nothing she does takes her below it, only a hit or a creature's drinking.</summary>
    public const float ReserveHp = BeamReserve * Hp;
    /// <summary>A shot of the plain damage (PlaneCombatTuning.ShotDamage) costs Shot lumens, a stronger shot as much more.</summary>
    public const float Shot = 0.0005f;
    /// <summary>An active pearl's use.</summary>
    public const float Active = 0.15f;
    /// <summary>A light source's charge (four plain shots' worth a second), and a fountain's, and what a fountain holds.</summary>
    public const float Source = 4f * Shot, Fountain = 0.25f, FountainPool = 0.5f;

    /// <summary>(0.359.0) Her light's own fade while her beam is on (PlaneOptions.LightFades): her starting light gone in FadeSeconds on Depth
    /// 1, FadePerDepth faster each depth below, lumens a second.</summary>
    public const float FadeSeconds = 300f, FadePerDepth = 0.1f;
    public static float FadeAt(int depth) => Start / FadeSeconds * (1f + FadePerDepth * Math.Max(depth - 1, 0));

    public static float Of(float hp) => hp / Hp;

    // Work in HP so thresholds such as 1.4 lumens (210 HP) remain exact in the simulation.
    static float SizeTier(float hp) => MathF.Floor(MathF.Max(hp, 0f) / SizeStepHp);
    public static float Incorporated(float hp) => SizeTier(hp) * SizeStepHp / Hp;

    public static float BodyScale(float hp)
    {
        float tiers = SizeTier(hp) - SizeTier(Start * Hp);
        // Diminishing changes keep the body usable across different increment sizes and uncapped pools.
        return tiers < 0f
            ? 1f + 0.72f * tiers / (4f - tiers)
            : 1f + 1.2f * tiers / (8f + tiers);
    }

    public static float CameraScale(float hp) => BodyScale(MathF.Floor(MathF.Max(hp, 0f) / (CameraStep * Hp)) * CameraStep * Hp);
}

/// <summary>How many lumens she can carry (0.263.0): Base, and Per more for each level bought at the well.</summary>
public static class LumenCarryTuning
{
    public const float Base = 2f, Per = 0.5f;
}

public sealed partial class PlaneWorld
{
    /// <summary>Her lumens now, and her max (her health's, for regrowth and mending).</summary>
    public float Lumens => LumenTuning.Of(Player.Hp);
    public float MaxLumens => LumenTuning.Of(Run.MaxHp);
    public float IncorporatedLumens => LumenTuning.Incorporated(Player.Hp);
    public float BodyScale => Options.LumenGrowth && Options.LumenSize ? LumenTuning.BodyScale(Player.Hp) : 1f;
    public float CameraScale => Options.LumenGrowth && Options.LumenSize ? LumenTuning.CameraScale(Player.Hp) : 1f;

    /// <summary>She has lost a half pip's worth or more (her glow sips all the time: a heart or a top-up waits for that).</summary>
    public bool Hurt => Player.Hp < Run.MaxHp - LightPips.Half * 0.5f;

    /// <summary>What her active pearl's use costs, in lumens (none without one).</summary>
    public float ActiveCost => Run.Active?.Active is null ? 0f : LumenTuning.Active + Boosted(Items.Boost.UseCost);

    /// <summary>She has the light for her active pearl: its use leaves her the reserve.</summary>
    public bool ActiveAffordable => Player.Hp - ActiveCost * LumenTuning.Hp >= LumenTuning.ReserveHp;

    /// <summary>She is down to her last spark: her lamp and her shots are faint, and free.</summary>
    public bool LastSpark => Player.Hp <= LumenTuning.ReserveHp;

    /// <summary>What her last spark leaves of a shot's damage (1: she has light to spend).</summary>
    float SparkScale => LastSpark ? LumenTuning.BeamReserveStrength : 1f;

    /// <summary>Lumens spent on her light, her shots or a pearl (not a hit: no shield or grace), down to the reserve and no further.</summary>
    void Spend(float lumens, LightUse use)
    {
        if (Defeated || lumens <= 0f || LastSpark) return;
        SetLight(MathF.Max(LumenTuning.ReserveHp, Player.Hp - lumens * LumenTuning.Hp), use);
    }

    /// <summary>Lumens gained: past her max (a speck) or only up to it (a light source).</summary>
    void Gain(float lumens, bool pastMax)
    {
        var p = Player;
        if (Defeated || lumens <= 0f) return;
        float hp = lumens * LumenTuning.Hp;
        SetLight(pastMax ? p.Hp + hp : MathF.Max(p.Hp, MathF.Min(p.Hp + hp, Run.MaxHp)), LightUse.Gathered);
    }

    /// <summary>The shots she threw since <paramref name="first"/>: each costs Shot lumens × its damage against the plain shot's (what her pearls' modifiers add to it is free, and may make it cheaper).</summary>
    void PayShots(int first)
    {
        float cost = 0f;
        for (int i = first; i < Shots.Count; i++)
            if (Shots[i].FromPlayer) cost += LumenTuning.Shot * Shots[i].Damage / PlaneCombatTuning.ShotDamage;
        // (Overdrive's extra shots are free too: the same lumens a second.)
        Spend(cost / (1f + Boosted(Items.Boost.Damage)) * (1f - Boosted(Items.Boost.Cost)) * SpinWait * GunSheet.Dearer(Run.Loadout), LightUse.Shots);
    }

    /// <summary>The lamp draws from her lumens, and the light sources she is in charge her.</summary>
    void StepLumens()
    {
        if (Defeated) return;
        // Her beam drinks only while it lights a creature of the ink (0.204.0); lighting rock or water is free.
        if (BeamOn) { if (BeamOnMob) Spend(LumenTuning.Beam * Dt, LightUse.Beam); }
        else if (Aura.Shining && !Options.LightFades) Spend(LumenTuning.Glow * Dt, LightUse.Faded);
        // (0.359.0) Her light fades while her beam shines (0.410.0: dark, she keeps it all): gathering is how she lives
        // (not where the sea is barren).
        if (Options.LightFades && BeamOn && !Map.Barren) Spend(LumenTuning.FadeAt(Map.Depth) * Beams.Fade * Dt, LightUse.Faded);
        // (0.263.0: a light source no longer charges her; only loose lumens and the creatures' drops give her light.)
    }

    /// <summary>She is in a light source's light: a crystal's, or a glowing plant's or animal's (in its reach, in sight).</summary>
    public bool InLightSource()
    {
        var at = Player.Position;
        bool In(LightEmitter? light) => light is { Active: true, Intensity: > 0f } l && Vector2.Distance(l.Position, at) <= l.Range && LineOfSight(l.Position, at);
        foreach (var c in ChargeStones) if (In(c.Light)) return true;
        foreach (var f in Flora) if (In(f.Light)) return true;
        foreach (var a in Fauna) if (In(a.Light)) return true;
        return false;
    }
}
