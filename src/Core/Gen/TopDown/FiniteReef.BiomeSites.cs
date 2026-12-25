using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

public sealed partial class FiniteReef
{
    readonly IReadOnlyList<Vector2>?[] _hoards = new IReadOnlyList<Vector2>?[Bands + 1];

    /// <summary>The ends of the Treasure Shoals' side branches that hold a find (0.433.0): those farthest from her landing,
    /// clear of the depth's places and shafts (metres).</summary>
    public IReadOnlyList<Vector2> Hoards(int band) => _hoards[band] ??= _topology[band] is not { } reef ? Array.Empty<Vector2>()
        : reef.Rooms.Where(room => room.DeadEnd).Select(room => Meters(room.Centre + new Vector2(MinCellX, MinCellZ)))
            .Where(at => BiomeAt(at, band) == Biome.SunkenRuins && Vector2.Distance(at, Start(band)) > HabitatTuning.HoardFromStart
                && Places(band).All(p => Vector2.Distance(p.At, at) > p.Radius + HabitatTuning.HoardClear * 0.5f)
                && !(Well(band)?.Contains(at) ?? false)
                && DiveSites(band).Concat(band > 1 ? DiveSites(band - 1) : Array.Empty<Vector2>()).All(s => Vector2.Distance(s, at) > HabitatTuning.HoardClear))
            .OrderByDescending(at => Vector2.Distance(at, Start(band))).Take(HabitatTuning.Hoards).ToArray();

    readonly IReadOnlyList<(Vector2 At, float Radius)>?[] _pillars = new IReadOnlyList<(Vector2, float)>?[Bands + 1];

    /// <summary>The Abyss's lone pillars on a depth (0.433.0): each piece of rock that stands clear in its water, its middle
    /// and how far it reaches from it (metres).</summary>
    public IReadOnlyList<(Vector2 At, float Radius)> Pillars(int band) => _pillars[band] ??= ReadPillars(band);

    IReadOnlyList<(Vector2, float)> ReadPillars(int band)
    {
        const int most = 90;
        int offset = Layer(band * Steps);
        var seen = new bool[Plane];
        var pillars = new List<(Vector2, float)>();
        for (int first = 0; first < Plane; first++)
        {
            if (seen[first] || _density[offset + first] < 0f) continue;
            var piece = new List<int> { first };
            seen[first] = true;
            for (int i = 0; i < piece.Count; i++)
                foreach (var (dx, dz) in Cardinal)
                {
                    int x = piece[i] % Width + dx, next = piece[i] + dx + dz * Width;
                    if (x < 0 || x >= Width || next < 0 || next >= Plane || seen[next] || _density[offset + next] < 0f) continue;
                    seen[next] = true;
                    piece.Add(next);
                }
            if (piece.Count > most) continue;
            var middle = piece.Aggregate(Vector2.Zero, (sum, cell) => sum + Point(cell)) / piece.Count;
            if (BiomeAt(Meters(middle), band) == Biome.DrownedTemple)
                pillars.Add((Meters(middle), piece.Max(cell => Vector2.Distance(Point(cell), middle)) * ReefField.Cell + ReefField.Cell / 2f));
        }
        return pillars;
    }

    /// <summary>
    /// (0.433.0) Where a Lost Atlantis court would hold the twin of a chamber cut into its rock on one side only: the shop's
    /// and the spring's, mirrored along and across the court (lattice cells). Its hidden room is looked for there first.
    /// </summary>
    IEnumerable<Vector2> Twins(int band)
    {
        var chambers = _places[band].Where(p => p.Kind == PoiKind.Shop).Select(p => p.At);
        if (_wells[band] is { } well) chambers = chambers.Append(well.At);
        foreach (var at in chambers)
        foreach (var (biome, middle, along) in _features[band] ?? Array.Empty<(string, Vector2, Vector2)>())
        {
            if (biome != "lost-atlantis") continue;
            var across = new Vector2(-along.Y, along.X);
            float u = Vector2.Dot(at - middle, along), v = Vector2.Dot(at - middle, across);
            foreach (var (a, b) in new[] { (-1f, 1f), (1f, -1f), (-1f, -1f) }) yield return Cell(middle + along * (a * u) + across * (b * v));
        }
    }

    /// <summary>How near a hidden room lies to where symmetry puts it (cells).</summary>
    const float TwinReach = 6f;

    /// <summary>Whether a depth's hidden room lies where its Atlantis's symmetry says.</summary>
    public bool SecretIsTwin(int band) => SecretAt(band) is { } room && Twins(band).Any(t => Vector2.Distance(t, Cell(room.Centre)) <= TwinReach);
}
