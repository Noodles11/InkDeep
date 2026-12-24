using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

public readonly record struct BiomeLandmarkSite(Vector2 At, BiomeLandmarkDefinition Definition);

public sealed partial class FiniteReef
{
    readonly IReadOnlyList<BiomeLandmarkSite>?[] _habitatLandmarks = new IReadOnlyList<BiomeLandmarkSite>?[Bands + 1];

    public IReadOnlyList<BiomeLandmarkSite> BiomeLandmarks(int band) =>
        _habitatLandmarks[band] ?? Array.Empty<BiomeLandmarkSite>();

    readonly record struct LandmarkCandidate(Vector2 At, int Band, float Score);

    void PlanBiomeLandmarks(BiomeLayout layout, ulong seed)
    {
        var candidates = new Dictionary<string, List<LandmarkCandidate>>(StringComparer.Ordinal);
        foreach (var biome in layout.Definitions)
            if (biome.Landmarks.Count > 0) candidates.Add(biome.Id, new List<LandmarkCandidate>());
        if (candidates.Count == 0) return;

        for (int band = 1; band < Crossover.ApproachDepth; band++)
        {
            int y = band * Steps;
            for (int z = MinCellZ + 3; z <= MaxCellZ - 3; z += 2)
            for (int x = MinCellX + 3; x <= MaxCellX - 3; x += 2)
            {
                if (!LandmarkRoom(x, z, y)) continue;
                var at = new Vector2(x, z) * ReefField.Cell;
                var blend = layout.At(at, band);
                var biome = blend.Dominant;
                if (!candidates.TryGetValue(biome.Id, out var sites) || !LandmarkApart(at, band)) continue;

                // Favor a sheltered wall in a wide passage and a site well inside its own habitat.
                bool sheltered = Sample(x - 4, z, y) >= 0f || Sample(x + 4, z, y) >= 0f
                    || Sample(x, z - 4, y) >= 0f || Sample(x, z + 4, y) >= 0f;
                float core = MathF.Max(1f - blend.SecondWeight, blend.SecondWeight);
                uint roll = LandmarkRoll(seed, x, z, band);
                float score = 2f * core + (sheltered ? 1f : 0f)
                    - MathF.Abs(band - biome.PreferredDepth) * 0.1f + (roll >> 8) * (1f / (1 << 24));
                sites.Add(new LandmarkCandidate(at, band, score));
            }
        }

        var placed = new List<BiomeLandmarkSite>?[Bands + 1];
        foreach (var biome in layout.Definitions)
        {
            if (!candidates.TryGetValue(biome.Id, out var sites)) continue;
            sites.Sort((a, b) => b.Score.CompareTo(a.Score));
            foreach (var definition in biome.Landmarks)
            {
                foreach (var candidate in sites)
                {
                    if (placed[candidate.Band] is { } existing &&
                        existing.Exists(o => Vector2.Distance(o.At, candidate.At)
                            < (o.Definition.Kind == definition.Kind ? PlaceRules.SameKindApart : 18f))) continue;
                    (placed[candidate.Band] ??= new List<BiomeLandmarkSite>()).Add(new(candidate.At, definition));
                    break;
                }
            }
        }
        for (int band = 1; band < Crossover.ApproachDepth; band++)
            if (placed[band] is { } sites) _habitatLandmarks[band] = sites.AsReadOnly();
    }

    bool LandmarkRoom(int x, int z, int y)
    {
        if (Sample(x, z, y) >= -0.75f) return false;
        // The entire central square gives a swimmer room to approach the fixture and its receivers.
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (Sample(x + dx, z + dz, y) >= 0f) return false;
        return Sample(x - 2, z, y) < 0f && Sample(x + 2, z, y) < 0f
            && Sample(x, z - 2, y) < 0f && Sample(x, z + 2, y) < 0f;
    }

    bool LandmarkApart(Vector2 at, int band)
    {
        if (Vector2.DistanceSquared(at, Start(band)) < 14f * 14f) return false;
        foreach (var shaft in DiveSites(band))
            if (Vector2.DistanceSquared(at, shaft) < 13f * 13f) return false;
        if (band > 1)
            foreach (var shaft in DiveSites(band - 1))
                if (Vector2.DistanceSquared(at, shaft) < 13f * 13f) return false;
        if (Arena(band) is { } arena && Vector2.DistanceSquared(at, arena.At) < (arena.Radius + 8f) * (arena.Radius + 8f)) return false;
        if (Well(band) is { } well && Vector2.DistanceSquared(at, well.At) < (well.Chamber + 5f) * (well.Chamber + 5f)) return false;
        foreach (var poi in Places(band))
        {
            float space = poi.Radius + 5f;
            if (Vector2.DistanceSquared(at, poi.At) < space * space) return false;
        }
        return true;
    }

    static uint LandmarkRoll(ulong seed, int x, int z, int band)
    {
        unchecked
        {
            uint hash = (uint)seed ^ (uint)(seed >> 32) ^ (uint)x * 0x7FEB352Du ^ (uint)z * 0x846CA68Bu ^ (uint)band * 0xAA53DED7u;
            hash = (hash ^ (hash >> 16)) * 0x45D9F3Bu;
            return hash ^ (hash >> 16);
        }
    }
}
