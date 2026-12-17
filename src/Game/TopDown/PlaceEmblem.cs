using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.TopDown;

/// <summary>The places' emblems (TopoMap's badges, 0.323.0 shared with the minimap): drawn on any canvas item.</summary>
public static class PlaceEmblem
{
    internal static readonly Color Ink = new(0.18f, 0.18f, 0.18f);

    /// <summary>
    /// A place's emblem: a badge in its landmark colour, ink-rimmed, with its sign — the start a pennant, the way down
    /// the evacuation sign (a figure running out of a door, on a green plate), the shop a dollar, a clam room a pearl in
    /// an open clam, a shell cache a shell, a curse den a spider, a secret a question mark.
    /// </summary>
    public static void Poi(CanvasItem c, PoiKind kind, Vector2 p, Font font, float k)
    {
        if (kind is PoiKind.Exit or PoiKind.Hole)
        {
            DrawExitSign(c, p, k);
            return;
        }
        c.DrawCircle(p, 9.5f * k, Ink);
        c.DrawCircle(p, 8f * k, LevelView.PoiColor(kind));
        switch (kind)
        {
            case PoiKind.Start:
                // A pennant on its pole.
                c.DrawLine(p + new Vector2(-3f, 5f) * k, p + new Vector2(-3f, -5f) * k, Ink, 1.5f * k, true);
                c.DrawColoredPolygon(new[] { p + new Vector2(-3f, -5f) * k, p + new Vector2(4.5f, -2.5f) * k, p + new Vector2(-3f, 0f) * k }, Ink);
                break;
            case PoiKind.Shop:
                c.DrawArc(p, 6f * k, 0f, Mathf.Tau, 24, new Color(1f, 1f, 1f, 0.45f), 1f * k, true);
                Glyph(c, font, p, "$", 15, k);
                break;
            case PoiKind.TreasureCave:
                DrawClam(c, p, k);
                break;
            case PoiKind.ShellCache:
                DrawScallop(c, p + new Vector2(0f, -1f) * k, k);
                break;
            case PoiKind.CurseDen:
                DrawSpider(c, p, k);
                break;
            case PoiKind.Secret:
                Glyph(c, font, p, "?", 15, k);
                break;
            case PoiKind.CrabDeal:
                Glyph(c, font, p, "X", 13, k);
                break;
            default:
                Glyph(c, font, p, "!", 15, k);
                break;
        }
    }

    /// <summary>A glyph in ink, centred on the badge.</summary>
    internal static void Glyph(CanvasItem c, Font font, Vector2 p, string text, int size, float k)
    {
        int px = Mathf.RoundToInt(size * k);
        var extent = font.GetStringSize(text, HorizontalAlignment.Left, -1, px);
        c.DrawString(font, p + new Vector2(-extent.X * 0.5f, px * 0.36f), text, HorizontalAlignment.Left, -1, px, Ink);
    }

    /// <summary>The way down: the evacuation sign — a white figure running out through a door, on a green plate.</summary>
    internal static void DrawExitSign(CanvasItem c, Vector2 p, float k)
    {
        var plate = new Color(0.05f, 0.62f, 0.32f);
        c.DrawRect(new Rect2(p - new Vector2(10f, 8.5f) * k, new Vector2(20f, 17f) * k), Ink);
        c.DrawRect(new Rect2(p - new Vector2(8.6f, 7.1f) * k, new Vector2(17.2f, 14.2f) * k), plate);
        var white = new Color(0.97f, 0.97f, 0.95f);
        Vector2 V(float x, float y) => p + new Vector2(x, y) * k;
        // The door, on the right: its frame, open.
        c.DrawRect(new Rect2(V(3.2f, -5.6f), new Vector2(4.2f, 11.2f) * k), white, false, 1.2f * k);
        // The figure, running toward it.
        c.DrawCircle(V(-1.2f, -4.6f), 1.5f * k, white);
        c.DrawLine(V(-1.8f, -2.6f), V(-3f, 1.2f), white, 1.9f * k, true);
        c.DrawLine(V(-3f, 1.2f), V(-0.4f, 2.6f), white, 1.5f * k, true);
        c.DrawLine(V(-0.4f, 2.6f), V(0.2f, 5.4f), white, 1.5f * k, true);
        c.DrawLine(V(-3f, 1.2f), V(-5.2f, 3.4f), white, 1.5f * k, true);
        c.DrawLine(V(-5.2f, 3.4f), V(-7f, 3f), white, 1.5f * k, true);
        c.DrawLine(V(-2f, -1.8f), V(0.8f, -0.4f), white, 1.4f * k, true);
        c.DrawLine(V(-2f, -1.8f), V(-4.6f, -1f), white, 1.4f * k, true);
    }

    /// <summary>A clam room: a pearl lying in an open clam — the lower valve a bowl, the upper raised clear above it.</summary>
    internal static void DrawClam(CanvasItem c, Vector2 p, float k)
    {
        Vector2 V(float x, float y) => p + new Vector2(x, y) * k;
        var gold = LevelView.PoiColor(PoiKind.TreasureCave);
        // The upper valve, raised: a scalloped, ribbed dome over the gap.
        var upper = new List<Vector2>();
        for (int i = 0; i <= 12; i++)
        {
            float a = Mathf.Pi * (1f + i / 12f), bump = 1f + 0.07f * Mathf.Cos(i * Mathf.Pi);
            upper.Add(V(Mathf.Cos(a) * 6f * bump, -2f + Mathf.Sin(a) * 4.6f * bump));
        }
        Fan(c, V(0f, -2f), upper, Ink);
        // Three crisp ribs (antialiased ones feather over the whole valve at map size).
        for (int i = 1; i <= 5; i += 2)
        {
            float a = Mathf.Pi * (1f + i / 6f);
            c.DrawLine(V(Mathf.Cos(a) * 1.6f, -2.4f + Mathf.Sin(a) * 1.2f), V(Mathf.Cos(a) * 4.8f, -2.4f + Mathf.Sin(a) * 3.6f), gold, Mathf.Max(1f, 0.5f * k));
        }
        // The lower valve: a shallow bowl.
        var lower = new List<Vector2>();
        for (int i = 0; i <= 12; i++)
        {
            float a = Mathf.Pi * i / 12f;
            lower.Add(V(Mathf.Cos(a) * 6.4f, 2f + Mathf.Sin(a) * 3.6f));
        }
        Fan(c, V(0f, 2f), lower, Ink);
        // The pearl, sitting in it, in the open gap.
        c.DrawCircle(V(0f, 0.6f), 2.5f * k, new Color(0.98f, 0.96f, 0.92f));
        c.DrawArc(V(0f, 0.6f), 2.5f * k, 0f, Mathf.Tau, 16, Ink, 0.7f * k, true);
        c.DrawCircle(V(-0.8f, -0.2f), 0.75f * k, Colors.White);
    }

    /// <summary>A shell cache: the shell the HUD counts (HudView.DrawShell), cream on its badge.</summary>
    internal static void DrawScallop(CanvasItem c, Vector2 p, float k)
    {
        float size = 6.4f * k;
        var hinge = p + new Vector2(0f, size * 0.55f);
        var rim = new List<Vector2>();
        for (int i = 0; i <= 12; i++)
        {
            float a = Mathf.Pi * (1.15f + 0.7f * i / 12f);
            float bump = 1f + 0.06f * Mathf.Cos(i * Mathf.Pi);
            rim.Add(hinge + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 1.05f * bump);
        }
        var cream = new Color(1f, 0.95f, 0.85f);
        Fan(c, hinge, rim, cream);
        var poly = new List<Vector2> { hinge };
        poly.AddRange(rim);
        // Its ribs only where there is room for them (the legend's small badges keep the plain fan).
        if (k >= 1.2f)
            for (int i = 3; i <= 9; i += 3) c.DrawLine(hinge, hinge + (rim[i] - hinge) * 0.9f, Ink, Mathf.Max(1f, 0.5f * k));
        poly.Add(hinge);
        c.DrawPolyline(poly.ToArray(), Ink, 1f, true);
        c.DrawRect(new Rect2(hinge - new Vector2(size * 0.28f, size * 0.12f), new Vector2(size * 0.56f, size * 0.22f)), cream);
    }

    /// <summary>
    /// A filled fan: triangles from its centre to each step of its rim, handed straight to the canvas (small scalloped
    /// outlines defeat the polygon triangulator).
    /// </summary>
    internal static void Fan(CanvasItem c, Vector2 centre, List<Vector2> rim, Color col)
    {
        var points = new Vector2[rim.Count + 1];
        var colors = new Color[rim.Count + 1];
        points[0] = centre;
        for (int i = 0; i < rim.Count; i++) points[i + 1] = rim[i];
        System.Array.Fill(colors, col);
        var indices = new int[(rim.Count - 1) * 3];
        for (int i = 0; i < rim.Count - 1; i++)
        {
            indices[i * 3] = 0;
            indices[i * 3 + 1] = i + 1;
            indices[i * 3 + 2] = i + 2;
        }
        RenderingServer.CanvasItemAddTriangleArray(c.GetCanvasItem(), indices, points, colors);
    }

    /// <summary>A curse den: a spider — a small body on eight long, jointed legs.</summary>
    internal static void DrawSpider(CanvasItem c, Vector2 p, float k)
    {
        Vector2 V(float x, float y) => p + new Vector2(x, y) * k;
        for (int side = -1; side <= 1; side += 2)
            for (int leg = 0; leg < 4; leg++)
            {
                float y = -1.4f + leg * 1f;
                var knee = V(side * 3.8f, -4.2f + leg * 2.4f);
                var foot = V(side * 6.4f, -2.2f + leg * 2.6f);
                c.DrawLine(V(side * 0.8f, y), knee, Ink, 1.1f * k, true);
                c.DrawLine(knee, foot, Ink, 1.1f * k, true);
            }
        c.DrawCircle(V(0f, 1.4f), 2.3f * k, Ink);
        c.DrawCircle(V(0f, -1.6f), 1.5f * k, Ink);
        c.DrawCircle(V(-0.6f, -2f), 0.45f * k, new Color(1f, 0.85f, 0.85f));
        c.DrawCircle(V(0.6f, -2f), 0.45f * k, new Color(1f, 0.85f, 0.85f));
    }

    /// <summary>
    /// A charted place's badge (the minimap and the whole-screen map): its colour, ink-rimmed, with its drawn sign, as
    /// TopoMap's places: a clam for a pearl, a shell for a cache, a dollar for a shop; a cross for a spring, a sun for a
    /// light room, a crab, a shrine's arch, a crossed arena, an arrow down a dive, a diamond a habitat site.
    /// </summary>
    public static void Chart(CanvasItem c, ChartPlace place, Vector2 p, Color colour, Font font, float k)
    {
        Vector2 V(float x, float y) => p + new Vector2(x, y) * k;
        c.DrawCircle(p, 9.5f * k, Ink);
        c.DrawCircle(p, 8f * k, colour);
        float w = Mathf.Max(1f, 1.6f * k);
        switch (place)
        {
            case ChartPlace.Treasure or ChartPlace.GuardedPearl:
                DrawClam(c, p, k);
                break;
            case ChartPlace.Cache:
                DrawScallop(c, p + new Vector2(0f, -1f) * k, k);
                break;
            case ChartPlace.Shop:
                Glyph(c, font, p, "$", 15, k);
                break;
            case ChartPlace.SecretChamber:
                Glyph(c, font, p, "?", 15, k);
                break;
            case ChartPlace.Spring:
                c.DrawLine(V(0f, -5f), V(0f, 5f), Ink, w * 1.4f, true);
                c.DrawLine(V(-5f, 0f), V(5f, 0f), Ink, w * 1.4f, true);
                break;
            case ChartPlace.Arena:
                c.DrawLine(V(-4.2f, -4.2f), V(4.2f, 4.2f), Ink, w * 1.3f, true);
                c.DrawLine(V(-4.2f, 4.2f), V(4.2f, -4.2f), Ink, w * 1.3f, true);
                break;
            case ChartPlace.LightRoom:
                c.DrawCircle(p, 2.6f * k, Ink);
                for (int i = 0; i < 8; i++)
                {
                    var d = Vector2.FromAngle(i * Mathf.Tau / 8f);
                    c.DrawLine(p + d * 3.8f * k, p + d * 5.8f * k, Ink, w, true);
                }
                break;
            case ChartPlace.Dive:
                c.DrawLine(V(0f, -5f), V(0f, 1f), Ink, w * 1.3f, true);
                c.DrawColoredPolygon(new[] { V(-4f, 0f), V(4f, 0f), V(0f, 5.2f) }, Ink);
                break;
            case ChartPlace.HabitatSite:
                c.DrawPolyline(new[] { V(0f, -5f), V(4.2f, 0f), V(0f, 5f), V(-4.2f, 0f), V(0f, -5f) }, Ink, w, true);
                break;
            case ChartPlace.Shrine:
                c.DrawLine(V(-3.5f, 4.5f), V(-3.5f, -1f), Ink, w, true);
                c.DrawLine(V(3.5f, 4.5f), V(3.5f, -1f), Ink, w, true);
                c.DrawArc(V(0f, -1f), 3.5f * k, Mathf.Pi, Mathf.Tau, 12, Ink, w, true);
                c.DrawCircle(V(0f, 1.6f), 1.5f * k, Ink);
                break;
            case ChartPlace.Crab:
                c.DrawCircle(V(0f, 1.2f), 3f * k, Ink);
                c.DrawCircle(V(-3.6f, -3f), 1.6f * k, Ink);
                c.DrawCircle(V(3.6f, -3f), 1.6f * k, Ink);
                c.DrawLine(V(-2f, -0.5f), V(-3.4f, -2.4f), Ink, w, true);
                c.DrawLine(V(2f, -0.5f), V(3.4f, -2.4f), Ink, w, true);
                break;
            case ChartPlace.Arrival:
                c.DrawLine(V(-3f, 5f), V(-3f, -5f), Ink, 1.5f * k, true);
                c.DrawColoredPolygon(new[] { V(-3f, -5f), V(4.5f, -2.5f), V(-3f, 0f) }, Ink);
                break;
            default:
                Glyph(c, font, p, "!", 15, k);
                break;
        }
    }
}
