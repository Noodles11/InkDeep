using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>
/// An open level's light features (phase 4): each tile brings its own the first time it lies whole in the window, and
/// takes them away when it leaves it altogether; they come back with it as she left them (a shattered pane stays
/// shattered, a spent spring spent, an anemone's shells given).
/// </summary>
public sealed partial class PlaneWorld
{
    /// <summary>How often a chunk's area holds one of its biome's light features (at half a level's count of it): a tile's PerTile times over.</summary>
    public const float SeaFeature = 0.5f;

    /// <summary>The area features are placed in: an open level's tile (AddSeaFeatures), else the whole level.</summary>
    (Vector2 Lo, Vector2 Hi)? _area;
    Rng? _areaRng;
    Biome? _areaBiome;
    Biome FeatureBiome => _areaBiome ?? Map.Biome;

    /// <summary>What features keep clear of: her start, or on an open level wherever she is.</summary>
    Vector2 FeatureStart => _area is null ? Map.Start.Position : Player.Position;

    /// <summary>A level's count of a feature, or one tile's feature's share of it (half, at least one).</summary>
    int AreaCount(int n) => _area is null || n <= 0 ? n : (n + 1) / 2;

    /// <summary>A tile's share of a level's count (about SeaTiles to the window), its fraction rolled.</summary>
    static int AreaShare(int n, Rng rng) => Rolled(n / SeaTiles, rng);

    static void Shuffle(List<Vector2> list, Rng rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Int(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }


    /// <summary>A grid of spots through the area, <paramref name="edge"/> in from its sides (from the level's rim on a whole level).</summary>
    IEnumerable<Vector2> GridSpots(float edge, float step)
    {
        var (lo, hi) = _area is { } a
            ? (a.Lo + new Vector2(edge), a.Hi - new Vector2(edge))
            : (new Vector2(LevelMap.RimWidth + edge), new Vector2(Map.Size - LevelMap.RimWidth - edge));
        for (float y = lo.Y; y < hi.Y; y += step)
        for (float x = lo.X; x < hi.X; x += step)
        {
            var at = new Vector2(x, y);
            // (Nor over a way down: it is a window on the depth below, 0.434.0.)
            if (!Map.Reserved(at) && !Map.NearDive(at, OpenSea.ShaftUseRadius + PocketTuning.RadiusMin)) yield return at;
        }
    }

    /// <summary>A tile's features: its box (in the window plus <see cref="_shifted"/>, so it holds still), and the shift when it was parked.</summary>
    sealed class SeaFeatures
    {
        public readonly List<object> Items = new();
        public Vector2 Lo, Hi, At;
    }

    readonly Dictionary<Vector2, SeaFeatures> _seaLive = new(), _seaParked = new();
    /// <summary>How far the window has moved in all (a point's place in the window plus this holds still in the sea).</summary>
    Vector2 _shifted;

    /// <summary>
    /// A tile's light features, now it lies whole in the window: those it had, back where they were; else, the first
    /// time, by its chances its biome's light features, its share of the level's charge stones, and perhaps a light
    /// spring (one to a window, about).
    /// </summary>
    void AddSeaFeatures(Vector2 min, Vector2 max, Vector2 inSea, Biome biome, ulong depthSalt)
    {
        if (_seaLive.ContainsKey(inSea)) return;
        if (_seaParked.Remove(inSea, out var back))
        {
            foreach (var o in back.Items)
            {
                var by = _shifted - back.At;
                MoveFeature(o, by);
                if (LightOf(o) is { } l)
                {
                    l.Position -= by;
                    Lights.Add(l);
                }
                Hold(o, true);
            }
            _seaLive[inSea] = back;
            return;
        }
        var rng = new Rng(Map.Seed ^ depthSalt ^ 0x5EAF_EA7UL ^ ((ulong)(uint)(int)MathF.Round(inSea.X) << 32) ^ (uint)(int)MathF.Round(inSea.Y));
        var had = (OpticWalls.Count, Flora.Count, LightRooms.Count, Pockets.Count, Fauna.Count, ChargeStones.Count, Springs.Count);
        var more = (Vases.Count, Vaults.Count, Seals.Count, BiomeLandmarks.Count);
        PlaceBiomeLandmarks(min, max);
        // (A level's one spring is its arrival lead's, SeaRoutes; since 0.288.0 no tile brings more.)
        var was = Features;
        _area = (min, max);
        _areaRng = rng;
        _areaBiome = biome;
        try
        {
            var has = BiomeFeatures();
            if (Map.Reef?.Layout is not null)
            {
                Features = LightFeature.Plants | LightFeature.Animals;
                if (Options.Flora) PlaceFlora();
                if (Options.Fauna) PlaceFauna();
                has.Remove(LightFeature.Plants);
                has.Remove(LightFeature.Animals);
            }
            // (0.433.0) Lost Atlantis has its mirrors everywhere: they are how her beam gets round its walls.
            if (Options.Optics && biome == Biome.Atlantis)
            {
                Features = LightFeature.Mirrors;
                PlaceOpticWalls();
                has.Remove(LightFeature.Mirrors);
            }
            for (int i = Rolled(SeaFeature * PerTile, rng); i > 0; i--)
            {
                Features = has[rng.Int(has.Count)];
                if (Options.Optics) PlaceOpticWalls();
                if (Options.Flora) PlaceFlora();
                if (Options.Pockets) PlacePockets();
                if (Options.Fauna) PlaceFauna();
            }
            float n = ChargeStoneCount / SeaTiles;
            PlaceChargeStones(min + new Vector2(2f), max - new Vector2(2f), (int)n + (rng.NextFloat() < n - (int)n ? 1 : 0), 300, rng);
            // (No amphorae in the game since 0.288.0: the Ruins' own pots went with the rest.)
            if (Options.Vases) PlaceVases();
            PlaceVaults();
        }
        finally
        {
            _area = null;
            _areaRng = null;
            _areaBiome = null;
            Features = was;
        }
        var mine = new SeaFeatures { Lo = min + _shifted, Hi = max + _shifted };
        mine.Items.AddRange(OpticWalls.GetRange(had.Item1, OpticWalls.Count - had.Item1));
        mine.Items.AddRange(Flora.GetRange(had.Item2, Flora.Count - had.Item2));
        mine.Items.AddRange(LightRooms.GetRange(had.Item3, LightRooms.Count - had.Item3));
        mine.Items.AddRange(Pockets.GetRange(had.Item4, Pockets.Count - had.Item4));
        mine.Items.AddRange(Fauna.GetRange(had.Item5, Fauna.Count - had.Item5));
        mine.Items.AddRange(ChargeStones.GetRange(had.Item6, ChargeStones.Count - had.Item6));
        mine.Items.AddRange(Springs.GetRange(had.Item7, Springs.Count - had.Item7));
        mine.Items.AddRange(Vases.GetRange(more.Item1, Vases.Count - more.Item1));
        mine.Items.AddRange(Vaults.GetRange(more.Item2, Vaults.Count - more.Item2));
        mine.Items.AddRange(Seals.GetRange(more.Item3, Seals.Count - more.Item3));
        for (int i = more.Item4; i < BiomeLandmarks.Count; i++) mine.Items.Add(BiomeLandmarks[i]);
        _seaLive[inSea] = mine;
    }

    // Parked features still occupy their original sea coordinates.
    bool SeaFeatureNear<T>(Vector2 at, float spacing, List<T> live, Func<T, Vector2> position) where T : class
    {
        float squared = spacing * spacing;
        if (live.Exists(feature => Vector2.DistanceSquared(at, position(feature)) < squared)) return true;
        var seaPoint = at + _shifted;
        foreach (var tile in _seaParked.Values)
        {
            if (Vector2.DistanceSquared(seaPoint, Vector2.Clamp(seaPoint, tile.Lo, tile.Hi)) >= squared) continue;
            var local = seaPoint - tile.At;
            foreach (var item in tile.Items)
                if (item is T feature && Vector2.DistanceSquared(local, position(feature)) < squared) return true;
        }
        return false;
    }

    /// <summary>The window moved on: every tile's features with it; those of a tile now out of it altogether parked.</summary>
    void ShiftSeaFeatures(Vector2 by)
    {
        _shifted += by;
        // (Every wall in the sim's rocks is the window's own: a curtain's.)
        for (int i = 0; i < _rocks.Count; i++) _rocks[i] = _rocks[i] with { Center = _rocks[i].Center - by };
        foreach (var s in _seaLive.Values)
            foreach (var o in s.Items) MoveFeature(o, by);
        foreach (var (key, s) in new List<KeyValuePair<Vector2, SeaFeatures>>(_seaLive))
        {
            Vector2 lo = s.Lo - _shifted, hi = s.Hi - _shifted;
            if (hi.X > 0f && hi.Y > 0f && lo.X < Map.Size && lo.Y < Map.Size) continue;
            foreach (var o in s.Items)
            {
                Hold(o, false);
                if (LightOf(o) is { } l) Lights.Remove(l);
            }
            s.At = _shifted;
            _seaLive.Remove(key);
            _seaParked[key] = s;
        }
    }


    /// <summary>A feature into the sim's lists, or out of them.</summary>
    void Hold(object o, bool keep)
    {
        switch (o)
        {
            case OpticWall w: Toggle(OpticWalls, w, keep); break;
            case PlaneFlora f: Toggle(Flora, f, keep); break;
            case LightRoom r: Toggle(LightRooms, r, keep); break;
            case WaterPocket p: Toggle(Pockets, p, keep); break;
            case PlaneFauna f: Toggle(Fauna, f, keep); break;
            case BiomeLandmark m: Toggle(BiomeLandmarks, m, keep); break;
            case ChargeStone c: Toggle(ChargeStones, c, keep); break;
            case LightSpring s: Toggle(Springs, s, keep); break;
            case PlaneVase v: Toggle(Vases, v, keep); break;
            case PlaneVault v: Toggle(Vaults, v, keep); break;
            case SecretSeal s:
                Toggle(Seals, s, keep);
                // (Its wall, or what of it stands once open, comes and goes with it.)
                foreach (var r in s.Open ? s.Rock.Remains() : new[] { s.Rock })
                    if (keep) _rocks.Add(r);
                    else _rocks.Remove(r);
                break;
        }
    }

    static void Toggle<T>(List<T> list, T o, bool keep)
    {
        if (keep) list.Add(o);
        else list.Remove(o);
    }

    static LightEmitter? LightOf(object o) => o switch
    {
        PlaneFlora f => f.Light,
        WaterPocket p => p.Light,
        PlaneFauna f => f.Light,
        BiomeLandmark m => m.Light,
        ChargeStone c => c.Light,
        _ => null,
    };

    /// <summary>A feature's place in the window moved back by <paramref name="by"/> (its light is the registry's).</summary>
    static void MoveFeature(object o, Vector2 by)
    {
        switch (o)
        {
            case OpticWall w: w.Centre -= by; break;
            case BiomeLandmark m: m.Position -= by; break;
            case PlaneFlora f: f.Position -= by; break;
            case LightRoom r: r.Centre -= by; break;
            case WaterPocket p: p.Centre -= by; break;
            case PlaneFauna f:
                f.Position -= by;
                f.Home -= by;
                f.Toward -= by;
                break;
            case ChargeStone c:
                c.Position -= by;
                c.Face -= by;
                break;
            case LightSpring s: s.Position -= by; break;
            case PlaneVase v: v.Position -= by; break;
            case PlaneVault v: v.Position -= by; break;
            case SecretSeal s:
                // (Its wall in the sim's rocks moves with them: only the seal's own copy here.)
                s.Rock = s.Rock with { Center = s.Rock.Center - by };
                s.Emblem -= by;
                break;
        }
    }
}
