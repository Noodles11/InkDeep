using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>What each biome changes in how she plays it (BIOMES.md "How each one plays", 0.433.0).</summary>
public static class HabitatTuning
{
    /// <summary>Kelp Forest: dark among the kelp, she is lost to whatever hunts her in KelpLose s, unless it is within KelpNear m;
    /// with her light on, a Murkling lying in the kelp wakes as she comes within KelpAmbush m.</summary>
    public const float KelpLose = 1.5f, KelpNear = 3f, KelpAmbush = 4f;

    /// <summary>Spore Grottos: a spore cap opens after PuffHold s in her beam; its cloud, Cloud m round it, hangs CloudTime s,
    /// and it rests CloudRest s before it can open again. What swims in a cloud keeps CloudPace of its speed.</summary>
    public const float PuffHold = 0.6f, Cloud = 3.2f, CloudTime = 5f, CloudRest = 6f, CloudPace = 0.45f;
    /// <summary>Kelp Forest: at most so many Murklings lie in its groves, so far apart and from her landing (metres).</summary>
    public const int KelpPosts = 8;
    public const float KelpPostsApart = 14f, KelpPostsFromStart = 14f;

    /// <summary>Treasure Shoals: a cache holds ShoalCache × the shells; the Hoards side branches that end farthest from her
    /// landing (HoardFromStart at least) hold a find of HoardLeast–HoardMost shells each, a Murkling lying by it.</summary>
    public const float ShoalCache = 1.5f, HoardFromStart = 16f, HoardClear = 9f;
    public const int Hoards = 4, HoardLeast = 3, HoardMost = 5;

    /// <summary>Abyss: a Murkling out of her light stirs the water she sees, from FarFrom to FarTo m off.</summary>
    public const float FarFrom = 9f, FarTo = 36f;

    /// <summary>How far apart the caps stand, how far from her landing, and how near the rock (metres).</summary>
    public const float PuffsApart = 8f, PuffsFromStart = 10f, PuffsByRock = 3.5f;
}

/// <summary>A cap of the Spore Grottos: held in her beam it opens into a cloud that slows whatever swims in it, her too.</summary>
public sealed class SporePuff
{
    public Vector2 Position;
    /// <summary>How near it is to opening (0..1), and the seconds its cloud still hangs and it still rests.</summary>
    public float Charge, CloudLeft, Rest;
    public bool Open => CloudLeft > 0f;
}

public sealed partial class PlaneWorld
{
    public List<SporePuff> Spores { get; } = new();

    /// <summary>Whether a point lies among the Kelp Forest's groves.</summary>
    public bool InKelp(Vector2 at) => Map.BiomeAt(at) == Biome.KelpForest
        && KelpForest.InGrove(at + Map.SeaOrigin, KelpForest.Groves(Map.ReefSeed), 0.5f);

    /// <summary>She is dark among the kelp: nothing farther than KelpNear finds her.</summary>
    public bool DarkInKelp => !BeamOn && InKelp(Player.Position);

    /// <summary>The level's spore caps, by the rock of its Spore Grottos.</summary>
    void PlaceSpores()
    {
        if (Map.Reef is null) return;
        var spots = ReachableReefSpots(HabitatTuning.PuffsFromStart);
        spots.RemoveAll(at => Map.BiomeAt(at - Map.SeaOrigin) != Biome.AlienWreckage || !ByRock(at) || Map.Reserved(at - Map.SeaOrigin));
        var rng = new Rng(Map.Seed ^ 0x5B0_2E5UL ^ ((ulong)Map.Depth << 32));
        for (int i = spots.Count - 1; i >= 0; i--)
        {
            int k = rng.Int(i + 1);
            var at = spots[k] - Map.SeaOrigin;
            spots[k] = spots[i];
            if (!Spores.Exists(s => Vector2.DistanceSquared(s.Position, at) < HabitatTuning.PuffsApart * HabitatTuning.PuffsApart))
                Spores.Add(new SporePuff { Position = at });
        }

        bool ByRock(Vector2 at)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * MathF.Tau / 8f;
                var p = (at + HabitatTuning.PuffsByRock * new Vector2(MathF.Cos(a), MathF.Sin(a))) / ReefField.Cell;
                if (Map.Reef.Sample((long)MathF.Round(p.X), (long)MathF.Round(p.Y), (long)Map.ReefBand * ReefField.Steps) >= 0f) return true;
            }
            return false;
        }
    }

    /// <summary>What moves in the open dark of the Abyss, out of her light: she sees the water stir there.</summary>
    public IEnumerable<Murkling> FarThreats()
    {
        foreach (var m in Murklings)
            if (m.Present && !m.Illuminated && Vector2.Distance(m.Position, Player.Position) is > HabitatTuning.FarFrom and < HabitatTuning.FarTo
                && Map.BiomeAt(m.Position) == Biome.DrownedTemple && LineOfSight(Player.Position, m.Position)) yield return m;
    }

    /// <summary>The level's own finds and who lies in wait on it: its shoals' side branches, its kelp's groves.</summary>
    void PlacePosts()
    {
        if (Map.Reef is not { } reef) return;
        var rng = new Rng(Map.Seed ^ 0x9057UL ^ ((ulong)Map.Depth << 32));
        foreach (var hoard in reef.Hoards(Map.ReefBand))
        {
            var at = hoard - Map.SeaOrigin;
            for (int i = HabitatTuning.HoardLeast + rng.Int(HabitatTuning.HoardMost - HabitatTuning.HoardLeast + 1); i > 0; i--)
            {
                float a = rng.Range(0f, MathF.Tau);
                // (The window may not reach it yet: it lies in open water by the reef itself.)
                Shells.Add(FoundShell(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(0.3f, 1.1f), ShellWorth.Cache, Vector2.Zero, rng));
            }
            if (DarkMurklings) Posts.Add(new MurkPost { At = at });
        }
        if (!DarkMurklings) return;
        var groves = ReachableReefSpots(HabitatTuning.KelpPostsFromStart);
        groves.RemoveAll(at => !InKelp(at - Map.SeaOrigin) || Map.Reserved(at - Map.SeaOrigin));
        for (int i = groves.Count - 1, left = HabitatTuning.KelpPosts; i >= 0 && left > 0; i--)
        {
            int k = rng.Int(i + 1);
            var at = groves[k] - Map.SeaOrigin;
            groves[k] = groves[i];
            if (Posts.Exists(p => Vector2.Distance(p.At, at) < HabitatTuning.KelpPostsApart)) continue;
            Posts.Add(new MurkPost { At = at });
            left--;
        }
    }

    void StepSpores()
    {
        foreach (var puff in Spores)
        {
            if (puff.Open)
            {
                puff.CloudLeft = MathF.Max(0f, puff.CloudLeft - Dt);
                if (InCloud(puff, Player.Position)) Player.SlowTimer = MathF.Max(Player.SlowTimer, 0.35f);
                if (!puff.Open) puff.Rest = HabitatTuning.CloudRest;
                continue;
            }
            if (puff.Rest > 0f)
            {
                puff.Rest = MathF.Max(0f, puff.Rest - Dt);
                continue;
            }
            bool lit = false;
            if (Vector2.DistanceSquared(puff.Position, Player.Position) < 64f * 64f)
                foreach (var (beam, _) in HerBeams)
                    lit |= beam.Shining && BeamLight(beam, puff.Position, 0f, 0.5f, puff) > 0f;
            puff.Charge = Math.Clamp(puff.Charge + (lit ? Dt : -Dt) / HabitatTuning.PuffHold, 0f, 1f);
            if (puff.Charge < 1f) continue;
            puff.Charge = 0f;
            puff.CloudLeft = HabitatTuning.CloudTime;
            Events.Add(new PlaneEvent(PlaneEventType.SporeBloomReleased, puff.Position, Vector2.Zero, HabitatTuning.Cloud));
        }
    }

    bool InCloud(SporePuff puff, Vector2 at) => puff.Open
        && Vector2.DistanceSquared(puff.Position, at) < HabitatTuning.Cloud * HabitatTuning.Cloud && LineOfSight(puff.Position, at);

    /// <summary>What a cloud of spores leaves of a swimmer's speed.</summary>
    float SporeDrag(Vector2 at)
    {
        foreach (var puff in Spores)
            if (InCloud(puff, at)) return HabitatTuning.CloudPace;
        return 1f;
    }
}
