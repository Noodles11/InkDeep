using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>
/// An open level's places (OpenSea.PlaceRules, phase 2): each comes into the sim with its tile (AddSeaPlace), set up as
/// it would be on any level, only one at a time; and everything of them moves with the window (ShiftWindow).
/// </summary>
public sealed partial class PlaneWorld
{
    /// <summary>
    /// A place (ReefPlaces), come into the window: a place on the map (its index), and what it holds: a clam with its
    /// pearl or murkling, a cache's shells, a shop's stands, a crab's deal, a relic (or a pearl if she has
    /// it). A hole is the map's own (OpenSea.Fill). Seeded by where it lies in the sea, so the same place holds the same.
    /// </summary>
    public int AddSeaPlace(PoiKind kind, Vector2 at, Vector2 inSea, bool guarded = false, Vector2? facing = null)
    {
        // (Never in the arena: -1, nothing placed.)
        if (NearArena(at, 2f) || kind == PoiKind.Shrine || kind == PoiKind.CrabDeal && CrabAt is not null
            || guarded && Clams.Any(c => c.Guarded)) return -1;
        int pi = Map.Pois.FindIndex(p => p.Kind == kind &&
            Vector2.DistanceSquared(p.Position, at) < PlaceRules.SameKindApart * PlaceRules.SameKindApart);
        var rng = new Rng(Map.Seed ^ 0x5EA9_1ACEUL ^ ((ulong)(uint)(int)MathF.Round(inSea.X) << 32) ^ (uint)(int)MathF.Round(inSea.Y));
        if (pi >= 0)
        {
            // A guaranteed pearl can use a trap's shell if that tile streamed before the route was installed.
            if (!guarded || kind != PoiKind.TreasureCave || Clams.Find(c => c.Poi == pi && c.Murk) is not { } trap) return -1;
            Clams.Remove(trap);
            Map.Pois[pi].RouteLandmark = Revealed[pi] = true;
            PlaceClam(pi, rng, trap: false, guarded: true);
            return pi;
        }

        pi = Map.Pois.Count;
        var poi = new Poi { Kind = kind, Position = at, Radius = SeaPlaceRadius, RouteLandmark = guarded };
        Map.Pois.Add(poi);
        Visited = Grown(Visited);
        Revealed = Grown(Revealed);
        Revealed[pi] = guarded;
        switch (kind)
        {
            case PoiKind.TreasureCave:
                // (0.263.0: a reef level's own clam always holds a pearl; on the open sea the guarded one alone does.)
                PlaceClam(pi, rng, trap: !guarded && !Map.FiniteReef, guarded: guarded);
                break;
            case PoiKind.ShellCache:
                PlaceCache(poi);
                break;
            case PoiKind.Shop:
                ShopAt(poi, facing ?? Vector2.UnitY, rng);
                break;
            case PoiKind.CrabDeal:
                CrabFacing = facing ?? Vector2.UnitY;
                CrabAt = at - CrabFacing * CrabTuning.Back;
                DealAt(poi, CrabFacing, rng);
                break;
            case PoiKind.Nest when Options.Elites:
                Nests.Add(new EliteNest { Poi = pi });
                StepNests();
                break;
            case PoiKind.Relic:
                RelicAt(poi, rng);
                break;
        }
        return pi;
    }

    public void AddSeaRoute(SeaRoute route, Vector2 origin)
    {
        var at = route.At - origin;
        // (A reef level's second pearl clam, by luck, has no guard: it opens in her light like its first, 0.264.0.)
        if (route.Kind == SeaRouteKind.GuardedPearl)
            AddSeaPlace(PoiKind.TreasureCave, at, route.At, guarded: !Map.FiniteReef);
        else if (route.Kind == SeaRouteKind.CrabDeal)
            AddSeaPlace(PoiKind.CrabDeal, at, route.At);
        else if (route.Kind == SeaRouteKind.Spring && SpringSiteApart(at))
        {
            float pool = SpringTuning.Pool * (1f + LuckTuning.SpringPool(Map.Luck));
            Springs.Add(new LightSpring { Position = at, Pool = pool, PoolMax = pool, RouteLandmark = true });
        }
    }

    /// <summary>
    /// A tile's life, once it lies whole in the window: the reef's own fish, each kind as often to the area as a chunk
    /// once held it (SeaLife, PerTile), at open spots of it apart from its place and from her. Seeded by where it lies
    /// in the sea.
    /// </summary>
    public void AddSeaLife(Vector2 min, Vector2 max, Vector2 inSea, Vector2? place)
    {
        ulong depthSalt = Map.FiniteReef ? (ulong)Map.Depth * 0x9E3779B97F4A7C15UL : 0;
        var rng = new Rng(Map.Seed ^ depthSalt ^ 0x11FE_5EAUL ^ ((ulong)(uint)(int)MathF.Round(inSea.X) << 32) ^ (uint)(int)MathF.Round(inSea.Y));
        var taken = new System.Collections.Generic.List<Vector2>();
        if (place is { } pl) taken.Add(pl);
        Vector2? Spot(float room, bool byRock, Func<Vector2, bool>? allowed = null)
        {
            for (int t = 0; t < 24; t++)
            {
                var q = new Vector2(rng.Range(min.X + 2f, max.X - 2f), rng.Range(min.Y + 2f, max.Y - 2f));
                if (Map.Reserved(q) || !Clear(q, room) || byRock && Clear(q, room + 2.5f) || Map.InShaft(q, 3f) || NearArena(q, 2f)) continue;
                if (Vector2.Distance(q, Player.Position) < SeaLifeClear || taken.Exists(o => Vector2.Distance(o, q) < 8f)) continue;
                if (allowed is not null && !allowed(q)) continue;
                taken.Add(q);
                return q;
            }
            return null;
        }
        // Its light features first (they keep their own dice: phase 4, PlaneSeaFeatures.cs).
        var centre = (min + max) * 0.5f;
        var biome = Map.BiomeAt(centre);
        var habitat = Map.BiomeBlendAt(centre);
        float activity = habitat is { } blend ? BlendRules(blend, blend.First.Rules.AmbientFishScale, blend.Second.Rules.AmbientFishScale) : 1f;
        AddSeaFeatures(min, max, inSea, biome, depthSalt);
        // (0.402.0) No anemones at sea: its clownfish swim free, a pair or trio together.
        for (int i = Rolled(SeaClowns * PerTile * activity, rng); i > 0; i--)
            if (Spot(ReefFishTuning.TangRadius + 0.6f, false) is { } a) AddClowns(a, 2 + rng.Int(2), rng);
        for (int i = Rolled(SeaTangs * PerTile * activity, rng); i > 0; i--)
            if (Spot(ReefFishTuning.TangRadius + 0.6f, false) is { } t) AddTangs(t, 1 + rng.Int(2), rng);
        // (A school the adventure's size: a template level's few big ones would crowd the sea.)
        for (int i = Rolled(SeaSchool * PerTile * activity, rng); i > 0; i--)
            if (Spot(2f, false) is { } s) AddSchool(s, AdventureTuning.SchoolMin + rng.Int(AdventureTuning.SchoolMax - AdventureTuning.SchoolMin + 1), rng);
        for (int i = Rolled(SeaPuffers * PerTile * activity, rng); i > 0; i--)
            if (Options.DormantLife && Spot(PufferlingTuning.CalmRadius + 0.5f, false) is { } f) AddPufferlings(f, 1 + rng.Int(3), rng);
        // Its biome's traps (the Ruins' darts, the Shipwreck's cannons), as many to the window as a level holds.
        bool ruins = Map.Templated && biome == Biome.SunkenRuins, wreck = Map.Templated && biome == Biome.Shipwreck;
        if (habitat is { } local)
        {
            if (rng.NextFloat() < BlendRules(local, local.First.Rules.CannonChance, local.Second.Rules.CannonChance))
                for (int k = 0; k < 18 && !TryTrap(new Vector2(rng.Range(min.X, max.X), rng.Range(min.Y, max.Y)), Player.Position, rng, true); k++) { }
        }
        else if (ruins || wreck)
            for (int i = Rolled((ruins ? HazardTuning.DartTraps : HazardTuning.Cannons) / SeaTiles, rng); i > 0; i--)
                for (int k = 0; k < 40 && !TryTrap(new Vector2(rng.Range(min.X, max.X), rng.Range(min.Y, max.Y)), Player.Position, rng, wreck); k++) { }
        // The reef noise sets this tile's share of the lumens. The patch layout uses absolute sea coordinates.
        // (A reef level's loose lumens are planned once as she lands: those this tile covers come in, PlaneLevelLumens.cs.)
        if (Options.Specks && PlannedLumens > 0)
        {
            SpawnPlannedLumens();
            return;
        }
        if (!Options.Specks || !_specked.Add(inSea)) return;
        var (want, worth) = SpeckCount();
        var lumens = rng.Stream("lumen patches");
        float density = Math.Clamp(1f + 3f * SpeckDensity(inSea + (max - min) * 0.5f), 0.40f, 2.4f);
        int count = Rolled(want / SeaTiles * density, lumens);
        var margin = new Vector2(SpeckTuning.SpeckSpacing * 0.5f);
        PlaceSpeckPatches(min + margin, max - margin, inSea - min, count, worth, lumens, Map.Start.Position);
    }

    static float BlendRules(BiomeBlend blend, float first, float second) => first + (second - first) * blend.SecondWeight;

    /// <summary>
    /// How many tiles' life lies in the window at once, by area (each tile brings its share of a level's traps, specks,
    /// stones and springs: a chunk's was a twelfth, and a tile holds PerTile chunks' area).
    /// </summary>
    const float SeaTiles = 12f / PerTile;
    /// <summary>A tile's area in chunks' (a 48 m tile over a chunk of two 18 m cells): its chances are a chunk's this many times over.</summary>
    const float PerTile = ReefField.Tile * ReefField.Tile / (2f * OpenSea.Cell * OpenSea.Cell);
    /// <summary>A count with a fraction: its whole part, and one more by the fraction's chance.</summary>
    static int Rolled(float n, Rng rng) => (int)n + (rng.NextFloat() < n - (int)n ? 1 : 0);
    /// <summary>The tiles (by where they lie in the sea) whose specks have come.</summary>
    readonly System.Collections.Generic.HashSet<Vector2> _specked = new();

    /// <summary>
    /// How often a chunk's area holds each kind of the reef's fish (an anemone with its clownfish, tangs, a chromis school,
    /// pufferlings): (0.143.0) the reef's fish three times a template level's to the window, its schools two and a half
    /// (pufferlings, which may turn into Inkwardens, as before).
    /// </summary>
    public const float SeaClowns = 1.5f, SeaTangs = 1.5f, SeaSchool = 0.5f, SeaPuffers = 0.35f;
    /// <summary>No fish comes in this near her (metres).</summary>
    const float SeaLifeClear = 10f;

    /// <summary>How far round its middle an open level's place reaches (she has found it within this, and one more metre).</summary>
    public const float SeaPlaceRadius = 6f;

    static bool[] Grown(bool[] a)
    {
        var b = new bool[a.Length + 1];
        Array.Copy(a, b, a.Length);
        return b;
    }

    /// <summary>
    /// An open level's window moved on by <paramref name="by"/> (its map refilled for its new place, OpenSea.Fill): she and
    /// everything on the level keep their place in the sea, so their place in the window moves back by as much; her shots
    /// in flight are let go.
    /// </summary>
    public void ShiftWindow(Vector2 by)
    {
        Player.Position -= by;
        Player.PrevPosition -= by;
        LocalWater.Shift(-by);
        // (Shots, darts, debris and ink go on where they were: cleared, her light vanished mid-fight each time, 0.389.0.)
        foreach (var s in Shots)
        {
            s.Position -= by;
            s.Line -= by;
            s.From -= by;
            if (s.PendingObstacle is { } hit) s.PendingObstacle = (hit.From - by, hit.At - by);
        }
        foreach (var c in Clouds) c.Position -= by;
        foreach (var s in Spores) s.Position -= by;
        foreach (var p in Posts) p.At -= by;
        foreach (var poi in Map.Pois) poi.Position -= by;
        foreach (var c in Clams) c.Position -= by;
        foreach (var q in Pearls) q.Position -= by;
        foreach (var s in Shells) s.Position -= by;
        foreach (var c in Cores) c.Position -= by;
        foreach (var s in Stands) s.Position -= by;
        foreach (var r in Relics) r.Position -= by;
        if (CrabAt is { } crab) CrabAt = crab - by;
        foreach (var f in Fish) Moved(f, by);
        foreach (var f in ReefFish) Moved(f, by);
        foreach (var a in Anemones) a.Position -= by;
        foreach (var s in Schools)
        {
            s.Position -= by;
            s.Home -= by;
            s.Target -= by;
        }
        foreach (var m in Murklings)
        {
            m.Position -= by;
            m.Target -= by;
            if (m.Home is { } h) m.Home = h - by;
            if (m.Haunt is { } w) m.Haunt = w - by;
        }
        foreach (var s in MurkShots)
        {
            s.Position -= by;
            s.From -= by;
        }
        foreach (var e in Lights.All) e.Position -= by;
        foreach (var s in Specks)
        {
            s.Position -= by;
            s.Home -= by;
            for (int k = 0; k < (s.Motes?.Length ?? 0); k++) s.Motes![k].Position -= by;
        }
        foreach (var s in Springs) if (s.RouteLandmark) s.Position -= by;
        foreach (var t in DartTraps) t.Position -= by;
        foreach (var b in LightBombs) b.Position -= by;
        foreach (var c in Curtains) c.Rock = c.Rock with { Center = c.Rock.Center - by };
        foreach (var d in Darts) d.Position -= by;
        foreach (var d in Debris) d.Position -= by;
        foreach (var b in Bombs)
        {
            b.From -= by;
            b.To -= by;
        }
        ShiftSeaFeatures(by);
        ShiftSeaArena(by);
        TerrainChanged();
        DropOutside();
        ReturnLeftSpecks();
    }

    /// <summary>
    /// The fish beyond the window let go (each with its anemone's or school's), the rest re-pointed at theirs: what lies
    /// out of the window is rock to the sim, and a tile's fish come back with it (AddSeaLife).
    /// </summary>
    void DropOutside()
    {
        bool Out(Vector2 p) => p.X < 0f || p.Y < 0f || p.X > Map.Size || p.Y > Map.Size;
        foreach (var c in Curtains.Where(c => Out(c.Rock.Center)).ToList())
        {
            _rocks.Remove(c.Rock);
            Curtains.Remove(c);
        }
        DropWhere(Out);
    }

    /// <summary>The life lying where <paramref name="gone"/> says let go: fish, murklings, traps, specks, each anemone's or school's with it.</summary>
    void DropWhere(Func<Vector2, bool> gone)
    {
        Fish.RemoveAll(f => gone(f.Position));
        Murklings.RemoveAll(m => !m.Clinging && gone(m.Position));
        DartTraps.RemoveAll(t => gone(t.Position));
        foreach (var s in Specks.Where(s => gone(s.Position)).ToList())
        {
            SpeckLeft(s, gone: false);
            Lights.Remove(s.Light);
            Specks.Remove(s);
        }
        var anemones = Anemones.Select(a => gone(a.Position) ? -1 : 0).ToArray();
        var schools = Schools.Select(sc => gone(sc.Home) ? -1 : 0).ToArray();
        int n = 0;
        for (int i = 0; i < anemones.Length; i++) if (anemones[i] == 0) anemones[i] = n++;
        n = 0;
        for (int i = 0; i < schools.Length; i++) if (schools[i] == 0) schools[i] = n++;
        // (A fish leaving, freed out of a creature (Drippus Prime's swallowed), keeps to no host: it goes by where it is.)
        ReefFish.RemoveAll(f => f.Leaving != Vector2.Zero ? gone(f.Position) : f.Kind switch
        {
            ReefFishKind.Clownfish when f.Host >= 0 => anemones[f.Host] < 0,
            ReefFishKind.Chromis => schools[f.Host] < 0,
            _ => gone(f.Position),
        });
        foreach (var f in ReefFish)
            if (f.Leaving == Vector2.Zero)
                f.Host = f.Kind switch { ReefFishKind.Clownfish when f.Host >= 0 => anemones[f.Host], ReefFishKind.Chromis => schools[f.Host], _ => f.Host };
        for (int i = anemones.Length - 1; i >= 0; i--) if (anemones[i] < 0) Anemones.RemoveAt(i);
        for (int i = schools.Length - 1; i >= 0; i--) if (schools[i] < 0) Schools.RemoveAt(i);
    }

    static void Moved(PlaneSwimmer f, Vector2 by)
    {
        f.Position -= by;
        f.Home -= by;
        f.Target -= by;
    }
}
