using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// Her light (docs/ADVENTURE.md §8): a lamp in her bell, shining all round her, that burns nothing. What burns is her
/// shots' light: each shot of hers in flight is a small lantern, reaching ShotReach for a plain shot (× the square root of
/// its share of one's damage, as its lamp is drawn), and every corrupted creature some of whose body it reaches, with
/// nothing solid between, slowly loses corruption, Burn a second for each shot lighting it (× her damage stat), and is
/// freed when it has none left; a guarding Inkwarden turns the burn aside as it turns her shots. Coming into a shot's
/// light dazzles a creature: it stops dead for Dazzle seconds (a throw it was winding up is let go), then carries on; it
/// can be dazzled again once it has been out of every shot's light Rearm seconds. Murklings, Inkwardens and Hearthguards
/// are dazzled; the older rooted and leaping creatures only burn, and a boss only burns where it lies open to the light.
/// </summary>
public static class HerLightTuning
{
    public const float ShotReach = 3.4f, Burn = 3f;
    /// <summary>
    /// Her beam (docs/LIGHT-AND-GRAPH.md §2.3) burns as BeamShots plain shots would, and strikes a seal it falls on
    /// with that many shots' light a second. Along its axis it clears the ink dots within BeamDots metres.
    /// </summary>
    public const int BeamShots = 6;
    public const float BeamDots = 0.5f;
    public const float Dazzle = 0.8f, Rearm = 2f;
    /// <summary>
    /// (0.154.0) Her light (her beam, her shots' lanterns, her pools) only wears a creature down: it takes at most this
    /// share of its corruption meter. Her shots striking it (CorruptionMeter.Hit) are what free it.
    /// </summary>
    public const float LightShare = 0.3f;
    /// <summary>Her light's reach on a cave's walls: the ash within it, in sight of her, clears (AshTuning).</summary>
    public const float Reach = 6f;
}

public sealed partial class PlaneWorld
{
    /// <summary>A creature's moments in her shots' light: in it now (and the nearest shot lighting it), dazzled for so long still, out of it for so long.</summary>
    sealed class Glare
    {
        public bool Lit;
        public Vector2 From;
        public float Frozen, Dark = HerLightTuning.Rearm;
        /// <summary>Held still till this tick by a burst of her light (Still), lit or not.</summary>
        public long Held;
        public long Seen;
    }

    readonly Dictionary<object, Glare> _glare = new();
    readonly List<PlaneShot> _burners = new();
    readonly List<PlaneShot> _lights = new();

    /// <summary>Tests: false turns her shots' burn and dazzle off, to watch a creature or a shot on its own.</summary>
    public bool LightBurns { get; set; } = true;
    /// <summary>How much of a creature's meter her light may take (HerLightTuning.LightShare; 1: all of it, freeing it).</summary>
    public float LightShare { get; set; } = HerLightTuning.LightShare;

    /// <summary>How far a shot of hers lights (and burns): a plain shot's ShotReach, × √ its share of one's damage.</summary>
    public static float ShotLightReach(PlaneShot shot) =>
        HerLightTuning.ShotReach * Math.Clamp(MathF.Sqrt(MathF.Max(shot.Damage, 0f) / PlaneCombatTuning.ShotDamage), 0.55f, 2.6f);

    /// <summary>Her shots burning something this step (the view sears the bodies they light).</summary>
    public IReadOnlyList<PlaneShot> Burners => _burners;

    /// <summary>Her beam is burning something this step (the view sears the bodies it lights).</summary>
    public bool BeamBurns { get; private set; }

    /// <summary>Her beam (not her glow) lights a corrupted creature or a boss this step: only then does it drink her lumens (0.204.0).</summary>
    public bool BeamOnMob { get; private set; }

    /// <summary>Whether this creature is in a shot's light now (burning, unless warded).</summary>
    public bool InHerLight(object creature) => _glare.TryGetValue(creature, out var g) && g.Lit;

    /// <summary>Where the nearest shot lighting this creature is (on her plane), if one does.</summary>
    public Vector2? LitFrom(object creature) => _glare.TryGetValue(creature, out var g) && g.Lit ? g.From : null;

    /// <summary>Whether this creature is dazzled now (it holds still).</summary>
    public bool Dazzled(object creature) => _glare.TryGetValue(creature, out var g) && (g.Frozen > 0f || g.Held > Tick);

    /// <summary>Her shots' light on the corrupted in it: each one burns and, coming into it, is dazzled.</summary>
    void StepHerLight()
    {
        _burners.Clear();
        _lights.Clear();
        BeamBurns = false;
        BeamOnMob = false;
        GatherBodies();
        StepBeam();
        if (Boss is { HollowMoon: { } moon } hollow) LightHollowMoon(hollow, moon);
        StepPools();
        StepBurningGlass();
        if (!LightBurns)
        {
            _glare.Clear();
            return;
        }
        foreach (var s in Shots)
            if (s.FromPlayer && !s.BossPearl && s.Life > 0f) _lights.Add(s);
        float burn = HerLightTuning.Burn * DamageScale * Dt;
        for (int i = 0; i < Murklings.Count; i++)
        {
            var m = Murklings[i];
            if (!m.Present || m.Budding || m.Clinging) continue;
            // (Her beam on it drinks her lumens even where her light does not burn it yet.)
            if (!BeamOnMob && BeamOn && CreatureBeamLight(Beam, m.Position, 0f, m.ShellRadius, m) > 0f) BeamOnMob = true;
            if (Options.RubyMurklings && m.LockedLight is null) continue;
            // A Backwake can return through her glow. Aimed light can still interrupt the strike.
            float n = Touch(m, m.Position, 0f, m.Radius, auraDazzles: m.Backwake?.Phase != BackwakePhase.Return);
            if (n == 0 || Guarded(m.Position) || !SearShown(m.Corruption, (m.Trait == MurkTrait.None ? burn * n : TraitBurn(m, burn * n)) * BurnMul(m), m.Position, MurklingShellLit(m))) continue;
            ReportMurklingHit(m, true, Vector2.Zero, burn);
            BurstMurkling(m, ember: true);
        }
        for (int i = 0; i < Inkwardens.Count; i++)
        {
            var w = Inkwardens[i];
            if (!w.Alive) continue;
            float n = Touch(w, w.Position, 0f, WardenTuning.Radius);
            if (n == 0 || !SearShown(w.Corruption, burn * n, w.Position)) continue;
            Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, w.Position, Vector2.Zero, burn, Health: w.Corruption.Max));
            FreeWarden(w);
        }
        foreach (var f in Flounders)
        {
            // A Hearthguard lies on its bed under her plane: a shot's light finds it as it passes over it.
            if (!f.Corrupted || f.Freed) continue;
            float n = Touch(f, f.Position, FlounderTuning.Bed(Map, f.Home) - LevelMap.SwimBand, FlounderTuning.Radius);
            if (n == 0 || Guarded(f.Position) || !SearShown(f.Corruption, burn * n, FlounderSeen(f))) continue;
            Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, FlounderSeen(f), Vector2.Zero, burn, Health: f.Corruption.Max));
            FreeFlounder(f);
        }
        if (Corruption is { } field)
        {
            for (int i = 0; i < Blotters.Count; i++)
            {
                var b = Blotters[i];
                if (!b.Alive || b.Rise > 0f) continue;
                float n = Touch(b, b.Position, 0f, BlotterTuning.Radius, dazzles: false);
                if (n == 0 || Guarded(b.Position) || !SearShown(b.Corruption, burn * n, b.Position)) continue;
                Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, b.Position, Vector2.Zero, burn, Health: b.Corruption.Max));
                BurstBlotter(b, field);
            }
            for (int i = 0; i < Thumpsquirts.Count; i++)
            {
                var t = Thumpsquirts[i];
                if (!t.Alive || t.Airborne) continue;
                float n = Touch(t, t.Position, 0f, ThumpTuning.Radius, dazzles: false);
                if (n == 0 || Guarded(t.Position) || !SearShown(t.Corruption, burn * n, t.Position)) continue;
                Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, t.Position, Vector2.Zero, burn, Health: t.Corruption.Max));
                BurstThump(t);
            }
            foreach (var l in Lashjaws)
            {
                if (!l.Alive) continue;
                float n = Touch(l, l.Position, 0f, LashTuning.Head, dazzles: false);
                if (n == 0 || Guarded(l.Position) || !SearShown(l.Corruption, burn * n, l.Position)) continue;
                if (l.Phase == 2) Events.Add(new PlaneEvent(PlaneEventType.MobDefeated, l.Position, Vector2.Zero, burn, Health: l.Corruption.Max));
                BreakLashjaw(l);
            }
            // An emptied Blightroot bursts on its own next step (its sac stands high on its pole).
            foreach (var root in Blightroots)
                if (root.Alive && Touch(root, root.Position, 1.9f, BlightTuning.SacRadius, dazzles: false) is var n and > 0 && !Guarded(root.Position))
                    SearShown(root.Corruption, burn * n, root.Position);
        }
        // A boss burns only where it lies open to the light (its pearl, or Drippus Prime's whole body), by its own rule for
        // her beam (PlaneBossLight.cs), and is never dazzled.
        if (Boss is { Stage: BossStage.Fight } boss) StepBossLight(boss, burn);
        else if (Boss is { } after) StepLamps(after);
        // Creatures gone (freed, or the level left) are forgotten.
        if (Tick % 60 == 0)
        {
            var gone = new List<object>();
            foreach (var (kin, g) in _glare)
                if (Tick - g.Seen > 60 && g.Held <= Tick) gone.Add(kin);
            foreach (var kin in gone) _glare.Remove(kin);
            // Kept in the order they came (a removal leaves a gap the next one would take): a saved level restored lists
            // them the same way.
            if (gone.Count > 0)
            {
                var kept = _glare.ToList();
                _glare.Clear();
                foreach (var (kin, g) in kept) _glare[kin] = g;
            }
        }
    }

    /// <summary>Her light's steady burn on a creature's meter (CorruptionMeter.Sear), what it took reported for the floating
    /// numbers (LightBurned): true when it empties the meter.</summary>
    bool SearShown(CorruptionMeter meter, float light, Vector2 at, bool visible = true) => SearBy(meter, light, LightShare, at, visible);

    bool SearBy(CorruptionMeter meter, float light, float share, Vector2 at, bool visible = true)
    {
        float before = meter.Value;
        bool emptied = meter.Sear(light, share);
        if (meter.Value < before) Events.Add(new PlaneEvent(PlaneEventType.LightBurned, at, Vector2.Zero, before - meter.Value, Visible: visible));
        return emptied;
    }

    /// <summary>
    /// How many of her shots light this creature (on her plane at <paramref name="at"/>, <paramref name="height"/> metres
    /// above it, this radius): some of its body within a shot's light, in sight of the shot. Dazzles it as it comes in.
    /// </summary>
    float Touch(object kin, Vector2 at, float height, float radius, bool dazzles = true, bool beams = true, bool auraDazzles = true)
    {
        float n = 0f, auraBurn = 0f;
        bool beamed = false;
        Vector2 from = default;
        float nearest = float.MaxValue;
        if (!Defeated)
            foreach (var s in _lights)
            {
                var to = new Vector3(at.X - s.Position.X, height, at.Y - s.Position.Y);
                float d = to.Length();
                if (d - radius > ShotLightReach(s) || !LineOfSight(s.Position, at)) continue;
                n++;
                if (!_burners.Contains(s)) _burners.Add(s);
                if (d < nearest)
                {
                    nearest = d;
                    from = s.Position;
                }
            }
        if (!Defeated && beams)
            foreach (var (beam, worth) in HerLights)
            {
                // As much as her beam's light reaches it: more near her, none past a body in the way.
                float light = CreatureBeamLight(beam, at, height, radius, kin);
                if (light <= 0f) continue;
                if (beam != _aura) BeamOnMob = beamed = true;
                float rayBurn = worth * light * Options.BeamBurn;
                if (rayBurn <= 0f) continue;
                if (beam == _aura) auraBurn = rayBurn;
                n += rayBurn;
                BeamBurns = true;
                float d = Vector2.Distance(beam.Position, at);
                if (d < nearest)
                {
                    nearest = d;
                    from = beam.Position;
                }
            }
        // Her pools of light burn on what stands in them.
        if (!Defeated && beams && Options.BeamBurn > 0f && Pools.Count > 0)
        {
            float pooled = PoolsOn(at, radius);
            if (pooled > 0f)
            {
                n += pooled;
                if (from == default) from = at;
            }
        }
        if (!_glare.TryGetValue(kin, out var g)) _glare[kin] = g = new Glare();
        g.Seen = Tick;
        if (beamed && Player.Lighthouse > 0f) g.Held = Math.Max(g.Held, Tick + (long)(WhirlTuning.LighthouseHold * TickRate));
        bool lightCanDazzle = auraDazzles || n > auraBurn;
        if (from == default && n > 0) from = at;
        g.Lit = n > 0;
        g.From = from;
        g.Frozen = MathF.Max(0f, g.Frozen - Dt);
        if (n == 0 || !lightCanDazzle)
        {
            g.Dark += Dt;
            return n;
        }
        if (dazzles && g.Dark >= HerLightTuning.Rearm)
        {
            g.Frozen = HerLightTuning.Dazzle;
            Events.Add(new PlaneEvent(PlaneEventType.Dazzled, at, SafeNormalize(at - from), radius));
        }
        g.Dark = 0f;
        return n;
    }

    /// <summary>
    /// Her beam on what is not a creature: the seal its axis falls on gains BeamShots shots' light a second, and the ink dots along its axis clear (the ash it
    /// lights clears in StepAsh).
    /// </summary>
    void StepBeam()
    {
        if (Options.SwitchableLight && Aura.Shining) StepGlow();
        if (!BeamOn) return;
        // Along each ray of it (a split beam's each strikes and clears where it falls), at its worth.
        foreach (var (ray, worth) in HerBeams)
        {
            if (!ray.Shining) continue;
            var from = ray.Position;
            var end = ray.LineRadius > 0f ? BeamStop(ray) : ray == Beam ? BeamEnd : StopOf(ray);
            var contact = ray.LineRadius > 0f ? end + ray.Direction * 0.04f : end;
            if (_rocks.Exists(r => r.Contains(contact))) StrikeSeal(contact, worth * Dt * BeamFalloff(ray, Vector2.Distance(from, end)) * (Options.SwitchableLight ? HerLightPhysics.Power : 1f), quiet: true);
            float width = ray.LineRadius > 0f ? ray.LineRadius : HerLightTuning.BeamDots;
            if (Dots is not null) ClearAlong(from, end, width);
        }
    }

    void StepGlow()
    {
        var glow = Aura;
        foreach (var seal in Seals)
        {
            if (seal.Open || seal.Barred || seal.Rock.Fake) continue;
            if (Vector2.DistanceSquared(seal.Emblem, glow.Position) > glow.Range * glow.Range) continue;
            var face = FirstBlocked(glow.Position, seal.Emblem, 0.1f);
            if (!seal.Rock.Contains(face, 0.3f)) continue;
            float light = GlowFalloff(glow, Vector2.Distance(glow.Position, face));
            StrikeSeal(face, light * HerLightTuning.BeamShots * LightTuning.GlowShare * LampPower * Dt, quiet: true);
        }

        if (Dots is not { } dots) return;
        InkDots.Span(glow.Position, glow.Range, out int x0, out int y0, out int x1, out int y1);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            int i = y * InkDots.N + x;
            if (dots.Ink[i] <= 0f) continue;
            var at = InkDots.Centre(i);
            if (Vector2.DistanceSquared(at, glow.Position) > glow.Range * glow.Range || !LineOfSight(glow.Position, at)) continue;
            dots.Remove(i);
            Events.Add(new PlaneEvent(PlaneEventType.DotCleared, at, Vector2.Zero));
        }
    }

    /// <summary>The corrupted creatures her light can burn now, and where. Shots can also aim at clingers.</summary>
    IEnumerable<(object Kin, Vector2 At)> CorruptedNow(bool includeClinging = false)
    {
        foreach (var m in Murklings)
            if (m.Present && !m.Budding && (includeClinging || !m.Clinging)) yield return (m, m.Position);
        foreach (var w in Inkwardens)
            if (w.Alive) yield return (w, w.Position);
        foreach (var b in Blotters)
            if (b.Alive && b.Rise <= 0f) yield return (b, b.Position);
        foreach (var t in Thumpsquirts)
            if (t.Alive && !t.Airborne) yield return (t, t.Position);
        foreach (var l in Lashjaws)
            if (l.Alive) yield return (l, l.Position);
    }

    /// <summary>An Inkwarden guards this spot: her light's burn is turned aside there (silently, as it is steady).</summary>
    bool Guarded(Vector2 at)
    {
        foreach (var w in Inkwardens)
            if (w.Alive && Vector2.Distance(w.Position, at) <= WardenTuning.Reach) return true;
        return false;
    }
}
