using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using InkDeep.Core.Run;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>One finite, seeded cave volume. Each depth is an exact slice of the same lattice used for visible rock and dives.</summary>
public sealed partial class FiniteReef
{
    public const int MinCellX = -72, MaxCellX = 72, MinCellZ = -56, MaxCellZ = 56;
    /// <summary>From its middle to its farthest corner (m).</summary>
    public const float FarCorner = 183f;
    public const int MinSampleDepth = ReefField.Steps - 2, MaxSampleDepth = Crossover.FinalDepth * ReefField.Steps + 2;
    const int Width = MaxCellX - MinCellX + 1, Height = MaxCellZ - MinCellZ + 1, Plane = Width * Height;
    const int Steps = ReefField.Steps, Bands = Crossover.FinalDepth, CacheLimit = 4;
    const float Solid = 3f, ShaftRadius = 2.65f;
    /// <summary>How much wider a way down is on its own depth than the shaft under it (cells, 0.434.0): what stands near keeps so much farther off.</summary>
    const float Wider = 1.5f;

    /// <summary>The least room (cells) between a funnel's middle and any place, however few rooms are left: 6 m past its mouth.</summary>
    const float MouthClear = (OpenSea.ShaftUseRadius + 6f) / ReefField.Cell;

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
    readonly List<Relief>[] _relief = new List<Relief>[Bands + 1];
    readonly IReadOnlyList<(string Biome, Vector2 At, Vector2 Along)>[] _features = new IReadOnlyList<(string, Vector2, Vector2)>[Bands + 1];
    readonly uint _noiseSeed;
    readonly ulong _seed;

    readonly record struct Shape(Vector2 Center, Vector2 Radii);
    readonly record struct Passage(Vector2 Across, Vector2 Center);
    readonly record struct Relief(Vector2 At, Vector2 Radii, float Angle, int Offset);
    readonly record struct ReefKey(ulong Seed, BiomeCatalog Catalog, string Order, bool CrossoverRock, bool PlannedSky, bool Secrets);

    public static FiniteReef For(ulong seed, BiomeCatalog? catalog = null, IReadOnlyList<string>? orderedIds = null,
        bool? crossoverRock = null, bool skyOpenings = true, bool secretChambers = true)
    {
        if (catalog is null && orderedIds is not null) throw new ArgumentException("A saved habitat order needs its catalog.", nameof(catalog));
        catalog ??= BiomeCatalog.BuiltIn;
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

    /// <summary>The footprint, the biomes on it, the shafts, each depth's structure, its rock between, and then its places.</summary>
    FiniteReef(ulong seed, BiomeCatalog catalog, string[]? orderedIds, bool crossoverRock, bool skyOpenings, bool secretChambers)
    {
        var rng = new Rng(seed);
        _seed = seed;
        _noiseSeed = (uint)rng.Stream("cave density").NextU64();
        MakeFootprint(rng.Stream("footprint"));
        if (crossoverRock) MakeCrossoverRock();
        _starts[1] = Meters(Snap(_shapes[1].Center + _shapes[1].Radii * new Vector2(-0.56f, 0.28f)));
        Catalog = catalog;
        Layout = BiomeLayout.Plan(this, seed, catalog, orderedIds);
        PlanDives(rng);
        Boss = Meters(Snap(_shapes[Bands].Center));
        BuildLastPlane(rng.Stream($"chambers {Bands}"));
        Parallel.For(1, Bands, band => BuildDepth(band, rng.Stream($"depth {band}")));
        BlendPlanes();
        HasPlannedSky = skyOpenings;
        for (int band = 1; band < Bands; band++) if (_wells[band] is not null) CarveWell(band);
        if (skyOpenings) CarveSkyOpenings();
        OpenWells();
        HasSecretChambers = secretChambers;
        if (secretChambers) CarveSecretChambers(rng.Stream("secret chambers"));
        PlanBiomeLandmarks(Layout, seed);
        ReadSky();
    }

    public Vector2 Boss { get; }
    public BiomeCatalog Catalog { get; }
    public BiomeLayout Layout { get; }
    public Vector2 Start(int band) => _starts[band];
    public IReadOnlyList<Vector2> DiveSites(int band) => _dives[band];
    public IReadOnlyList<ReefPlace> Places(int band) => _places[band];
    public bool Contains(long x, long z, long y) => InLattice(x, z, y) && _inside[Index((int)x, (int)z, (int)y)];
    public bool IsBoundary(long x, long z, long y) => InLattice(x, z, y) && _boundary[Index((int)x, (int)z, (int)y)];
    public float Sample(long x, long z, long y)
    {
        if (InLattice(x, z, y)) return _density[Index((int)x, (int)z, (int)y)];
        if (HasPlannedSky && y < MinSampleDepth && InLattice(x, z, MinSampleDepth))
            return _density[Index((int)x, (int)z, MinSampleDepth)] < 0f ? -1.15f : Solid;
        return Solid;
    }

    public BiomeBlend BiomeBlendAt(Vector2 at, float band) => Layout.At(at, band);

    /// <summary>Compatibility profile for existing light, life and decoration rules.</summary>
    public Biome BiomeAt(Vector2 at, int band) => Layout.DominantAt(at, band).LegacyProfile;

    /// <summary>The middle and the half axes of the reef's outline at a depth (metres; between depths too).</summary>
    internal (Vector2 Centre, Vector2 Radii) ShapeAt(float band)
    {
        var shape = Outline(band);
        return (Meters(shape.Center), Meters(shape.Radii));
    }

    Shape Outline(float band)
    {
        band = Math.Clamp(band, 1f, Bands);
        int low = (int)band, high = Math.Min(Bands, low + 1);
        return new Shape(Vector2.Lerp(_shapes[low].Center, _shapes[high].Center, band - low), Vector2.Lerp(_shapes[low].Radii, _shapes[high].Radii, band - low));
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
            var shape = Outline((float)y / Steps);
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
            // (Where two biomes lie below, her ways down lead to them by turns.)
            var below = band + 1 < Bands ? BiomesOn(band + 1) : new[] { 0 };
            bool Leads(Vector2 candidate, int slot) => below.Length < 2 || Layout.PlaceAt(Meters(candidate), band + 1) == below[slot % below.Length];
            for (int slot = 0; slot < want; slot++)
            {
                Vector2 best = next.Center;
                float bestDistance = -1f;
                for (int attempt = 0; attempt < 160; attempt++)
                {
                    Vector2 candidate = Spot(next, 0.66f, random);
                    if (!Apart(candidate) || !Leads(candidate, slot) || !ShaftFits(candidate, band)) continue;
                    float nearest = float.PositiveInfinity;
                    foreach (var entry in entries) nearest = MathF.Min(nearest, Vector2.Distance(Cell(entry), candidate));
                    foreach (var other in picked) nearest = MathF.Min(nearest, Vector2.Distance(Cell(other), candidate));
                    if (nearest <= bestDistance) continue;
                    best = candidate;
                    bestDistance = nearest;
                    if (nearest >= spacing) break;
                }
                // This covers the full central footprint if bounded dart throws fail to find a viable site.
                foreach (bool both in new[] { true, false })
                {
                    if (bestDistance > 0f) break;
                    for (int z = MinCellZ + 5; z <= MaxCellZ - 5; z++)
                    for (int x = MinCellX + 5; x <= MaxCellX - 5; x++)
                    {
                        var candidate = new Vector2(x, z);
                        if (((candidate - next.Center) / next.Radii).LengthSquared() > 0.50f || !Apart(candidate) || both && !Leads(candidate, slot) || !ShaftFits(candidate, band)) continue;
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
            int center = At(at, y), wide = y == band * Steps ? 5 : 3;
            for (int z = -wide; z <= wide; z++)
            for (int x = -wide; x <= wide; x++)
            {
                if (x * x + z * z > 5.4f * 5.4f) continue;
                int i = center + z * Width + x;
                if (!_inside[i] || _boundary[i]) return false;
            }
        }
        return true;
    }

    /// <summary>Where water has to be on a depth: her landing or the shafts from above, and the shafts on down (cells).</summary>
    List<Vector2> Shafts(int band) => (band == 1 ? new[] { _starts[1] } : _dives[band - 1]).Concat(_dives[band]).Select(Cell).ToList();

    /// <summary>The one or two biomes of a depth, as places in the run's order.</summary>
    int[] BiomesOn(int band)
    {
        int offset = Index(MinCellX, MinCellZ, band * Steps);
        var cells = new int[BiomeLayout.BiomesPerRun];
        for (int i = 0; i < Plane; i++)
            if (CanCarve(offset + i)) cells[Layout.PlaceAt(Meters(Point(i)), band)]++;
        // (A corner a border only grazes is no second biome.)
        return Enumerable.Range(0, cells.Length).Where(b => cells[b] > cells.Sum() * BiomeLayout.Least / 2f).ToArray();
    }

    /// <summary>How often a depth is shaped anew until all its places stand by their rules (the best of them is kept).</summary>
    const int Tries = 8;

    void BuildDepth(int band, Rng rng)
    {
        int best = 0, least = int.MaxValue;
        // (Three times as often where a place has no room at all.)
        for (int turn = 0; turn < (least >= 4 ? 3 * Tries : Tries) && least > 0; turn++)
            if (BuildPlane(band, turn, rng.Stream($"turn {turn}")) is var loose && loose < least) (best, least) = (turn, loose);
        if (least > 0) BuildPlane(band, best, rng.Stream($"turn {best}"));
    }

    /// <summary>A depth's water as its biome shapes it, or its two biomes; the rock round each `kept` spot stays whole.</summary>
    float[] PlanStructure(int band, ulong seed, IReadOnlyList<(Vector2 At, float Radius)> kept)
    {
        int offset = Index(MinCellX, MinCellZ, band * Steps);
        bool Kept(Vector2 p) => kept.Any(k => Vector2.DistanceSquared(p, k.At) < k.Radius * k.Radius);
        var area = Enumerable.Range(0, Plane).Select(i => CanCarve(offset + i) && !Kept(Point(i))).ToArray();
        var here = BiomesOn(band);
        var corner = new Vector2(MinCellX, MinCellZ);
        var down = _dives[band].Select(Cell).ToHashSet();
        var sites = Shafts(band).Select(s => (s - corner, down.Contains(s) ? BiomeStructure.MouthRadius : BiomeStructure.LandingRadius)).ToArray();
        var features = new List<(string Biome, Vector2 At, Vector2 Along)>();
        float[] density;
        if (here.Length == 1) density = BiomeStructure.Plan(Layout.OrderedIds[here[0]], area, Width, sites, seed, features);
        else
        {
            var past = Enumerable.Range(0, Plane).Select(i => Layout.Past(here[0], Meters(Point(i)), band) / ReefField.Cell).ToArray();
            density = BiomeStructure.Plan(Layout.OrderedIds[here[0]], Layout.OrderedIds[here[1]], past, area, Width, sites, seed, features);
        }
        _features[band] = features.Select(f => (f.Biome, Meters(f.At + corner), f.Along)).ToArray();
        return density;
    }

    /// <summary>A depth's plane and the places in it. The answer is how far they are from their rules (their Loose, all told).</summary>
    int BuildPlane(int band, int turn, Rng rng)
    {
        int y = band * Steps;
        Array.Clear(_keep, Layer(y), Plane);
        // (From the third turn on, rock is kept in the middle of the reef for the spring; from the fifth, a secret chamber's too.)
        var kept = new List<(Vector2 At, float Radius)>();
        if (turn >= 2 && KeptSpot(band, Central * 0.9f, WellRock, WellAway / ReefField.Cell, kept, rng.Stream("spring rock")) is { } spring) kept.Add((spring, WellRock));
        if (turn >= 4 && KeptSpot(band, 0.8f, OutcropCells, 0f, kept, rng.Stream("secret rock")) is { } chamber) kept.Add((chamber, OutcropCells));
        var erosion = Rough(band, PlanStructure(band, rng.Stream("structure").NextU64(), kept));
        var required = Shafts(band);
        _relief[band] = new List<Relief>();
        _places[band] = SetPlaces(band, required, erosion, rng.Stream("places"), _relief[band]);
        AddArches(y, Passages(y, rng.Stream("arches")), required, _relief[band]);
        ClosePockets(y, Cell(_starts[band]));
        PlanWell(band, rng.Stream("light spring"));
        // (0.435.0) The spring's tunnel is cut later (CarveWell): the rock it goes through takes no chamber.
        bool OnTunnel(Vector2 chamber) => _wells[band] is { DeadEnd: true } well && Along(chamber, Cell(well.Mouth), Cell(well.At), out _) < WellTunnel + 4f;
        var chambers = SecretCandidates(y).Where(c => SecretSpace(new ReefSecret(Meters(c.Outside + 4f * c.Inward), Meters(c.Outside), c.Inward), band, relaxed: true)
            && SecretFits(c.Outside + 4f * c.Inward, y, coverToo: false) && !OnTunnel(c.Outside + 4f * c.Inward)).ToList();
        int secret = chambers.Any(c => Between(band, c.Outside + 4f * c.Inward)) ? 0 : chambers.Count > 0 ? 1 : 4;
        int missing = (band >= NestFrom ? 5 : 4) + (PlaceRules.HasCrabDeal(_seed, band) ? 1 : 0) - _places[band].Count;
        return _places[band].Sum(p => p.Loose) + (_wells[band]?.Loose ?? 5) + secret + 5 * missing;
    }

    /// <summary>The boss's clearing.</summary>
    void BuildLastPlane(Rng terrain)
    {
        int y = Bands * Steps;
        var shape = _shapes[Bands];
        var erosion = Rough(Bands, null);
        _relief[Bands] = new List<Relief>();
        Vector2 boss = Cell(Boss);
        StampEllipse(y, boss, shape.Radii * new Vector2(0.82f, 0.78f), 0.15f, erosion, 1.5f);
        foreach (var entry in Shafts(Bands)) StampPassage(y, entry, boss, 3.4f, 4f, erosion);
        // Eroded floor formations frame the boss's clearing beneath the swim plane.
        for (int i = 0; i < 6; i++)
        {
            float angle = (i + terrain.Range(-0.2f, 0.2f)) * MathF.Tau / 6f;
            var radial = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var rock = boss + radial * terrain.Range(5f, 13f);
            _relief[Bands].Add(new Relief(rock, new Vector2(terrain.Range(2.4f, 5f), terrain.Range(1.7f, 3.6f)), angle, 1));
        }
        _places[Bands] = Array.Empty<ReefPlace>();
        ClosePockets(y, Cell(_starts[Bands]));
    }

    /// <summary>Lays a depth's structure (null: solid rock) into the lattice. The answer is how rough its rock is.</summary>
    float[] Rough(int band, float[]? structure)
    {
        int y = band * Steps, offset = Index(MinCellX, MinCellZ, y);
        var erosion = new float[Plane];
        for (int i = 0; i < Plane; i++)
        {
            if (!_inside[offset + i]) continue;
            Vector2 point = Point(i);
            var p = new Vector3(point.X, y, point.Y);
            float coarse = SdfMath.Noise(p / 14f, _noiseSeed ^ 0x5ca7);
            float fine = SdfMath.Noise(p / 4.5f, _noiseSeed ^ 0xe820);
            erosion[i] = coarse * 0.92f + fine * 0.67f;
            _density[offset + i] = structure?[i] ?? 3.4f + coarse * 1.1f + fine * 0.55f;
        }

        return erosion;
    }

    /// <summary>Spots in the middle of a way between two walls, in a random turn: an arch may span them.</summary>
    List<Passage> Passages(int y, Rng rng)
    {
        var passages = new List<Passage>();
        for (int cell = 0; cell < Plane; cell++)
        {
            var at = Point(cell);
            if (!Water(at, y)) continue;
            foreach (var (dx, dz) in Directions)
            {
                var side = Vector2.Normalize(new Vector2(dx, dz));
                var along = new Vector2(-side.Y, side.X) * 3f;
                if (dx > 0 || dx == 0 && dz > 0 || Water(Snap(at + side * 4.2f), y) || Water(Snap(at - side * 4.2f), y)
                    || !Water(Snap(at + along), y) || !Water(Snap(at - along), y)) continue;
                passages.Add(new Passage(side, at));
                break;
            }
        }
        for (int i = passages.Count - 1; i > 0; i--)
        {
            int j = rng.Int(i + 1);
            (passages[i], passages[j]) = (passages[j], passages[i]);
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

    IReadOnlyList<ReefPlace> SetPlaces(int band, List<Vector2> entries, float[] erosion, Rng rng, List<Relief> relief)
    {
        int y = band * Steps, offset = Index(MinCellX, MinCellZ, y);
        var reef = ReadTopology(band);
        IEnumerable<(Vector2 At, uint Key)> water = Array.Empty<(Vector2, uint)>();
        var all = new List<(Vector2 At, uint Key)>();
        for (int cell = 0; cell < Plane; cell++)
            if (_density[offset + cell] < 0f)
                all.Add((Point(cell), (uint)rng.NextU64()));
        all.Sort(static (a, b) => a.Key.CompareTo(b.Key));
        var reserved = entries.ToList();
        var mouths = _dives[band].Select(Cell).ToHashSet();
        bool ByMouth(Vector2 at) => mouths.Any(m => Vector2.Distance(m, at) < MouthClear);
        bool Taken(Vector2 at, float apart) => ByMouth(at) || reserved.Any(p => Vector2.Distance(p, at) < apart + (mouths.Contains(p) ? Wider : 0f));
        var places = new List<ReefPlace>();

        bool AddAlcove(PoiKind kind, float depth, float radius, float spacing, bool compact = false)
        {
            bool shop = kind == PoiKind.Shop;
            foreach (var (mouth, _) in water)
            {
                if (Taken(mouth, spacing)) continue;
                var placement = FindAlcove(y, mouth, depth, radius, compact);
                if (placement is not { } site || ByMouth(site.At)) continue;
                Vector2 turn = Vector2.Lerp(mouth, site.At, 0.52f) + new Vector2(-site.Inward.Y, site.Inward.X) * rng.Range(-0.65f, 0.65f);
                StampPassage(y, mouth, turn, shop ? 1.85f : 1.4f, 1.55f, erosion, 0.28f);
                StampPassage(y, turn, site.At, 1.55f, radius * 0.76f, erosion, 0.28f);
                float angle = MathF.Atan2(site.Inward.Y, site.Inward.X);
                StampEllipse(y, site.At, new Vector2(radius + 0.25f, radius), angle, erosion, 0.55f);
                relief.Add(new Relief(site.At, new Vector2(radius + 0.35f, radius * 0.84f), angle, shop ? -1 : 1));
                places.Add(new ReefPlace(kind, Meters(site.At), radius * ReefField.Cell) { Facing = -site.Inward, Loose = 2 });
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
                if (Taken(mouth, 8.4f)) continue;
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
                    // (Rock up to the chamber: its rough rim may not open the corner beside the tunnel.)
                    if (k > 1 && k <= length) _density[j] = Math.Clamp(_density[j], 0.1f, 1f - ShopTunnel);
                    else if (_density[j] > 0f) _density[j] = MathF.Min(_density[j], 1f - ShopTunnel);
                }
            }
            // Roofed and walled: the sky cuts no column through it, nor carves through its walls (FiniteReef.Sky.cs).
            float reach = radius + ShopWall;
            int rr = (int)MathF.Ceiling(reach);
            for (int z = -rr; z <= rr; z++)
            for (int x = -rr; x <= rr; x++)
                if (x * x + z * z <= reach * reach) _keep[At(centre + new Vector2(x, z), y)] = true;
            for (int k = 1; k <= length; k++)
                for (int s = -2; s <= 2; s++) _keep[At(mouth + inward * k + side * s, y)] = true;
        }

        // (0.267.0) The clam stands in her water against the rock, on a shelf of it: carved into a pocket it lay under the
        // pocket's roof and her plane's rock cap, out of sight. A pocket only where no wall fits.
        bool AddShelf()
        {
            foreach (var (at, _) in water)
            {
                if (Taken(at, 8.4f)) continue;
                foreach (var (x, z) in Directions)
                {
                    // Toward the wall: water a cell in, rock two cells in (the clam's 2.5 m half nearly touches it); open
                    // before it, and along the wall to one side (not a pocket).
                    var wall = Vector2.Normalize(new Vector2(x, z));
                    var side = new Vector2(-wall.Y, wall.X);
                    bool Open(Vector2 p) => Water(Snap(p), y);
                    if (!Open(at + wall) || Open(at + wall * 2f) || !Open(at - wall * 2f) || !Open(at - wall * 3f)
                        || !Open(at + side) || !Open(at - side) || !Open(at + side * 2f) && !Open(at - side * 2f)) continue;
                    // Its shelf and the wall it stands against stay rock (the sky, cut later, keeps off them).
                    for (int k = -1; k <= 3; k++)
                    for (int s = -1; s <= 1; s++)
                        if (InLattice((long)MathF.Round(at.X + wall.X * k + side.X * s), (long)MathF.Round(at.Y + wall.Y * k + side.Y * s), y))
                            _keep[At(Snap(at + wall * k + side * s), y)] = true;
                    // Its shelf: the rock at the step under her plane, under the clam and into the wall it stands against.
                    relief.Add(new Relief(at + wall * 0.6f, new Vector2(2.4f, 2f), MathF.Atan2(wall.Y, wall.X), 1));
                    places.Add(new ReefPlace(PoiKind.TreasureCave, Meters(at), 1.6f * ReefField.Cell) { Facing = -wall });
                    reserved.Add(at);
                    return true;
                }
            }
            return false;
        }

        // A place tries the rooms its rule names, then a looser rule's, then all the water (0.432.0, BIOMES.md).
        bool Set(Func<ReefTopology.Room, bool> rule, Func<ReefTopology.Room, bool> looser, Func<int, bool> put)
        {
            for (int loose = 0; loose < 3; loose++)
            {
                int tier = loose;
                water = all.Where(w => tier == 2 || RoomOf(reef, w.At) is { } room && (tier == 0 ? rule : looser)(room)).ToList();
                if (!put(loose)) continue;
                places[^1] = places[^1] with { Loose = Math.Max(places[^1].Loose, loose) };
                return true;
            }
            return false;
        }

        // An open place in the middle of a room, its back to the rock.
        bool AddOpen(PoiKind kind, float radius, float room, float apart)
        {
            foreach (var (at, _) in water)
            {
                if (Taken(at, apart) || !Roomy(at, room)) continue;
                var back = Directions.Select(d => Vector2.Normalize(new Vector2(d.X, d.Z))).MinBy(d => Enumerable.Range(1, 12).TakeWhile(k => Water(Snap(at + d * k), y)).Count());
                places.Add(new ReefPlace(kind, Meters(at), radius) { Facing = -back });
                reserved.Add(at);
                return true;
            }
            return false;
        }

        bool Roomy(Vector2 at, float room)
        {
            int r = (int)MathF.Ceiling(room);
            for (int z = -r; z <= r; z++)
            for (int x = -r; x <= r; x++)
                if (x * x + z * z <= room * room && !Water(at + new Vector2(x, z), y)) return false;
            return true;
        }

        bool ByJunction(ReefTopology.Room room) => room.Exits.Any(e => reef.Rooms[e].Junction);
        // (0.292.0) The shop: a round chamber deep in the rock at the dead end of a very narrow tunnel carved to it from the
        // sea, by a busy junction; smaller where the rock is thin.
        if (!Set(r => r.Junction, ByJunction, _ => AddShopChamber(3f, 3, 7) || AddShopChamber(2.5f, 3, 7)) && !AddAlcove(PoiKind.Shop, 5.2f, 3.6f, 8.4f))
            AddAlcove(PoiKind.Shop, 3.8f, 2.85f, 6f, compact: true);
        // The clam at the far end of the reef.
        var ends = reef.Rooms.Where(r => r.DeadEnd).OrderByDescending(r => r.Far).Take(3).Select(r => r.Id).ToHashSet();
        if (!Set(r => ends.Contains(r.Id), r => r.DeadEnd, _ => AddShelf()) && !AddAlcove(PoiKind.TreasureCave, 2.8f, 2.2f, 8.4f))
            AddAlcove(PoiKind.TreasureCave, 2.4f, 2f, 6f, compact: true);
        // The elite's nest: one of the reef's larger rooms, with few ways in.
        var large = reef.Rooms.OrderByDescending(r => r.Cells).Take((reef.Rooms.Count + 2) / 3).Select(r => r.Id).ToHashSet();
        if (band >= NestFrom)
            Set(r => large.Contains(r.Id) && r.Exits.Count <= 3, r => large.Contains(r.Id) || r.Exits.Count <= 3, loose => AddOpen(PoiKind.Nest, 6f, 2f, loose < 2 ? 9f : 6f));
        if (PlaceRules.HasCrabDeal(_seed, band))
            Set(r => r.Exits.Count <= 2 && Out(r.Centre, band) >= RimFrom, r => r.Exits.Count <= 2 || Out(r.Centre, band) >= RimFrom,
                loose => AddOpen(PoiKind.CrabDeal, 6f, 1.5f, loose < 2 ? 6f : 4f));

        foreach (var kind in new[] { PoiKind.ShellCache, PoiKind.Relic })
        {
            // (Nearer to the others where the reef is small.)
            foreach (float apart in new[] { 10f, 7f, 4f })
            {
                var spot = all.Where(w => !Taken(w.At, apart)
                    && Cardinal.All(d => Water(w.At + new Vector2(d.X, d.Z), y))).Select(w => (Vector2?)w.At).FirstOrDefault();
                if (spot is not { } at) continue;
                places.Add(new ReefPlace(kind, Meters(at), 4f));
                reserved.Add(at);
                break;
            }
        }
        return places.AsReadOnly();
    }

    /// <summary>The first depth with an elite's nest, and how near the reef's rim a crab's bay lies (a share of the way out to it).</summary>
    public const int NestFrom = 2;
    const float RimFrom = 0.55f, Central = 0.6f;

    readonly ReefTopology?[] _topology = new ReefTopology?[Bands + 1];

    /// <summary>A depth's water read as rooms, before its places were set in it (cells from the lattice's corner); null on the last.</summary>
    public ReefTopology? Topology(int band) => _topology[band];

    ReefTopology ReadTopology(int band)
    {
        int offset = Layer(band * Steps);
        var landings = (band == 1 ? new[] { _starts[1] } : _dives[band - 1]).Select(d => Cell(d) - new Vector2(MinCellX, MinCellZ)).ToArray();
        return _topology[band] = new ReefTopology(Enumerable.Range(0, Plane).Select(i => _density[offset + i] < 0f).ToArray(), Width, landings);
    }

    /// <summary>The room a cell of the lattice lies in.</summary>
    static ReefTopology.Room? RoomOf(ReefTopology reef, Vector2 cell) => reef.RoomAt(cell - new Vector2(MinCellX, MinCellZ));

    /// <summary>How far out toward the reef's rim a room's middle lies (0 the middle, 1 the rim).</summary>
    float Out(Vector2 centre, int band) => ((centre + new Vector2(MinCellX, MinCellZ) - _shapes[band].Center) / _shapes[band].Radii).Length();

    /// <summary>The shop's walls (cells of rock round its chamber), and its tunnel's water on its line (its walls a
    /// cell off at 1 − this: about a metre from its middle).</summary>
    const float ShopWall = 1.5f, ShopTunnel = 0.55f;
    /// <summary>The shops' and light springs' chambers, tunnels and their walls, and the clams' shelves, on their own planes: kept from
    /// the sky.</summary>
    readonly bool[] _keep = new bool[(MaxSampleDepth - MinSampleDepth + 1) * Plane];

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
