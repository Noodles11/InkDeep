using System.Collections.Generic;
using OctoShoots.Core.Saves;

namespace OctoShoots.Core.Plane;

/// <summary>
/// Saving a level in play exactly (<see cref="Snapshot"/>): the objects a level regenerated from its seed shares with
/// the one that was saved. The world and the run are restored in place, so whoever holds them still does; the level
/// map with everything in it is restored in place too (the sim changes it: rock breaks, seals open); the item catalog,
/// the options, the tuning and her unlocks are the game's own and are left as they are.
/// </summary>
public sealed partial class PlaneWorld
{
    bool _mobHealthDoubled = true;

    /// <summary>
    /// Right after the world is made, on both sides: the same objects in the same order. <paramref name="kept"/>: the
    /// game's own trackers of the level (its achievements, its profile recorder), saved and restored in place with it;
    /// <paramref name="profile"/> is left as it is (they write into it as they go, and it is saved on its own).
    /// </summary>
    public Snapshot.Anchors SaveAnchors(object? profile = null, params object?[] kept)
    {
        var roots = new List<(object?, bool, bool)> { (this, false, true), (Run, false, true) };
        foreach (var k in kept) roots.Add((k, false, true));
        // The reef is immutable and regenerated from the seed. Keep its reference without walking its lattice.
        roots.Add((Map.Reef, false, false));
        roots.Add((Map, true, true));
        roots.Add((Run.Unlocked, false, false));
        roots.Add((profile, false, false));
        roots.Add((Run.Catalog, true, false));
        roots.Add((Options, true, false));
        roots.Add((Tuning, true, false));
        return Snapshot.Anchor(roots);
    }

    /// <summary>
    /// The same, but her run left as it is (a dive's level kept while she is in a leak cave, docs/DIVE.md §6): what she
    /// gains in the cave stays hers when the level is put back.
    /// </summary>
    public Snapshot.Anchors SaveLevelAnchors(object? profile = null) => Snapshot.Anchor(new List<(object?, bool, bool)>
    {
        (this, false, true), (Run, false, false), (Map.Reef, false, false), (Map, true, true), (Run.Unlocked, false, false), (profile, false, false),
        (Run.Catalog, true, false), (Options, true, false), (Tuning, true, false),
    });

    /// <summary>The level as it stands now.</summary>
    public byte[] SaveState(Snapshot.Anchors anchors) => Snapshot.Take(anchors);

    /// <summary>The level put back as it was saved (into a world just made from the same level and run).</summary>
    public void LoadState(Snapshot.Anchors anchors, byte[] state)
    {
        _mobHealthDoubled = false;
        Snapshot.Restore(anchors, state);
        if (!_mobHealthDoubled) DoubleSavedMobHealth();
        if (Options.BeamOnly && _aura is { } aura)
        {
            // An older save in glow mode resumes with the beam. A newer save may have deliberately switched it off.
            if (aura.Shining && !Defeated) Beam.Active = true;
            PlaceAura();
        }
        Stands.RemoveAll(stand => stand.Kind == StandKind.Shrine);
        foreach (var vault in Vaults) RestoreVault(vault, _shifted);
        foreach (var tile in _seaParked.Values)
            foreach (var feature in tile.Items)
                if (feature is PlaneVault vault) RestoreVault(vault, tile.At);
        foreach (var murk in Murklings)
        {
            if (murk.Sized) murk.Radius = murk.Body = murk.Full;
            if (Options.LumenGrowth && murk.AppliedThreat <= 0f)
            {
                // Old snapshots held the absolute, Menace-adjusted meter. Recover its base while preserving damage.
                float oldSize = murk.Sized ? MurkSizeTuning.MeterScale(murk.Full, LegacyMurkGrowth) : 1f;
                murk.AppliedThreat = System.MathF.Max(0.1f, oldSize) * (1f + BlightTuning.MeterPerMenace * Menace);
            }
        }
        SyncMurklingThreats();
        foreach (var stone in ChargeStones) stone.KeepFull(Lights);
        // What happened in the step before it was saved has been seen already.
        Events.Clear();
    }

    void DoubleSavedMobHealth()
    {
        foreach (var mob in Mobs) mob.Hp *= 2f;
        foreach (var murk in Murklings) DoubleMeter(murk.Corruption);
        foreach (var root in Blightroots) DoubleMeter(root.Corruption);
        foreach (var blotter in Blotters) DoubleMeter(blotter.Corruption);
        foreach (var warden in Inkwardens) DoubleMeter(warden.Corruption);
        foreach (var lashjaw in Lashjaws) DoubleMeter(lashjaw.Corruption);
        foreach (var thump in Thumpsquirts) DoubleMeter(thump.Corruption);
        foreach (var flounder in Flounders) DoubleMeter(flounder.Corruption);
        _mobHealthDoubled = true;

        static void DoubleMeter(CorruptionMeter meter)
        {
            meter.Max *= 2f;
            meter.Value *= 2f;
            meter.LastHit *= 2f;
        }
    }

    void RestoreVault(PlaneVault vault, System.Numerics.Vector2 origin)
    {
        vault.Radius = System.Math.Clamp(vault.Radius, VaultTuning.RadiusMin, VaultTuning.RadiusMax);
        if (!Options.LumenGrowth) return;
        if (vault.SpawnRank == 0f) vault.SpawnRank = VaultRank(vault.Position + origin);
        vault.Suppressed = vault.SpawnRank > VaultTuning.ShareForSize(BodyScale);
    }
}
