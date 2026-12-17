using System.Collections.Generic;
using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.336.0) The HUD's pixel-art look, drawn wholly in code: a chunky 5×7 pixel font (digits, '!', 'x') and small
/// sprites (her shell, a light bomb), each pixel a square of <c>px</c> HUD units, every one with a black outline and a
/// dark drop shadow under it, so they read on bright sand and in the deeps alike.
/// </summary>
public static class PixelHud
{
    /// <summary>The HUD's pixel (in HUD units), and a glyph's cells: 5 wide (6 with its gap), 7 tall.</summary>
    public const float Px = 2.5f;
    public const int GlyphRows = 7, Advance = 6;
    static readonly Color Outline = new(0f, 0f, 0f, 0.95f), Shadow = new(0f, 0f, 0f, 0.42f);

    static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['0'] = new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
        ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
        ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
        ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
        ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
        ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
        ['6'] = new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." },
        ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
        ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
        ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
        ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
        ['x'] = new[] { ".....", ".....", "#...#", ".#.#.", "..#..", ".#.#.", "#...#" },
    };

    /// <summary>A line of text's width (HUD units) at this pixel size.</summary>
    public static float Width(string text, float px = Px) => text.Length == 0 ? 0f : (text.Length * Advance - 1) * px;

    /// <summary>Pixel text with its top-left at <paramref name="at"/>: shadow, outline, then its colour (alpha fades all).</summary>
    public static void Text(CanvasItem c, Vector2 at, string text, Color colour, float px = Px)
    {
        var fill = new List<Vector2I>();
        for (int i = 0; i < text.Length; i++)
        {
            if (!Glyphs.TryGetValue(text[i], out var rows)) continue;
            for (int y = 0; y < GlyphRows; y++)
                for (int x = 0; x < 5; x++)
                    if (rows[y][x] == '#') fill.Add(new Vector2I(i * Advance + x, y));
        }
        // The outline: every cell next to a lit one (8 ways), each drawn once so the shadow's shade stays even.
        var rim = new HashSet<Vector2I>();
        foreach (var p in fill)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    rim.Add(p + new Vector2I(dx, dy));
        Cells(c, at + new Vector2(px, px), rim, Shadow with { A = Shadow.A * colour.A }, px);
        Cells(c, at, rim, Outline with { A = Outline.A * colour.A }, px);
        Cells(c, at, fill, colour, px);
    }

    /// <summary>Pixel text whose right edge ends at <paramref name="right"/>, centred on <paramref name="middleY"/>.</summary>
    public static void TextEndingAt(CanvasItem c, float right, float middleY, string text, Color colour, float px = Px) =>
        Text(c, new Vector2(right - Width(text, px), middleY - GlyphRows * px * 0.5f), text, colour, px);

    /// <summary>Pixel text starting at <paramref name="left"/>, centred on <paramref name="middleY"/>.</summary>
    public static void TextFrom(CanvasItem c, float left, float middleY, string text, Color colour, float px = Px) =>
        Text(c, new Vector2(left, middleY - GlyphRows * px * 0.5f), text, colour, px);

    static void Cells(CanvasItem c, Vector2 at, IEnumerable<Vector2I> cells, Color colour, float px)
    {
        foreach (var p in cells) c.DrawRect(new Rect2(at + new Vector2(p.X, p.Y) * px, new Vector2(px, px)), colour);
    }

    // ───────────────────────── sprites ─────────────────────────

    /// <summary>Her shell, a nautilus seen side on: a pale round shell, its coil a brown line winding in to its eye, lit from the top left.</summary>
    public static readonly string[] Shell =
    {
        "...ooooo...",
        "..owwccco..",
        ".odddddddo.",
        "owwcccccdgo",
        "owdddddcdgo",
        "ocdcocdgdgo",
        "ocdcdddgdgo",
        "ocdccgggdgo",
        ".odddddddo.",
        "..ogggggo..",
        "...ooooo...",
    };

    /// <summary>A light bomb: a violet orb, its pale heart, a gold-white X on it.</summary>
    public static readonly string[] Bomb =
    {
        "...ooooo...",
        "..ovvvvvo..",
        ".ovwppppvo.",
        "ovwxpppxpvo",
        "ovppxpxppvo",
        "ovpppxpppvo",
        "ovppxpxppvo",
        "ovpxpppxpvo",
        ".ovpppppvo.",
        "..ovvvvvo..",
        "...ooooo...",
    };

    static readonly Dictionary<char, Color> Palette = new()
    {
        ['o'] = new(0.06f, 0.04f, 0.07f),
        ['w'] = new(1f, 1f, 0.97f),
        ['c'] = new(1f, 0.93f, 0.8f),
        ['g'] = new(0.9f, 0.68f, 0.42f),
        ['d'] = new(0.58f, 0.36f, 0.22f),
        ['v'] = new(0.56f, 0.3f, 0.92f),
        ['p'] = new(0.86f, 0.74f, 1f),
        ['x'] = new(1f, 0.94f, 0.72f),
    };

    /// <summary>A sprite centred on <paramref name="centre"/>, its shadow first (alpha fades it all).</summary>
    public static void Sprite(CanvasItem c, Vector2 centre, string[] rows, float px = Px, float alpha = 1f)
    {
        var at = centre - new Vector2(rows[0].Length, rows.Length) * px * 0.5f;
        for (int pass = 0; pass < 2; pass++)
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    if (!Palette.TryGetValue(rows[y][x], out var colour)) continue;
                    var cell = new Rect2(at + new Vector2(x, y) * px + (pass == 0 ? new Vector2(px, px) : Vector2.Zero), new Vector2(px, px));
                    c.DrawRect(cell, pass == 0 ? Shadow with { A = Shadow.A * alpha } : colour with { A = alpha });
                }
    }
}
