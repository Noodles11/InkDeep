using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Floating numbers for the damage her light deals to creatures and bosses (docs/CORRUPTION.md, "Damage numbers"): each
/// shot, burst or snap shows its amount where it landed (hits on one spot within Combine of each other, a spread's pellets,
/// in one number that pops again as each adds to it), and her light's steady burn (PlaneEventType.LightBurned, a
/// sliver each step) is gathered into one number a creature every <see cref="Gather"/> seconds. Hits on her show none
/// (ink splatters off her bell instead, BellView.Splatter).
/// <para>
/// Drawn on the screen, not in the world: the same size in pixels however the camera zooms or tilts (scaled only with
/// the window, as the HUD is), each pinned to the point it rose from and drifting up the screen. A warm, bright gold in
/// a slim face (Nunito Regular), kept legible on the water by a dark warm outline and a soft shadow. Never over one
/// another: a new number starts just above any it would cover, and live ones are eased apart.
/// </para>
/// </summary>
public partial class DamageNumbers : Control
{
    const float Life = 0.95f, Pop = 1.3f;
    /// <summary>How far a number rises up the screen over its life, and its font size (px at 1080 lines).</summary>
    const float Rise = 64f, FontPx = 30f;
    /// <summary>Its start above the point it rose from (m, above her plane; a boss's a little higher).</summary>
    const float Height = 1.1f;
    /// <summary>Her steady burn: gathered this long (s) into one number, from whatever burned within this reach (m).</summary>
    const float Gather = 0.4f, GatherReach = 1.6f;
    /// <summary>Hits on one spot this close together (s; a spread of shots, 0.246.0) add up in one number, which pops again.</summary>
    const float Combine = 0.3f;
    /// <summary>Space kept between two numbers (px at 1080 lines).</summary>
    const float Gap = 3f;

    static readonly Color Gold = new(1f, 0.9f, 0.6f);
    static readonly Color Outline = new(0.1f, 0.04f, 0.01f, 0.95f);
    static readonly Color Shadow = new(0f, 0f, 0f, 0.45f);
    static Font? _font;
    static Font Slim => _font ??= TitleStyle.Slim;

    sealed class Number
    {
        public Vector3 At;
        public string Text = "";
        public float Amount, Age, Popped, Drift, Lift;
    }

    readonly List<Number> _live = new();
    readonly List<(System.Numerics.Vector2 At, float Total, float Age, float Lift)> _gathering = new();
    readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    float ScreenScale => Mathf.Clamp(GetViewportRect().Size.Y / 1080f, 0.7f, 2f);

    /// <summary>The damage her light dealt this step (MobHit, MobDefeated, BossHit, LightBurned); others are ignored.</summary>
    public void Show(in PlaneEvent e)
    {
        if (!e.Visible || e.Size <= 0f) return;
        // Lumens just banked at a spring (0.256.0): one number as she lets go, over her.
        if (e.Type == PlaneEventType.LumensBanked)
        {
            Add(e.Position, e.Size, Height * 1.4f, $"+{e.Size.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} banked");
            return;
        }
        if (e.Type is not (PlaneEventType.MobHit or PlaneEventType.MobDefeated or PlaneEventType.BossHit or PlaneEventType.LightBurned)) return;
        float lift = e.Type == PlaneEventType.BossHit ? Height * 2f : Height;
        // A sliver (the steady burn, or the last of it as a creature is freed) joins what is gathering there.
        if (e.Type == PlaneEventType.LightBurned || e.Size < 1f)
        {
            var at = e.Position;
            int i = _gathering.FindIndex(g => System.Numerics.Vector2.Distance(g.At, at) < GatherReach);
            if (i < 0) _gathering.Add((e.Position, e.Size, 0f, lift));
            else _gathering[i] = (e.Position, _gathering[i].Total + e.Size, _gathering[i].Age, _gathering[i].Lift);
            // Freed: what it gathered shows at once.
            if (e.Type == PlaneEventType.MobDefeated) Flush(i < 0 ? _gathering.Count - 1 : i);
            return;
        }
        Add(e.Position, e.Size, lift);
    }

    void Flush(int i)
    {
        var g = _gathering[i];
        _gathering.RemoveAt(i);
        Add(g.At, g.Total, g.Lift);
    }

    static string Format(float amount) =>
        amount >= 9.95f ? Mathf.RoundToInt(amount).ToString() : amount.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    void Add(System.Numerics.Vector2 at, float amount, float lift, string? label = null)
    {
        // A hit just after another on the same spot (each pellet of a spread) adds to its number.
        var near = label is not null ? null : _live.Find(o => o.Age < Combine && System.Numerics.Vector2.Distance(new(o.At.X, o.At.Z), at) < GatherReach);
        if (near is not null)
        {
            near.Amount += amount;
            near.Text = Format(near.Amount);
            near.Popped = 0f;
            return;
        }
        string text = label ?? Format(amount);
        if (text == "0" || !IsInsideTree()) return;
        var n = new Number { At = new Vector3(at.X, LevelMap.SwimBand + lift, at.Y), Text = text, Amount = amount, Drift = _rng.RandfRange(-10f, 10f) };
        // Above any live number it would cover (it rises as fast as they do, so it stays clear).
        if (GetViewport().GetCamera3D() is { } cam)
            for (int tries = 0; tries < 12 && Covering(n, cam) is { } over; tries++)
                n.Lift += Box(n, cam).End.Y - Box(over, cam).Position.Y + Gap * ScreenScale;
        _live.Add(n);
    }

    /// <summary>Where a number is drawn (its text's centre, px), or null behind the camera.</summary>
    Vector2? Where(Number n, Camera3D cam)
    {
        if (cam.IsPositionBehind(n.At)) return null;
        var size = GetViewportRect().Size;
        float t = n.Age / Life;
        var p = Fisheye.Shown(cam.UnprojectPosition(n.At), size);
        return p + new Vector2(n.Drift * (1f - t) * ScreenScale, -(Rise * t * ScreenScale + n.Lift));
    }

    float FontSize(Number n)
    {
        float t = n.Popped / Life;
        float pop = t < 0.12f ? 1f + (Pop - 1f) * (1f - t / 0.12f) : 1f;
        return FontPx * ScreenScale * pop;
    }

    /// <summary>A number's box on the screen (px), or an empty one behind the camera.</summary>
    Rect2 Box(Number n, Camera3D cam)
    {
        if (Where(n, cam) is not { } c) return new Rect2();
        int px = Mathf.RoundToInt(FontPx * ScreenScale * Pop);
        var size = Slim.GetStringSize(n.Text, HorizontalAlignment.Left, -1, px);
        size.Y = px * 0.8f;
        return new Rect2(c - size / 2f, size);
    }

    /// <summary>The highest live number this one covers, or null.</summary>
    Number? Covering(Number n, Camera3D cam)
    {
        var box = Box(n, cam);
        Number? over = null;
        foreach (var other in _live)
            if (box.Intersects(Box(other, cam)) && (over is null || Box(other, cam).Position.Y < Box(over, cam).Position.Y)) over = other;
        return over;
    }

    /// <summary>Gathers, rises and fades the numbers; frozen while paused (not called).</summary>
    public void Tick(float dt)
    {
        for (int i = _gathering.Count - 1; i >= 0; i--)
        {
            var g = _gathering[i];
            _gathering[i] = g with { Age = g.Age + dt };
            if (g.Age + dt >= Gather) Flush(i);
        }
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            _live[i].Age += dt;
            _live[i].Popped += dt;
            if (_live[i].Age >= Life) _live.RemoveAt(i);
        }
        // Kept apart: where two still cover each other (a pop, a drift), the younger is eased up over the older.
        if (GetViewport()?.GetCamera3D() is { } cam)
            for (int i = 0; i < _live.Count; i++)
            for (int j = i + 1; j < _live.Count; j++)
            {
                Rect2 older = Box(_live[i], cam), younger = Box(_live[j], cam);
                if (!older.Intersects(younger)) continue;
                float need = younger.End.Y - older.Position.Y + Gap * ScreenScale;
                if (need > 0f) _live[j].Lift += need * Mathf.Min(1f, dt * 20f);
            }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (GetViewport().GetCamera3D() is not { } cam) return;
        float scale = ScreenScale;
        foreach (var n in _live)
        {
            if (Where(n, cam) is not { } c) continue;
            int px = Mathf.RoundToInt(FontSize(n));
            float t = n.Age / Life;
            float alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            var width = Slim.GetStringSize(n.Text, HorizontalAlignment.Left, -1, px).X;
            // The baseline, so the text is centred on its point.
            var at = c + new Vector2(-width / 2f, px * 0.36f);
            int outline = Mathf.Max(2, Mathf.RoundToInt(5.5f * scale));
            DrawStringOutline(Slim, at + new Vector2(0f, 2f * scale), n.Text, HorizontalAlignment.Left, -1, px, outline + 2, Shadow with { A = Shadow.A * alpha });
            DrawStringOutline(Slim, at, n.Text, HorizontalAlignment.Left, -1, px, outline, Outline with { A = Outline.A * alpha });
            DrawString(Slim, at, n.Text, HorizontalAlignment.Left, -1, px, Gold with { A = alpha });
        }
    }

    /// <summary>An open level's window moved on by <paramref name="by"/> (sea metres): the numbers stay over the spots they rose from.</summary>
    public void Shift(System.Numerics.Vector2 by)
    {
        foreach (var n in _live) n.At -= new Vector3(by.X, 0f, by.Y);
        for (int i = 0; i < _gathering.Count; i++) _gathering[i] = _gathering[i] with { At = _gathering[i].At - by };
    }

    /// <summary>A new room: no numbers carry over.</summary>
    public void Clear()
    {
        _live.Clear();
        _gathering.Clear();
        QueueRedraw();
    }
}
