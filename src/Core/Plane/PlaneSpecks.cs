using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;

namespace InkDeep.Core.Plane;

/// <summary>
/// A light speck (docs/GAME.md): a mote of light worth some energy (Value), lying on the level or dropped by a creature
/// her light frees. It glows faintly, a light like any other (an emitter in the registry): it shows the murklings near
/// it, and they come to drink it. She gathers it by touching it (it drifts to her when she is near), and its energy is
/// hers to grow with (PlaneGrowth.cs). A murkling that drinks it keeps what it drank, grows stronger by it, and lets it
/// all go again when her light frees it.
/// </summary>
public sealed class LightSpeck : ILightOwner
{
    public Vector2 Position, Velocity;
    /// <summary>Where it lies (it wanders round it, Wander), and a turn of its way after it meets rock.</summary>
    public Vector2 Home;
    public float Turn;
    public float Value, Seed;
    /// <summary>(0.311.0) It is a cloud of light's particles this wide (m, its radius); since 0.348.0 she gathers them one
    /// by one (Motes). A freed creature's bursts out as wide as its shell's shards fly (DropSpread).</summary>
    public float Spread = SpeckTuning.CloudSpread;
    /// <summary>Its colour (0.296.0): white for a loose one, red, green or blue for a creature's.</summary>
    public LightHue Hue = LightHue.White;
    public bool Gone;
    /// <summary>Its place among the level's loose lumens (PlaneLevelLumens.cs), or −1 (a drop).</summary>
    public int Plan = -1;
    /// <summary>(0.427.0) She came by it with no room for it: it is marked on her map until she takes it.</summary>
    public bool Passed;
    public LightEmitter Light = null!;
    /// <summary>(0.348.0) Its particles, made at its first step (PlaneWorld.StepSpecks): each gathered on its own, and
    /// within her magnet's reach (Stat.LumenMagnet) it leaves the cloud and drifts lazily to her. Their worth adds up to Value.</summary>
    public LumenMote[]? Motes;
    /// <summary>Regrowth: her own light, knocked out of her, gone after so long (s; 0: any other lumen, which stays). Not
    /// counted as gathered: it was hers.</summary>
    public float Fades;
    /// <summary>1 → 0 over that time (1 for one that stays).</summary>
    public float Left => Fades <= 0f ? 1f : Math.Clamp(1f - Age / Fades, 0f, 1f);
    /// <summary>How long it has been out (a freed creature's cloud bursts open over it).</summary>
    public float Age;

    public float Energy => Gone ? 0f : Value;

    /// <summary>Drunk (by a murkling feeding on it): it loses what is drunk (its last particles first), and is gone when none is left.</summary>
    public float Absorb(float amount)
    {
        if (Gone) return 0f;
        float taken = MathF.Min(MathF.Max(amount, 0f), Value);
        Value -= taken;
        // Its last particles are drunk first.
        float left = taken;
        for (int i = (Motes?.Length ?? 0) - 1; i >= 0 && left > 0f; i--)
        {
            float drink = MathF.Min(Motes![i].Worth, left);
            Motes[i].Worth -= drink;
            left -= drink;
        }
        if (Value <= 1e-4f) Gone = true;
        return taken;
    }

    /// <summary>More worth poured into it (a drop with no room for a cloud of its own): its particles each gain their share.</summary>
    public void AddWorth(float worth)
    {
        if (Motes is not null && Value > 1e-6f)
            for (int i = 0; i < Motes.Length; i++) Motes[i].Worth *= (Value + worth) / Value;
        Value += worth;
    }
}

/// <summary>(0.348.0) One particle of a lumen's cloud: where it sits in the cloud (Offset), where it is, and its worth (0: gone).</summary>
public struct LumenMote
{
    public Vector2 Offset, Position, Velocity;
    public float Worth;
    /// <summary>It has left the cloud for her (her magnet took it): it no longer follows the cloud.</summary>
    public bool Free;
}

/// <summary>Light specks (docs/GAME.md). (tune)</summary>
public static class SpeckTuning
{
    /// <summary>How many lie on a level (Scatter + PerDepth a depth below the first), and what each is worth (Least to Most).</summary>
    public const int Scatter = 30, PerDepth = 6;
    /// <summary>(0.159.0: a speck's worth in lumens, her pool's 1 at the start: small, and many more of them; 0.311.0: each
    /// a cloud worth three times a speck of before.)</summary>
    public const float Least = 0.06f, Most = 0.18f, Typical = (Least + Most) * 0.5f;
    /// <summary>(0.311.0) A loose lumen's cloud's radius (m), and a freed creature's, burst as wide as its shell's shards fly.</summary>
    public const float CloudSpread = 0.55f, DropSpread = 1.2f;
    /// <summary>(0.354.0) A freed creature's cloud: half its particles a dot this wide (m) where its core was, half a splash
    /// from SplashFrom × its spread out round it.</summary>
    public const float DropDot = 0.12f, SplashFrom = 0.35f;
    /// <summary>(0.354.0) A freed creature's cloud has at least this many particles, so its splash reads.</summary>
    public const int DropMotes = 16;
    /// <summary>How far from her start they lie, and the open water round each.</summary>
    public const float FromStart = 6f, Clearance = 0.5f;
    public const float PatchNoiseScale = 34f, PatchRadius = 4.2f, PatchSpacing = 10f, SpeckSpacing = 1.15f;
    public const int MaxBatchSpecks = 6;
    /// <summary>What a freed creature's lumen is worth (Least to Most × DropWorth; always one, 0.269.0); a freed boss's specks.</summary>
    public const float DropWorth = 0.8f / 3f, BossSpecks = 1f;
    /// <summary>(0.167.0) What stood for a healing orb (a den's, a prime's, a vase's, a vault's): specks worth about the orb's heal.</summary>
    public const float OrbWorth = 0.12f;
    /// <summary>Its light: faint, a small reach (it shows only the murklings near it), and how bright to the eye far off (the view).</summary>
    public const float Intensity = 0.55f, Reach = 4f;
    /// <summary>She gathers it within Gather m of her body; within Draw m it drifts to her at DrawSpeed m/s.</summary>
    public const float Gather = 0.45f, Draw = 2.6f, DrawSpeed = 7f;
    /// <summary>(0.348.0) A cloud's particles: one for each MoteWorth lumens (MinMotes to MaxMotes), a freed creature's
    /// cloud opening at Burst /s. She gathers each within Gather m of her body; within her magnet's reach (Magnet m past
    /// her body, Stat.LumenMagnet: MagnetPer more a level at the well) one leaves its cloud and is pulled in, from
    /// MagnetSlow m/s at the reach's edge to MagnetFast at her (0.387.0: was 1.2 to 5, too slow), easing into its way at
    /// MagnetEase /s: near her it falls into her.</summary>
    public const float MoteWorth = 0.012f, Burst = 3.4f, Magnet = 3f, MagnetPer = 0.5f, MagnetSlow = 4f, MagnetFast = 22f, MagnetEase = 14f;
    public const int MinMotes = 4, MaxMotes = 40;
    /// <summary>A dropped speck's fling (m/s) and the water's drag on it (/s).</summary>
    public const float Fling = 3.5f, Drag = 3f;
    /// <summary>A murkling for each unit of energy it drinks: its corruption (× 1 + Hardier), its size (× 1 + Bigger, to MostBigger) and its drain (× 1 + Hungrier).</summary>
    public const float Hardier = 7.5f, Bigger = 1.75f, MostBigger = 1.6f, Hungrier = 3.75f;
    /// <summary>A murkling drinks a speck this many times as fast as it drains her.</summary>
    public const float DrinkRate = 0.04f;
    /// <summary>
    /// (0.153.0) It wanders: WanderSpeed m/s along a way that turns slowly and at random (its seed's), back toward where
    /// it lay once Leash m off. A dormant murkling wanders just so (it passes for one).
    /// </summary>
    public const float WanderSpeed = 0.35f, Leash = 2.5f;
    /// <summary>(0.427.0) Full, she marks a lumen she comes this near (m).</summary>
    public const float Notice = 8f;
}

public sealed partial class PlaneWorld
{
    /// <summary>The level's light specks, lying or dropped (gathered and drunk ones leave).</summary>
    public List<LightSpeck> Specks { get; } = new();

    Rng? _speckRng;
    Rng SpeckRng => _speckRng ??= new Rng(Map.Seed ^ 0x5BECC5UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 30) ^ ((ulong)Map.Attempt << 46));

    /// <summary>The level's specks laid at its start, in patches through the open water.</summary>
    void PlaceSpecks()
    {
        var (want, worth) = SpeckCount();
        var rim = new Vector2(LevelMap.RimWidth + 0.5f);
        PlaceSpeckPatches(rim, new Vector2(Map.Size) - rim, Vector2.Zero, want, worth, SpeckRng, Map.Start.Position);
    }

    float SpeckDensity(Vector2 absolute)
    {
        uint seed = (uint)(SpeckRng.Seed ^ (SpeckRng.Seed >> 32));
        return TerrainNoise.Fbm(absolute.X / SpeckTuning.PatchNoiseScale, absolute.Y / SpeckTuning.PatchNoiseScale, seed, 3);
    }

    void PlaceSpeckPatches(Vector2 lo, Vector2 hi, Vector2 origin, int want, float worth, Rng rng, Vector2 avoid)
    {
        var centers = new List<Vector2>();
        int first = Specks.Count, target = first + want, batchStart = first;
        bool Fits(Vector2 at)
        {
            if (at.X < lo.X || at.Y < lo.Y || at.X >= hi.X || at.Y >= hi.Y
                || Vector2.DistanceSquared(at, avoid) < SpeckTuning.FromStart * SpeckTuning.FromStart
                || Map.Reserved(at) || !Clear(at, SpeckTuning.Clearance) || Map.InShaft(at) || InQuietWater(at)
                || Options.OpenSea && NearArena(at, 2f)) return false;

            for (int i = 0; i < Specks.Count; i++)
            {
                // Give adjacent schools room, including across streamed tile boundaries.
                float spacing = i < batchStart ? SpeckTuning.PatchRadius : SpeckTuning.SpeckSpacing;
                if (!Specks[i].Gone && Vector2.DistanceSquared(at, Specks[i].Home) < spacing * spacing) return false;
            }
            return true;
        }

        void Scatter(Vector2 at) => AddSpeck(at, rng.Range(SpeckTuning.Least, SpeckTuning.Most) * worth, Vector2.Zero);

        while (Specks.Count < target)
        {
            batchStart = Specks.Count;
            Vector2? center = null;
            float best = float.NegativeInfinity;
            for (int i = 0; i < 72; i++)
            {
                var at = new Vector2(rng.Range(lo.X, hi.X), rng.Range(lo.Y, hi.Y));
                if (!Fits(at)) continue;
                float density = SpeckDensity(at + origin);
                bool crowded = centers.Exists(p => Vector2.DistanceSquared(p, at) < SpeckTuning.PatchSpacing * SpeckTuning.PatchSpacing);
                float score = density - (crowded ? 1f : 0f);
                if (score <= best) continue;
                center = at;
                best = score;
            }
            if (center is not { } patch) break;
            centers.Add(patch);
            float noise = SpeckDensity(patch + origin);
            int batchSize = Math.Clamp((int)MathF.Round(4f + 9f * noise), 2, SpeckTuning.MaxBatchSpecks);
            int end = Math.Min(target, batchStart + batchSize);
            Scatter(patch);
            for (int i = 0; i < 48 && Specks.Count < end; i++)
            {
                float angle = rng.Range(0f, MathF.Tau);
                var offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (SpeckTuning.PatchRadius * MathF.Sqrt(rng.NextFloat()));
                var at = patch + offset;
                if (Fits(at)) Scatter(at);
            }
        }

        int placed = Specks.Count - first;
        if (placed > 0 && placed < want)
        {
            // Tight water keeps its share of light in the schools that fit.
            float share = want / (float)placed;
            for (int i = first; i < Specks.Count; i++) Specks[i].Value *= share;
        }
    }

    /// <summary>How many specks a level holds, and what each is worth for it (tidy: fewer, each worth the more, out of the quiet water).</summary>
    (int Want, float Worth) SpeckCount()
    {
        int want = SpeckTuning.Scatter + SpeckTuning.PerDepth * Math.Max(0, Map.Depth - 1);
        if (!Options.Tidy) return (want, 1f);
        int fewer = Math.Max(1, (int)MathF.Round(want * TidyTuning.SpeckShare));
        return (fewer, want / (float)fewer);
    }

    /// <summary>A speck on the level (its light registered: the murklings see it).</summary>
    public LightSpeck AddSpeck(Vector2 at, float value, Vector2 velocity)
    {
        var s = new LightSpeck { Position = at, Home = at, Velocity = velocity, Value = value, Seed = SpeckRng.Range(0f, 100f) };
        s.Light = Lights.Add(new LightEmitter
        {
            Owner = s, Position = at, Colour = new Vector3(1f, 0.92f, 0.7f),
            Range = SpeckTuning.Reach * (Options.Tidy ? TidyTuning.SpeckReach : 1f),
            Intensity = SpeckTuning.Intensity * (Options.Tidy ? TidyTuning.SpeckLight : 1f),
        });
        Specks.Add(s);
        return s;
    }

    /// <summary>Drop the full reward within the nearby speck budget.</summary>
    void DropSpecks(Vector2 at, float total)
    {
        if (!Options.Specks || total <= 0.001f) return;
        int slots = SpeckTuning.MaxBatchSpecks;
        float radiusSquared = SpeckTuning.PatchRadius * SpeckTuning.PatchRadius;
        float nearestDistance = radiusSquared;
        LightSpeck? nearest = null;
        foreach (var speck in Specks)
        {
            if (speck.Gone) continue;
            float d = Vector2.DistanceSquared(speck.Position, at);
            if (d >= radiusSquared) continue;
            slots--;
            if (d < nearestDistance)
            {
                nearest = speck;
                nearestDistance = d;
            }
        }

        if (slots > 0)
        {
            var rng = SpeckRng;
            int n = (int)Math.Clamp(MathF.Round(total / SpeckTuning.Typical), 1f, slots);
            bool clear = Clear(at, 0.3f);
            for (int i = 0; i < n; i++)
            {
                float a = rng.Range(0f, MathF.Tau);
                var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
                AddSpeck(clear ? at : at + way * 0.5f, total / n, way * SpeckTuning.Fling * rng.Range(0.5f, 1f));
            }
        }
        else nearest?.AddWorth(total);
        Events.Add(new PlaneEvent(PlaneEventType.SpecksDropped, at, Vector2.Zero, total));
    }

    /// <summary>
    /// The specks' step: drifting (a dropped one slows), drawn to her when she is near and gathered when she touches one
    /// (her energy grows by its worth); the drunk ones gone; and a speck for what her light freed this step (a murkling's
    /// with what it had drunk; a boss's, BossSpecks).
    /// </summary>
    void StepSpecks()
    {
        if (!Options.Specks) return;
        // (Gathered first, dropped after: dropping tells of it among the very events walked.)
        List<(Vector2 At, float Worth, bool Lumen)>? drops = null;
        foreach (var e in Events)
        {
            if (e.Type == PlaneEventType.MobDefeated && !e.ReleasedCore)
                (drops ??= new()).Add((e.Position, SpeckRng.Range(SpeckTuning.Least, SpeckTuning.Most) * SpeckTuning.DropWorth * MathF.Max(e.Worth, 1f), true));
            else if (e.Type == PlaneEventType.BossFreed) (drops ??= new()).Add((e.Position, SpeckTuning.BossSpecks, false));
        }
        if (drops is not null)
            foreach (var (at, worth, lumen) in drops)
            {
                if (!lumen)
                {
                    DropSpecks(at, worth);
                    continue;
                }
                // A freed creature's lumen (0.269.0): always one, at its middle, where its shell shatters around it; a cloud
                // bursting out as wide as the shards fly (0.311.0).
                var drop = AddSpeck(at, worth, Vector2.Zero);
                drop.Hue = CreatureHue();
                drop.Spread = SpeckTuning.DropSpread;
                Events.Add(new PlaneEvent(PlaneEventType.SpecksDropped, at, Vector2.Zero, worth));
            }
        var her = Player.Position;
        // (Burst Back's push: one quick front out from her, as Tide Pulse's waves are.)
        if (Player.BurstTime > 0f)
        {
            Player.BurstTime = MathF.Max(0f, Player.BurstTime - Dt);
            Sweep(her, BodyPearls.BurstReach * (1f - Player.BurstTime / BodyPearls.BurstTime), BodyPearls.BurstKick);
        }
        for (int i = Specks.Count - 1; i >= 0; i--)
        {
            var s = Specks[i];
            if (!s.Gone && !Defeated)
            {
                // (0.311.0) The cloud never moves of itself (no wander, no draw to her): only a fling's last way, slowing,
                // and the water (StepLocalWater) carry it. (0.348.0) Its particles are gathered one by one (StepMotes).
                s.Velocity *= MathF.Max(0f, 1f - SpeckTuning.Drag * Dt);
                StepMotes(s, her);
                if (!s.Gone && s.Velocity.LengthSquared() > 1e-6f)
                {
                    var next = s.Position + s.Velocity * Dt;
                    if (Map.IsOpen(next)) s.Position = next;
                    else
                    {
                        s.Velocity = Vector2.Zero;
                        s.Turn += MathF.PI;
                    }
                }
                s.Light.Position = s.Position;
                s.Light.Intensity = SpeckTuning.Intensity * MathF.Min(1f, 0.5f + 0.5f * s.Value);
            }
            if (!s.Gone) continue;
            SpeckLeft(s, gone: true);
            Lights.Remove(s.Light);
            Specks.RemoveAt(i);
        }
    }

    /// <summary>
    /// (0.348.0) A cloud's particles: each follows its place in the cloud until her magnet takes it, then drifts lazily to
    /// her; she gathers each that her body touches, up to her carry (0.263.0: full, none is drawn or taken).
    /// </summary>
    void StepMotes(LightSpeck s, Vector2 her)
    {
        s.Motes ??= MakeMotes(s);
        s.Age += Dt;
        if (s.Fades > 0f && s.Age >= s.Fades)
        {
            s.Gone = true;
            return;
        }
        float open = s.Spread >= SpeckTuning.DropSpread ? 1f - MathF.Exp(-SpeckTuning.Burst * s.Age) : 1f;
        float reach = Radius + Run.Magnet, gather = Radius + SpeckTuning.Gather;
        bool loose = s.Fades <= 0f || s.Age >= BodyPearls.RegrowLeaves;
        if (!s.Passed && s.Fades <= 0f && Run.Carry - Lumens <= 1e-4f && Vector2.DistanceSquared(s.Position, her) <= SpeckTuning.Notice * SpeckTuning.Notice
            && LineOfSight(her, s.Position)) s.Passed = true;
        for (int k = 0; k < s.Motes.Length && !s.Gone; k++)
        {
            ref var m = ref s.Motes[k];
            if (m.Worth <= 0f) continue;
            if (!m.Free) m.Position = s.Position + m.Offset * open;
            var to = her - m.Position;
            float d = to.Length(), room = Run.Carry - Lumens;
            if (loose && room > 1e-4f && d <= gather)
            {
                // (Her lumens, past her max; Energy keeps what she has gathered this dive: her beam's look.)
                float took = MathF.Min(m.Worth, room);
                Gain(took, pastMax: true);
                if (s.Fades <= 0f) GatherLight(took, m.Position);
                else if (Run.Body.BurstBack && !s.Passed)
                {
                    s.Passed = true;
                    Player.BurstTime = BodyPearls.BurstTime;
                    Events.Add(new PlaneEvent(PlaneEventType.BurstBack, her, Vector2.Zero, BodyPearls.BurstReach));
                }
                m.Worth -= took;
                s.Value -= took;
                s.Gone = s.Value <= 1e-4f;
                Events.Add(new PlaneEvent(PlaneEventType.SpeckGathered, m.Position, Vector2.Zero, took, Hue: s.Hue));
                continue;
            }
            Vector2 want = Vector2.Zero;
            if (loose && room > 1e-4f && d <= reach && d > 1e-4f)
            {
                m.Free = true;
                float near = 1f - Math.Clamp((d - gather) / MathF.Max(reach - gather, 1e-3f), 0f, 1f);
                want = to / d * (SpeckTuning.MagnetSlow + (SpeckTuning.MagnetFast - SpeckTuning.MagnetSlow) * near * near) * Run.Body.Pull;
            }
            if (!m.Free) continue;
            // Out of her reach (or she is full) a loose one slows and stays where it is.
            m.Velocity += (want - m.Velocity) * MathF.Min(1f, SpeckTuning.MagnetEase * Dt);
            var step = m.Velocity * Dt;
            // (0.387.0: fast now, it never flies past her: a step longer than the way left lands on her.)
            if (want != Vector2.Zero && step.LengthSquared() > d * d) step = to;
            var next = m.Position + step;
            if (Map.IsOpen(next)) m.Position = next;
            else m.Velocity = Vector2.Zero;
        }
    }

    /// <summary>Regrowth: light knocked out of her, thrown off the way the blow went, to gather back before it fades.</summary>
    void ThrowLight(float lumens, Vector2 way)
    {
        if (!Options.Specks || lumens <= 0.001f) return;
        way = SafeNormalize(way);
        if (way == Vector2.Zero) way = -Player.Aim;
        // (The water's drag stops it after speed / Drag metres.)
        var cloud = AddSpeck(Player.Position, lumens, way * BodyPearls.RegrowThrow * SpeckTuning.Drag);
        cloud.Fades = Run.Body.RegrowTime;
        Events.Add(new PlaneEvent(PlaneEventType.SpecksDropped, Player.Position, way, lumens));
    }

    /// <summary>A cloud's particles, spread through it (from its seed), sharing its worth.</summary>
    static LumenMote[] MakeMotes(LightSpeck s)
    {
        var rng = new Rng((ulong)BitConverter.SingleToInt32Bits(s.Seed) * 0x9E3779B97F4A7C15UL ^ 0x10E7UL);
        bool drop = s.Spread >= SpeckTuning.DropSpread;
        int n = Math.Clamp((int)MathF.Round(s.Value / SpeckTuning.MoteWorth), drop ? SpeckTuning.DropMotes : SpeckTuning.MinMotes, SpeckTuning.MaxMotes);
        var motes = new LumenMote[n];
        for (int k = 0; k < n; k++)
        {
            float a = rng.Range(0f, MathF.Tau), u = rng.NextFloat();
            float r = !drop ? s.Spread * MathF.Pow(u, 0.65f)
                : k < n / 2 ? SpeckTuning.DropDot * MathF.Sqrt(u)
                : s.Spread * (SpeckTuning.SplashFrom + (1f - SpeckTuning.SplashFrom) * MathF.Sqrt(u));
            motes[k].Offset = new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            motes[k].Position = s.Position;
            motes[k].Worth = s.Value / n;
        }
        return motes;
    }

    /// <summary>A creature's lumen's colour (0.296.0): red, green or blue alike.</summary>
    LightHue CreatureHue() => (LightHue)(1 << SpeckRng.Int(3));

    /// <summary>
    /// A lumen's wander (and a dormant murkling's, so it passes for one): WanderSpeed along a way turning slowly at
    /// random (from its seed, the clock and its <paramref name="turn"/>), drawn back toward <paramref name="home"/> past Leash.
    /// </summary>
    Vector2 Wander(Vector2 at, Vector2 home, float seed, float turn)
    {
        float a = seed * 2.3f + turn + 2.5f * MathF.Sin(Time * 0.21f + seed * 1.7f) + 1.5f * MathF.Sin(Time * 0.37f + seed * 3.1f);
        var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
        float out_ = Vector2.Distance(at, home) / SpeckTuning.Leash;
        if (out_ > 1f) way = SafeNormalize(way + SafeNormalize(home - at) * (out_ - 1f) * 3f);
        return way * SpeckTuning.WanderSpeed;
    }

    /// <summary>A murkling drank a speck's light (<paramref name="got"/> of its energy): it keeps it, and grows stronger by it.</summary>
    void MurklingAte(Murkling m, float got)
    {
        if (got <= 0f) return;
        m.Specks += got;
        float hardier = 1f + SpeckTuning.Hardier * got;
        m.Corruption.Max *= hardier;
        m.Corruption.Value *= hardier;
        if (!m.Sized)
        {
            float bigger = MathF.Min(1f + SpeckTuning.Bigger * got, SpeckTuning.MostBigger * BlightTuning.MurkRadius / MathF.Max(m.Radius, 0.01f));
            m.Radius *= bigger;
            m.Body *= bigger;
        }
        m.ClingDrain *= 1f + SpeckTuning.Hungrier * got;
        Events.Add(new PlaneEvent(PlaneEventType.SpeckEaten, m.Position, Vector2.Zero, got));
    }
}
