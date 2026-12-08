using System;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Plane;

/// <summary>
/// The adventure's murklings (docs/ADVENTURE.md §4): on every reef, at every depth, the only creatures are murklings
/// budded out of the leaks' ink (no fish turns). Four kinds: basic (seeks her light, clings and drinks), thrower (keeps a
/// throw's distance and throws ink), shoal (a whole school buds at once and rings her) and prime (big, rams, breaks
/// into murklings). The Menace makes them bigger and more of them. First guesses, tuned in play.
/// </summary>
public static class MurkRosterTuning
{
    /// <summary>
    /// A budding murkling's kind: this share basic, the rest a thrower (a prime is its own roll). (0.151.0: no more
    /// shoals ringing her, and a thrower no longer throws: it dashes at her, PlaneMurkStrike.cs.)
    /// </summary>
    public const float BasicShare = 0.5f;
    /// <summary>The native shell grows by this share per point of Menace, keeping its native grade.</summary>
    public const float SizePerMenace = 0.65f;
    /// <summary>A shoal's school: ShoalLeast + ShoalPerMenace × Menace murklings, each with this share of a murkling's meter.</summary>
    public const int ShoalLeast = 5;
    public const float ShoalPerMenace = 4f, ShoalMeter = 0.3f;
    /// <summary>
    /// A reef's murklings at its start: Start + StartPerMenace × Menace, in its ink, Spacing apart and at least FromStart
    /// from where she comes in.
    /// </summary>
    public const int Start = 4;
    public const float StartPerMenace = 8f, Spacing = 9f, FromStart = 18f;
    /// <summary>
    /// While a leak of the reef is open, one buds out of its ink every BudEvery s ÷ (1 + BudPerMenace × Menace),
    /// BudNear–BudFar from her, while fewer than Cap + CapPerMenace × Menace are within CapReach of her.
    /// </summary>
    public const float BudEvery = 9f, BudPerMenace = 1f, BudNear = 9f, BudFar = 20f, CapPerMenace = 5f, CapReach = 26f;
    public const int Cap = 4;
}

public sealed partial class PlaneWorld
{
    /// <summary>Whether this reef buds the adventure's murklings out of its ink (not a haven, a station or a labyrinth).</summary>
    bool InkMurklings => Options.Adventure && Options.InkMurklings && !Map.Labyrinth;

    /// <summary>How much bigger a budded murkling grows with the Menace (the adventure's; 1 elsewhere).</summary>
    float MurkGrowth => Options.LumenGrowth ? 1f + MurkRosterTuning.SizePerMenace * Menace : LegacyMurkGrowth;
    float LegacyMurkGrowth => Options.Adventure && Options.InkMurklings ? MathF.Min(1f + 0.5f * Menace, 1.8f) : 1f;

    /// <summary>The next shoal's school (apart from the reef fish's schools).</summary>
    int _nextShoal = 1 << 20;

    /// <summary>The adventure's kind for a budding murkling, from its own seed (on every depth alike).</summary>
    MurkKind RosterKind(float seed, Vector2 at)
    {
        if (Options.RubyMurklings && seed * 0.5698403f % 1f < TeleporterTuning.SpawnShare) return MurkKind.Teleporter;
        float roll = seed * 0.618034f % 1f;
        if (!Map.FiniteReef) return roll < MurkRosterTuning.BasicShare ? MurkKind.Basic : MurkKind.Thrower;
        if (HabitatForSpawn(at, seed * 0.41421356f % 1f) is { Mobs.Count: > 0 } habitat)
            return BiomeCatalog.Pick(habitat.Mobs, roll);
        float basicShare = Map.BiomeAt(at) switch
        {
            Biome.SunlitReef or Biome.KelpForest => 0.76f,
            Biome.Shipwreck or Biome.AlienWreckage => 0.25f,
            _ => MurkRosterTuning.BasicShare,
        };
        return roll < basicShare ? MurkKind.Basic : MurkKind.Thrower;
    }

    /// <summary>A shoal murkling, small and quick, one of a school (Swarm).</summary>
    void MakeShoal(Murkling m, int school, float meter)
    {
        m.Kind = MurkKind.Shoal;
        m.Swarm = school;
        m.Full = 0f;
        m.FixedGrowth = Options.LumenGrowth ? MurkGrowth : 1f;
        m.Radius = m.Body = AdventureTuning.ShoalRadius * m.FixedGrowth;
        m.Corruption.Max = m.Corruption.Value = (Options.LumenGrowth ? BlightTuning.MurkCorruption : meter) * MurkRosterTuning.ShoalMeter;
        m.AppliedThreat = 1f;
        if (Options.LumenGrowth) ApplyMurklingThreat(m, BodyScale);
    }

    /// <summary>
    /// A murkling of the roster buds here out of the ink (a prime if asked): a shoal buds its whole school round the spot.
    /// </summary>
    bool BudRoster(Vector2 at, bool prime, bool born, bool fromDark = false)
    {
        if (Bud(at, -1, prime, drink: false, born: born, fit: Options.LumenGrowth) is not { } m) return false;
        if (fromDark && !prime && Options.RubyMurklings && Map.Id.Depth >= BackwakeTuning.FirstDepth
            && m.Grade == MurkGrade.Regular && m.Seed * 0.7548777f % 1f < BackwakeTuning.Share)
            m.Kind = MurkKind.Backwake;
        if (m.Kind != MurkKind.Shoal) return true;
        int more = MurkRosterTuning.ShoalLeast + (int)MathF.Round(MurkRosterTuning.ShoalPerMenace * Menace) - 1;
        float meter = m.Corruption.Max / MurkRosterTuning.ShoalMeter;
        for (int i = 0; i < more; i++)
        {
            float a = _blightRng.Range(0f, MathF.Tau), r = 0.5f + 0.7f * MathF.Sqrt(_blightRng.NextFloat());
            var p = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            if (!Clear(p, m.Body)) p = at;
            if (Bud(p, -1, drink: false, born: born) is { } o) MakeShoal(o, m.Swarm, meter);
        }
        return true;
    }

    void EnsureReefTeleporter()
    {
        if (!Options.RubyMurklings || Murklings.Any(m => m.Kind == MurkKind.Teleporter)) return;
        var candidate = Murklings.FirstOrDefault(m => !m.Prime && m.Kind is MurkKind.Basic or MurkKind.Thrower)
            ?? Murklings.FirstOrDefault(m => !m.Prime && m.Kind == MurkKind.Backwake);
        if (candidate is not null) candidate.Kind = MurkKind.Teleporter;
    }

    /// <summary>A reef's murklings at its start: scattered through its ink, away from where she comes in and from the boss's arena.</summary>
    void PlaceReefMurklings(InkDots dots)
    {
        if (!InkMurklings || dots.Live.Count == 0) return;
        int want = MurkRosterTuning.Start + (int)MathF.Round(MurkRosterTuning.StartPerMenace * Menace);
        var cells = dots.Live.ToList();
        Shuffle(cells, _blightRng);
        int placed = 0;
        foreach (int cell in cells)
        {
            if (placed >= want) break;
            var at = InkDots.Centre(cell);
            if (Vector2.Distance(at, Map.Start.Position) < MurkRosterTuning.FromStart || !Clear(at, BlightTuning.MurkRadius * MurkGrowth)) continue;
            if (NearArena(at, 4f)) continue;
            if (Map.InShaft(at, 2f) || Murklings.Any(m => Vector2.Distance(m.Position, at) < MurkRosterTuning.Spacing)) continue;
            if (BudRoster(at, prime: false, born: true)) placed++;
        }
        _reefBud = MurkRosterTuning.BudEvery * 0.5f;
    }

    float _reefBud;

    /// <summary>While a leak of the reef is open, murklings bud out of its ink near her (never a prime, 0.152.0).</summary>
    void StepReefMurklings(InkDots dots)
    {
        if (!InkMurklings || LeaksOpen == 0 || Defeated || BossBattle) return;
        _reefBud -= Dt;
        if (_reefBud > 0f) return;
        _reefBud = MurkRosterTuning.BudEvery / (1f + MurkRosterTuning.BudPerMenace * Menace);
        int cap = MurkRosterTuning.Cap + (int)MathF.Round(MurkRosterTuning.CapPerMenace * Menace);
        var her = Player.Position;
        if (Murklings.Count(m => m.Alive && Vector2.Distance(m.Position, her) < MurkRosterTuning.CapReach) >= cap || dots.Live.Count == 0) return;
        for (int tries = 0; tries < 16; tries++)
        {
            var at = InkDots.Centre(dots.Live[_blightRng.Int(dots.Live.Count)]);
            float d = Vector2.Distance(at, her);
            if (d < MurkRosterTuning.BudNear || d > MurkRosterTuning.BudFar || !Clear(at, BlightTuning.MurkRadius * MurkGrowth)) continue;
            if (NearArena(at, 2f)) continue;
            if (!BudRoster(at, prime: false, born: false)) continue;
            // It is made of the reef's ink: the dots round it go into it.
            foreach (int cell in dots.Live.Where(c => Vector2.Distance(InkDots.Centre(c), at) < BlightTuning.GatherRadius).ToList()) dots.Remove(cell);
            return;
        }
    }
}
