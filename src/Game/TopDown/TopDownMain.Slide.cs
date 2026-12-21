using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The sweep (docs/DIVE.md, as the Reef Survey prototype dives): from an open level onto the next, the cut at her plane
/// sweeps a band (ReefField.Band) down through the reef volume (the reef rising past her: ReefStreamer.Depth), its walls
/// changing shape under the cap, while she drifts to her landing (OpenSea.Landing). At the band's foot the level below
/// takes over on the same tiles (LevelView.AdoptReef, ReefStreamer.Rebase), the image unchanged.
/// </summary>
public partial class TopDownMain
{
    /// <summary>This dive is a sweep; the level below being made for it; where she lands (sea metres).</summary>
    bool _sliding;
    Task<LevelShape>? _slideShape;
    System.Numerics.Vector2 _slideLanding;
    /// <summary>Where a dive from her spot this frame would land (sea metres), as OpenSea.DiveLanding allowed it; null if it may not.</summary>
    System.Numerics.Vector2? _diveLanding;
    /// <summary>The level and 2 m cell _diveLanding was found for (from the cell's middle): found again only when either changes.</summary>
    (OpenSea? Sea, long X, long Z) _diveLandingCell;
    /// <summary>The sweep's speed down (m/s).</summary>
    float _slideSpeed;
    /// <summary>The level below's decoration, grown during a sweep on the band below (with that level's own sea: its arena, places and biome).</summary>
    readonly Dictionary<(int X, int Z), Task<LevelView.SeaDecor>> _belowDecor = new();

    /// <summary>The prototype's dive (reef_world.gd depth_step): its top speed (m/s) and acceleration (m/s²).</summary>
    const float SweepSpeed = 13f, SweepAcceleration = 85f;

    /// <summary>Where a dive from her cell of the open level would land (DiveLanding's flood, once a cell), or null.</summary>
    System.Numerics.Vector2? DiveLandingHere()
    {
        if (_map.SilentApproach) return _world.Player.Position + _seaW;
        if (!_diveAnywhere || Sea is not { } sea)
        {
            _diveLandingCell = default;
            return null;
        }
        var at = _world.Player.Position + _seaW;
        if (sea.Finite is not null) return sea.DiveLanding(at);
        var cell = (sea, (long)Mathf.Floor(at.X / ReefField.Cell), (long)Mathf.Floor(at.Y / ReefField.Cell));
        if (cell == _diveLandingCell) return _diveLanding;
        _diveLandingCell = cell;
        return sea.DiveLanding((new System.Numerics.Vector2(cell.Item2, cell.Item3) + new System.Numerics.Vector2(0.5f)) * ReefField.Cell);
    }

    /// <summary>The sweep's level below, made round where she lands.</summary>
    void BeginSlide(LevelId next)
    {
        DropBelowView();
        var at = (_diveHole >= 0 ? HoleCenter(_diveHole) : _world.Player.Position) + _seaW;
        // (The landing the dive was allowed by, within DiveReach; down a hole, the nearest to it.)
        var landing = _slideLanding = _diveHole < 0 && _diveLanding is { } allowed ? allowed : Sea!.Landing(at);
        var seed = _seed;
        bool finite = _finiteReef;
        var biomePlan = _requestedBiomePlan;
        float luck = Luck;
        _slideSpeed = 0f;
        _slideShape = Task.Run(() => SeaShape(seed, next, luck, landing, finite, biomePlan));
    }

    /// <summary>
    /// One frame of the sweep: the cut goes down the band with the prototype's profile (accelerating to its top speed,
    /// braking to stop at the band's foot), she drifts to her landing, this level's life fades and the next depth's look
    /// blends in by how far it has gone. If the level below is not made yet, it waits at the band's foot.
    /// </summary>
    void StepSlide(float dt)
    {
        _diveTime += dt;
        if (_below is null && _slideShape is { IsCompleted: true } task)
        {
            _slideShape = null;
            if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
            else ShowBelow(task.Result, _diveHole, slide: true);
        }
        if (_below is not null && _belowMap is { } belowMap) OctoShoots.Game.Fx.SunMap.Prepare(belowMap, OctoShoots.Game.Fx.SunLight.Direction);
        bool ready = _below is not null && _belowCorruption is null && _belowMap is { } made && OctoShoots.Game.Fx.SunMap.Ready(made);
        var reef = _level.Reef!;
        // She gathers at the lip until the band below is in view whole (its tiles uploaded): no hole in the sweep.
        bool held = reef.Depth == 0f && !reef.BandReady(Sea!.Slice + 1);
        // The band below's decoration is grown now and shown on it, so it is there as the cut reaches it and when she
        // lands (not filled in after). The cut waits just before that band comes into view until it is in.
        bool decorIn = !LevelView.DrawStreamedDecor || Sea.Finite is null || _belowMap is { Barren: true } || GrowBelowDecor(reef);
        float limit = decorIn || reef.Depth > ReefField.Band - ReefStreamer.ViewBelow ? ReefField.Band : ReefField.Band - ReefStreamer.ViewBelow;
        // (reef_world.gd depth_step, a band's request: braked so it stops at the band's foot.)
        float remaining = held ? 0f : limit - reef.Depth;
        float speed = Mathf.MoveToward(_slideSpeed, Mathf.Min(SweepSpeed, Mathf.Sqrt(2f * SweepAcceleration * remaining)), SweepAcceleration * dt);
        float step = (_slideSpeed + speed) * 0.5f * dt;
        if (!held) reef.Depth = step >= remaining - 1e-3f ? limit : reef.Depth + step;
        SyncBiomeVisuals(reef.Depth);
        _slideSpeed = speed;
        float t = reef.Depth / ReefField.Band, k = Ease(t);
        if (ready && !_belowShaded && t > 0.5f) _belowShaded = OctoShoots.Game.Fx.SunMap.ShowAhead(_belowMap!, _belowOffset);
        // She drifts to her landing (the sim is held), dipping as the reef rises past her: head-down from the first fifth
        // of the sweep (0.140.0), righting herself over its last.
        float alignment = Sea?.Finite is not null ? Ease(t * 3f) : k;
        _world.Player.Position = _diveFrom + (_slideLanding - _seaW - _diveFrom) * alignment;
        float dip = Mathf.Sin(Mathf.Pi * t);
        _bell.DiveDepth = dip * 1.2f;
        _bell.DiveTurn = Mathf.SmoothStep(0f, 0.2f, t) * (1f - Mathf.SmoothStep(0.85f, 1f, t));
        _bell.Sync(_world, 1f, dt);
        SyncLantern();
        var her = _world.Player.Position;
        var focus = new Vector3(her.X, LevelMap.SwimBand, her.Y);
        TrackCamera(focus, dt);
        var look = _lookFrom == _lookTo ? _lookFrom : ReefLook.Blend(_lookFrom, _lookTo, k);
        if (_lookFrom != _lookTo) ApplyLook(look);
        SetDepthToneBetween(k);
        // This level's life goes as the cut leaves its plane.
        float stay = 1f - k;
        FadeLevelLife(new Vector2(her.X, her.Y), 1000f, stay);
        _level.FadeCrack(stay);
        _arrows.DiveOut(k);
        _damage.Tick(dt);
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (t >= 1f && ready) FinishDive();
    }

    /// <summary>
    /// The band below's decoration grown (a few tiles at a time, the nearest to her first) and shown under the shared
    /// streamer in the level below's flora skins; true once every tile of that band in view has it.
    /// </summary>
    bool GrowBelowDecor(ReefStreamer reef)
    {
        if (_below is null || _belowShape?.Sea is not { } below) return false;
        var her = _world.Player.Position + _seaW;
        while (_belowDecor.Values.Count(t => !t.IsCompleted) < DecorJobs + 1)
        {
            var next = reef.Tiles.Where(t => t.Band == below.Slice && !reef.HasDecor(t) && !_belowDecor.ContainsKey((t.X, t.Z)))
                .MinBy(t => ((new System.Numerics.Vector2(t.X, t.Z) + new System.Numerics.Vector2(0.5f)) * ReefField.Tile - her).LengthSquared());
            if (next is null) break;
            _belowDecor[(next.X, next.Z)] = Task.Run(() => LevelView.GrowSeaDecor(below, next));
        }
        foreach (var (key, task) in _belowDecor)
        {
            if (!task.IsCompleted) continue;
            if (task.IsFaulted) GD.PushError(task.Exception?.ToString());
            var decor = task.IsFaulted ? new LevelView.SeaDecor(new(), new()) : task.Result;
            if (reef.TileAt(key.X, key.Z, below.Slice) is { } tile)
                Timed("ShowTileDecor", () => _below.ShowTileDecor(tile, decor, _props.Build(decor.Props), reef));
            _belowDecor.Remove(key);
            break;
        }
        return reef.DecorReady(below.Slice);
    }
}
