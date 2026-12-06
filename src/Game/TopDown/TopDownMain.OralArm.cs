using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Controls;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class TopDownMain
{
    const float ArmHeatSeconds = 0.21f;
    bool _snapArmLatched;
    SVec _armHeatOrigin, _armHeatAim;
    float _armHeatReach, _armHeatTime;

    void LatchSnapArm() => _snapArmLatched = Input.IsActionPressed(InputSetup.SnapArm);

    void ReadOralArmInput(ref PlaneInput input, SVec crosshairAim)
    {
        bool wasHeld = _snapArmLatched;
        LatchSnapArm();
        input.SnapArm = _snapArmLatched && !wasHeld;
        if (!input.SnapArm) return;
        input.SnapArmAim = crosshairAim;
        input.SnapArmIndex = _bell.ClosestOralArm(crosshairAim == SVec.Zero ? _world.Player.Aim : crosshairAim);
    }

    void ShowOralArmSnap(PlaneEvent snap)
    {
        var from = snap.Position - snap.Direction * snap.Size;
        _combat.OralArmCrack(from, snap.Position, snap.Direction, _view.ReducedMotion);
        _sfx.PlayAt("snap", new Vector3(snap.Position.X, LevelMap.SwimBand, snap.Position.Y), -7f);
        _haptics.Pulse(0.18f, 0.29f, 0.08f);
        if (_view.ReducedMotion) return;
        if (_view.CameraShake) _camera.Shake(0.055f);

        _armHeatOrigin = from + ChartOrigin;
        _armHeatAim = snap.Direction;
        _armHeatReach = snap.Size;
        _armHeatTime = ArmHeatSeconds;
        TickOralArmHeat(0f);
    }

    void TickOralArmHeat(float dt)
    {
        if (_armHeatTime <= 0f) return;
        _armHeatTime = Mathf.Max(0f, _armHeatTime - dt);
        float life = _armHeatTime / ArmHeatSeconds;
        var from = _armHeatOrigin - ChartOrigin;
        _camera.SetOralArmHeat(new Vector4(from.X, from.Y, _armHeatReach, _view.ReducedMotion ? 0f : life * life), new Vector2(_armHeatAim.X, _armHeatAim.Y));
    }
}
