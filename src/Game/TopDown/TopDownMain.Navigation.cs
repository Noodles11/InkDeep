using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Game.Controls;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class TopDownMain
{
    SeaChartView _seaMini = null!, _seaReview = null!;
    SeaChart _chart = new();
    ChartRoute? _chartedRoute;
    Node3D? _seaLandmarks;
    ChartCell? _chartedCell;
    float _chartRefresh;
    bool _readingChart;
    bool _dbgChartBelow;
    string _chartAid = "";
    (LevelId Level, ChartCell Cell)? _chartPreviewKey;
    Task<Dictionary<ChartCell, byte>>? _chartPreview;

    bool UsesSeaChart => Sea is not null || _map is { FinalArena: true };
    SVec ChartOrigin => Sea is not null ? _seaW : SVec.Zero;

    void MakeSeaChart(CanvasLayer layer)
    {
        _seaMini = new SeaChartView { Visible = false };
        _hudRoot.AddChild(_seaMini);
        _seaReview = new SeaChartView { Expanded = true, Visible = false };
        layer.AddChild(_seaReview);
        _seaReview.Changed += () => _chartRefresh = 0f;
    }

    void EnterSeaChart()
    {
        _chart = new SeaChart();
        _chartedCell = null;
        _chartedRoute = null;
        _chartRefresh = 0f;
        _chartAid = "";
        _chartPreviewKey = null;
        _chartPreview = null;
        _seaMini.Chart = _seaReview.Chart = _chart;
        _seaReview.BelowTerrain = null;
        _seaReview.Open(_world.Player.Position + ChartOrigin);
        SetSeaReview(false);
        if (!UsesSeaChart) return;
        _chart.Mark(_map.Start.Position + ChartOrigin, ChartPlace.Arrival);
    }

    void SetSeaReview(bool open)
    {
        if (open && !_seaReview.Visible) _seaReview.Open(_world.Player.Position + ChartOrigin);
        if (_readingChart && !open)
        {
            _fireBlocked = true;
            _diveLatched = Input.IsActionPressed(InputSetup.Dive);
            _beamLatched = Input.IsActionPressed(InputSetup.Beam);
        }
        _readingChart = open;
        _seaReview.Visible = open;
    }

    void MoveSeaLandmarks()
    {
        if (IsInstanceValid(_seaLandmarks)) _seaLandmarks!.Position = new Vector3(-_seaW.X, 0f, -_seaW.Y);
    }

    void ShowSeaLandmarks()
    {
        _seaLandmarks = null;
        if (_levelShape is not { SeaRoutes.Count: > 0 } shape) return;
        var parts = new List<BiomePropView.Part>();
        foreach (var route in shape.SeaRoutes)
        {
            var here = new Vector3(route.At.X, route.Floor, route.At.Y);
            if (route.Kind == SeaRouteKind.GuardedPearl)
            {
                var mast = here + new Vector3(1.7f, 0f, -1.6f);
                parts.Add(new("mast", new Transform3D(new Basis(Vector3.Forward, 0.26f), mast + Vector3.Up * 2.8f)));
                parts.Add(new("yard", new Transform3D(new Basis(Vector3.Forward, 1.34f), mast + Vector3.Up * 3.9f)));
                parts.Add(new("keel", new Transform3D(new Basis(Vector3.Up, 0.45f), mast + Vector3.Up * 0.25f)));
            }
            else
            {
                var arch = here + new Vector3(0f, 0f, -2f);
                parts.Add(new("broken-arch", new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.8f), arch)));
            }
        }
        _seaLandmarks = _props.Build(parts);
        _props.AddChild(_seaLandmarks);
        MoveSeaLandmarks();
    }

    void RestoreSeaChart(SeaChartState chart)
    {
        _chart.Load(chart);
        if (Sea is not { } sea) return;
        var by = chart.Window.Position - _seaW;
        _seaW = chart.Window.Position;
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
        _seaMini.Visible = UsesSeaChart && !_readingChart && !_hud.Diving;
        if (!UsesSeaChart) { _hud.Forecast = null; return; }
        var origin = ChartOrigin;
        var player = _world.Player.Position + origin;
        _chart.Follow(player);
        _chartRefresh -= dt;
        var cell = ChartCell.Of(player);
        if (cell != _chartedCell || _chartRefresh <= 0f)
        {
            _chartedCell = cell;
            _chartRefresh = 0.35f;
            _chart.Observe(player, at => _world.Clear(at - origin, _world.Radius));
            MarkSeaPlaces(origin);
            _chartedRoute = _chart.Pin is { } pin ? _chart.Route(player, pin.Point.Position) : null;
            _chartAid = DiveForecast.LowLight(_world.Player.Hp, _world.Run.MaxHp) && !_map.Barren ? Resupply(player, origin) : "";
        }
        _seaMini.MiniRange = _view.MinimapRange * 2f;
        string here = Crossover.Where(_id);
        _seaMini.HereTitle = here;
        _seaReview.HereTitle = $"{here} · {DiveForecast.Destination(_id)}";
        Track(_seaMini);
        Track(_seaReview);

        void Track(SeaChartView view)
        {
            view.Player = player;
            if (_world.Player.Velocity.LengthSquared() > 0.04f) view.Heading = _world.Player.Velocity;
            view.Route = _chartedRoute;
        }
        _hud.Forecast = null;
        if (Sea is { } sea)
        {
            var ways = Biomes.Exits(_seed, _id);
            var next = DestinationOf(-1);
            var destination = $"{Crossover.Where(next)} · {DiveForecast.Destination(next)}";
            _seaReview.BelowTitle = destination;
            if (_dbgChartBelow && _seaReview.Visible)
            {
                _seaReview.ShowBelow(true);
                _dbgChartBelow = false;
            }
            _seaReview.Alternate = ways.Count == 2 ? DiveForecast.Destination(ways.First(id => id != next)) : "";
            _seaReview.ForkBearing = ways.Count == 2 ? sea.ForkBearing : null;
            _seaReview.Landing = _diveLanding;
            float drop = _map.SilentApproach ? RunFinale.Drop : ReefField.Band;
            var landing = _diveLanding is { } at ? $"Landing · {SVec.Distance(player, at):0} m drift" : "Rock below · move to open water";
            _seaReview.BelowNote = $"{drop:0} m deeper · {landing}";
            string threat = _map.SilentApproach ? $"{drop:0} m descent · {DiveForecast.Threat(next)}" : DiveForecast.Threat(next);
            string caution = DiveForecast.LowLight(_world.Player.Hp, _world.Run.MaxHp) ? DiveForecast.LightLeft(_world.Player.Hp) : "";
            _hud.Forecast = (destination, threat, caution.Length == 0 ? "" : caution + (_chartAid.Length == 0 ? "" : $" · {_chartAid}"));
            if (_seaReview.Visible && _seaReview.Below) UpdateBelowChart(next, player);
        }
        else
        {
            _seaReview.BelowTitle = "";
            _seaReview.ForkBearing = null;
        }
        if (_seaMini.Visible) _seaMini.QueueRedraw();
        if (_seaReview.Visible) _seaReview.QueueRedraw();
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
                PoiKind.CrabDeal => ChartPlace.Crab, _ => null,
            };
            if (place is not { } known) continue;
            var player = _world.Player.Position;
            if (!_world.Visited[i] && !_world.Revealed[i] && Sea is not null && (poi.Kind is PoiKind.TreasureCave or PoiKind.Shop or PoiKind.Shrine)
                && SVec.DistanceSquared(poi.Position, player) <= 23f * 23f && _world.LineOfSight(player, poi.Position)) _world.Revealed[i] = true;
            if (poi.RouteLandmark || _world.Visited[i] || _world.Revealed[i])
                _chart.Mark(poi.Position + origin, known, _world.PoiDone(i), poi.RouteLandmark && !_world.Visited[i]);
        }
        foreach (var spring in _world.Springs)
            if (spring.Found || spring.RouteLandmark) _chart.Mark(spring.Position + origin, ChartPlace.Spring, spring.Spent, !spring.Found);
        foreach (var room in _world.LightRooms)
            if (room.Found) _chart.Mark(room.Centre + origin, ChartPlace.LightRoom, room.Opened);
        if (Sea?.Arena is { } arena) _chart.Mark(arena.At, ChartPlace.Arena, _seaBossFreed);
        if (_map.FinalArena) _chart.Mark(_world.ArenaCenter, ChartPlace.Arena, _world.RunWon);
    }

    string Resupply(SVec player, SVec origin)
    {
        var aid = _chart.Marks.Where(m => !m.Complete && m.Place is ChartPlace.Spring or ChartPlace.Shop)
            .Where(m => SVec.DistanceSquared(m.Point.Position, player) <= 80f * 80f && (m.Place == ChartPlace.Spring || _world.Stands.Any(s =>
                s.Kind == StandKind.Health && !s.Sold && s.Price <= _world.Run.Shells && SVec.DistanceSquared(s.Position + origin, m.Point.Position) <= 8f * 8f)))
            .OrderBy(m => SVec.DistanceSquared(m.Point.Position, player)).Select(m => (ChartMark?)m).FirstOrDefault();
        if (aid is not { } mark) return "";
        var offset = mark.Point.Position - player;
        var path = _chart.Route(player, mark.Point.Position);
        var bearing = Math.Abs(offset.X) > Math.Abs(offset.Y) ? (offset.X > 0 ? "E" : "W") : (offset.Y > 0 ? "S" : "N");
        string place = mark.Place == ChartPlace.Shop ? "Shop healing" : "Light spring";
        return path.ReachesDestination ? $"{place} {path.Distance:0} m by water" : $"{place} {offset.Length():0} m {bearing}";
    }

    void UpdateBelowChart(LevelId next, SVec player)
    {
        var key = (next, ChartCell.Of(Crossover.IsFinale(next) ? player : player / 4f));
        if (_chartPreviewKey != key)
        {
            _chartPreviewKey = key;
            _seaReview.BelowTerrain = null;
            var seed = _seed;
            var anchor = _diveLanding ?? player;
            _chartPreview = Task.Run(() => SampleBelow(seed, next, player, anchor));
        }
        if (_chartPreview is not { IsCompleted: true } finished) return;
        _chartPreview = null;
        if (finished.IsCompletedSuccessfully) _seaReview.BelowTerrain = finished.Result;
        else GD.PushWarning(finished.Exception?.GetBaseException().Message ?? "The depth preview could not be read.");
    }

    static Dictionary<ChartCell, byte> SampleBelow(SeedCode seed, LevelId next, SVec player, SVec landing)
    {
        const int span = 110;
        var map = Crossover.IsFinale(next) ? RunFinale.Arena(seed) : new LevelMap(span);
        var origin = map.FinalArena ? landing - map.Start.Position : new SVec(MathF.Floor(player.X), MathF.Floor(player.Y)) - new SVec(span / 2f);
        if (!map.FinalArena) SeaFor(seed, next, Biomes.Of(next)).Fill(map, origin);
        var cells = new Dictionary<ChartCell, byte>();
        const float reach = 48f;
        var lo = ChartCell.Of(player - new SVec(reach));
        var hi = ChartCell.Of(player + new SVec(reach));
        for (int z = lo.Z; z <= hi.Z; z++)
        for (int x = lo.X; x <= hi.X; x++)
        {
            var cell = new ChartCell(x, z);
            if (SVec.DistanceSquared(cell.Centre, player) <= reach * reach)
                cells[cell] = map.IsOpen(cell.Centre - origin) ? SeaChart.Water : (byte)0;
        }
        return cells;
    }
}
