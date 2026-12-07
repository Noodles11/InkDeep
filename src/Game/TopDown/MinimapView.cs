using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Controls;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>The circular crossover HUD map, with the dive chart's landmarks, route and player trail.</summary>
public partial class MinimapView : Control
{
    const int Diameter = 220;
    const float Margin = 18f, Top = 66f;
    static readonly Color Rim = new(0.85f, 0.88f, 0.9f, 0.9f);

    public SeaChartView ChartView { get; } = new();

    ShaderMaterial _terrain = null!;
    ImageTexture? _heights, _fog;
    byte[] _seen = Array.Empty<byte>();
    float[] _depths = Array.Empty<float>();
    ChartCell _corner;

    /// <summary>Diving in, the minimap comes in from beyond the top right corner as the HUD does (HudView.Arrive).</summary>
    public void Arrive(float arrive)
    {
        var size = GetParentAreaSize();
        var off = HudView.Arriving(new Vector2(size.X - Margin - Diameter * 0.5f, Top + Diameter * 0.5f), size, arrive);
        OffsetLeft = -Diameter - Margin + off.X;
        OffsetRight = -Margin + off.X;
        OffsetTop = Top + off.Y;
        OffsetBottom = Top + Diameter + 36f + off.Y;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.TopRight);
        OffsetLeft = -Diameter - Margin;
        OffsetRight = -Margin;
        OffsetTop = Top;
        OffsetBottom = Top + Diameter + 36f;

        var viewport = new SubViewport
        {
            Size = new Vector2I(Diameter, Diameter), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
        };
        AddChild(viewport);
        _terrain = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/topo_map.gdshader") };
        _terrain.SetShaderParameter(SN.Of("edges_only"), true);
        _terrain.SetShaderParameter(SN.Of("use_fog"), true);
        _terrain.SetShaderParameter(SN.Of("fog_rock"), true);
        _terrain.SetShaderParameter(SN.Of("shore"), LevelMap.BlockHeight);
        var background = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Material = _terrain };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        viewport.AddChild(background);
        viewport.AddChild(ChartView);

        var display = new TextureRect
        {
            Texture = viewport.GetTexture(), Size = new Vector2(Diameter, Diameter), MouseFilter = MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/minimap_mask.gdshader") },
        };
        AddChild(display);
        var frame = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = display.Size };
        frame.Draw += () =>
        {
            var centre = frame.Size * 0.5f;
            frame.DrawArc(centre, Diameter * 0.5f - 0.75f, 0f, Mathf.Tau, 128, Rim, 1.5f, true);
            var north = new Vector2(centre.X, 3f);
            frame.DrawColoredPolygon(new[] { north + new Vector2(0f, -1f), north + new Vector2(5f, 8f), north + new Vector2(-5f, 8f) }, Rim);
        };
        AddChild(frame);
    }

    public void SetLook(ReefLook look)
    {
        _terrain.SetShaderParameter(SN.Of("water_col"), look.WaterShallow);
        _terrain.SetShaderParameter(SN.Of("deep_col"), look.Murk);
        _terrain.SetShaderParameter(SN.Of("rock_col"), TopoMap.RockTone(look));
    }

    public void Refresh(LevelMap map, SVec worldOrigin, bool observed)
    {
        if (ChartView.Chart is not { } chart) return;
        float span = ChartView.MiniRange / SeaChart.Cell;
        // The extra cells let the original fineliner shader interpolate past the visible edge.
        int size = Mathf.CeilToInt(span) + 9;
        var centre = ChartCell.Of(ChartView.Player);
        var corner = new ChartCell(centre.X - size / 2, centre.Z - size / 2);
        if (observed || corner != _corner || size * size != _seen.Length)
            Sample(chart.Soundings, map, worldOrigin, corner, size);

        var player = ChartView.Player / SeaChart.Cell;
        var origin = new Vector2(player.X - _corner.X, player.Y - _corner.Z) - Vector2.One * (span * 0.5f + 0.5f);
        float scale = Diameter / span;
        _terrain.SetShaderParameter(SN.Of("view_origin"), origin);
        _terrain.SetShaderParameter(SN.Of("view_size"), Vector2.One * span);
        _terrain.SetShaderParameter(SN.Of("ppm"), scale);
        _terrain.SetShaderParameter(SN.Of("line_px"), scale > 3f ? 2.8f : 2.2f);
        _terrain.SetShaderParameter(SN.Of("band_px"), scale > 4f ? Mathf.Clamp(scale * 3.2f, 14f, 26f) : 16f);
        ChartView.QueueRedraw();
        QueueRedraw();
    }

    void Sample(IReadOnlyDictionary<ChartCell, byte> soundings, LevelMap map, SVec worldOrigin, ChartCell corner, int size)
    {
        _corner = corner;
        bool resized = _seen.Length != size * size;
        if (resized)
        {
            _seen = new byte[size * size];
            _depths = new float[size * size];
        }
        bool changed = resized;
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            int i = z * size + x;
            var cell = new ChartCell(corner.X + x, corner.Z + z);
            byte seen = soundings.TryGetValue(cell, out byte mask) ? byte.MaxValue : (byte)0;
            var local = cell.Centre - worldOrigin;
            // Draw the reef's real coastline inside the live window, under fog. Past the window, use the saved soundings.
            float height = local.X >= 0f && local.Y >= 0f && local.X < map.Size && local.Y < map.Size
                ? map.HeightAt(local) : LevelMap.BlockHeight + ((mask & SeaChart.Water) != 0 ? -2.5f : 2.5f);
            changed |= seen != _seen[i] || height != _depths[i];
            _seen[i] = seen;
            _depths[i] = height;
        }
        if (!changed) return;

        var water = Array.ConvertAll(_depths, height => height <= LevelMap.BlockHeight);
        var intoRock = CaveLayout.Chamfer(water, true);
        var intoWater = CaveLayout.Chamfer(water, false);
        var heights = Image.CreateEmpty(size, size, false, Image.Format.Rgbf);
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            int i = z * size + x;
            heights.SetPixel(x, z, new Color(_depths[i], Mathf.Min(intoRock[i], 64f), Mathf.Min(intoWater[i], 64f)));
        }
        var fog = Image.CreateFromData(size, size, false, Image.Format.L8, _seen);
        if (resized)
        {
            _heights = ImageTexture.CreateFromImage(heights);
            _fog = ImageTexture.CreateFromImage(fog);
            _terrain.SetShaderParameter(SN.Of("samples"), (float)size);
            _terrain.SetShaderParameter(SN.Of("heights"), _heights);
            _terrain.SetShaderParameter(SN.Of("fog"), _fog);
        }
        else
        {
            _heights!.Update(heights);
            _fog!.Update(fog);
        }
    }

    public override void _Draw()
    {
        if (ChartView.Chart is null) return;
        var font = TitleStyle.Mono;
        DrawString(font, new Vector2(0f, Diameter + 16f), ChartView.HereTitle, HorizontalAlignment.Center, Diameter, 15, Rim);
        float below = Diameter + 32f;
        if (ChartView.BiomeTitle.Length != 0)
        {
            DrawString(font, new Vector2(0f, below), ChartView.BiomeTitle, HorizontalAlignment.Center, Diameter, 12, Rim);
            below += 15f;
        }
        string hint = ChartView.Chart.Pin is { } pin ? ChartView.PinText(pin) : $"{InputSetup.Hint(InputSetup.Review)} · chart";
        DrawString(font, new Vector2(0f, below), hint, HorizontalAlignment.Center, Diameter, 11, Rim);
    }
}
