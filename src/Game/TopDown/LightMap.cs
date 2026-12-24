using System;
using Godot;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.417.0) The light map: for every point of her plane in view, how much light reaches it now from every source, as one
/// number and its colour, drawn on the GPU (light_map.gdshader, by the same rule the water is painted: light_level). Its
/// view (F4, or the F1 menu) shows it as a heat map, or as the light alone on a flat bright board. (0.418.0) What swims,
/// grows and throws in the sea, and the reef's lines, read it (light_map.gdshaderinc): it is drawn every frame. (0.419.0) The sea is
/// painted evenly bright, so all its darkness is this.
/// </summary>
public partial class LightMap : CanvasLayer
{
    public enum Show { Off, Heat, LightOnly }

    /// <summary>Its pixels, a share of the screen's each way: enough for the beam's edges.</summary>
    const float Scale = 0.5f;
    /// <summary>How much wider than the screen it is: what lies on the sheets under her plane is seen drawn in by their
    /// parallax (PaperSeaCanvas), from up to this far past the edge.</summary>
    const float Margin = 1.16f;
    static readonly float[] Ticks = { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.6f };

    public Camera3D? Camera { get; set; }
    SubViewport _map = null!;
    ShaderMaterial _light = null!, _view = null!;
    Control _legend = null!;
    bool _on;

    public Show Shown { get; private set; }

    public override void _Ready()
    {
        Layer = 1;
        // (After the camera and the reef's own canvases, which settle at 50: ReefStreamer.)
        ProcessPriority = 60;
        _map = new SubViewport { Disable3D = true, World2D = new World2D(), TransparentBg = true, UseHdr2D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_map);
        RenderingServer.GlobalShaderParameterSet("light_map", _map.GetTexture());
        _light = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_map.gdshader") };
        _map.AddChild(Full(_light));
        _view = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_map_view.gdshader") };
        _view.SetShaderParameter("light_map", _map.GetTexture());
        _view.SetShaderParameter("margin", Margin);
        AddChild(Full(_view));
        AddChild(_legend = BuildLegend());
        SetShown(Show.Off);
    }

    public override void _ExitTree()
    {
        RenderingServer.GlobalShaderParameterSet(SN.Of("light_map_on"), _on = false);
        RenderingServer.GlobalShaderParameterSet(SN.Of("light_map"), default(Variant));
    }

    static ColorRect Full(Material material)
    {
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = material };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    static Control BuildLegend()
    {
        const float width = 420f, height = 14f;
        var ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/light_map_view.gdshader") };
        ink.SetShaderParameter("legend", true);
        var legend = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f };
        legend.AddChild(new ColorRect { Material = ink, Size = new Vector2(width, height), Position = new Vector2(-width / 2f, -106f), MouseFilter = Control.MouseFilterEnum.Ignore });
        foreach (float tick in Ticks)
        {
            var label = new Label { Text = tick.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), Size = new Vector2(60f, 20f),
                Position = new Vector2(width * (tick / Ticks[^1] - 0.5f) - 30f, -90f), HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", 14);
            label.AddThemeConstantOverride("outline_size", 5);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            legend.AddChild(label);
        }
        return legend;
    }

    public void SetShown(Show shown)
    {
        Shown = shown;
        Visible = shown != Show.Off;
        _legend.Visible = shown == Show.Heat;
        _view.SetShaderParameter("mode", (int)shown);
    }

    /// <summary>The next view: off, the heat map, the light alone.</summary>
    public void Next() => SetShown((Show)(((int)Shown + 1) % Enum.GetValues<Show>().Length));

    /// <summary>The Hollow Moon's arena, where what no light reaches is wholly dark (the water's dark_arena).</summary>
    public void SetDarkArena(bool dark) => _light.SetShaderParameter("dark_arena", dark);

    public override void _Process(double delta)
    {
        if (Camera is not { } camera || !IsInstanceValid(camera)) return;
        // (Looking straight down with no perspective, the plane's height does not move it on the screen.)
        var frame = PaperCameraFrame.From(camera, 0f);
        var pixels = (Vector2I)(frame.ViewSize * Scale * Margin).Ceil();
        if (_map.Size != pixels) _map.Size = pixels;
        var world = frame.ScreenFromWorld.AffineInverse();
        var right = world.X * frame.ViewSize.X * Margin;
        var down = world.Y * frame.ViewSize.Y * Margin;
        var zero = world * (frame.ViewSize * 0.5f) - (right + down) * 0.5f;
        _light.SetShaderParameter(SN.Of("world_zero"), zero);
        _light.SetShaderParameter(SN.Of("world_right"), right);
        _light.SetShaderParameter(SN.Of("world_down"), down);
        var toMap = new Transform2D(right, down, zero).AffineInverse();
        RenderingServer.GlobalShaderParameterSet(SN.Of("light_map_axes"), new Vector4(toMap.X.X, toMap.X.Y, toMap.Y.X, toMap.Y.Y));
        RenderingServer.GlobalShaderParameterSet(SN.Of("light_map_zero"), toMap.Origin);
        if (!_on) RenderingServer.GlobalShaderParameterSet(SN.Of("light_map_on"), _on = true);
    }
}
