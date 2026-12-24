using Godot;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using InkDeep.Game.Controls;

namespace InkDeep.Game.TopDown;

public partial class TopDownMain
{
    const float CrossReach = 0.45f, PadCrossLeast = 0.3f;
    float _padCrossOut = 0.6f;
    ColorRect _crosshair = null!;
    ShaderMaterial _crosshairMaterial = null!;
    PlaneWorld? _crosshairShotWorld;
    Loadout? _crosshairShotLoadout;
    int _crosshairProjectiles;
    float _crosshairShotAt, _crosshairPulseSeconds;

    void BuildCrosshair(CanvasLayer layer)
    {
        _crosshairMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/gonad_crosshair.gdshader") };
        _crosshair = new ColorRect
        {
            Material = _crosshairMaterial,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        layer.AddChild(_crosshair);
    }

    bool CrosshairPlaying => _world is { Defeated: false } && !Paused && !_readingChart
        && !_runEndSplash && !_diving && _transition == Transition.None && !_autopilot;

    void SyncPointer()
    {
        bool playing = CrosshairPlaying;
        bool mouseAim = playing && !_pad && GetWindow().HasFocus();
        // (Looking at her active pearl, the pointer stays away: there is nothing to click.)
        var mode = _pad || mouseAim || _pearlLook > 0f && !_pause.IsOpen ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != mode) Input.MouseMode = mode;
        if (!playing) _crosshair.Visible = false;
        if (!mouseAim) return;

        var mouse = GetViewport().GetMousePosition();
        var her = OnScreen(_world.Player.Position);
        float reach = CrossReach * GetViewport().GetVisibleRect().Size.Y;
        var off = mouse - her;
        if (off.LengthSquared() > (reach + 1f) * (reach + 1f))
            GetViewport().WarpMouse(her + off.Normalized() * reach);
    }

    void PulseCrosshair(int projectiles)
    {
        _crosshairShotWorld = _world;
        _crosshairShotLoadout = _world.Run.Loadout;
        _crosshairProjectiles = projectiles;
        _crosshairShotAt = _world.Time;
        _crosshairPulseSeconds = Mathf.Clamp(_world.Player.ShotWait * 0.92f, 0.04f, 0.18f);
    }

    void DrawCrosshair()
    {
        var viewport = GetViewport().GetVisibleRect();
        var center = GetViewport().GetMousePosition();
        _crosshair.Visible = CrosshairPlaying && (_pad || GetWindow().HasFocus() && viewport.HasPoint(center));
        if (!_crosshair.Visible) return;

        if (_pad)
        {
            var her = OnScreen(_world.Player.Position);
            var tilt = Input.GetVector(InputSetup.AimLeft, InputSetup.AimRight, InputSetup.AimUp, InputSetup.AimDown).Length();
            if (tilt > 0.2f) _padCrossOut = Mathf.Clamp(tilt, PadCrossLeast, 1f);
            var way = OnScreen(_world.Player.Position + _world.Player.Aim) - her;
            center = her + way.Normalized() * (viewport.Size.Y * CrossReach * _padCrossOut);
        }

        bool fired = ReferenceEquals(_crosshairShotWorld, _world) && ReferenceEquals(_crosshairShotLoadout, _world.Run.Loadout);
        int projectiles = fired ? _crosshairProjectiles : _world.NominalVolleySize;
        int petals = projectiles switch { >= 20 => 8, >= 10 => 7, >= 6 => 6, >= 3 => 5, _ => 4 };
        float designSize = 32f + (petals - 4) * 6f;
        // A short swell fits inside the time to the next volley, even under sustained fire.
        float age = _world.Time - _crosshairShotAt + (float)_accumulator + PlaneWorld.Dt * 0.5f;
        float phase = fired ? age / _crosshairPulseSeconds : 1f;
        float pulse = Mathf.SmoothStep(0f, 0.27f, phase) * (1f - Mathf.SmoothStep(0.27f, 1f, phase));
        float scale = Mathf.Max(1f, viewport.Size.Y / 1080f) * (1f + (_view.ReducedMotion ? 0.07f : 0.2f) * pulse);
        _crosshair.Size = Vector2.One * (designSize * scale);
        _crosshair.Position = center - _crosshair.Size * 0.5f;
        _crosshairMaterial.SetShaderParameter("petals", petals);
        _crosshairMaterial.SetShaderParameter("design_size", designSize);
        _crosshairMaterial.SetShaderParameter("shot_load", _world.ShotLoad);
        _crosshairMaterial.SetShaderParameter("pulse", pulse);
    }
}
