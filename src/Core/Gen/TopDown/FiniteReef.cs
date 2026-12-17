using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Run;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>One finite, seeded cave volume. Each depth is an exact slice of the same lattice used for visible rock and dives.</summary>
public sealed partial class FiniteReef
{
    public const int MinCellX = -72, MaxCellX = 72, MinCellZ = -56, MaxCellZ = 56;
    public const int MinSampleDepth = ReefField.Steps - 2, MaxSampleDepth = Crossover.FinalDepth * ReefField.Steps + 2;
    const int Width = MaxCellX - MinCellX + 1, Height = MaxCellZ - MinCellZ + 1, Plane = Width * Height;
    const int Steps = ReefField.Steps, Bands = Crossover.FinalDepth, CacheLimit = 4;
    const float Solid = 3f, ShaftRadius = 2.65f;

    static readonly LinkedList<(ReefKey Key, Lazy<FiniteReef> Reef)> Recent = new();
    static readonly (int X, int Z)[] Cardinal = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    static readonly (int X, int Z)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, -1), (-1, 1), (1, 1)];
    readonly float[] _density = new float[(MaxSampleDepth - MinSampleDepth + 1) * Plane];
    readonly bool[] _inside = new bool[(MaxSampleDepth - MinSampleDepth + 1) * Plane];
    readonly bool[] _boundary = new bool[(MaxSampleDepth - MinSampleDepth + 1) * Plane];
    readonly Shape[] _shapes = new Shape[Bands + 1];
    readonly Vector2[] _starts = new Vector2[Bands + 1];
    readonly IReadOnlyList<Vector2>[] _dives = new IReadOnlyList<Vector2>[Bands + 1];
    readonly IReadOnlyList<ReefPlace>[] _places = new IReadOnlyList<ReefPlace>[Bands + 1];
    /// <summary>Each depth's boss arena (cells), Depth 11's the finale's own (Boss).</summary>
    readonly Vector2?[] _arenas = new Vector2?[Bands + 1];
    readonly List<Relief>[] _relief = new List<Relief>[Bands + 1];
    readonly (Biome Kind, Vector3 At)[] _biomes;
    readonly uint _noiseSeed;

    readonly record struct Shape(Vector2 Center, Vector2 Radii);
    readonly record struct Passage(Vector2 Across, Vector2 Center);
    readonly record struct Relief(Vector2 At, Vector2 Radii, float Angle, int Offset);
    readonly record struct ReefKey(ulong Seed, BiomeCatalog? Catalog, string Order, bool CrossoverRock, bool PlannedSky, bool Secrets);

    public static FiniteReef For(ulong seed, BiomeCatalog? catalog = null, IReadOnlyList<string>? orderedIds = null,
        bool? crossoverRock = null, bool skyOpenings = true, bool secretChambers = true)
    {
        if (catalog is null && orderedIds is not null) throw new ArgumentException("A saved habitat order needs its catalog.", nameof(catalog));
        var saved = orderedIds?.ToArray();
        bool crossover = crossoverRock ?? CrossoverRock;
        var key = new ReefKey(seed, catalog, saved is null ? "" : string.Join("\n", saved), crossover, skyOpenings, secretChambers);
        Lazy<FiniteReef> reef;
        lock (Recent)
        {
            var earlier = Recent.First;
            while (earlier is not null && earlier.Value.Key != key) earlier = earlier.Next;
            if (earlier is null)
            {
                reef = new Lazy<FiniteReef>(() => new FiniteReef(seed, catalog, saved, crossover, skyOpenings, secretChambers));
                Recent.AddFirst((key, reef));
                if (Recent.Count > CacheLimit) Recent.RemoveLast();
            }
            else
            {
                reef = earlier.Value.Reef;
                Recent.Remove(earlier);
                Recent.AddFirst(earlier);
            }
        }
        return reef.Value;
    }

    FiniteReef(ulong seed, BiomeCatalog? catalog, string[]? orderedIds, bool crossoverRock, bool skyOpenings, bool secretChambers)
    {
        var rng = new Rng(seed);
        _noiseSeed = (uint)rng.Stream("cave density").NextU64();
        _biomes = MakeBiomes(rng.Stream("biomes"));
        MakeFootprint(rng.Stream("footprint"));
        if (crossoverRock) MakeCrossoverRock();
        PlanDives(rng);
        Boss = Meters(Snap(_shapes[Bands].Center));
        for (int band = 1; band <= Bands; band++)
            BuildPlane(band, rng.Stream($"chambers {band}"), rng.Stream($"places {band}"), rng.Stream($"arena {band}"));
        BlendPlanes();
        HasPlannedSky = skyOpenings;
        if (skyOpenings) CarveSkyOpenings();
        ReadSky();
        if (catalog is not null)
        {
            Catalog = catalog;
            Layout = BiomeLayout.Plan(this, seed, catalog, orderedIds);
            PlanBiomeLandmarks(Layout, seed);
        }
        HasSecretChambers = secretChambers;
        if (secretChambers) CarveSecretChambers(rng.Stream("secret chambers"));
    }

    public Vector2 Boss { get; }
    public BiomeCatalog? Catalog { get; }
    public BiomeLayout? Layout { get; }
    public Vector2 Start(int band) => _starts[band];
    public IReadOnlyList<Vector2> DiveSites(int band) => _dives[band];
    public IReadOnlyList<ReefPlace> Places(int band) => _places[band];
    /// <summary>A boss arena's radius on Depths 1-10 (metres, a template boss arena's).</summary>
    public const float ArenaRadius = CaveLayout.ArenaRadius;
    const float ArenaCells = ArenaRadius / ReefField.Cell;
    /// <summary>
    /// Depth <paramref name="band"/>'s boss arena (0.288.0): a round clearing on Depths 1-10, joined to the reef's passages
    /// and never sealed (she and a chasing boss may leave it); null on Depth 11 (the finale's, Boss) or where none fits.
    /// </summary>
    public ReefArena? Arena(int band) => band < Bands && _arenas[band] is { } at
        ? new ReefArena(Meters(at), ArenaRadius, Vector2.UnitX, Meters(at)) : null;
    public bool Contains(long x, long z, long y) => InLattice(x, z, y) && _inside[Index((int)x, (int)z, (int)y)];
    public bool IsBoundary(long x, long z, long y) => InLattice(x, z, y) && _boundary[Index((int)x, (int)z, (int)y)];
    public float Sample(long x, long z, long y)
    {
        if (InLattice(x, z, y)) return _density[Index((int)x, (int)z, (int)y)];
        if (HasPlannedSky && y < MinSampleDepth && InLattice(x, z, MinSampleDepth))
            return _density[Index((int)x, (int)z, MinSampleDepth)] < 0f ? -1.15f : Solid;
        return Solid;
    }

    public BiomeBlend? BiomeBlendAt(Vector2 at, float band) => Layout?.At(at, band);

    /// <summary>Compatibility profile for existing light, life and decoration rules.</summary>
    public Biome BiomeAt(Vector2 at, int band)
    {
        if (Layout is { } layout) return layout.DominantAt(at, band).LegacyProfile;
        if (band >= Bands) return Biome.Atlantis;
        var p = new Vector3(at.X / ReefField.Cell, band * 8f, at.Y / ReefField.Cell);
        p.X += SdfMath.Noise(p / 36f, _noiseSeed ^ 0x7ab5) * 11f;
        p.Z += SdfMath.Noise(p / 34f, _noiseSeed ^ 0x6bb2) * 10f;
        float distance = float.PositiveInfinity;
        Biome best = Biome.SunlitReef;
        foreach (var (kind, anchor) in _biomes)
        {
            float candidate = Vector3.DistanceSquared(p, anchor);
            if (candidate >= distance) continue;
            distance = candidate;
            best = kind;
        }
        return best;
    }

    static (Biome, Vector3)[] MakeBiomes(Rng rng)
    {
        (Biome, Vector3)[] anchors =
        [
            (Biome.SunlitReef, new(-29f, 9f, 9f)),
            (Biome.KelpForest, new(-18f, 26f, -23f)),
            (Biome.Shipwreck, new(29f, 28f, 10f)),
            (Biome.SunkenRuins, new(2f, 49f, 13f)),
            (Biome.AlienWreckage, new(19f, 65f, -16f)),
            (Biome.DrownedTemple, new(-23f, 66f, 14f)),
            (Biome.Atlantis, new(0f, 85f, 0f)),
        ];
        for (int i = 0; i < anchors.Length; i++)
            anchors[i].Item2 += new Vector3(rng.Range(-6f, 6f), rng.Range(-3f, 3f), rng.Range(-6f, 6f));
        return anchors;
    }

    static bool InLattice(long x, long z, long y) => x >= MinCellX && x <= MaxCellX && z >= MinCellZ && z <= MaxCellZ &&
        y >= MinSampleDepth && y <= MaxSampleDepth;
    static int Index(int x, int z, int y) => (y - MinSampleDepth) * Plane + (z - MinCellZ) * Width + x - MinCellX;
    static Vector2 Point(int index) => new(index % Width + MinCellX, index % Plane / Width + MinCellZ);
    static Vector2 Snap(Vector2 point) => new(MathF.Round(point.X), MathF.Round(point.Y));
    static Vector2 Meters(Vector2 point) => point * ReefField.Cell;
    static Vector2 Cell(Vector2 at) => at / ReefField.Cell;
    static int At(Vector2 point, int y) => Index((int)point.X, (int)point.Y, y);

    void MakeFootprint(Rng rng)
    {
        Vector2 center = Vector2.Zero;
        for (int band = 1; band <= Bands; band++)
        {
            center += new Vector2(rng.Range(-1.5f, 1.5f), rng.Range(-1.5f, 1.5f));
            float taper = (band - 1f) / (Bands - 1f);
            _shapes[band] = new Shape(center, Vector2.Lerp(new Vector2(68f, 51f), new Vector2(28f, 22f), taper));
        }

        Array.Fill(_density, Solid);
        for (int y = MinSampleDepth; y <= MaxSampleDepth; y++)
        {
            float level = Math.Clamp((float)y / Steps, 1f, Bands);
            int low = (int)level, high = Math.Min(Bands, low + 1);
            var shape = new Shape(Vector2.Lerp(_shapes[low].Center, _shapes[high].Center, level - low),
                Vector2.Lerp(_shapes[low].Radii, _shapes[high].Radii, level - low));
            for (int z = MinCellZ + 1; z < MaxCellZ; z++)
            for (int x = MinCellX + 1; x < MaxCellX; x++)
            {
                var p = (new Vector2(x, z) - shape.Center) / shape.Radii;
                float bend = 0.13f * p.X * p.Y * (p.X + p.Y) + 0.08f * (p.X * p.X - p.Y * p.Y) * p.Y;
                float rough = SdfMath.Noise(new Vector3(x / 16f, y / 16f, z / 16f), _noiseSeed) * 0.14f;
                _inside[Index(x, z, y)] = p.LengthSquared() + bend + rough <= 1f;
            }
        }

        // Erode in X, Z, then depth to reserve two horizontal rock cells across both neighboring slices.
        // Every slice's outermost row and column are outside, so an erosion neighborhood cannot wrap around them.
        var across = new bool[_inside.Length];
        var inset = new bool[_inside.Length];
        for (int i = 2; i < across.Length - 2; i++)
            across[i] = _inside[i - 2] && _inside[i - 1] && _inside[i] && _inside[i + 1] && _inside[i + 2];
        for (int i = 2 * Width; i < inset.Length - 2 * Width; i++)
            inset[i] = across[i - 2 * Width] && across[i - Width] && across[i] && across[i + Width] && across[i + 2 * Width];
        for (int i = 0; i < _boundary.Length; i++)
            _boundary[i] = _inside[i] && (!inset[i] || i >= Plane && !inset[i - Plane] || i < inset.Length - Plane && !inset[i + Plane]);
    }

    static Vector2 Spot(Shape shape, float scale, Rng rng)
    {
        float angle = rng.Range(0f, MathF.Tau);
        var unit = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        return Snap(shape.Center + unit * shape.Radii * (MathF.Sqrt(rng.NextFloat()) * scale));
    }

    void PlanDives(Rng rng)
    {
        _starts[1] = Meters(Snap(_shapes[1].Center + _shapes[1].Radii * new Vector2(-0.56f, 0.28f)));
        for (int band = 1; band < Bands; band++)
        {
            var random = rng.Stream($"shafts {band}");
            var next = _shapes[band + 1];
            var picked = new List<Vector2>();
            var entries = band == 1 ? new[] { _starts[1] } : _dives[band - 1];
            int want = band <= 4 ? 3 : 2;
            float spacing = MathF.Min(24f, next.Radii.Y * 0.76f);
            const float betweenShafts = PlaceRules.SameKindApart / ReefField.Cell;
            bool Apart(Vector2 candidate) => picked.All(p => Vector2.DistanceSquared(Cell(p), candidate) >= betweenShafts * betweenShafts);
            for (int slot = 0; slot < want; slot++)
            {
                Vector2 best = next.Center;
                float bestDistance = -1f;
                for (int attempt = 0; attempt < 160; attempt++)
                {
                    Vector2 candidate = Spot(next, 0.66f, random);
                    if (!Apart(candidate) || !ShaftFits(candidate, band)) continue;
                    float nearest = float.PositiveInfinity;
                    foreach (var entry in entries) nearest = MathF.Min(nearest, Vector2.Distance(Cell(entry), candidate));
                    foreach (var other in picked) nearest = MathF.Min(nearest, Vector2.Distance(Cell(other), candidate));
                    if (nearest <= bestDistance) continue;
                    best = candidate;
                    bestDistance = nearest;
                    if (nearest >= spacing) break;
                }
                // This covers the full central footprint if bounded dart throws fail to find a viable site.
                if (bestDistance <= 0f)
                {
                    for (int z = MinCellZ + 5; z <= MaxCellZ - 5; z++)
                    for (int x = MinCellX + 5; x <= MaxCellX - 5; x++)
                    {
                        var candidate = new Vector2(x, z);
                        if (((candidate - next.Center) / next.Radii).LengthSquared() > 0.50f || !Apart(candidate) || !ShaftFits(candidate, band)) continue;
                        float nearest = entries.Concat(picked).Min(p => Vector2.DistanceSquared(Cell(p), candidate));
                        if (nearest <= bestDistance) continue;
                        best = candidate;
                        bestDistance = nearest;
                    }
                }
                if (bestDistance <= 0f) throw new InvalidOperationException("The reef has no clear shaft site.");
                picked.Add(Meters(best));
            }
            _dives[band] = picked.AsReadOnly();
            _starts[band + 1] = picked[0];
        }
        _dives[Bands] = Array.Empty<Vector2>();
    }

    bool ShaftFits(Vector2 at, int band)
    {
        for (int y = band * Steps; y <= (band + 1) * Steps; y++)
        {
            int center = At(at, y);
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
            {
                int i = center + z * Width + x;
                if (!_inside[i] || _boundary[i]) return false;
            }
        }
        return true;
    }

    void BuildPlane(int band, Rng terrain, Rng places, Rng arenas)
    {
        int y = band * Steps, offset = Index(MinCellX, MinCellZ, y);
        var shape = _shapes[band];
        var erosion = new float[Plane];
        for (int i = 0; i < Plane; i++)
        {
            if (!_inside[offset + i]) continue;
            Vector2 point = Point(i);
            var p = new Vector3(point.X, y, point.Y);
            float coarse = SdfMath.Noise(p / 14f, _noiseSeed ^ 0x5ca7);
            float fine = SdfMath.Noise(p / 4.5f, _noiseSeed ^ 0xe820);
            erosion[i] = coarse * 0.92f + fine * 0.67f;
            // (The prototype's rock, but for the boss's depth: its arena is carved alone, as planned.)
            _density[offset + i] = band < Bands && _crossover is { } rock ? rock[offset + i] : 3.4f + coarse * 1.1f + fine * 0.55f;
        }

        var required = new List<Vector2>();
        if (band == 1) required.Add(Cell(_starts[1]));
        else required.AddRange(_dives[band - 1].Select(Cell));
        required.AddRange(_dives[band].Select(Cell));
        _relief[band] = new List<Relief>();
        if (band == Bands)
        {
            Vector2 boss = Cell(Boss);
            StampEllipse(y, boss, shape.Radii * new Vector2(0.82f, 0.78f), 0.15f, erosion, 1.5f);
            foreach (var entry in required) StampPassage(y, entry, boss, 3.4f, 4f, erosion);
            // Eroded floor formations frame the boss's clearing beneath the swim plane.
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + terrain.Range(-0.2f, 0.2f)) * MathF.Tau / 6f;
                var radial = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                var rock = boss + radial * terrain.Range(5f, 13f);
                _relief[band].Add(new Relief(rock, new Vector2(terrain.Range(2.4f, 5f), terrain.Range(1.7f, 3.6f)), angle, 1));
            }
            _places[band] = Array.Empty<ReefPlace>();
        }
        else
        {
            // Its boss arena, a node of the passages, carved round after them.
            var arena = _arenas[band] = PlaceArena(y, shape, required, arenas);
            if (arena is { } a) required.Add(a);
            var passages = CarveGraph(y, shape, required, erosion, terrain);
            if (arena is { } round) StampEllipse(y, round, new Vector2(ArenaCells + 0.3f, ArenaCells), arenas.Range(0f, MathF.Tau), erosion, 0.3f);
            foreach (var site in required) StampEllipse(y, site, new Vector2(3.55f), 0f, erosion, 0.25f);
            ClosePockets(y, Cell(_starts[band]));
            _places[band] = SetPlaces(y, required, erosion, places, _relief[band]);
            AddArches(y, passages, required, _relief[band]);
            var protectedSites = required.Concat(_places[band].Select(p => Cell(p.At))).ToArray();
            KeepRockInView(y, protectedSites);
        }
        ClosePockets(y, Cell(_starts[band]));
    }

    /// <summary>
    /// Where a depth's arena lies (cells): its clearing and a margin carvable rock, well away from her landings and the
    /// shafts; of the tries, the one farthest from them. Null if none fits.
    /// </summary>
    Vector2? PlaceArena(int y, Shape shape, List<Vector2> required, Rng rng)
    {
        Vector2? best = null;
        // (At least 9 m of rock and water between its rim and a landing or shaft, failing that 8 m, then 6 m, farther out:
        // the deep, narrow depths need it that near.)
        float bestGap = ArenaCells + 4.5f;
        for (int attempt = 0; attempt < 720; attempt++)
        {
            if (attempt % 240 == 0 && attempt > 0 && best is null) bestGap = ArenaCells + (attempt == 240 ? 4f : 3f);
            var at = Spot(shape, attempt < 240 ? 0.72f : 0.88f, rng);
            float gap = required.Count == 0 ? float.PositiveInfinity : required.Min(r => Vector2.Distance(r, at));
            if (gap <= bestGap || !ArenaFits(at, y)) continue;
            best = at;
            bestGap = gap;
            if (gap >= ArenaCells + 16f) break;
        }
        return best;
    }

    bool ArenaFits(Vector2 at, int y)
    {
        if (!InLattice((long)at.X, (long)at.Y, y) || !CanCarve(At(at, y))) return false;
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathF.Tau / 24f;
            var rim = Snap(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (ArenaCells + 0.5f));
            if (!InLattice((long)rim.X, (long)rim.Y, y) || !CanCarve(At(rim, y))) return false;
        }
        return true;
    }

    List<Passage> CarveGraph(int y, Shape shape, List<Vector2> required, float[] erosion, Rng rng)
    {
        var nodes = required.ToList();
        int target = 6 + (int)(shape.Radii.X * shape.Radii.Y / 143f);
        for (int attempt = 0; attempt < 450 && nodes.Count < target; attempt++)
        {
            Vector2 next = Spot(shape, 0.84f, rng);
            if (CanCarve(At(next, y)) && nodes.All(p => Vector2.DistanceSquared(p, next) >= 81f))
                nodes.Add(next);
        }

        var attached = new bool[nodes.Count];
        var parent = Enumerable.Repeat(-1, nodes.Count).ToArray();
        var distance = Enumerable.Repeat(float.PositiveInfinity, nodes.Count).ToArray();
        var edges = new List<(int A, int B)>();
        distance[0] = 0f;
        for (int step = 0; step < nodes.Count; step++)
        {
            int next = -1;
            for (int i = 0; i < nodes.Count; i++)
                if (!attached[i] && (next < 0 || distance[i] < distance[next])) next = i;
            attached[next] = true;
            if (parent[next] >= 0) edges.Add((parent[next], next));
            for (int i = 0; i < nodes.Count; i++)
            {
                if (attached[i]) continue;
                float cost = Vector2.DistanceSquared(nodes[next], nodes[i]);
                if (cost >= distance[i]) continue;
                distance[i] = cost;
                parent[i] = next;
            }
        }

        var shortcuts = new List<(int A, int B, float Score)>();
        for (int a = 0; a < nodes.Count; a++)
        for (int b = a + 1; b < nodes.Count; b++)
        {
            if (a == parent[b] || b == parent[a]) continue;
            float length = Vector2.Distance(nodes[a], nodes[b]);
            if (length >= 11f && length <= 31f) shortcuts.Add((a, b, length + rng.Range(0f, 17f)));
        }
        edges.AddRange(shortcuts.OrderBy(e => e.Score).Take(nodes.Count / 3).Select(e => (e.A, e.B)));

        var passages = new List<Passage>();
        foreach (var (a, b) in edges)
        {
            Vector2 from = nodes[a], to = nodes[b];
            Vector2 delta = to - from;
            float length = delta.Length();
            var side = new Vector2(-delta.Y, delta.X) / length;
            float bend = rng.Range(-0.20f, 0.20f) * MathF.Min(length, 28f);
            Vector2 turn = Vector2.Lerp(from, to, 0.45f) + bend * side;
            // Pull bends inside the protected rim without changing their connected endpoints.
            if (!CanCarve(At(Snap(turn), y))) turn = Vector2.Lerp(from, to, 0.45f);
            float width = rng.Range(2.45f, 3.55f);
            StampPassage(y, from, turn, width + 0.4f, width, erosion);
            StampPassage(y, turn, to, width, width + 0.4f, erosion);
            passages.Add(new Passage(side, Snap(turn)));
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            float radius = i < required.Count || rng.NextFloat() > 0.58f ? rng.Range(4.6f, 8.6f) : rng.Range(3f, 4.7f);
            StampEllipse(y, nodes[i], new Vector2(radius, radius * rng.Range(0.74f, 1.08f)), rng.Range(0f, MathF.Tau), erosion);
        }
        return passages;
    }

    bool CanCarve(int i) => _inside[i] && !_boundary[i];

    bool Water(Vector2 point, int y) => InLattice((long)point.X, (long)point.Y, y) && _density[At(point, y)] < 0f;

    void StampEllipse(int y, Vector2 center, Vector2 radii, float angle, float[] erosion, float rough = 1f)
    {
        float cr = MathF.Cos(angle), sr = MathF.Sin(angle);
        float reach = MathF.Max(radii.X, radii.Y) + 2f;
        (int left, int right, int top, int bottom) = TileBounds(center - new Vector2(reach), center + new Vector2(reach));
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            int i = Index(x, z, y);
            if (!CanCarve(i)) continue;
            Vector2 d = new Vector2(x, z) - center;
            var local = new Vector2(d.X * cr + d.Y * sr, d.Y * cr - d.X * sr) / radii;
            float distance = (local.Length() - 1f) * MathF.Min(radii.X, radii.Y);
            _density[i] = SdfMath.SMin(_density[i], distance + erosion[i % Plane] * rough, 0.85f);
        }
    }

    static (int Left, int Right, int Top, int Bottom) TileBounds(Vector2 min, Vector2 max) =>
        (Math.Max(MinCellX, (int)MathF.Floor(min.X)), Math.Min(MaxCellX, (int)MathF.Ceiling(max.X)),
         Math.Max(MinCellZ, (int)MathF.Floor(min.Y)), Math.Min(MaxCellZ, (int)MathF.Ceiling(max.Y)));

    void StampPassage(int y, Vector2 a, Vector2 b, float radiusA, float radiusB, float[] erosion, float rough = 0.65f)
    {
        Vector2 reach = new(MathF.Max(radiusA, radiusB) + 2f);
        (int left, int right, int top, int bottom) = TileBounds(Vector2.Min(a, b) - reach, Vector2.Max(a, b) + reach);
        Vector2 axis = b - a;
        float length = MathF.Max(axis.LengthSquared(), 0.01f);
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            int i = Index(x, z, y);
            if (!CanCarve(i)) continue;
            var delta = new Vector2(x, z) - a;
            float t = Math.Clamp(Vector2.Dot(delta, axis) / length, 0f, 1f);
            float cut = (delta - axis * t).Length() - MathUtil.Lerp(radiusA, radiusB, t);
            _density[i] = SdfMath.SMin(_density[i], cut + erosion[i % Plane] * rough, 0.85f);
        }
    }

    void ClosePockets(int y, Vector2 start)
    {
        int offset = Index(MinCellX, MinCellZ, y);
        var seen = new bool[Plane];
        var queue = new int[Plane];
        int first = At(start, y) - offset, tail = 0;
        if (_density[offset + first] < 0f)
        {
            seen[first] = true;
            queue[tail++] = first;
        }
        for (int head = 0; head < tail; head++)
        {
            int cell = queue[head];
            foreach (var (dx, dz) in Cardinal)
            {
                int next = cell + dx + dz * Width;
                // Exterior cells form an unbroken frame, so the queue never finds a grid edge.
                if (seen[next] || _density[offset + next] >= 0f) continue;
                seen[next] = true;
                queue[tail++] = next;
            }
        }
        for (int cell = 0; cell < Plane; cell++)
            if (!seen[cell] && _density[offset + cell] < 0f) _density[offset + cell] = 1f;
    }

    IReadOnlyList<ReefPlace> SetPlaces(int y, List<Vector2> entries, float[] erosion, Rng rng, List<Relief> relief)
    {
        int offset = Index(MinCellX, MinCellZ, y);
        var water = new List<(Vector2 At, uint Key)>();
        var arena = _arenas[y / Steps];
        for (int cell = 0; cell < Plane; cell++)
            if (_density[offset + cell] < 0f && (arena is not { } a || Vector2.DistanceSquared(Point(cell), a) >= (ArenaCells + 6f) * (ArenaCells + 6f)))
                water.Add((Point(cell), (uint)rng.NextU64()));
        water.Sort(static (a, b) => a.Key.CompareTo(b.Key));
        var reserved = entries.ToList();
        var places = new List<ReefPlace>();

        bool AddAlcove(PoiKind kind, float depth, float radius, float spacing, bool compact = false)
        {
            bool shop = kind == PoiKind.Shop;
            foreach (var (mouth, _) in water)
            {
                if (reserved.Any(other => Vector2.DistanceSquared(mouth, other) < spacing * spacing)) continue;
                var placement = FindAlcove(y, mouth, depth, radius, compact);
                if (placement is not { } site) continue;
                Vector2 turn = Vector2.Lerp(mouth, site.At, 0.52f) + new Vector2(-site.Inward.Y, site.Inward.X) * rng.Range(-0.65f, 0.65f);
                StampPassage(y, mouth, turn, shop ? 1.85f : 1.4f, 1.55f, erosion, 0.28f);
                StampPassage(y, turn, site.At, 1.55f, radius * 0.76f, erosion, 0.28f);
                float angle = MathF.Atan2(site.Inward.Y, site.Inward.X);
                StampEllipse(y, site.At, new Vector2(radius + 0.25f, radius), angle, erosion, 0.55f);
                relief.Add(new Relief(site.At, new Vector2(radius + 0.35f, radius * 0.84f), angle, shop ? -1 : 1));
                places.Add(new ReefPlace(kind, Meters(site.At), radius * ReefField.Cell) { Facing = -site.Inward });
                reserved.Add(site.At);
                return true;
            }
            return false;
        }

        // A tunnel along a lattice line from a water cell at the rock's edge (inward rock), `length` cells of it, then the
        // chamber; all of it inside rock, with a full cell of rock round the tunnel and ShopWall round the chamber.
        bool AddShopChamber(float radius, int shortest, int longest)
        {
            foreach (var (mouth, _) in water)
            {
                if (reserved.Any(other => Vector2.DistanceSquared(mouth, other) < 8.4f * 8.4f)) continue;
                foreach (var (dx, dz) in Cardinal)
                {
                    var inward = new Vector2(dx, dz);
                    if (!Water(mouth - inward, y) || !ShopRock(mouth + inward, 0.2f)) continue;
                    for (int length = shortest; length <= longest; length++)
                    {
                        // (On the lattice: a half-cell radius leaves its rim half a cell past the tunnel, which is carved a cell on.)
                        var centre = mouth + inward * (length + MathF.Ceiling(radius));
                        if (!ShopFits(mouth, inward, length, centre, radius)) continue;
                        CarveShop(mouth, inward, length, centre, radius);
                        relief.Add(new Relief(centre, new Vector2(radius * 0.85f), 0f, -1));
                        places.Add(new ReefPlace(PoiKind.Shop, Meters(centre), radius * ReefField.Cell) { Facing = -inward });
                        reserved.Add(centre);
                        return true;
                    }
                }
            }
            return false;
        }

        bool ShopRock(Vector2 p, float least) => InLattice((long)p.X, (long)p.Y, y) && CanCarve(At(p, y)) && _density[At(p, y)] > least;

        bool ShopFits(Vector2 mouth, Vector2 inward, int length, Vector2 centre, float radius)
        {
            var side = new Vector2(-inward.Y, inward.X);
            for (int k = 1; k <= length; k++)
            {
                var at = mouth + inward * k;
                if (!ShopRock(at, 0.2f)) return false;
                // (Its first cell may sit in a ragged edge; past it the tunnel is walled a cell and more each side.)
                if (k > 1 && (!ShopRock(at + side, 0.2f) || !ShopRock(at - side, 0.2f) || !ShopRock(at + side * 2f, 0f) || !ShopRock(at - side * 2f, 0f)))
                    return false;
            }
            float reach = radius + ShopWall;
            int r = (int)MathF.Ceiling(reach);
            for (int z = -r; z <= r; z++)
            for (int x = -r; x <= r; x++)
            {
                var at = centre + new Vector2(x, z);
                if (x * x + z * z <= reach * reach && !ShopRock(at, 0.2f)) return false;
            }
            return true;
        }

        void CarveShop(Vector2 mouth, Vector2 inward, int length, Vector2 centre, float radius)
        {
            var side = new Vector2(-inward.Y, inward.X);
            // Round, and smooth: little of the erosion that roughs the passages.
            StampEllipse(y, centre, new Vector2(radius), 0f, erosion, 0.12f);
            // The tunnel a cell wide: water on its line, its sides held to thin rock, so its walls stand about a metre
            // either side of its middle (the sea's own rock round it would close it to a slit).
            for (int k = 0; k <= length + 1; k++)
            {
                var at = mouth + inward * k;
                int i = At(at, y);
                _density[i] = MathF.Min(_density[i], -ShopTunnel);
                if (k == 0) continue;
                foreach (var s in new[] { side, -side })
                {
                    int j = At(at + s, y);
                    if (_density[j] > 0f) _density[j] = MathF.Min(_density[j], 1f - ShopTunnel);
                }
            }
            // Roofed and walled: the sky cuts no column through it, nor carves through its walls (FiniteReef.Sky.cs).
            float reach = radius + ShopWall;
            int rr = (int)MathF.Ceiling(reach);
            for (int z = -rr; z <= rr; z++)
            for (int x = -rr; x <= rr; x++)
                if (x * x + z * z <= reach * reach) _shopKeep.Add(At(centre + new Vector2(x, z), y));
            for (int k = 1; k <= length; k++)
                for (int s = -2; s <= 2; s++) _shopKeep.Add(At(mouth + inward * k + side * s, y));
        }

        // (0.267.0) The clam stands in her water against the rock, on a shelf of it: carved into a pocket it lay under the
        // pocket's roof and her plane's rock cap, out of sight. A pocket only where no wall fits.
        bool AddShelf()
        {
            foreach (var (at, _) in water)
            {
                if (reserved.Any(other => Vector2.DistanceSquared(at, other) < 8.4f * 8.4f)) continue;
                foreach (var (x, z) in Directions)
                {
                    // Toward the wall: water a cell in, rock two cells in (the clam's 2.5 m half nearly touches it); open
                    // before it, and along the wall to one side (not a pocket).
                    var wall = Vector2.Normalize(new Vector2(x, z));
                    var side = new Vector2(-wall.Y, wall.X);
                    bool Open(Vector2 p) => Water(Snap(p), y);
                    if (!Open(at + wall) || Open(at + wall * 2f) || !Open(at - wall * 2f) || !Open(at - wall * 3f)
                        || !Open(at + side) || !Open(at - side) || !Open(at + side * 2f) && !Open(at - side * 2f)) continue;
                    // Its shelf and the wall it stands against stay rock (the sky, cut later through every shallower depth, keeps
                    // off them).
                    for (int k = -1; k <= 3; k++)
                    for (int s = -1; s <= 1; s++)
                        if (InLattice((long)MathF.Round(at.X + wall.X * k + side.X * s), (long)MathF.Round(at.Y + wall.Y * k + side.Y * s), y))
                            _skyKeep[At(Snap(at + wall * k + side * s), y) - offset] = true;
                    // Its shelf: the rock at the step under her plane, under the clam and into the wall it stands against.
                    relief.Add(new Relief(at + wall * 0.6f, new Vector2(2.4f, 2f), MathF.Atan2(wall.Y, wall.X), 1));
                    places.Add(new ReefPlace(PoiKind.TreasureCave, Meters(at), 1.6f * ReefField.Cell) { Facing = -wall });
                    reserved.Add(at);
                    return true;
                }
            }
            return false;
        }

        // (0.292.0) The shop: a round chamber deep in the rock at the dead end of a very narrow tunnel carved to it from the
        // sea; smaller and nearer where the rock is thin, an alcove only where no tunnel fits at all.
        if (!AddShopChamber(3f, 3, 7) && !AddShopChamber(2.5f, 2, 7) && !AddAlcove(PoiKind.Shop, 5.2f, 3.6f, 8.4f))
            AddAlcove(PoiKind.Shop, 3.8f, 2.85f, 6f, compact: true);
        if (!AddShelf() && !AddAlcove(PoiKind.TreasureCave, 2.8f, 2.2f, 8.4f))
            AddAlcove(PoiKind.TreasureCave, 2.4f, 2f, 6f, compact: true);

        foreach (var kind in new[] { PoiKind.ShellCache, PoiKind.Relic })
        {
            foreach (var (at, _) in water)
            {
                if (reserved.Any(p => Vector2.DistanceSquared(p, at) < 100f) ||
                    !Cardinal.All(d => Water(at + new Vector2(d.X, d.Z), y))) continue;
                places.Add(new ReefPlace(kind, Meters(at), 4f));
                reserved.Add(at);
                break;
            }
        }
        return places.AsReadOnly();
    }

    /// <summary>The shop's walls (cells of rock round its chamber), and its tunnel's water on its line (its walls a
    /// cell off at 1 − this: about a metre from its middle).</summary>
    const float ShopWall = 1.5f, ShopTunnel = 0.55f;
    /// <summary>The shops' chambers, tunnels and their walls, on their own planes (absolute indices): kept from the sky.</summary>
    readonly HashSet<int> _shopKeep = new();

    (Vector2 At, Vector2 Inward)? FindAlcove(int y, Vector2 mouth, float depth, float radius, bool compact)
    {
        foreach (var (x, z) in Directions)
        {
            var direction = Vector2.Normalize(new Vector2(x, z));
            var side = new Vector2(-direction.Y, direction.X);
            var at = Snap(mouth + direction * depth);
            var back = Snap(at + direction * (radius + 1.2f));
            var left = Snap(at - side * (radius + 1f));
            var right = Snap(at + side * (radius + 1f));
            if (!Water(Snap(mouth - direction * 1.6f), y) || !compact && Water(Snap(mouth + direction * 1.45f), y)) continue;
            bool leftRock = Rock(left), rightRock = Rock(right);
            if (!Rock(at) || !Rock(back) || !(compact ? leftRock || rightRock : leftRock && rightRock)) continue;
            if (!CanCarve(At(at, y)) || !CanCarve(At(Snap(at + direction * radius * 0.8f), y)) ||
                !CanCarve(At(Snap(at - side * radius * 0.8f), y)) || !CanCarve(At(Snap(at + side * radius * 0.8f), y))) continue;
            return (at, direction);
        }
        return null;

        bool Rock(Vector2 p) => InLattice((long)p.X, (long)p.Y, y) && _inside[At(p, y)] && !Water(p, y);
    }

    void AddArches(int y, List<Passage> passages, List<Vector2> required, List<Relief> relief)
    {
        int arches = 0;
        foreach (var passage in passages)
        {
            if (!Water(passage.Center, y) || required.Any(at => Vector2.DistanceSquared(at, passage.Center) < 28f) ||
                relief.Any(r => Vector2.DistanceSquared(r.At, passage.Center) < 45f)) continue;
            var side = passage.Across;
            var left = Snap(passage.Center - side * 4.2f);
            var right = Snap(passage.Center + side * 4.2f);
            if (Water(left, y) || Water(right, y) || !Contains((int)left.X, (int)left.Y, y) || !Contains((int)right.X, (int)right.Y, y))
                continue;
            relief.Add(new Relief(passage.Center, new Vector2(5.3f, 1.85f), MathF.Atan2(side.Y, side.X), -1));
            if (++arches == 4) break;
        }
    }

    void KeepRockInView(int y, Vector2[] reserved)
    {
        const int DistanceLimit = 8;
        int offset = Index(MinCellX, MinCellZ, y);
        var distances = new int[Plane];
        for (int pass = 0; pass < 24; pass++)
        {
            for (int i = 0; i < Plane; i++) distances[i] = _density[offset + i] >= 0f ? 0 : Width + Height;
            for (int i = Width + 1; i < Plane; i++)
                distances[i] = Math.Min(distances[i], 1 + Math.Min(distances[i - 1], distances[i - Width]));
            for (int i = Plane - Width - 2; i >= 0; i--)
                distances[i] = Math.Min(distances[i], 1 + Math.Min(distances[i + 1], distances[i + Width]));

            int at = -1, widest = DistanceLimit;
            for (int i = 0; i < Plane; i++)
            {
                if (distances[i] <= widest || reserved.Any(p => Vector2.DistanceSquared(p, Point(i)) < 22f)
                    || _arenas[y / Steps] is { } arena && Vector2.DistanceSquared(arena, Point(i)) < (ArenaCells + 2f) * (ArenaCells + 2f)) continue;
                at = i;
                widest = distances[i];
            }
            if (at < 0) return;
            Vector2 center = Point(at);
            // (In the reef prototype a pillar's outline is broken by noise, a rock rather than a block.)
            float rough = _crossover is null ? 0f : 0.8f;
            (int left, int right, int top, int bottom) = TileBounds(center - new Vector2(3), center + new Vector2(3));
            for (int z = top; z <= bottom; z++)
            for (int x = left; x <= right; x++)
            {
                int i = Index(x, z, y);
                float pillar = 1.64f - Vector2.Distance(new Vector2(x, z), center) + rough * SdfMath.Noise(new Vector3(x, y, z) / 1.8f, _noiseSeed ^ 0x91e3);
                if (pillar > 0f) _density[i] = MathF.Max(pillar, _density[i]);
            }
        }
    }

    void BlendPlanes()
    {
        if (_crossover is { } rock) BlendCrossover(rock);
        else for (int y = MinSampleDepth + 1; y < MaxSampleDepth; y++)
        {
            if (y % Steps == 0) continue;
            int a = Math.Clamp(y / Steps, 1, Bands), b = Math.Min(a + 1, Bands);
            float blend = MathUtil.Smoothstep(Math.Clamp((float)y / Steps - a, 0f, 1f));
            float stratum = MathF.Sin(blend * MathF.PI);
            int offset = Index(MinCellX, MinCellZ, y), above = Index(MinCellX, MinCellZ, a * Steps), below = Index(MinCellX, MinCellZ, b * Steps);
            for (int i = 0; i < Plane; i++)
            {
                if (!CanCarve(offset + i)) continue;
                var point = Point(i);
                var p = new Vector3(point.X, y, point.Y);
                float grain = SdfMath.Noise(p / 8.4f, _noiseSeed ^ 0x6a9c);
                float densities = MathUtil.Lerp(_density[above + i], _density[below + i], blend);
                float end = y < Steps || y > Bands * Steps ? 0.95f : 0f;
                _density[offset + i] = densities + stratum * (0.72f + grain * 0.64f) + end;
            }
        }

        for (int band = 1; band <= Bands; band++)
        {
            foreach (var boulder in _relief[band]) RaiseRelief(band * Steps + boulder.Offset, boulder);
            foreach (Vector2 site in _dives[band])
            {
                Vector2 at = Cell(site);
                for (int y = band * Steps + 1; y < (band + 1) * Steps; y++)
                    CarveShaft(y, at);
            }
        }
    }

    void RaiseRelief(int y, Relief shape)
    {
        float cr = MathF.Cos(shape.Angle), sr = MathF.Sin(shape.Angle);
        var reach = new Vector2(MathF.Max(shape.Radii.X, shape.Radii.Y));
        (int left, int right, int top, int bottom) = TileBounds(shape.At - reach, shape.At + reach);
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            int i = Index(x, z, y);
            if (!CanCarve(i)) continue;
            Vector2 p = new Vector2(x, z) - shape.At;
            var local = new Vector2(p.X * cr + p.Y * sr, p.Y * cr - p.X * sr) / shape.Radii;
            float rock = (1f - local.Length()) * 1.5f;
            if (rock > 0f) _density[i] = MathF.Max(_density[i], rock);
        }
    }

    void CarveShaft(int y, Vector2 at)
    {
        float radius = ShaftRadius + 0.21f * SdfMath.Noise(new Vector3(at.X, y, at.Y) / 5f, _noiseSeed);
        var reach = new Vector2(radius + 1f);
        (int left, int right, int top, int bottom) = TileBounds(at - reach, at + reach);
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            int i = Index(x, z, y);
            if (!CanCarve(i)) continue;
            float cut = Vector2.Distance(at, new Vector2(x, z)) - radius;
            _density[i] = SdfMath.SMin(_density[i], cut, 0.7f);
        }
    }
}
