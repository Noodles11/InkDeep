using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>Where a murkling lives (0.251.0, docs/CORRUPTION.md): each kind has its own place on a level, none random.</summary>
public enum MurkHabitat { None, Brood, Bed, Chamber, Channel, Dark }

/// <summary>
/// Murkling habitats (0.251.0): a brood of regular ones packed round one spot, a lesser one grazing in each lumen bed,
/// a big one holding each wide chamber, Backwakes in long open runs, a Teleporter in the darkest place, and clear water
/// where none goes. New ones bud only at the brood. First guesses, tuned in play.
/// </summary>
public static class MurkHabitatTuning
{
    /// <summary>The brood: BroodLeast + BroodPerMenace × Menace regular ones within BroodRadius of its heart, BroodSpacing apart.</summary>
    public const int BroodLeast = 12;
    public const float BroodPerMenace = 6f, BroodRadius = 7f, BroodSpacing = 1.8f;
    /// <summary>A brood one that wakes wakes every dormant brood one within this reach (and so on through the brood).</summary>
    public const float WakeReach = 6f;
    /// <summary>The clear water round a light spring (or where she comes in): no murkling is placed, buds or swims in it.</summary>
    public const float ClearRadius = 16f;
    /// <summary>A big one's chamber: open water this wide round it, the most of them, and how far apart.</summary>
    public const float ChamberRoom = 5f, ChamberApart = 25f;
    public const int ChamberMost = 2;
    /// <summary>A dormant big one draws the lumens within SpeckDraw to it at SpeckDrawSpeed m/s (the tell).</summary>
    public const float SpeckDraw = 10f, SpeckDrawSpeed = 0.35f;
    /// <summary>A Backwake's channel: an open run this long from where it rests.</summary>
    public const float ChannelRun = 14f;
    /// <summary>A grazing lesser one drinks a lumen it lies by this fast (lumens a second), and looks for one this far.</summary>
    public const float GrazeRate = 0.004f, GrazeReach = 5f;
    /// <summary>Any other murkling keeps this far from one placed in its habitat.</summary>
    public const float Apart = 4f;
}

public sealed partial class PlaneWorld
{
    /// <summary>The brood's heart and the clear water's middle (null: none on this level).</summary>
    public Vector2? BroodAt { get; private set; }
    public Vector2? ClearAt { get; private set; }

    public bool InClearWater(Vector2 at, float margin = 0f) =>
        ClearAt is { } c && Vector2.Distance(at, c) < MurkHabitatTuning.ClearRadius + margin;

    /// <summary>The level's first murklings, each in its habitat (a dark level's: PlaceDarkMurklings).</summary>
    void PlaceMurkHabitats()
    {
        ClearAt = Springs.Count > 0 ? Springs[0].Position : Map.Start.Position;
        var spots = new List<Vector2>();
        for (int tries = 0; tries < 900; tries++)
        {
            var at = new Vector2(_blightRng.Range(0f, Map.Size), _blightRng.Range(0f, Map.Size));
            if (!DarkSpawnAt(at) || Vector2.Distance(at, Map.Start.Position) < MurkRosterTuning.FromStart) continue;
            if (InClearWater(at, 2f) || !Clear(at, BlightTuning.MurkRadius * MurkGrowth) || Map.InShaft(at, 2f) || NearArena(at, 4f)) continue;
            if (Stands.Any(s => Vector2.Distance(s.Position, at) < MurkHabitatTuning.Apart)) continue;
            spots.Add(at);
        }
        if (spots.Count == 0) return;

        // The brood: a roomy spot as far as can be from both the clear water and where she comes in.
        var brood = spots.Where(s => Clear(s, 3f) && !Stands.Any(t => Vector2.Distance(t.Position, s) < MurkHabitatTuning.BroodRadius + 6f)).DefaultIfEmpty(spots[0])
            .MaxBy(s => MathF.Min(Vector2.Distance(s, ClearAt.Value), Vector2.Distance(s, Map.Start.Position)));
        BroodAt = brood;
        int want = MurkHabitatTuning.BroodLeast + (int)MathF.Round(MurkHabitatTuning.BroodPerMenace * Menace);
        for (int tries = 0, placed = 0; tries < want * 20 && placed < want; tries++)
        {
            float a = _blightRng.Range(0f, MathF.Tau), r = MurkHabitatTuning.BroodRadius * MathF.Sqrt(_blightRng.NextFloat());
            var at = brood + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            if (!DarkSpawnAt(at) || Murklings.Any(m => Vector2.Distance(m.Position, at) < MurkHabitatTuning.BroodSpacing)) continue;
            if (Hatch(at, MurkGrade.Regular, MurkHabitat.Brood) is not null) placed++;
        }

        bool Free(Vector2 at) => Vector2.Distance(at, brood) > MurkHabitatTuning.BroodRadius + MurkHabitatTuning.Apart
            && !Murklings.Any(m => Vector2.Distance(m.Position, at) < MurkHabitatTuning.Apart);

        // Big ones: the middle of wide chambers, far apart.
        var chambers = new List<Vector2>();
        foreach (var at in spots)
        {
            if (chambers.Count >= MurkHabitatTuning.ChamberMost) break;
            if (!Free(at) || !Clear(at, MurkHabitatTuning.ChamberRoom * 0.5f) || !Clear(at, MurkHabitatTuning.ChamberRoom)) continue;
            if (chambers.Any(c => Vector2.Distance(c, at) < MurkHabitatTuning.ChamberApart)) continue;
            if (Hatch(at, MurkGrade.Elite, MurkHabitat.Chamber) is { } big)
            {
                big.Home = big.Haunt = at;
                chambers.Add(at);
            }
        }

        // Backwakes: long open runs (from Depth 2).
        if (Map.Id.Depth >= BackwakeTuning.FirstDepth)
        {
            int runs = 1 + Map.Id.Depth / 4;
            foreach (var at in spots)
            {
                if (runs == 0) break;
                if (!Free(at) || !LongRun(at)) continue;
                if (Hatch(at, MurkGrade.Regular, MurkHabitat.Channel, MurkKind.Backwake) is not null) runs--;
            }
        }

        // A Teleporter: the darkest place (under a roof, else the farthest from where she comes in).
        if (Options.RubyMurklings && spots.Where(Free).OrderBy(s => Map.SkyAt(s)).ThenByDescending(s => Vector2.Distance(s, Map.Start.Position))
                .Cast<Vector2?>().FirstOrDefault() is { } dark)
            Hatch(dark, MurkGrade.Regular, MurkHabitat.Dark, MurkKind.Teleporter);

        // Lesser ones: one grazing in each lumen bed.
        var beds = new List<Vector2>();
        foreach (var speck in Specks)
        {
            var at = speck.Position;
            if (speck.Gone || beds.Any(b => Vector2.Distance(b, at) < SpeckTuning.PatchSpacing * 0.6f)) continue;
            beds.Add(at);
            if (InClearWater(at, 2f) || Vector2.Distance(at, Map.Start.Position) < MurkRosterTuning.FromStart || NearArena(at, 4f)) continue;
            float a = _blightRng.Range(0f, MathF.Tau);
            var beside = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 0.8f;
            if (Clear(beside, BlightTuning.MurkRadius) && Hatch(beside, MurkGrade.Lesser, MurkHabitat.Bed) is { } lesser) lesser.Grazing = speck;
        }

        bool LongRun(Vector2 at)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.Tau / 8f;
                if (LineOfSight(at, at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * MurkHabitatTuning.ChannelRun)) return true;
            }
            return false;
        }
    }

    /// <summary>A murkling of this grade (and kind) placed in its habitat, dormant.</summary>
    Murkling? Hatch(Vector2 at, MurkGrade grade, MurkHabitat habitat, MurkKind? kind = null)
    {
        if (MakeMurkling(at, -1, false, drink: false, born: true, fit: Options.LumenGrowth, grade, kind) is not { } m) return null;
        // (Its habitat's biome still picks basic or thrower; the other kinds have habitats of their own.)
        if (m.Kind is not (MurkKind.Basic or MurkKind.Thrower) && kind is null) RegradeTo(m, grade, MurkKind.Basic);
        m.Habitat = habitat;
        return m;
    }

    /// <summary>New ones bud only at the brood, out of sight of her (StepDarkMurklings' cap and pace).</summary>
    bool BudAtBrood(Vector2 brood, int cap)
    {
        if (Murklings.Count(m => m.Alive && m.Habitat == MurkHabitat.Brood) >= cap) return true;
        for (int tries = 0; tries < 16; tries++)
        {
            float a = _blightRng.Range(0f, MathF.Tau), r = MurkHabitatTuning.BroodRadius * MathF.Sqrt(_blightRng.NextFloat());
            var at = brood + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            if (Vector2.Distance(at, Player.Position) < MurkRosterTuning.BudNear || !Clear(at, BlightTuning.MurkRadius * MurkGrowth) || !DarkSpawnAt(at)) continue;
            if (Bud(at, -1, drink: false, fit: Options.LumenGrowth) is not { } m) continue;
            // A bud is a regular one, basic or thrower: its size rolled again from a seed that gives one.
            if (m.Grade != MurkGrade.Regular || m.Kind is not (MurkKind.Basic or MurkKind.Thrower))
                RegradeTo(m, MurkGrade.Regular, m.Kind is MurkKind.Thrower ? MurkKind.Thrower : MurkKind.Basic);
            m.Habitat = MurkHabitat.Brood;
            return true;
        }
        return true;
    }

    void RegradeTo(Murkling m, MurkGrade grade, MurkKind kind)
    {
        m.Kind = kind;
        m.Swarm = -1;
        for (int i = 0; i < 64 && GradeFor(m.Seed) != grade; i++) m.Seed = _blightRng.Range(0f, 100f);
        Size(m, BlightTuning.MurkCorruption * (1f + BlightTuning.MeterPerMenace * Menace));
        m.AppliedThreat = 1f;
        if (Options.LumenGrowth) ApplyMurklingThreat(m, BodyScale);
    }

    /// <summary>After the murklings' step: a waking brood one wakes its neighbours; none goes into the clear water.</summary>
    void StepMurkHabitats()
    {
        foreach (var m in Murklings)
        {
            if (!m.Alive || m.Habitat != MurkHabitat.Brood) continue;
            if (!m.Activated) m.WokeBrood = false;
            else if (!m.WokeBrood)
            {
                m.WokeBrood = true;
                foreach (var o in Murklings)
                    if (o != m && o.Alive && !o.Activated && !o.Budding && o.Habitat == MurkHabitat.Brood
                        && Vector2.Distance(o.Position, m.Position) < MurkHabitatTuning.WakeReach)
                        WakeOnPlayer(o);
            }
        }
        if (ClearAt is not { } c) return;
        bool sheIsIn = InClearWater(Player.Position);
        foreach (var m in Murklings)
        {
            // (Dormant ones are never placed nor budded there; a woken one chasing her turns back at its edge.)
            if (!m.Alive || m.Phasing || !m.Activated) continue;
            if (m.Clinging && sheIsIn)
            {
                m.Clinging = false;
                m.Shaken = BlightTuning.ShakeSeconds;
            }
            var off = m.Position - c;
            float edge = MurkHabitatTuning.ClearRadius + m.Body, d = off.Length();
            if (d >= edge) continue;
            var outward = d > 1e-4f ? off / d : Vector2.UnitX;
            m.Position = c + outward * edge;
            float inward = Vector2.Dot(m.Velocity, outward);
            if (inward < 0f) m.Velocity -= outward * inward;
            m.Dash = 0f;
        }
    }

    /// <summary>
    /// A dormant murkling's habitat ways (StepDormant): a big one holds its chamber and draws the lumens round it in; a
    /// lesser one lies by a lumen and drinks it, and splits when it has drunk enough. False: it drifts as a lumen.
    /// </summary>
    bool StepDormantHabitat(Murkling murk)
    {
        if (murk.Habitat == MurkHabitat.Chamber && murk.IsMagnet)
        {
            murk.Velocity = Vector2.Zero;
            murk.Magnet?.Rest();
            float hold = murk.Hull + 0.4f;
            foreach (var s in Specks)
            {
                if (s.Gone) continue;
                var to = murk.Position - s.Home;
                float d = to.Length();
                if (d < MurkHabitatTuning.SpeckDraw && d > hold) s.Home += to / d * MathF.Min(MurkHabitatTuning.SpeckDrawSpeed * Dt, d - hold);
            }
            return true;
        }
        if (murk.Habitat != MurkHabitat.Bed || !murk.IsSucker) return false;
        if (murk.Grazing is not { Gone: false } food || Vector2.Distance(food.Position, murk.Position) > MurkHabitatTuning.GrazeReach)
            murk.Grazing = food = Specks.Where(s => !s.Gone && Vector2.Distance(s.Position, murk.Position) < MurkHabitatTuning.GrazeReach)
                .MinBy(s => Vector2.Distance(s.Position, murk.Position));
        if (food is null) return false;
        var side = SafeNormalize(murk.Position - food.Position);
        if (side == Vector2.Zero) side = Vector2.UnitX;
        var spot = food.Position + side * (murk.Hull + 0.15f);
        var wish = (spot - murk.Position) * 2f;
        if (wish.Length() > SpeckTuning.WanderSpeed * 2f) wish = SafeNormalize(wish) * SpeckTuning.WanderSpeed * 2f;
        murk.Velocity += (wish - murk.Velocity) * MathF.Min(1f, SpeckTuning.Drag * Dt);
        Move(ref murk.Position, ref murk.Velocity, murk.Body, report: false);
        float got = food.Absorb(MurkHabitatTuning.GrazeRate * Dt);
        GrowSucker(murk, got * LumenTuning.Hp);
        return true;
    }
}
