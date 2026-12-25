using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using InkDeep.Game.Controls;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

public partial class TopDownMain
{
    MinimapView _seaMini = null!, _seaFull = null!;
    SeaChartView _seaReview = null!;
    readonly List<SVec> _minimapHostiles = new();
    readonly List<SVec> _leftLumens = new();
    SeaChart _chart = new();
    ChartRoute? _chartedRoute;
    ChartCell? _chartedCell;
    bool _chartedSecret;
    float _chartRefresh;
    bool _readingChart;
    bool _dbgChartBelow;
    (LevelId Level, ChartCell Cell)? _chartPreviewKey;
    Task<Dictionary<ChartCell, byte>>? _chartPreview;

    bool UsesSeaChart => Sea is not null || _map is { FinalArena: true };
    SVec ChartOrigin => Sea is not null ? _seaW : SVec.Zero;

    void MakeSeaChart(CanvasLayer layer)
    {
        _seaMini = new MinimapView { Visible = false };
        _seaMini.ChartView.Hostiles = _minimapHostiles;
        _seaMini.ChartView.LeftLumens = _leftLumens;
        _hudRoot.AddChild(_seaMini);
        // (0.323.0) Held Tab / Select: the minimap's own map over the whole screen (the dive chart is --map's alone).
        _seaFull = new MinimapView { Full = true, Visible = false };
        _seaFull.ChartView.Hostiles = _minimapHostiles;
        _seaFull.ChartView.LeftLumens = _leftLumens;
        _seaFull.ChartView.Beacon = true;
        layer.AddChild(_seaFull);
        _seaReview = new SeaChartView { Expanded = true, Visible = false };
        layer.AddChild(_seaReview);
        _seaReview.Changed += () => _chartRefresh = 0f;
    }

    void EnterSeaChart()
    {
        _chart = new SeaChart();
        _chartedCell = null;
        _chartedSecret = false;
        _chartedRoute = null;
        _chartRefresh = 0f;
        _chartPreviewKey = null;
        _chartPreview = null;
        _seaMini.ChartView.Chart = _seaFull.ChartView.Chart = _seaReview.Chart = _chart;
        _seaMini.SetLook(ReefLook.Of(_map.Id));
        _seaFull.SetLook(ReefLook.Of(_map.Id));
        _seaFull.Level = Sea is { Finite: { } reef } sea ? MinimapView.Reach(reef, sea.Slice) : null;
        _seaReview.BelowTerrain = null;
        _seaReview.Open(_world.Player.Position + ChartOrigin);
        SetSeaReview(false);
        if (!UsesSeaChart) return;
        _chart.Mark(_map.Start.Position + ChartOrigin, ChartPlace.Arrival);
        // (0.433.0) The Abyss's pillars are her bearings: charted from her arrival, the open dark round them not.
        _biomesTold.Clear();
        if (Sea is not { Finite: { } abyss } depth || _map.FinalArena) return;
        var rock = abyss.Contour(depth.Slice);
        foreach (var (at, radius) in abyss.Pillars(depth.Slice)) _chart.Observe(at, p => rock.At(p, opened: false) < 0f, radius + 2f);
    }

    /// <summary>The biomes of this depth whose rule she has been told (BiomeRuleView.Hint).</summary>
    readonly HashSet<Biome> _biomesTold = new();

    void SetSeaReview(bool open, bool chart = true)
    {
        if (open && !_seaReview.Visible) _seaReview.Open(_world.Player.Position + ChartOrigin);
        if (_readingChart && !open)
        {
            _fireBlocked = true;
            _diveLatched = Input.IsActionPressed(InputSetup.Dive);
            _beamLatched = Input.IsActionPressed(InputSetup.Beam);
        }
        _readingChart = open;
        _seaReview.Visible = open && chart;
        _seaFull.Visible = open && !chart;
    }

    void RestoreSeaChart(SeaChartState chart)
    {
        _chart.Load(chart);
        if (Sea is not { } sea) return;
        var by = chart.Window.Position - _seaW;
        _seaW = chart.Window.Position;
        _map.SeaOrigin = _seaW;
        _origin += new Vector2(by.X, by.Y);
        _level.SetSeaOrigin(_seaW);
        _level.Place(Vector3.Zero, _origin);
        _camera.SetWorldOrigin(_origin);
        _seaPlaced.Clear();
        foreach (var poi in _map.Pois)
            if (poi.Kind is not (PoiKind.Start or PoiKind.Exit) && !poi.RouteLandmark) _seaPlaced.Add(poi.Position + _seaW);
        _seaLife.Clear();
        const int tile = (int)ReefField.Tile;
        for (int z = (int)Math.Ceiling(_seaW.Y / tile); (z + 1) * tile <= _seaW.Y + _map.Size; z++)
        for (int x = (int)Math.Ceiling(_seaW.X / tile); (x + 1) * tile <= _seaW.X + _map.Size; x++) _seaLife.Add((x, z));
        if (sea.Arena is { } arena) _seaBossFreed = _world.SeaArenaCleared(arena.At);
        _seaSunStale = true;
    }

    void SyncSeaNavigation(float dt)
    {
        _seaMini.Visible = UsesSeaChart && !_readingChart && !_mapOverlay && !_hud.Diving;
        _hud.Minimap = UsesSeaChart ? new Rect2(_seaMini.Position, _seaMini.Size) : null;
        if (!UsesSeaChart) return;
        var origin = ChartOrigin;
        var player = _world.Player.Position + origin;
        _chart.Follow(player);
        _chartRefresh -= dt;
        var cell = ChartCell.Of(player);
        bool observed = cell != _chartedCell || _chartRefresh <= 0f || _chartedSecret != _map.SecretFound;
        if (observed)
        {
            _chartedCell = cell;
            _chartedSecret = _map.SecretFound;
            _chartRefresh = 0.35f;
            _chart.Observe(player, at => !_map.HidesOnChart(at - origin) && _world.Clear(at - origin, _world.Radius));
            MarkSeaPlaces(origin);
            _chartedRoute = _chart.Pin is { } pin ? _chart.Route(player, pin.Point.Position) : null;
        }
        var mini = _seaMini.ChartView;
        mini.MiniRange = _view.MinimapRange * 2f;
        string here = Crossover.Where(_id);
        mini.HereTitle = here;
        string region = CurrentBiomeName(player, dt);
        mini.BiomeTitle = region;
        // (Where she is stays bottom left: her habitat, her depth.)
        if (region.Length != 0) _hud.KeepTitle(region, here);
        if (!_hud.Diving && _map.BiomeAt(_world.Player.Position) is var biome && _biomesTold.Add(biome)) _hud.Tell(_map.FinalArena ? null : BiomeRuleView.Hint(biome));
        _seaReview.HereTitle = $"{here} · {region}";
        Track(mini);
        Track(_seaFull.ChartView);
        Track(_seaReview);

        void Track(SeaChartView view)
        {
            view.Player = player;
            if (_world.Player.Velocity.LengthSquared() > 0.04f) view.Heading = _world.Player.Velocity;
            view.Route = _chartedRoute;
        }
        if (Sea is { } sea && !_map.FinalArena)
        {
            var ways = Biomes.Exits(_seed, _id);
            var next = DestinationOf(-1);
            bool finite = sea.Finite is not null;
            string below = sea.Finite is { } reef && !Crossover.IsFinale(next)
                ? reef.BiomeBlendAt(sea.NearestDive(player) ?? player, sea.Slice + 1).Dominant.Name
                : DiveForecast.Destination(next);
            var destination = $"{Crossover.Where(next)} · {below}";
            _seaReview.BelowTitle = destination;
            if (_dbgChartBelow && _seaReview.Visible)
            {
                _seaReview.ShowBelow(true);
                _dbgChartBelow = false;
            }
            _seaReview.Alternate = !finite && ways.Count == 2 ? DiveForecast.Destination(ways.First(id => id != next)) : "";
            _seaReview.ForkBearing = !finite && ways.Count == 2 ? sea.ForkBearing : null;
            _seaReview.Landing = _diveLanding;
            float drop = _map.SilentApproach ? RunFinale.Drop : ReefField.Band;
            var landing = _diveLanding is { } at ? $"Landing · {SVec.Distance(player, at):0} m drift"
                : finite ? "Find a dive shaft" : "Rock below · move to open water";
            _seaReview.BelowNote = $"{drop:0} m deeper · {landing}";
            if (_seaReview.Visible && _seaReview.Below) UpdateBelowChart(next, player, finite);
        }
        else
        {
            _seaReview.BelowTitle = "";
            _seaReview.ForkBearing = null;
            _seaReview.Alternate = "";
        }
        if (_seaMini.Visible || _seaFull.Visible)
        {
            _leftLumens.Clear();
            _leftLumens.AddRange(_world.MarkedLumens());
            _minimapHostiles.Clear();
            foreach (var murkling in _world.Murklings)
                if (murkling is { Present: true, Budding: false } && (murkling is { Activated: true, Illuminated: true } || murkling.Marked > 0f))
                    _minimapHostiles.Add(murkling.Position + origin);
            if (_world.BossBattle && _world.Boss is { Stage: BossStage.Drop or BossStage.Fight } boss)
                _minimapHostiles.Add(boss.Position + origin);
            if (_seaMini.Visible) _seaMini.Refresh(_map, origin, observed);
            if (_seaFull.Visible) _seaFull.Refresh(_map, origin, observed);
        }
        if (_seaReview.Visible) _seaReview.QueueRedraw();
    }

    /// <summary>Sounding: the reef this far round her is charted at once, as far as this depth goes.</summary>
    void ChartPing(SVec at, float reach)
    {
        if (!UsesSeaChart) return;
        var origin = ChartOrigin;
        if (Sea is { Finite: { } reef } sea)
        {
            var rock = reef.Contour(sea.Slice);
            bool opened = _map.SecretFound || _map.SecretCharted;
            bool whole = reach >= ActivePearls.PingWhole;
            _chart.Observe(whole ? SVec.Zero : at + origin, p => rock.At(p, opened) < 0f, whole ? FiniteReef.FarCorner : reach);
        }
        else _chart.Observe(at + origin, p => _world.Clear(p - origin, _world.Radius), MathF.Min(reach, _map.Size));
        _chartRefresh = 0f;
    }

    void MarkSeaPlaces(SVec origin)
    {
        for (int i = 0; i < _map.Pois.Count; i++)
        {
            var poi = _map.Pois[i];
            ChartPlace? place = poi.Kind switch
            {
                PoiKind.TreasureCave => poi.RouteLandmark ? ChartPlace.GuardedPearl : ChartPlace.Treasure,
                PoiKind.ShellCache => ChartPlace.Cache, PoiKind.Shop => ChartPlace.Shop, PoiKind.Shrine => ChartPlace.Shrine,
                PoiKind.Secret when _map.SecretFound || _map.SecretCharted => ChartPlace.SecretChamber,
                PoiKind.CrabDeal => ChartPlace.Crab, _ => null,
            };
            if (place is not { } known) continue;
            var player = _world.Player.Position;
            if (!_world.Visited[i] && !_world.Revealed[i] && Sea is not null && (poi.Kind is PoiKind.TreasureCave or PoiKind.Shop or PoiKind.Shrine)
                && SVec.DistanceSquared(poi.Position, player) <= 23f * 23f && _world.LineOfSight(player, poi.Position)) _world.Revealed[i] = true;
            if (poi.RouteLandmark || _world.Visited[i] || _world.Revealed[i] || poi.Kind == PoiKind.Secret)
                _chart.Mark(poi.Position + origin, known, _world.PoiDone(i), poi.RouteLandmark && !_world.Visited[i]);
        }
        foreach (var spring in _world.Springs)
            if (spring.Found || spring.RouteLandmark) _chart.Mark(spring.Position + origin, ChartPlace.Spring, spring.Spent, !spring.Found);
        foreach (var room in _world.LightRooms)
            if (room.Found) _chart.Mark(room.Centre + origin, ChartPlace.LightRoom, room.Opened);
        foreach (var site in _world.BiomeLandmarks)
            if (site.Found) _chart.Mark(site.Position + origin, ChartPlace.HabitatSite, site.Opened, name: site.Name);
        if (Sea?.Arena is { } arena) _chart.Mark(arena.At, ChartPlace.Arena, _seaBossFreed);
        if (Sea is { Finite: not null } sea)
        {
            var player = _world.Player.Position;
            foreach (var shaft in sea.DiveSites)
            {
                var local = shaft - origin;
                if (SVec.DistanceSquared(local, player) <= 23f * 23f && _world.LineOfSight(player, local))
                    _chart.Mark(shaft, ChartPlace.Dive);
            }
        }
        if (_map.FinalArena) _chart.Mark(_world.ArenaCenter + origin, ChartPlace.Arena, _world.RunWon);
    }

    void UpdateBelowChart(LevelId next, SVec player, bool finite)
    {
        var key = (next, ChartCell.Of(!finite && Crossover.IsFinale(next) ? player : player / 4f));
        if (_chartPreviewKey != key)
        {
            _chartPreviewKey = key;
            _seaReview.BelowTerrain = null;
            var seed = _seed;
            var anchor = _diveLanding ?? player;
            var biomePlan = _requestedBiomePlan;
            _chartPreview = Task.Run(() => SampleBelow(seed, next, player, anchor, finite, biomePlan));
        }
        if (_chartPreview is not { IsCompleted: true } finished) return;
        _chartPreview = null;
        if (finished.IsCompletedSuccessfully) _seaReview.BelowTerrain = finished.Result;
        else GD.PushWarning(finished.Exception?.GetBaseException().Message ?? "The depth preview could not be read.");
    }

    static Dictionary<ChartCell, byte> SampleBelow(SeedCode seed, LevelId next, SVec player, SVec landing, bool finite, BiomeRunPlan? biomePlan)
    {
        const int span = 110;
        var map = !finite && Crossover.IsFinale(next) ? RunFinale.Arena(seed) : new LevelMap(span);
        var origin = map.FinalArena ? landing - map.Start.Position : new SVec(MathF.Floor(player.X), MathF.Floor(player.Y)) - new SVec(span / 2f);
        if (!map.FinalArena) SeaFor(seed, next, Biomes.Of(next), finite, biomePlan).Fill(map, origin);
        var cells = new Dictionary<ChartCell, byte>();
        const float reach = 48f;
        var lo = ChartCell.Of(player - new SVec(reach));
        var hi = ChartCell.Of(player + new SVec(reach));
        for (int z = lo.Z; z <= hi.Z; z++)
        for (int x = lo.X; x <= hi.X; x++)
        {
            var cell = new ChartCell(x, z);
            if (SVec.DistanceSquared(cell.Centre, player) <= reach * reach)
                cells[cell] = map.IsOpen(cell.Centre - origin) && !map.HidesSecret(cell.Centre - origin) ? SeaChart.Water : (byte)0;
        }
        return cells;
    }
}
