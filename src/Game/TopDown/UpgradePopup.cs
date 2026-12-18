using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Her upgrade at a light spring (0.282.0, docs/GAME.md §8 "The lumen bank"): the moment her banked lumens reach the
/// next threshold, up to three stat cards (WellTuning.Offer) over the ink overlay. Each shows the stat's emblem in her
/// light, its name, a line of what it does, and its level and effect now (purple) and next (gold). She picks one with the
/// arrows and confirm or the mouse: it is raised at once (Picked), the card flares and sends its light into her, the
/// others dissolve into ink, and the popup fades. No panel: the cards stand on a soft radial shadow.
/// </summary>
public partial class UpgradePopup : Control
{
    public event Action<string>? Picked;

    /// <summary>Open, or still playing out its pick.</summary>
    public bool IsOpen { get; private set; }

    const float FadeIn = 0.45f, FadeOut = 0.35f, PickSeconds = 1.1f, CardW = 300f, CardH = 400f, Gap = 44f;
    static readonly Color Gold = OctoShoots.Game.Ui.DrawerStyle.Gold;
    static readonly Color Purple = new(0.74f, 0.58f, 1f);
    static readonly Color Text = new(0.93f, 0.95f, 0.96f);
    static readonly Color Soft = OctoShoots.Game.Ui.DrawerStyle.Soft;
    static readonly Color Ink = new(0.02f, 0.02f, 0.035f);

    static readonly Dictionary<string, string> Lines = new()
    {
        ["damage"] = "Her shots strike harder.",
        ["rate"] = "She fires faster.",
        ["range"] = "Her shots reach farther.",
        ["speed"] = "She swims faster.",
        ["dash"] = "Her dash comes back sooner.",
        ["carry"] = "She carries more lumens.",
        ["magnet"] = "Lumens drift to her from farther.",
        ["luck"] = "Finer pearls and finds.",
    };

    readonly List<string> _ids = new();
    readonly Dictionary<string, int> _levels = new();
    Vector2 _her;
    float _shown, _pickAge, _openAge;
    /// <summary>(0.318.0) No pick for this long after it opens: a shot or button press already under way cannot choose.</summary>
    const float PickLock = 0.8f;
    int _focus, _picked = -1;
    bool _closing;
    Font _font = null!;

    struct Mote { public Vector2 From, Bend; public float Delay, Life, Size; }
    readonly List<Mote> _motes = new();
    readonly Random _rng = new();

    static GradientTexture2D? _shade;

    /// <summary>A soft round shadow, dark in the middle and gone at its rim: what a menu's contents stand on.</summary>
    public static GradientTexture2D Shade => _shade ??= new GradientTexture2D
    {
        Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient { Colors = new[] { new Color(0f, 0f, 0f, 0.62f), new Color(0f, 0f, 0f, 0f) }, Offsets = new[] { 0f, 1f } },
    };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        _font = OctoShoots.Game.Title.TitleStyle.Slim;
    }

    /// <summary>Shows these stats (WellTuning ids) at her levels; her place on the screen is where the chosen light goes.</summary>
    public void Open(IReadOnlyList<string> ids, IReadOnlyDictionary<string, int> levels, Vector2 her)
    {
        _ids.Clear();
        _ids.AddRange(ids);
        _levels.Clear();
        foreach (var (id, level) in levels) _levels[id] = level;
        _her = her;
        _shown = 0f;
        _openAge = 0f;
        _focus = 0;
        _picked = -1;
        _closing = false;
        _motes.Clear();
        IsOpen = Visible = _ids.Count > 0;
    }

    /// <summary>Gone at once (a new level, her end).</summary>
    public void Shut()
    {
        IsOpen = Visible = false;
        _motes.Clear();
    }

    float Scale => Size.Y / 1080f;

    Rect2 CardRect(int i)
    {
        float s = Scale, w = CardW * s, h = CardH * s, gap = Gap * s;
        float total = _ids.Count * w + (_ids.Count - 1) * gap;
        return new Rect2(new Vector2((Size.X - total) * 0.5f + i * (w + gap), (Size.Y - h) * 0.5f), new Vector2(w, h));
    }

    /// <summary>The card in focus chosen (verification: --dbg-upgrade=pick).</summary>
    public void PickFocused() => Pick(_focus);

    void Pick(int i)
    {
        if (_picked >= 0 || i < 0 || i >= _ids.Count || _openAge < PickLock) return;
        _picked = i;
        _pickAge = 0f;
        var card = CardRect(i);
        for (int k = 0; k < 90; k++)
        {
            var from = card.Position + new Vector2((float)_rng.NextDouble() * card.Size.X, (float)_rng.NextDouble() * card.Size.Y);
            _motes.Add(new Mote
            {
                From = from,
                Bend = (from + _her) * 0.5f + new Vector2((float)_rng.NextDouble() - 0.5f, (float)_rng.NextDouble() - 0.5f) * 420f * Scale,
                Delay = 0.12f + (float)_rng.NextDouble() * 0.3f, Life = 0.55f + (float)_rng.NextDouble() * 0.35f,
                Size = (1.5f + (float)_rng.NextDouble() * 3f) * Scale,
            });
        }
        Picked?.Invoke(_ids[i]);
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        float dt = (float)delta;
        _openAge += dt;
        if (_picked >= 0)
        {
            _pickAge += dt;
            if (_pickAge > PickSeconds) _closing = true;
        }
        _shown = _closing ? Mathf.Max(0f, _shown - dt / FadeOut) : Mathf.Min(1f, _shown + dt / FadeIn);
        if (_closing && _shown <= 0f && _pickAge > PickSeconds + 0.2f) Shut();
        if (_picked < 0 && _openAge >= PickLock)
        {
            if (Input.IsActionJustPressed("ui_left")) _focus = (_focus + _ids.Count - 1) % _ids.Count;
            else if (Input.IsActionJustPressed("ui_right")) _focus = (_focus + 1) % _ids.Count;
            else if (Input.IsActionJustPressed("ui_accept")) Pick(_focus);
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_picked >= 0) return;
        for (int i = 0; i < _ids.Count; i++)
        {
            if (!CardRect(i).HasPoint(GetLocalMousePosition())) continue;
            if (e is InputEventMouseMotion) _focus = i;
            else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                _focus = i;
                Pick(i);
                AcceptEvent();
            }
        }
    }

    public override void _Draw()
    {
        if (!IsOpen || _ids.Count == 0) return;
        float s = Scale, a = _shown * _shown * (3f - 2f * _shown);
        var first = CardRect(0);
        var last = CardRect(_ids.Count - 1);
        var middle = (first.Position + last.End) * 0.5f;
        var reach = new Vector2((last.End.X - first.Position.X) * 0.85f + 300f * s, last.Size.Y * 1.5f);
        DrawTextureRect(Shade, new Rect2(middle - reach, reach * 2f), false, new Color(1f, 1f, 1f, a));
        var title = "Her light grows";
        DrawString(_font, new Vector2(0f, first.Position.Y - 60f * s), title, HorizontalAlignment.Center, Size.X, Mathf.RoundToInt(40 * s), Gold with { A = a });
        DrawString(_font, new Vector2(0f, first.Position.Y - 24f * s), "Choose one to raise for good", HorizontalAlignment.Center, Size.X, Mathf.RoundToInt(20 * s), Soft with { A = a * 0.85f });
        for (int i = 0; i < _ids.Count; i++) DrawCard(i, a);
        DrawMotes();
    }

    void DrawCard(int i, float a)
    {
        float s = Scale;
        var rect = CardRect(i);
        string id = _ids[i];
        var stat = Array.Find(WellTuning.Stats, x => x.Id == id)!;
        int level = _levels.GetValueOrDefault(id);
        bool focused = i == _focus && _picked < 0, chosen = i == _picked;
        float t = _picked < 0 ? 0f : Mathf.Clamp(_pickAge / PickSeconds, 0f, 1f);
        // The chosen card swells and flares; the others sink and go to ink.
        float lift = focused ? -10f * s : 0f, grow = 1f;
        float alpha = a;
        Color edge = focused ? Gold : new Color(0.55f, 0.62f, 0.7f, 0.55f);
        if (_picked >= 0 && !chosen)
        {
            lift = 40f * s * t * t;
            alpha *= Mathf.Max(0f, 1f - t * 1.6f);
        }
        if (chosen)
        {
            grow = 1f + 0.06f * Mathf.Sin(Mathf.Min(t * 2f, 1f) * Mathf.Pi);
            alpha *= Mathf.Max(0f, 1f - Mathf.Max(0f, t - 0.55f) / 0.45f);
            edge = Gold;
        }
        if (alpha <= 0.005f) return;
        var centre = rect.GetCenter() + new Vector2(0f, lift);
        var size = rect.Size * grow;
        rect = new Rect2(centre - size * 0.5f, size);
        // Its body: deep ink-blue glass, her light at its rim.
        DrawRect(rect, new Color(0.03f, 0.05f, 0.08f, 0.78f * alpha));
        if (chosen)
        {
            float flare = Mathf.Sin(Mathf.Min(t * 1.6f, 1f) * Mathf.Pi);
            DrawRect(rect, new Color(1f, 0.86f, 0.55f, 0.55f * flare * alpha));
            for (int r = 1; r <= 3; r++)
                DrawArc(centre, rect.Size.X * (0.4f + t * 0.9f * r / 3f), 0f, Mathf.Tau, 64, Gold with { A = 0.5f * (1f - t) * alpha / r }, 3f * s, true);
        }
        DrawRect(rect, edge with { A = edge.A * alpha }, false, focused || chosen ? 3f * s : 1.5f * s);
        if (_picked >= 0 && !chosen)
        {
            // Ink running down over it as it goes.
            for (int k = 0; k < 7; k++)
            {
                float x = rect.Position.X + rect.Size.X * (k + 0.5f) / 7f;
                float run = rect.Size.Y * Mathf.Clamp(t * (1.3f + 0.35f * Mathf.Sin(k * 2.7f)), 0f, 1f);
                DrawRect(new Rect2(x - 14f * s, rect.Position.Y, 28f * s, run), Ink with { A = 0.85f * a });
                DrawCircle(new Vector2(x, rect.Position.Y + run), 14f * s, Ink with { A = 0.85f * a });
            }
        }
        DrawEmblem(id, rect.Position + new Vector2(rect.Size.X * 0.5f, rect.Size.Y * 0.3f), 62f * s * grow, alpha * (chosen ? 1f : 0.92f));
        float x0 = rect.Position.X, w = rect.Size.X;
        DrawString(_font, new Vector2(x0, rect.Position.Y + rect.Size.Y * 0.58f), stat.Name, HorizontalAlignment.Center, w, Mathf.RoundToInt(28 * s), Text with { A = alpha });
        DrawMultilineString(_font, new Vector2(x0 + 24f * s, rect.Position.Y + rect.Size.Y * 0.67f), Lines.GetValueOrDefault(id, ""),
            HorizontalAlignment.Center, w - 48f * s, Mathf.RoundToInt(18 * s), -1, Soft with { A = alpha * 0.9f });
        // Level and effect: now in purple, next in gold.
        DrawPair(rect, rect.Position.Y + rect.Size.Y * 0.84f, $"Level {level}", $"{level + 1}", alpha, 22);
        DrawPair(rect, rect.Position.Y + rect.Size.Y * 0.93f, WellTuning.Effect(id, level), WellTuning.Effect(id, level + 1), alpha, 20);
    }

    void DrawPair(Rect2 rect, float y, string now, string next, float alpha, int fontSize)
    {
        float s = Scale;
        int size = Mathf.RoundToInt(fontSize * s);
        string arrow = "  →  ";
        float wNow = _font.GetStringSize(now, HorizontalAlignment.Left, -1, size).X;
        float wArrow = _font.GetStringSize(arrow, HorizontalAlignment.Left, -1, size).X;
        float wNext = _font.GetStringSize(next, HorizontalAlignment.Left, -1, size).X;
        float x = rect.Position.X + (rect.Size.X - wNow - wArrow - wNext) * 0.5f;
        DrawString(_font, new Vector2(x, y), now, HorizontalAlignment.Left, -1, size, Purple with { A = alpha });
        DrawString(_font, new Vector2(x + wNow, y), arrow, HorizontalAlignment.Left, -1, size, Soft with { A = alpha * 0.7f });
        DrawString(_font, new Vector2(x + wNow + wArrow, y), next, HorizontalAlignment.Left, -1, size, Gold with { A = alpha });
    }

    /// <summary>Each stat's emblem, drawn in her light: a burst (damage), chevrons (rate), a long arrow (range), a body
    /// with its wake (speed), a bolt (dash), an orb in its ring (carry), motes drawn into an orb (magnet), a four-point star (luck).</summary>
    void DrawEmblem(string id, Vector2 c, float r, float alpha)
    {
        float s = Scale, width = 3.5f * s;
        var col = new Color(1f, 0.9f, 0.62f, alpha);
        DrawCircle(c, r * 1.15f, new Color(1f, 0.82f, 0.45f, 0.10f * alpha));
        switch (id)
        {
            case "damage":
                for (int k = 0; k < 8; k++)
                {
                    var d = Vector2.Right.Rotated(k * Mathf.Tau / 8f);
                    DrawLine(c + d * r * 0.25f, c + d * r * (k % 2 == 0 ? 0.95f : 0.6f), col, width, true);
                }
                DrawCircle(c, r * 0.18f, col);
                break;
            case "rate":
                for (int k = 0; k < 3; k++)
                {
                    float x = c.X - r * 0.55f + k * r * 0.45f;
                    DrawPolyline(new[] { new Vector2(x, c.Y - r * 0.5f), new Vector2(x + r * 0.35f, c.Y), new Vector2(x, c.Y + r * 0.5f) }, col, width, true);
                }
                break;
            case "range":
                DrawLine(c + new Vector2(-r * 0.9f, 0f), c + new Vector2(r * 0.8f, 0f), col, width, true);
                DrawPolyline(new[] { c + new Vector2(r * 0.45f, -r * 0.35f), c + new Vector2(r * 0.9f, 0f), c + new Vector2(r * 0.45f, r * 0.35f) }, col, width, true);
                DrawCircle(c + new Vector2(-r * 0.9f, 0f), r * 0.12f, col);
                break;
            case "speed":
                DrawCircle(c + new Vector2(r * 0.35f, 0f), r * 0.3f, col);
                for (int k = -1; k <= 1; k++)
                    DrawLine(c + new Vector2(-r * 0.9f, k * r * 0.28f), c + new Vector2(-r * 0.05f, k * r * 0.28f), col with { A = alpha * (k == 0 ? 1f : 0.6f) }, width, true);
                break;
            case "dash":
                DrawPolyline(new[] { c + new Vector2(r * 0.25f, -r * 0.95f), c + new Vector2(-r * 0.3f, r * 0.05f), c + new Vector2(r * 0.2f, r * 0.05f),
                    c + new Vector2(-r * 0.25f, r * 0.95f) }, col, width * 1.2f, true);
                break;
            case "carry":
                DrawArc(c, r * 0.8f, 0f, Mathf.Tau, 48, col, width, true);
                DrawCircle(c, r * 0.38f, col);
                break;
            case "magnet":
                DrawCircle(c, r * 0.25f, col);
                for (int k = 0; k < 6; k++)
                {
                    var d = Vector2.Right.Rotated(k * Mathf.Tau / 6f + 0.3f);
                    DrawCircle(c + d * r * 0.9f, r * 0.1f, col);
                    DrawLine(c + d * r * 0.72f, c + d * r * 0.42f, col with { A = alpha * 0.6f }, width * 0.7f, true);
                }
                break;
            default:
                var star = new Vector2[9];
                for (int k = 0; k < 8; k++) star[k] = c + Vector2.Up.Rotated(k * Mathf.Tau / 8f) * r * (k % 2 == 0 ? 0.95f : 0.25f);
                star[8] = star[0];
                DrawPolyline(star, col, width, true);
                break;
        }
    }

    void DrawMotes()
    {
        if (_picked < 0) return;
        foreach (var m in _motes)
        {
            float t = (_pickAge - m.Delay) / m.Life;
            if (t < 0f || t > 1f) continue;
            float e = t * t * (3f - 2f * t);
            // A curve from the card through its bend into her.
            var p = m.From.Lerp(m.Bend, e).Lerp(m.Bend.Lerp(_her, e), e);
            float fade = Mathf.Sin(t * Mathf.Pi);
            DrawCircle(p, m.Size * 2.6f, new Color(1f, 0.8f, 0.4f, 0.18f * fade));
            DrawCircle(p, m.Size, new Color(1f, 0.96f, 0.85f, 0.95f * fade));
        }
        // Her light taking it in: a ring at her as the motes land.
        float land = Mathf.Clamp((_pickAge - 0.55f) / 0.5f, 0f, 1f);
        if (land > 0f && land < 1f)
            DrawArc(_her, (20f + 90f * land) * Scale, 0f, Mathf.Tau, 48, Gold with { A = 0.7f * (1f - land) }, 3f * Scale, true);
    }
}
