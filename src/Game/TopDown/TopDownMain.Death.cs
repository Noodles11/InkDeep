using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Her light going out (docs/LIGHT-AND-GRAPH.md §2.1; the Theme Bible's freed, not killed): when her light is
/// spent, the reef holds still while her beams fold away and her aura draws in, and the screen fades to black with her
/// silhouette centred on top. The dive summary fades in after the silhouette has dissolved.
/// </summary>
public partial class TopDownMain
{
    /// <summary>Her light going out (and how long since it began).</summary>
    bool _dying;
    float _dyingTime;
    /// <summary>How much of her aura's reach she still shows (1, but while her light goes out).</summary>
    float _auraShown = 1f;
    DeathVeil _veil = null!;
    /// <summary>Verification (--dbg-die=seconds): that long onto the first reef, her light is spent.</summary>
    float _dbgDie;

    const float DimSeconds = 1.4f, ZoomSeconds = 1.6f;

    void BeginDying()
    {
        _dying = true;
        _sfx.PlayFail();
        _dyingTime = 0f;
        _accumulator = 0;
        _hud.Diving = true;
        // Her beams fold away (the sim holds still from here).
        foreach (var (beam, _) in _world.HerBeams) beam.Active = false;
        _darkness.HideBeams();
        _bell.UsePaperBell(false);
        _veil.Begin(_bell);
        if (_captureDir is not null) GD.Print($"Her light goes out at frame {_frame}");
    }

    /// <summary>One frame of her light going out, followed by the summary once the shape is gone.</summary>
    void StepDying(float dt)
    {
        _dyingTime += dt;
        float t = _dyingTime;
        _auraShown = 1f - Ease(t / DimSeconds);
        _bell.Sync(_world, 1f, dt);
        SyncLantern();
        _beam.Sync(_world, _bell.LightPosition, dt);
        // The camera closes in a little on where she was.
        _camera.Zoom = 1f - 0.12f * Ease(t / ZoomSeconds);
        TrackCamera(Focus(1f), dt);
        _hud.Elapsed = _elapsed;
        _hud.Track(_world, _catalog, dt);
        if (!_veil.Step(t, _camera.Camera, _bell.GlobalPosition)) return;
        _dying = false;
        BeginRunEnd();
        _splash.OverDeathVeil();
    }

    /// <summary>Her bell as it was before her light went out (a new run, under the splash).</summary>
    void RelightBell()
    {
        _auraShown = 1f;
        _camera.Zoom = 1f;
        _veil.Gone();
        _bell.UsePaperBell(true);
        // (Dying hid the HUD's dive prompt and the minimap with it; a new run shows them again: bug before 0.204.0.)
        _hud.Diving = false;
    }
}
