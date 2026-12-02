using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// The mouse pointer while she plays with the mouse (TopDownMain) and on the title screen (TitleMain): a small orange
/// crosshair of her four gonads, its hot spot at its heart.
/// </summary>
public static class GonadCursor
{
    static ImageTexture? _texture;
    /// <summary>The loading crosshairs (Loading), by step.</summary>
    static readonly ImageTexture?[] _loading = new ImageTexture?[Steps + 1];
    /// <summary>Each gonad fills in this many steps.</summary>
    const int PerGonad = 4, Steps = 4 * PerGonad;
    static int _shown = -1;

    /// <summary>The crosshair for the arrow and the pointing hand (the menus' buttons) alike.</summary>
    public static void Use()
    {
        var image = Texture();
        var hot = new Vector2(image.GetWidth(), image.GetHeight()) * 0.5f;
        Input.SetCustomMouseCursor(image, Input.CursorShape.Arrow, hot);
        Input.SetCustomMouseCursor(image, Input.CursorShape.PointingHand, hot);
    }

    /// <summary>
    /// The crosshair as her next shot loads (0 just fired, 1 ready, PlaneWorld.ShotLoad): ready, every gonad lit; just
    /// fired, all four faded to a faint dark; then each regains its colour in turn, clockwise from the top right. The dot
    /// at its heart always lit. Set as the pointer only when its step changes.
    /// </summary>
    public static void UseLoading(float load)
    {
        int step = Step(load);
        if (step == _shown) return;
        _shown = step;
        var image = Loading(load);
        var hot = new Vector2(image.GetWidth(), image.GetHeight()) * 0.5f;
        Input.SetCustomMouseCursor(image, Input.CursorShape.Arrow, hot);
        Input.SetCustomMouseCursor(image, Input.CursorShape.PointingHand, hot);
    }

    static int Step(float load) => Mathf.Clamp(Mathf.FloorToInt(load * Steps + 1e-4f), 0, Steps);

    /// <summary>The crosshair at this much of her next shot loaded (UseLoading's), for the controller's crosshair too.</summary>
    public static ImageTexture Loading(float load)
    {
        int step = Step(load);
        if (step == Steps) return Texture();
        if (_loading[step] is { } made) return made;
        var lit = new float[4];
        // (Clockwise on screen from the top right: the gonads at 315°, 45°, 135°, 225°.)
        int[] order = { 3, 0, 1, 2 };
        for (int i = 0; i < 4; i++) lit[order[i]] = Mathf.Clamp((step - i * PerGonad) / (float)PerGonad, 0f, 1f);
        return _loading[step] = ImageTexture.CreateFromImage(Draw(32, new Color(1f, 0.58f, 0.18f), lit));
    }

    /// <summary>Back to the system's own pointers.</summary>
    public static void Release()
    {
        _shown = -1;
        Input.SetCustomMouseCursor(null, Input.CursorShape.Arrow);
        Input.SetCustomMouseCursor(null, Input.CursorShape.PointingHand);
    }

    /// <summary>
    /// The crosshair: her four gonads, small horseshoes at the quarters (as on her bell, at 45°), open toward the middle
    /// where she aims, in her warm orange with a dark edge so it reads on bright sand and in the deeps; a dot at its heart.
    /// </summary>
    public static ImageTexture Texture()
    {
        if (_texture is not null) return _texture;
        var image = Draw(32, new Color(1f, 0.58f, 0.18f));
        // Verification: --dbg-crosshair=path saves it.
        _texture = ImageTexture.CreateFromImage(image);
        // (And its loading steps beside it: name_load0.png …)
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--dbg-crosshair="))
            {
                string path = arg["--dbg-crosshair=".Length..];
                image.SavePng(path);
                for (int step = 0; step < Steps; step += 2)
                    Loading(step / (float)Steps).GetImage().SavePng(path.Replace(".png", $"_load{step}.png"));
            }
        return _texture;
    }

    /// <summary>The emblem at this size (drawn on a 32-unit square, scaled to it).</summary>
    static Image Draw(int size, Color orange, float[]? lit = null)
    {
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float unit = 32f / size;
        var edge = new Color(0.12f, 0.05f, 0.02f, 0.85f);
        var c = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var q = (new Vector2(x + 0.5f, y + 0.5f) - c) * unit;
                float ink = 0f, line = 0f, glow = 1f;
                for (int k = 0; k < 4; k++)
                {
                    float a = Mathf.Pi * 0.25f + k * Mathf.Pi * 0.5f;
                    var at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8.5f;
                    var d = q - at;
                    // Open toward the middle.
                    float open = d.Length() > 1e-3f ? d.Normalized().Dot(-at.Normalized()) : 0f;
                    if (open > 0.55f) continue;
                    float ring = Mathf.Abs(d.Length() - 4f);
                    float l = Mathf.Clamp(1.6f - ring, 0f, 1f), n = Mathf.Clamp(2.9f - ring, 0f, 1f);
                    if (n > ink) glow = lit?[k] ?? 1f;
                    line = Mathf.Max(line, l);
                    ink = Mathf.Max(ink, n);
                }
                float dot = q.Length();
                float dotLine = Mathf.Clamp(1.8f - dot, 0f, 1f), dotInk = Mathf.Clamp(3f - dot, 0f, 1f);
                // (The dot is always lit.)
                if (dotInk > 0f) glow = 1f;
                line = Mathf.Max(line, dotLine);
                ink = Mathf.Max(ink, dotInk);
                if (ink <= 0f) continue;
                // Unlit, a gonad is a faint dark shape: its edge's ink, its middle barely warm.
                var bright = edge.Lerp(orange, line);
                var faint = edge.Lerp(orange * 0.35f, line) with { A = 1f };
                var col = faint.Lerp(bright, glow);
                float alpha = Mathf.Max(edge.A * ink, line);
                image.SetPixel(x, y, col with { A = alpha * Mathf.Lerp(0.45f, 1f, glow) });
            }
        return image;
    }
}
