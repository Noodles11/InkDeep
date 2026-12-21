using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Controls;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The circular crossover HUD map, with the dive chart's landmarks, route and player trail. Full (0.323.0): the same map
/// over the whole screen (held Tab / Select), all she has charted framed in its middle, the unseen left clear.
/// </summary>
public partial class MinimapView : Control
{
    public bool Full { get; init; }
    /// <summary>
    /// (0.328.0) The level, if it is whole (a finite reef): the bounds of its swimmable water and LevelPad cells round it
    /// (chart cells, inclusive), and each lattice cell's distance to that water (Reach). The Tab map frames it and
    /// darkens what of it is unseen.
    /// </summary>
    public (ChartCell Lo, ChartCell Hi, ChartCell Origin, Vector2I Dims, ImageTexture Reach)? Level { get; set; }
    const float LevelDark = 0.62f, MiniShade = 0.28f, SeenLight = 0.1f;
    const int LevelPad = 4;
    /// <summary>(0.329.0) The level outline's subtle violet rim.</summary>
    static readonly Color LevelRim = new(0.66f, 0.5f, 1f, 0.7f);

    /// <summary>The level's swimmable water on its swim plane (band), padded: for <see cref="Level"/>.</summary>
    public static (ChartCell, ChartCell, ChartCell, Vector2I, ImageTexture) Reach(FiniteReef reef, int band)
    {
        int width = FiniteReef.MaxCellX - FiniteReef.MinCellX + 1, height = FiniteReef.MaxCellZ - FiniteReef.MinCellZ + 1;
        int n = Math.Max(width, height);
        var water = new bool[n * n];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            water[z * n + x] = reef.VisiblePlaneSample(FiniteReef.MinCellX + x, FiniteReef.MinCellZ + z, band, false) < 0f;
        var to = CaveLayout.Chamfer(water, true);
        // (0.329.0) No holes: what the padded outline closes round (rock islands) is the level too, filled.
        var outside = new bool[width * height];
        var open = new Queue<int>();
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            if ((x == 0 || z == 0 || x == width - 1 || z == height - 1) && to[z * n + x] > LevelPad && !outside[z * width + x])
            {
                outside[z * width + x] = true;
                open.Enqueue(z * width + x);
            }
        while (open.Count > 0)
        {
            int i = open.Dequeue(), x = i % width, z = i / width;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, nz = z + dz, j = nz * width + nx;
                if (nx < 0 || nz < 0 || nx >= width || nz >= height || outside[j] || to[nz * n + nx] <= LevelPad) continue;
                outside[j] = true;
                open.Enqueue(j);
            }
        }
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            if (!outside[z * width + x]) to[z * n + x] = Math.Min(to[z * n + x], 0f);
        // Two box blurs round the cell staircase out of the outline (its rim is drawn on it).
        for (int pass = 0; pass < 2; pass++)
        {
            var was = (float[])to.Clone();
            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    sum += Math.Min(was[Math.Clamp(z + dz, 0, height - 1) * n + Math.Clamp(x + dx, 0, width - 1)], 15f);
                to[z * n + x] = sum / 9f;
            }
        }
        var bytes = new byte[width * height];
        int x0 = width, z0 = height, x1 = -1, z1 = -1;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            float d = to[z * n + x];
            bytes[z * width + x] = (byte)Math.Min(255f, d * 16f);
            if (d > LevelPad) continue;
            x0 = Math.Min(x0, x); z0 = Math.Min(z0, z); x1 = Math.Max(x1, x); z1 = Math.Max(z1, z);
        }
        var origin = new ChartCell(FiniteReef.MinCellX, FiniteReef.MinCellZ);
        if (x1 < 0) (x0, z0, x1, z1) = (0, 0, width - 1, height - 1);
        var image = Image.CreateFromData(width, height, false, Image.Format.R8, bytes);
        return (new ChartCell(origin.X + x0, origin.Z + z0), new ChartCell(origin.X + x1, origin.Z + z1), origin,
            new Vector2I(width, height), ImageTexture.CreateFromImage(image));
    }
    const float FullMargin = 48f, FullMostPx = 14f;
    SubViewport _viewport = null!;
    const int Diameter = 220;
    const float Margin = 18f;
    static readonly Color Rim = new(0.85f, 0.88f, 0.9f, 0.9f);
    const float RingGap = 2f, RingWidth = 2f;

    public SeaChartView ChartView { get; } = new();

    ShaderMaterial _terrain = null!;
    ImageTexture? _heights, _fog;
    byte[] _seen = Array.Empty<byte>();
    float[] _depths = Array.Empty<float>();
    ChartCell _corner;

    /// <summary>Diving in, the minimap comes in from beyond the bottom right corner as the HUD does (HudView.Arrive).</summary>
    public void Arrive(float arrive)
    {
        var size = GetParentAreaSize();
        var off = HudView.Arriving(new Vector2(size.X - Margin - Diameter * 0.5f, size.Y - Margin - Under - Diameter * 0.5f), size, arrive);
        Place(off);
    }

    /// <summary>(0.382.0) Bottom right (was top right), its pin's line under it (Under).</summary>
    void Place(Vector2 off)
    {
        OffsetLeft = -Diameter - Margin + off.X;
        OffsetRight = -Margin + off.X;
        OffsetTop = -Margin - Under - Diameter + off.Y;
        OffsetBottom = -Margin + off.Y;
    }
    const float Under = 22f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        if (Full) SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        else SetAnchorsPreset(LayoutPreset.BottomRight);
        if (!Full) Place(Vector2.Zero);

        var viewport = new SubViewport
        {
            Size = new Vector2I(Diameter, Diameter), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
        };
        AddChild(viewport);
        _viewport = viewport;
        _terrain = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/topo_map.gdshader") };
        _terrain.SetShaderParameter(SN.Of("edges_only"), true);
        _terrain.SetShaderParameter(SN.Of("use_fog"), true);
        _terrain.SetShaderParameter(SN.Of("fog_rock"), true);
        _terrain.SetShaderParameter(SN.Of("fog_clear"), true);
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
        // (0.327.0) Both maps draw only the rock's outline and hatching in the ring's gold, nothing filled.
        _terrain.SetShaderParameter(SN.Of("lines_only"), true);
        _terrain.SetShaderParameter(SN.Of("line_col"), HerColor.Light);
        _terrain.SetShaderParameter(SN.Of("seen_light"), Full ? 0f : SeenLight);
        _terrain.SetShaderParameter(SN.Of("level_pad"), (float)LevelPad);
        if (Full)
        {
            _terrain.SetShaderParameter(SN.Of("level_dark"), LevelDark);
            _terrain.SetShaderParameter(SN.Of("level_rim"), LevelRim);
            ((ShaderMaterial)display.Material).SetShaderParameter(SN.Of("disc"), false);
            display.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(display);
            return;
        }
        // (0.326.0) A light dark shade inside the circle, under the map.
        var shade = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = display.Size };
        shade.Draw += () => shade.DrawCircle(shade.Size * 0.5f, Diameter * 0.5f, new Color(0f, 0f, 0f, MiniShade), true, -1f, true);
        AddChild(shade);
        AddChild(display);
        var frame = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = display.Size };
        frame.Draw += () =>
        {
            var centre = frame.Size * 0.5f;
            // (0.281.0) A gold ring, the lumen bar's gold (her light), 2 px clear of the map.
            frame.DrawArc(centre, Diameter * 0.5f + RingGap + RingWidth * 0.5f, 0f, Mathf.Tau, 128, HerColor.Light, RingWidth, true);
            // (No north mark since 0.328.0: north is always up.)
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
        if (Full)
        {
            RefreshFull(chart, map, worldOrigin, observed);
            return;
        }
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

    /// <summary>The whole screen's map: every charted cell and found place in view, as large as fits (FullMostPx a cell at most).</summary>
    void RefreshFull(SeaChart chart, LevelMap map, SVec worldOrigin, bool observed)
    {
        var px = Size;
        if (px.X < 64f || px.Y < 64f) return;
        var lo = ChartCell.Of(ChartView.Player);
        var hi = lo;
        void Take(ChartCell c)
        {
            lo = new ChartCell(Math.Min(lo.X, c.X), Math.Min(lo.Z, c.Z));
            hi = new ChartCell(Math.Max(hi.X, c.X), Math.Max(hi.Z, c.Z));
        }
        foreach (var cell in chart.Soundings.Keys) Take(cell);
        if (Level is { } level)
        {
            Take(level.Lo);
            Take(level.Hi);
        }
        foreach (var mark in chart.Marks) if (!mark.Complete) Take(ChartCell.Of(mark.Point.Position));
        var room = px - Vector2.One * (2f * FullMargin);
        float scale = Mathf.Min(FullMostPx, Mathf.Min(room.X / (hi.X - lo.X + 1), room.Y / (hi.Z - lo.Z + 1)));
        var view = px / scale;
        var mid = new SVec(lo.X + hi.X + 1, lo.Z + hi.Z + 1) * 0.5f;
        int size = Mathf.CeilToInt(Mathf.Max(view.X, view.Y)) + 9;
        var corner = new ChartCell((int)MathF.Floor(mid.X) - size / 2, (int)MathF.Floor(mid.Y) - size / 2);
        if (observed || corner != _corner || size * size != _seen.Length)
            Sample(chart.Soundings, map, worldOrigin, corner, size);
        _viewport.Size = new Vector2I(Mathf.CeilToInt(px.X), Mathf.CeilToInt(px.Y));
        if (Level is { } box)
        {
            _terrain.SetShaderParameter(SN.Of("level_reach"), box.Reach);
            _terrain.SetShaderParameter(SN.Of("level_lo"), new Vector2(box.Origin.X - _corner.X, box.Origin.Z - _corner.Z));
            _terrain.SetShaderParameter(SN.Of("level_dims"), new Vector2(box.Dims.X, box.Dims.Y));
        }
        else _terrain.SetShaderParameter(SN.Of("level_dims"), Vector2.Zero);
        ChartView.Focus = mid * SeaChart.Cell;
        ChartView.MiniRange = Mathf.Min(px.X, px.Y) / scale * SeaChart.Cell;
        _terrain.SetShaderParameter(SN.Of("view_origin"), new Vector2(mid.X - _corner.X, mid.Y - _corner.Z) - view * 0.5f - Vector2.One * 0.5f);
        _terrain.SetShaderParameter(SN.Of("view_size"), view);
        _terrain.SetShaderParameter(SN.Of("ppm"), scale);
        _terrain.SetShaderParameter(SN.Of("line_px"), scale > 3f ? 2.8f : 2.2f);
        _terrain.SetShaderParameter(SN.Of("band_px"), scale > 4f ? Mathf.Clamp(scale * 3.2f, 14f, 26f) : 16f);
        ChartView.QueueRedraw();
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
                ? map.ChartHeightAt(local) : LevelMap.BlockHeight + ((mask & SeaChart.Water) != 0 ? -2.5f : 2.5f);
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
        if (ChartView.Chart is null || Full) return;
        var font = TitleStyle.Mono;
        // (Her depth and habitat are bottom left since 0.195.0, the level's title kept there; her shells come under this.)
        float below = Diameter + 16f;
        // (No key hint under it since 0.230.0; Tab / Select opens the whole chart again since 0.322.0.)
        if (ChartView.Chart.Pin is { } pin)
            DrawString(font, new Vector2(0f, below), ChartView.PinText(pin), HorizontalAlignment.Center, Diameter, 11, Rim);
    }
}
