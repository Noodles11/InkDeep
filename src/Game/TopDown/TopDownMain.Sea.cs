using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// An open level (docs/GAME.md §5, Open levels; OpenSea): one slice of the run's reef volume, streamed tile by tile round
/// her (LevelView.Reef, a ReefStreamer: docs/STREAMING.md). The sim's map is a window onto the sea that follows her,
/// filled from the volume's density at her plane: each of her band's tiles fills its part as it arrives, and brings its
/// places, decoration and life. When she is a cell from the window's middle it moves on a cell, and the whole world with
/// it (as a dive's arrival moves it back to the origin), so no coordinate ever grows large.
/// </summary>
public partial class TopDownMain
{
    OpenSea? Sea => _levelShape?.Sea;
    static readonly StringName SecretOpenY = "reef_secret_open_y", SecretCrack = "reef_secret_crack", SecretLight = "reef_secret_light";
    bool _finiteReef = true;
    /// <summary>The window's corner in the sea (sea metres, whole cells).</summary>
    System.Numerics.Vector2 _seaW;
    /// <summary>Her band's tiles' decoration being grown on workers.</summary>
    readonly Dictionary<(int X, int Z), Task<LevelView.SeaDecor>> _seaDecor = new();
    /// <summary>Her band's tiles uploaded whose decoration is yet to be grown (at most <see cref="DecorJobs"/> at a time, the nearest first: the tiles' builds share the pool).</summary>
    readonly Dictionary<(int X, int Z), ReefTile> _seaDecorWaiting = new();
    const int DecorJobs = 2;
    /// <summary>The places come into the sim (by where they lie in the sea), and the tiles whose life has.</summary>
    readonly HashSet<System.Numerics.Vector2> _seaPlaced = new();
    readonly HashSet<(int X, int Z)> _seaLife = new();
    /// <summary>The window's sun map waits to be cast again (a tile filled its part of the window this frame).</summary>
    bool _seaSunStale;
    bool _waitingForReef;
    /// <summary>The streamer whose uploads this level hears (one across a dive).</summary>
    ReefStreamer? _seaHeard;
    /// <summary>Where she was in the sea last frame (her heading and speed for the streamer).</summary>
    System.Numerics.Vector2? _seaLast;
    /// <summary>Verification (--dbg-explore): she swims on to a far reachable water point (sea metres), another once there.</summary>
    bool _dbgExplore;
    System.Numerics.Vector2? _dbgGoal;

    /// <summary>Whether a level is an open one: any crossover template level (a boss's too: its boss waits in the sea's arena).</summary>
    static bool OpenLevel(SeedCode seed, LevelId id, bool finiteReef) =>
        !id.Haven && (finiteReef && !_dbgClosed || !Crossover.IsFinale(id)
            && (Crossover.IsApproach(id) || !_dbgClosed && LevelPlan.For(seed, id).Templated));

    /// <summary>
    /// Which slice of the run's one reef a depth is (ReefField's y): one step down for each depth from the run's start,
    /// so a depth's reef is the one above's, a band deeper.
    /// </summary>
    static int SliceOf(LevelId id) => Crossover.DepthOf(id);

    static OpenSea SeaFor(SeedCode seed, LevelId id, Biome biome, bool finiteReef, BiomeRunPlan? biomePlan)
    {
        var finite = finiteReef && !_dbgClosed
            ? biomePlan?.Rebuild(seed.Value) ?? NewBiomeReef(seed.Value)
            : null;
        bool silent = finite is null && Crossover.IsApproach(id);
        return new OpenSea(new RunStreams(seed).TopDown(id, 0, "open sea").NextU64(), biome, reef: seed.Value, slice: SliceOf(id),
            arena: finite is null && !silent, barren: silent || Crossover.IsFinale(id), finite: finite);
    }

    /// <summary>
    /// An open level made: its sea (seeded by the run and the level), her start (the reachable water nearest where she
    /// dived, or the sea's middle) and the sim's window round it, filled from the field. Pure: any thread.
    /// </summary>
    /// <param name="luck">Her luck (LevelMap.Luck: a light spring's pool, the bubble vaults' density).</param>
    static LevelShape SeaShape(SeedCode seed, LevelId id, float luck, SVec? at, bool finiteReef, BiomeRunPlan? biomePlan)
    {
        id = Crossover.Normalize(id);
        var plan = LevelPlan.For(seed, id);
        // (Its reef the run's one volume, this level's slice of it: dived into at a spot, the level below lies under it.)
        var sea = SeaFor(seed, id, plan.Biome, finiteReef, biomePlan);
        bool silent = sea.Finite is null && Crossover.IsApproach(id);
        var start = sea.Start(at ?? sea.Finite?.Start(sea.Slice) ?? new SVec(OpenSea.Cell / 2f));
        var boss = sea.BossCenter;
        var w = WindowFor(boss ?? start);
        var exit = boss ?? (sea.DiveSites.Count > 0 ? sea.DiveSites[0] : start);
        var map = new LevelMap
        {
            Seed = seed.Value, Id = id, Templated = true, Biome = sea.BiomeAt(start), Menace = plan.Menace,
            AreaScale = plan.AreaScale, SilentApproach = silent, Luck = luck, FinalArena = boss.HasValue, HasBoss = boss.HasValue,
        };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start - w, Radius = 6f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = exit - w, Radius = boss.HasValue ? RunFinale.Radius : 6f });
        sea.Fill(map, w);
        var routes = map.Barren ? System.Array.Empty<SeaRoute>() : SeaRoutes.Choose(map, w, start - w, sea.Seed,
            sea.Places.In(w, w + new SVec(map.Size)), sea.Arena,
            // (A reef level's lies in its own bay: FiniteReef.SetPlaces, 0.432.0.)
            sea.Finite is null && PlaceRules.HasCrabDeal(sea.ReefSeed, sea.Slice),
            // (A reef level keeps its own pearl clam; now and then, likelier with luck, a guarded second: 0.263.0.)
            guardedPearl: sea.Finite is null || !boss.HasValue && InkDeep.Core.Items.LuckTuning.SecondClam(sea.Seed, sea.Slice, luck),
            spring: sea.Finite?.Well(sea.Slice)?.At);
        return new LevelShape { Map = map, Sea = sea, SeaOrigin = w, SeaArrival = new SeaPoint(start), SeaRoutes = routes };
    }

    /// <summary>How far past the window an open level's sun map reaches on every side (SunMap.Wide).</summary>
    const int SunMargin = 2 * (int)OpenSea.Cell;

    /// <summary>Her band's tile at (x, z), if streamed.</summary>
    ReefTile? HerTile(int x, int z) => Sea is { } sea ? _level.Reef?.TileAt(x, z, sea.Slice) : null;

    /// <summary>
    /// The sea round the window, SunMargin past it on every side, from the tiles streamed there (SunMap.Wide): the tiles
    /// looked up here (the streamer is the main thread's), the map filled on the sun cast's worker.
    /// </summary>
    (System.Func<LevelMap> Map, float Margin) WideSea()
    {
        var sea = Sea!;
        var corner = _seaW - new System.Numerics.Vector2(SunMargin);
        const int Size = LevelMap.Seeded + 2 * SunMargin, Tile = (int)ReefField.Tile;
        var tiles = new Dictionary<(int, int), ReefTile?>();
        for (int z = Mathf.FloorToInt(corner.Y / Tile); z <= Mathf.FloorToInt((corner.Y + Size) / Tile); z++)
        for (int x = Mathf.FloorToInt(corner.X / Tile); x <= Mathf.FloorToInt((corner.X + Size) / Tile); x++)
            tiles[(x, z)] = HerTile(x, z);
        return (() =>
        {
            var wide = new LevelMap(Size);
            sea.Fill(wide, corner, tiles: (x, z) => tiles.GetValueOrDefault((x, z)));
            return wide;
        }, SunMargin);
    }

    /// <summary>The window round a point: its corner a whole number of cells, the point within a cell of its middle.</summary>
    static System.Numerics.Vector2 WindowFor(System.Numerics.Vector2 at)
    {
        float half = LevelMap.Seeded / 2f;
        return new System.Numerics.Vector2(Mathf.Round((at.X - half) / OpenSea.Cell) * OpenSea.Cell, Mathf.Round((at.Y - half) / OpenSea.Cell) * OpenSea.Cell);
    }

    /// <summary>An open level entered: its reef streamed from its slice (the tiles kept from the level above, if she dived).</summary>
    void EnterSea()
    {
        EnterBiomeVisuals(Sea?.Finite?.Layout);
        RenderingServer.GlobalShaderParameterSet(SecretOpenY, -1000f);
        RenderingServer.GlobalShaderParameterSet(SecretLight, 0f);
        _seaDecor.Clear();
        _seaDecorWaiting.Clear();
        // (A dive's: what was being grown for this level's band during the sweep is this level's now.)
        foreach (var (key, task) in _belowDecor) _seaDecor[key] = task;
        _belowDecor.Clear();
        _seaLife.Clear();
        _seaPlaced.Clear();
        _seaLast = null;
        _seaSunStale = false;
        _waitingForReef = false;
        _dbgGoal = null;
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_rim"), Sea is null ? 1f : 0f);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_volume"), Sea is null ? 0f : 1f);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_view"), new Vector2(ReefStreamer.ViewBelow, ReefStreamer.ViewAbove));
        InkDeep.Game.Fx.SunMap.Wide = Sea is null ? null : WideSea;
        if (_levelShape is not { Sea: { } sea } shape || _level.Reef is not { } reef) return;
        _seaW = shape.SeaOrigin;
        _seaBossFreed = false;
        // (Its slice's arena and the next's, which a dive's landing keeps out of, made on a worker if not yet: the first
        // CanDive does not wait on them. (A level loaded directly makes its own in SeaShape's Start, as part of its load.))
        if (!shape.Map.Barren && sea.Finite is null) _ = Task.Run(() =>
        {
            InkDeep.Core.Gen.TopDown.ReefPlaces.ArenaOf((long)sea.ReefSeed, sea.Slice, sea.Cutoff);
            InkDeep.Core.Gen.TopDown.ReefPlaces.ArenaOf((long)sea.ReefSeed, sea.Slice + 1, sea.Cutoff);
        });
        reef.Perf = _perf;
        // (Its places' nudges on the bands round its plane, the one under it too (they reach the plane it shares with her
        // band): read when a tile is built, on its worker.)
        reef.Reset((long)sea.ReefSeed, sea.Cutoff, (x0, z0, band) =>
            System.Math.Abs(band - sea.Slice) <= 1 ? sea.Nudges(x0, z0, 1) : System.Array.Empty<ReefField.Nudge>(), sea.Slice, sea.Finite);
        _waitingForReef = !reef.HasTiles;
        if (_waitingForReef && !_splash.Visible && !_booting) _blackout.Set(1f, loading: true);
        if (LevelView.DrawStreamedDecor && sea.Finite is not null && !shape.Map.Barren)
            foreach (var tile in reef.Tiles.Where(tile => tile.Band == sea.Slice && !reef.HasDecor(tile) && !_seaDecor.ContainsKey((tile.X, tile.Z))))
                _seaDecorWaiting[(tile.X, tile.Z)] = tile;
        if (_seaHeard != reef)
        {
            reef.Uploaded += TileUploaded;
            _seaHeard = reef;
        }
        // (Its sun map cast wide at once, past the window.)
        InkDeep.Game.Fx.SunMap.Shifted(_map, InkDeep.Game.Fx.SunLight.Direction, Vector3.Zero);
    }

    /// <summary>A tile streamed in: one of her band's fills its part of the window, brings its places (if not yet in), and its decoration is grown.</summary>
    void TileUploaded(ReefTile tile)
    {
        if (Sea is not { } sea || tile.Band != sea.Slice || _diving) return;
        var (min, max) = TileRect(tile);
        if (!_map.Barren) Timed("tile places", () =>
        {
            AddSeaPlacesIn(sea, min, max);
        });
        if (LevelView.DrawStreamedDecor && !_map.Barren && !_seaDecor.ContainsKey((tile.X, tile.Z))) _seaDecorWaiting[(tile.X, tile.Z)] = tile;
        if (max.X - _seaW.X > 0f && max.Y - _seaW.Y > 0f && min.X - _seaW.X < LevelMap.Seeded && min.Y - _seaW.Y < LevelMap.Seeded)
        {
            Timed("tile Fill", () => sea.Fill(_map, _seaW, tile));
            _world.TerrainChanged();
            // (Its sun's shade cast again once, at the end of the frame's StepSea: two tiles may come in a frame.)
            _seaSunStale = true;
        }
    }

    static (System.Numerics.Vector2 Min, System.Numerics.Vector2 Max) TileRect(ReefTile t)
    {
        var min = new System.Numerics.Vector2(t.X, t.Z) * ReefField.Tile;
        return (min, min + new System.Numerics.Vector2(ReefField.Tile));
    }

    /// <summary>Once a frame on an open level: the reef streamed round her, one tile's decoration shown, the window moved on.</summary>
    void StepSea()
    {
        if (Sea is not { } sea || _level.Reef is not { } reef) return;
        var her = _world.Player.Position;
        var inSea = her + _seaW;
        reef.ReducedParallax = _view.ReducedMotion;
        float dt = (float)GetProcessDeltaTime();
        var moved = _seaLast is { } last && dt > 0f ? (inSea - last) / dt : System.Numerics.Vector2.Zero;
        _seaLast = inSea;
        float speed = moved.Length();
        // (The camera's half view on her plane: its height up and down the screen, its width across.)
        float tall = CameraRig.ViewHeight(_camera.Camera, _camera.Camera.GlobalPosition.DistanceTo(_bell.GlobalPosition)) * 0.5f;
        float wide = tall * GetViewport().GetVisibleRect().Size.Aspect();
        float tilt = CameraRig.Tilt;
        var view = new Vector2(wide, tall / Mathf.Sin(Mathf.DegToRad(tilt)));
        float next = _world.Options.LumenGrowth && _world.Options.LumenSize
            ? LumenTuning.CameraScale(_world.Player.Hp + LumenTuning.CameraStep * LumenTuning.Hp) : 1f;
        float zoomAhead = Mathf.Max(1f, next / _camera.TrackedBodyScale);
        var reserve = view * zoomAhead;
        Timed("reef Step", () => reef.Step(inSea, speed > 0.1f ? moved / speed : System.Numerics.Vector2.Zero, speed, view, reserve, _world.BodyScale));
        SetReefGlobals();
        if (_diving) return;
        // Decoration grown on workers, a few tiles at a time, the nearest to her first.
        while (_seaDecorWaiting.Count > 0 && _seaDecor.Values.Count(t => !t.IsCompleted) < DecorJobs)
        {
            var (key, waiting) = _seaDecorWaiting.MinBy(w => (new System.Numerics.Vector2(w.Key.X + 0.5f, w.Key.Z + 0.5f) * ReefField.Tile - inSea).LengthSquared());
            _seaDecorWaiting.Remove(key);
            _seaDecor[key] = Task.Run(() => LevelView.GrowSeaDecor(sea, waiting));
        }
        // One tile's decoration a frame, once grown.
        foreach (var (key, task) in _seaDecor)
        {
            if (!task.IsCompleted) continue;
            if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
            // (A failed one shown bare: the loading cover and her landing wait on every tile in view having its decoration.)
            var decor = task.IsFaulted ? new LevelView.SeaDecor(new(), new()) : task.Result;
            if (reef.TileAt(key.X, key.Z, sea.Slice) is { } tile)
                Timed("ShowTileDecor", () => _level.ShowTileDecor(tile, decor, _props.Build(decor.Props)));
            _seaDecor.Remove(key);
            break;
        }
        if ((_dbgExplore || _autopilot && _autoDive && sea.Finite is not null && !_map.FinalArena)
            && (_route.Count == 0 || _routeProgress >= _route.Count - 3) && _frame % 15 == 0) Timed("Explore", () => Explore(sea));
        if (_world.HasArena && _world.Boss is { Freed: true }) _seaBossFreed = true;
        // The window moves on a cell once she is a cell from its middle; never while she fights in the arena (the boss's
        // fight, its ink and its brood all hold to the window).
        var off = her - new System.Numerics.Vector2(LevelMap.Seeded / 2f);
        int dx = off.X > OpenSea.Cell ? 1 : off.X < -OpenSea.Cell ? -1 : 0, dy = off.Y > OpenSea.Cell ? 1 : off.Y < -OpenSea.Cell ? -1 : 0;
        bool fighting = _world.BossBattle && System.Numerics.Vector2.Distance(her, _world.ArenaCenter) < _world.ArenaRadius + 6f;
        if ((dx != 0 || dy != 0) && !fighting && !_map.FinalArena) ShiftSea(new System.Numerics.Vector2(dx, dy) * OpenSea.Cell);
        if (_seaSunStale) Timed("tile SunMap", () => InkDeep.Game.Fx.SunMap.Shifted(_map, InkDeep.Game.Fx.SunLight.Direction, Vector3.Zero));
        _seaSunStale = false;
    }

    /// <summary>Keeps the loading cover on a fresh sea until its visible bands are meshed.</summary>
    bool AwaitSeaView()
    {
        if (!_waitingForReef) return false;
        // (Its band's decoration in too, so the level is not seen bare and then filling in.)
        bool waiting = _level.Reef is { } reef && (!reef.ViewReady || !_map.Barren && Sea is { } sea && !reef.DecorReady(sea.Slice));
        if (!waiting && _chartedCell is null && UsesSeaChart)
        {
            // Give the minimap's SubViewport a frame to draw before the cover comes off.
            SyncSeaNavigation(0f);
            waiting = true;
        }
        if (waiting)
        {
            if (!_splash.Visible) _blackout.Set(1f, loading: true);
            return true;
        }
        _waitingForReef = false;
        if (!_splash.Visible && (!_arriving || !_arriveBlack)) _blackout.Set(0f, loading: false);
        return false;
    }

    /// <summary>The reef volume's globals (level_frame): on for an open level, her plane, her, the camera's back axis.</summary>
    void SetReefGlobals()
    {
        SyncBiomeVisuals(_level.Reef?.Depth ?? 0f);
        _camera.SetReefPlane(_level.Position.Y + LevelMap.SwimBand);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_player"), _bell.GlobalPosition);
        RenderingServer.GlobalShaderParameterSet(InkDeep.Game.Fx.SN.Of("reef_camera_back"), _camera.Camera.GlobalBasis.Z);
        float openedAt = _map.SecretFound ? _level.Position.Y + LevelMap.SwimBand + (_level.Reef?.Depth ?? 0f) : -1000f;
        RenderingServer.GlobalShaderParameterSet(SecretOpenY, openedAt);
        if (_level.Reef is { } reef) reef.SecretCoverY = openedAt;
        float crackLight = 0f;
        // (Far off, the crack lies out of all reach: its break in the rock's line is drawn wherever it points, 0.288.0.)
        var crack = new Vector4(1e6f, 1e6f, 1f, 0f);
        if (!_diving && _map.SecretChamber is { } chamber)
        {
            var at = chamber.Outside - _seaW;
            if (InWindow(at, 0f) && SVec.DistanceSquared(at, _world.Player.Position) < 52f * 52f)
            {
                crackLight = _world.SecretCrackLight();
                crack = new Vector4(at.X, at.Y, chamber.Inward.X, chamber.Inward.Y);
            }
        }
        RenderingServer.GlobalShaderParameterSet(SecretCrack, crack);
        RenderingServer.GlobalShaderParameterSet(SecretLight, crackLight);
    }

    /// <summary>The places and life of the window come into the sim with the level, once its sim is made (its tiles' decoration as they stream in).</summary>
    async Task AddSeaPlaces()
    {
        if (Sea is not { } sea || _map.Barren) return;
        // (The arena first: the places' life and light features keep out of it.)
        SyncSeaArena(entering: true);
        await Breathe();
        foreach (var route in _levelShape!.SeaRoutes) _world.AddSeaRoute(route, _seaW);
        AddSeaPlacesIn(sea, _seaW, _seaW + new SVec(LevelMap.Seeded));
        await Breathe();
        await AddingSeaLife(moved: false, entering: true);
        _world.PlaceStartingMurklings();
    }

    void AddSeaPlacesIn(OpenSea sea, SVec min, SVec max)
    {
        foreach (var place in sea.Places.In(min, max))
            if (place.Kind != PoiKind.Secret && _seaPlaced.Add(place.At))
                _world.AddSeaPlace(place.Kind, place.At - _seaW, place.At, facing: place.Facing);
    }

    /// <summary>Each tile of the sea lying whole in the window, its life not yet come in: its fish (PlaneWorld.AddSeaLife).</summary>
    /// <param name="entering">The level is being entered: the views EnterLevel shows itself after are left to it (shown twice was a hitch).</param>
    void AddSeaLife(bool moved = false, bool entering = false) => Done(AddingSeaLife(moved, entering));

    /// <summary>AddSeaLife, a tile a piece while she dives in (Breathe).</summary>
    async Task AddingSeaLife(bool moved, bool entering)
    {
        if (Sea is not { } sea || _map.Barren) return;
        bool added = moved;
        const int Tile = (int)ReefField.Tile;
        int x0 = (int)Mathf.Floor(_seaW.X / Tile) - 1, z0 = (int)Mathf.Floor(_seaW.Y / Tile) - 1;
        // (Out of the window altogether, a tile's fish are gone from the sim: they come back with it.)
        _seaLife.RemoveWhere(k => (k.X + 1) * Tile <= _seaW.X || (k.Z + 1) * Tile <= _seaW.Y || k.X * Tile >= _seaW.X + LevelMap.Seeded || k.Z * Tile >= _seaW.Y + LevelMap.Seeded);
        for (int z = z0; z <= z0 + LevelMap.Seeded / Tile + 2; z++)
        for (int x = x0; x <= x0 + LevelMap.Seeded / Tile + 2; x++)
        {
            var inSea = new System.Numerics.Vector2(x, z) * Tile;
            var min = inSea - _seaW;
            var max = min + new System.Numerics.Vector2(Tile);
            if (min.X < 0f || min.Y < 0f || max.X > LevelMap.Seeded || max.Y > LevelMap.Seeded || !_seaLife.Add((x, z))) continue;
            var place = sea.Places.In(inSea, inSea + new System.Numerics.Vector2(Tile)).Select(p => (System.Numerics.Vector2?)(p.At - _seaW)).FirstOrDefault();
            _world.AddSeaLife(min, max, inSea, place);
            added = true;
            await Breathe();
        }
        // (The light features' views are drawn where they lie: shown again as they come, go and move.)
        if (!added || _opticWalls is null) return;
        _chargeStones.Show(_world);
        _hazards.ShowCurtains(_world);
        if (entering) return;
        _opticWalls.Show(_world);
        _flora.Show(_world, spread: moved);
        _pockets.Clear();
        _fauna.Clear();
        _springs.Show(_world);
        _vases.Show(_world);
        _vaults.Show(_world);
        _seals.Show(_world, _level);
    }

    /// <summary>The window moved on by <paramref name="by"/> (sea metres): the sim's map refilled (from the tiles there), she and the whole world moved back by as much.</summary>
    void ShiftSea(System.Numerics.Vector2 by)
    {
        // (She left a fight under way: it is forgotten, the boss fresh when its arena comes back.)
        if (_world.BossBattle) DropSeaArena();
        _seaW += by;
        SyncBiomeVisuals(_level.Reef?.Depth ?? 0f);
        Timed("shift Fill", () => Sea!.Shift(_map, _seaW, by, tiles: HerTile));
        Timed("shift ShiftWindow", () => _world.ShiftWindow(by));
        _level.ShiftSeaSeal(by);
        for (int i = 0; i < _route.Count; i++) _route[i] -= by;
        var shift = new Vector3(-by.X, 0f, -by.Y);
        _origin += new Vector2(by.X, by.Y);
        _camera.Shift(shift);
        _camera.SetWorldOrigin(_origin);
        _bell.Shift(shift);
        _blight.Shift(shift);
        _damage.Shift(by);
        _combat.Shift(by);
        _springs.Shift(by);
        _specks.Shift(by);
        Timed("shift Place", () => _level.Place(Vector3.Zero, _origin));
        _level.SetSeaOrigin(_seaW);
        Timed("shift SunMap", () => InkDeep.Game.Fx.SunMap.Shifted(_map, InkDeep.Game.Fx.SunLight.Direction, new Vector3(by.X, 0f, by.Y)));
        _seaSunStale = false;
        SyncSeaArena();
        if (Sea is { Finite: not null } finite) AddSeaPlacesIn(finite, _seaW, _seaW + new SVec(LevelMap.Seeded));
        Timed("shift AddSeaLife", () => AddSeaLife(moved: true));
    }

    /// <summary>
    /// --dbg-explore: on to a reachable water point 60–120 m away (ReefPlaces.Reachable), routed through the window toward
    /// it, a new one once she is near; --dbg-arena: on to the boss arena's door, its seal opened there, and in (on as
    /// --dbg-explore once its boss is freed).
    /// </summary>
    void Explore(OpenSea sea)
    {
        var her = _world.Player.Position;
        var inSea = her + _seaW;
        bool toArena = _dbgArena && !_seaBossFreed && sea.Arena is not null;
        bool toShaft = _autoDive && sea.Finite is not null && sea.DiveSites.Count > 0;
        if (toArena && sea.Arena is { } arena)
        {
            var seal = _world.Seals.FirstOrDefault(s => s.Kind == SealKind.Boss);
            if (seal is { Open: false, Barred: false } && System.Numerics.Vector2.Distance(inSea, arena.Outside) < 6f)
            {
                for (int hit = 0; hit < 64 && !seal.Open; hit++) _world.DebugStrikeSeal(seal);
                _level.Slide(seal.Rock.Center);
                foreach (var e in _world.Events) _seals.OnEvent(_world, e);
            }
            _dbgGoal = seal is { Open: true } ? arena.At : arena.Outside;
        }
        else if (toShaft) _dbgGoal = sea.NearestDive(inSea);
        else if (_dbgGoal is not { } g || System.Numerics.Vector2.Distance(g, inSea) < 12f)
        {
            var rng = new InkDeep.Core.Rng((ulong)_frame * 7919UL + 17UL);
            float a = rng.Range(0f, Mathf.Tau), r = rng.Range(60f, 120f);
            var toward = inSea + new SVec(Mathf.Cos(a), Mathf.Sin(a)) * r;
            _dbgGoal = sea.Finite is not null ? sea.NearestDive(toward) ?? sea.BossCenter
                : InkDeep.Core.Gen.TopDown.ReefPlaces.Reachable(toward, (long)sea.ReefSeed, sea.Slice, sea.Cutoff, 24);
            if (_dbgGoal is null) return;
        }
        if (_dbgGoal is not { } target) return;
        var goal = target - _seaW;
        if ((toArena || toShaft) && InWindow(goal, 2f))
        {
            _route = LevelValidator.ShortestPath(_map, her, goal, clearance: 0.8f);
            _routeProgress = 0;
            if (_route.Count > 0 || toArena) return;
        }
        // (The window's water she can reach (a flood from her) nearest the goal; a new goal if that is where she is.)
        int n = _map.Samples, from = (int)her.Y * n + (int)her.X;
        var seen = new bool[n * n];
        var queue = new Queue<int>();
        if (from >= 0 && from < seen.Length) { seen[from] = true; queue.Enqueue(from); }
        int best = from;
        float bestD = float.MaxValue;
        while (queue.Count > 0)
        {
            int k = queue.Dequeue();
            var p = new System.Numerics.Vector2(k % n, k / n);
            float d = System.Numerics.Vector2.Distance(p, goal);
            if (d < bestD) (bestD, best) = (d, k);
            foreach (int o in new[] { k - 1, k + 1, k - n, k + n })
                if (o >= 0 && o < seen.Length && !seen[o] && o % n is > 1 and < LevelMap.Seeded - 2 && o / n is > 1 and < LevelMap.Seeded - 2 && _map.Heights[o] < 0f)
                {
                    seen[o] = true;
                    queue.Enqueue(o);
                }
        }
        var spot = new System.Numerics.Vector2(best % n + 0.5f, best / n + 0.5f);
        if (System.Numerics.Vector2.Distance(spot, her) > 4f)
        {
            var route = LevelValidator.ShortestPath(_map, her, spot, clearance: 0.8f);
            if (route.Count >= 3)
            {
                _route = route;
                _routeProgress = 0;
                return;
            }
        }
        _dbgGoal = null;
    }

    /// <summary>Verification (--dbg-arena): she swims to the boss arena, opens its seal and goes in (Explore).</summary>
    bool _dbgArena;
    bool _dbgElite;

    /// <summary>Verification (--elite): four elite murklings round her, with one to four modifiers.</summary>
    void DebugElites()
    {
        _dbgElite = false;
        var mods = new[] { EliteMod.Armoured, EliteMod.Cruel | EliteMod.Tiny, EliteMod.Swift | EliteMod.Shaded | EliteMod.Leech,
            EliteMod.Vengeful | EliteMod.Regrowing | EliteMod.Splitting | EliteMod.Spiteful };
        for (int i = 0; i < mods.Length; i++)
        {
            float a = i * Mathf.Tau / mods.Length + 0.4f;
            var at = _world.Player.Position + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.2f;
            var m = _world.DebugBud(at, prime: false);
            m.Bud = 0f;
            _world.MakeElite(m, mods[i]);
        }
    }
    /// <summary>Verification (--dormant): two sleeping Murklings 7 m to either side of her, out of her glow (their lumen
    /// cloud disguise, 0.359.0).</summary>
    bool _dbgDormant;

    void DebugDormant()
    {
        _dbgDormant = false;
        foreach (float side in new[] { -1f, 1f })
        {
            var m = _world.DebugBud(_world.Player.Position + new System.Numerics.Vector2(7f * side, -1f), prime: false);
            m.Bud = 0f;
        }
    }
    /// <summary>Verification (--dbg-closed): every level a template level, as before open levels (to compare their look).</summary>
    static bool _dbgClosed;

    // ───────────────────────── its boss arena ─────────────────────────

    /// <summary>This level's arena's boss was freed (it never comes back while the level lasts; its arrow goes).</summary>
    bool _seaBossFreed;

    /// <summary>Whether a window point lies at least <paramref name="margin"/> inside the window.</summary>
    static bool InWindow(System.Numerics.Vector2 p, float margin) =>
        p.X >= margin && p.Y >= margin && p.X <= LevelMap.Seeded - margin && p.Y <= LevelMap.Seeded - margin;

    /// <summary>
    /// The level's boss arena in the sim while it is in the window: it comes in (its boss, its seal, the seal's wall drawn)
    /// once its disc and its door's seal lie inside the window, and goes once its middle has left it.
    /// </summary>
    /// <param name="entering">The level is being entered: EnterLevel shows the boss and the seals itself.</param>
    void SyncSeaArena(bool entering = false)
    {
        if (Sea?.Arena is not { } arena) return;
        var at = arena.At - _seaW;
        // (A finite reef's arena has no door to break: open to her from the first, its boss coming as she enters, 0.288.0.)
        WeakRock? seal = null;
        if (Sea.Finite is null)
        {
            var inSea = InkDeep.Core.Gen.TopDown.ReefPlaces.SealOf(arena);
            seal = inSea with { Center = inSea.Center - _seaW };
        }
        if (_world.HasArena)
        {
            if (!InWindow(at, 0f)) DropSeaArena();
            else StampSeaSeal(_world.Seals.FirstOrDefault(s => s.Kind == SealKind.Boss)?.Rock);
            return;
        }
        // (Never shut on her: while she is in its door or inside its seal's line (she can swim in while it is out of the
        // sim, its seal out of the window), it waits for a later move of the window.)
        var her = _world.Player.Position;
        if (_seaBossFreed || !InWindow(at, arena.Radius)) return;
        if (seal is { } wall && (!InWindow(wall.Center, wall.Radius + wall.Thick + 2f) || wall.Contains(her, 1.5f)
            || System.Numerics.Vector2.Distance(her, at) < System.Numerics.Vector2.Distance(wall.Center, at) + wall.Thick + 1.5f)) return;
        // (Its boss the depth's, as a boss level's, but varied by the level: a depth's levels meet different ones.)
        var spec = DebugBossSpec() ?? InkDeep.Core.Bosses.BossRoster.For(_map.Seed ^ ((ulong)_id.Level * 0x9E3779B97F4A7C15UL), _id.Cycle,
            System.Math.Max(1, _id.Depth), biome: _map.Biome);
        _world.AddSeaArena(at, arena.Radius, seal, arena.At, spec);
        if (!_world.HasArena) return;
        StampSeaSeal(seal);
        if (seal is { } door) _level.AddSeaSeal(_map, door, _seaW);
        if (_bossHp is { } hp && _world.Boss is { } boss) boss.Hp = hp;
        if (entering) return;
        _boss.Show(_world);
        _seals.Show(_world, _level);
    }

    /// <summary>The arena gone from the sim (left the window, or left mid-fight): its boss, its seal and its wall.</summary>
    void DropSeaArena()
    {
        if (!_world.HasArena) return;
        _world.RemoveSeaArena();
        StampSeaSeal(null);
        _level.RemoveSeaSeal();
        _boss.Show(_world);
        _seals.Show(_world, _level);
    }

    /// <summary>
    /// The arena's seal stood in the window's map as a sealed wall where it shuts water (LevelMap.Sealed: the heights its
    /// wall and carving are made from), with what stands either side of its gate once open (SealedOpen).
    /// </summary>
    void StampSeaSeal(WeakRock? rock)
    {
        System.Array.Fill(_map.Sealed, float.NaN);
        System.Array.Fill(_map.SealedOpen, float.NaN);
        if (rock is not { } r) return;
        int n = _map.Samples, reach = (int)(r.Radius + r.Thick) + 2;
        for (int y = System.Math.Max(0, (int)r.Center.Y - reach); y <= System.Math.Min(n - 1, (int)r.Center.Y + reach); y++)
        for (int x = System.Math.Max(0, (int)r.Center.X - reach); x <= System.Math.Min(n - 1, (int)r.Center.X + reach); x++)
        {
            var p = new System.Numerics.Vector2(x, y);
            if (!r.Contains(p) || _map.Heights[y * n + x] >= OpenSea.Top) continue;
            _map.Sealed[y * n + x] = OpenSea.Top;
            if (r.Gate < r.Radius && System.MathF.Abs(System.Numerics.Vector2.Dot(p - r.Center, r.Across)) > r.Gate) _map.SealedOpen[y * n + x] = OpenSea.Top;
        }
    }
}
