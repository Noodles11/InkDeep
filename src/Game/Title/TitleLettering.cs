using System;
using System.Runtime.InteropServices;
using Godot;

namespace OctoShoots.Game.Title;

/// <summary>One word's ink mask, shared by its drawing, beam shadows, and shot contact.</summary>
sealed class TitleLettering
{
    const int SampleScale = 2, Padding = 28;
    const float Diagonal = 1.414214f;

    readonly Button _button;
    readonly int _fontSize;
    ColorRect? _surface;
    float[] _distance = Array.Empty<float>();
    Vector2 _target;
    Transform2D _toScreen = Transform2D.Identity, _fromScreen = Transform2D.Identity;

    public Rect2I AtlasRegion { get; }
    public ShaderMaterial? Material { get; private set; }
    public bool Visible => _surface?.IsVisibleInTree() == true;
    public Vector2 Target => _surface is null ? _button.GetGlobalRect().GetCenter() : _toScreen * _target;

    public TitleLettering(Button button, SubViewport atlas, int top)
    {
        _button = button;
        var font = button.GetThemeFont("font");
        _fontSize = button.GetThemeFontSize("font_size");
        int size = _fontSize * SampleScale;
        var inkSize = font.GetStringSize(button.Text, fontSize: size);
        var bounds = new Vector2I(Mathf.CeilToInt(inkSize.X), Mathf.CeilToInt(inkSize.Y)) + Vector2I.One * (2 * Padding * SampleScale);
        AtlasRegion = new Rect2I(0, top, bounds.X, bounds.Y);
        var ink = TitleStyle.Text(button.Text, size, Colors.White, font, HorizontalAlignment.Center);
        ink.VerticalAlignment = VerticalAlignment.Center;
        ink.Position = AtlasRegion.Position;
        ink.Size = bounds;
        atlas.AddChild(ink);
    }

    public void ReadMask(Image atlas, Shader shader, Color ink, Color outline)
    {
        using var glyph = atlas.GetRegion(AtlasRegion);
        byte[] pixels = glyph.GetData();
        int width = AtlasRegion.Size.X, height = AtlasRegion.Size.Y, count = width * height;
        var toInk = new float[count];
        var toWater = new float[count];
        var data = new float[count * 2];
        var centre = (Vector2)AtlasRegion.Size * 0.5f;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            byte alpha = pixels[i * 4 + 3];
            bool solid = alpha >= 128;
            toInk[i] = solid ? 0f : count;
            toWater[i] = solid ? count : 0f;
            data[i * 2 + 1] = alpha / 255f;
            if (!solid) continue;
            var at = new Vector2(i % width + 0.5f, i / width + 0.5f);
            float distance = at.DistanceSquaredTo(centre);
            if (distance >= nearest) continue;
            _target = at / SampleScale;
            nearest = distance;
        }
        if (float.IsPositiveInfinity(nearest)) return;

        Measure(toInk, width, height);
        Measure(toWater, width, height);
        _distance = new float[count];
        for (int i = 0; i < count; i++)
        {
            float d = toInk[i] - toWater[i];
            data[2 * i] = _distance[i] = (d - MathF.CopySign(0.5f, d)) / SampleScale;
        }
        using var field = Image.CreateFromData(width, height, false, Image.Format.Rgf, MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("glyph", ImageTexture.CreateFromImage(field));
        material.SetShaderParameter("ink", ink);
        material.SetShaderParameter("outline", outline);
        Material = material;
        _surface = new ColorRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = material,
            Size = (Vector2)AtlasRegion.Size / SampleScale,
        };
        _button.AddChild(_surface);
        foreach (string state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_focus_color", "font_hover_pressed_color", "font_disabled_color" })
            _button.AddThemeColorOverride(state, Colors.Transparent);
        _button.AddThemeConstantOverride("outline_size", 0);
    }

    public void Layout()
    {
        if (_surface is null) return;
        _surface.Position = (_button.Size - _surface.Size) * 0.5f;
        _toScreen = _surface.GetGlobalTransformWithCanvas();
        _fromScreen = _toScreen.AffineInverse();
    }

    public void Sync(Vector3 origin, Vector3 x, Vector3 y, float wakeTime, float ringWidthPx, bool reduced)
    {
        if (Material is not { } m) return;
        float scale = _toScreen.X.Length();
        m.SetShaderParameter("plane_origin", origin);
        m.SetShaderParameter("plane_x", x);
        m.SetShaderParameter("plane_y", y);
        m.SetShaderParameter("screen_scale", scale);
        m.SetShaderParameter("ring_width", ringWidthPx / Mathf.Max(scale, 0.01f));
        var spread = Vector3.Zero;
        var alpha = Vector3.Zero;
        for (int beat = 0; beat < TopDown.MurklingWake.RingCount; beat++)
        {
            float t = TopDown.MurklingWake.Progress(wakeTime, beat);
            if (t is < 0f or >= 1f || reduced && beat > 0) continue;
            spread[beat] = reduced ? 0f : _fontSize * 0.70f * TopDown.MurklingWake.Expansion(t);
            alpha[beat] = TopDown.MurklingWake.Opacity(t);
        }
        m.SetShaderParameter("ring_spread", spread);
        m.SetShaderParameter("ring_alpha", alpha);
    }

    public bool NearInk(Vector2 screen)
    {
        var at = _fromScreen * screen;
        return Visible && new Rect2(Vector2.Zero, _surface!.Size).HasPoint(at) && Distance(at) <= 1.5f;
    }

    /// <summary>March toward the ink using the same signed distances that shade its edges.</summary>
    public bool FirstHit(Vector2 from, Vector2 to, Vector2 dissolveOrigin, Vector2 dissolveDirection, float front, out float fraction)
    {
        fraction = 1f;
        if (!Visible) return false;
        var start = _fromScreen * from;
        var delta = _fromScreen * to - start;
        float length = delta.Length();
        if (length < 0.001f) return false;
        var dir = delta / length;
        float enter = 0f, exit = length;
        var size = _surface!.Size;
        if (!Clip(start.X, dir.X, 0f, size.X, ref enter, ref exit) || !Clip(start.Y, dir.Y, 0f, size.Y, ref enter, ref exit)) return false;
        // The rough front is drawn in the shader. Remove the spent ink behind it from the light's path.
        if (front > -99999f && !Clip((from - dissolveOrigin).Dot(dissolveDirection),
            (to - from).Dot(dissolveDirection) / length, front, float.PositiveInfinity, ref enter, ref exit)) return false;
        for (float d = enter; d <= exit;)
        {
            float edge = Distance(start + dir * d);
            if (edge <= 0f)
            {
                fraction = d / length;
                return true;
            }
            d += Mathf.Max(0.12f, edge * 0.65f);
        }
        return false;
    }

    float Distance(Vector2 at)
    {
        var p = (at * SampleScale - Vector2.One * 0.5f).Clamp(Vector2.Zero, (Vector2)AtlasRegion.Size - new Vector2(1.001f, 1.001f));
        int width = AtlasRegion.Size.X, x = (int)p.X, y = (int)p.Y, i = y * width + x;
        return Mathf.Lerp(Mathf.Lerp(_distance[i], _distance[i + 1], p.X - x),
            Mathf.Lerp(_distance[i + width], _distance[i + width + 1], p.X - x), p.Y - y);
    }

    static bool Clip(float from, float dir, float low, float high, ref float enter, ref float exit)
    {
        if (Mathf.Abs(dir) < 1e-5f) return from >= low && from <= high;
        float a = (low - from) / dir, b = (high - from) / dir;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        exit = Mathf.Min(exit, Mathf.Max(a, b));
        return enter <= exit;
    }

    // Two chamfer passes leave the distance to the nearest pixel of the other side of the silhouette.
    static void Measure(float[] d, int width, int height)
    {
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            if (x > 0) d[i] = MathF.Min(d[i], d[i - 1] + 1f);
            if (y == 0) continue;
            d[i] = MathF.Min(d[i], d[i - width] + 1f);
            if (x > 0) d[i] = MathF.Min(d[i], d[i - width - 1] + Diagonal);
            if (x + 1 < width) d[i] = MathF.Min(d[i], d[i - width + 1] + Diagonal);
        }
        for (int y = height - 1; y >= 0; y--)
        for (int x = width - 1; x >= 0; x--)
        {
            int i = y * width + x;
            if (x + 1 < width) d[i] = MathF.Min(d[i], d[i + 1] + 1f);
            if (y + 1 == height) continue;
            d[i] = MathF.Min(d[i], d[i + width] + 1f);
            if (x + 1 < width) d[i] = MathF.Min(d[i], d[i + width + 1] + Diagonal);
            if (x > 0) d[i] = MathF.Min(d[i], d[i + width - 1] + Diagonal);
        }
    }
}
