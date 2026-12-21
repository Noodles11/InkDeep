using System;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Composes the paper sheets and their light on a GPU-only 2D target, before legacy actors are composited.</summary>
public partial class PaperWaterCanvas : SubViewport
{
    public static bool Requested { get; } = PaperActorCanvas.Requested;
    ColorRect _pass = null!;
    CameraRig? _owner;
    Transform2D? _worldFromScreen;
    float _eyeHeight = float.NaN;

    public override void _Ready()
    {
        _pass = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_pass);
        _pass.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    internal void Frame(CameraRig camera, PaperCameraFrame frame, Vector2I pixels, Texture2D sheets)
    {
        if (camera.PaperWaterInk is not { } ink) return;
        if (Size != pixels) Size = pixels;
        var viewportToWorld = frame.ScreenFromWorld.AffineInverse();
        var projected = new Transform2D(viewportToWorld.X * frame.ViewSize.X, viewportToWorld.Y * frame.ViewSize.Y, viewportToWorld.Origin);
        if (_owner != camera)
        {
            Stop();
            _owner = camera;
            _pass.Material = ink;
            ink.SetShaderParameter(SN.Of("sheet_field"), sheets);
            _worldFromScreen = null;
            _eyeHeight = float.NaN;
            RenderTargetUpdateMode = UpdateMode.Always;
        }
        if (_worldFromScreen != projected)
        {
            _worldFromScreen = projected;
            ink.SetShaderParameter(SN.Of("world_zero"), projected.Origin);
            ink.SetShaderParameter(SN.Of("world_right"), projected.X);
            ink.SetShaderParameter(SN.Of("world_down"), projected.Y);
        }
        if (_eyeHeight != frame.Eye.Y)
            ink.SetShaderParameter(SN.Of("eye_height"), _eyeHeight = frame.Eye.Y);
        // (0.363.0) For the sheets' grain (paper_water: where a pixel lies on its own sheet).
        ink.SetShaderParameter(SN.Of("eye_at"), new Vector2(frame.Eye.X, frame.Eye.Z));
        camera.PresentPaperWater(this);
    }

    internal void Stop()
    {
        if (_owner is null) return;
        if (IsInstanceValid(_owner)) _owner.HidePaperWater(this);
        _owner = null;
        RenderTargetUpdateMode = UpdateMode.Disabled;
    }

    public override void _ExitTree() => Stop();
}
