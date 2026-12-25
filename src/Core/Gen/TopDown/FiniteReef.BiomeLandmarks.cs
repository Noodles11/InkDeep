using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>A biome's landmark; Loose as ReefPlace.Loose.</summary>
public readonly record struct BiomeLandmarkSite(Vector2 At, BiomeLandmarkDefinition Definition, int Loose = 0);

public sealed partial class FiniteReef
{
    readonly IReadOnlyList<BiomeLandmarkSite>?[] _habitatLandmarks = new IReadOnlyList<BiomeLandmarkSite>?[Bands + 1];

    public IReadOnlyList<BiomeLandmarkSite> BiomeLandmarks(int band) =>
        _habitatLandmarks[band] ?? Array.Empty<BiomeLandmarkSite>();

    readonly record struct LandmarkCandidate(Vector2 At, int Band, float Score, int Loose);

    /// <summary>A landmark stands this near its biome's own feature (metres): the keel's end, the middle court, the largest grotto
    /// (BiomeStructure). Twice as far by the looser rule.</summary>
    const float ByFeature = 14f;
    /// <summary>How near the depth's other places it may stand where there is no other room (a share of the usual distance).</summary>
    const float Crowded = 0.65f;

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
                if (!candidates.TryGetValue(biome.Id, out var sites) || !LandmarkApart(at, band, Crowded)) continue;
                bool apart = LandmarkApart(at, band);

                // Favor a sheltered wall in a wide passage and a site well inside its own habitat.
                bool sheltered = Sample(x - 4, z, y) >= 0f || Sample(x + 4, z, y) >= 0f
                    || Sample(x, z - 4, y) >= 0f || Sample(x, z + 4, y) >= 0f;
                float core = MathF.Max(1f - blend.SecondWeight, blend.SecondWeight);
                float feature = _features[band].Where(f => f.Biome == biome.Id).Select(f => Vector2.Distance(f.At, at)).DefaultIfEmpty(4f * ByFeature).Min();
                uint roll = LandmarkRoll(seed, x, z, band);
                float score = -MathF.Max(feature, 6f) / 4f + 2f * core + (sheltered ? 1f : 0f)
                    - MathF.Abs(band - biome.PreferredDepth) * 0.1f + (roll >> 8) * (1f / (1 << 24)) - (apart ? 0f : 100f);
                sites.Add(new LandmarkCandidate(at, band, score, !apart ? 2 : feature <= ByFeature ? 0 : feature <= 2f * ByFeature ? 1 : 2));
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
                    (placed[candidate.Band] ??= new List<BiomeLandmarkSite>()).Add(new(candidate.At, definition, candidate.Loose));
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

    bool LandmarkApart(Vector2 at, int band, float share = 1f)
    {
        if (Vector2.Distance(at, Start(band)) < 14f * share) return false;
        foreach (var shaft in DiveSites(band))
            if (Vector2.Distance(at, shaft) < 13f * share + Wider * ReefField.Cell) return false;
        if (band > 1)
            foreach (var shaft in DiveSites(band - 1))
                if (Vector2.Distance(at, shaft) < 13f * share) return false;
        if (Well(band) is { } well && Vector2.Distance(at, well.At) < well.Chamber + 5f * share) return false;
        foreach (var poi in Places(band))
        {
            if (Vector2.Distance(at, poi.At) < poi.Radius + 5f * share) return false;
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
