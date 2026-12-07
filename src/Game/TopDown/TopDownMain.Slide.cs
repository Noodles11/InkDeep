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
        // (reef_world.gd depth_step, a band's request: braked so it stops at the band's foot.)
        float remaining = held ? 0f : ReefField.Band - reef.Depth;
        float speed = Mathf.MoveToward(_slideSpeed, Mathf.Min(SweepSpeed, Mathf.Sqrt(2f * SweepAcceleration * remaining)), SweepAcceleration * dt);
        float step = (_slideSpeed + speed) * 0.5f * dt;
        if (!held) reef.Depth = step >= remaining - 1e-3f ? ReefField.Band : reef.Depth + step;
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
        _camera.Track(focus, dt);
        var look = _lookFrom == _lookTo ? _lookFrom : ReefLook.Blend(_lookFrom, _lookTo, k);
        if (_lookFrom != _lookTo) ApplyLook(look);
        _snow.Tick(dt, focus + Vector3.Up * 6f, _camera.Camera.GlobalBasis);
        _plankton.Tick(dt, focus + Vector3.Up * 2f, _camera.Camera.GlobalBasis);
        // This level's life goes as the cut leaves its plane.
        float stay = 1f - k;
        FadeLevelLife(new Vector2(her.X, her.Y), 1000f, stay);
        _level.FadeCrack(stay);
        _corruption.Fade(stay);
        _arrows.DiveOut(k);
        _damage.Tick(dt);
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (t >= 1f && ready) FinishDive();
    }
}
