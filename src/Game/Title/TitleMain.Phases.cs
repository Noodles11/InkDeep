using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Game.Fx;

using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Title;

/// <summary>
/// The title's phases (docs/TITLE-MENU.md): the opening out of the loader, her beam on the items, an item chosen (its
/// text dissolving, her push wave throwing the rest off), the dive below to her jellies, and the climb back.
/// </summary>
public partial class TitleMain
{
    /// <summary>The unlit menu lettering and its shadow.</summary>
    static readonly Color Murk = VisualStudy.Active ? VisualStudy.Paper : new Color(0.36f, 0.16f, 0.56f);
    static readonly Color MurkEdge = VisualStudy.Active ? VisualStudy.Panel with { A = 0.95f } : new Color(0.05f, 0.02f, 0.09f, 0.55f);

    static Shader? _dissolve;
    static Shader DissolveShader => _dissolve ??= GD.Load<Shader>("res://assets/shaders/menu_dissolve.gdshader");

    /// <summary>The item her beam lights: the one the pointer is over, or (with the controller or the keys) the one in focus.</summary>
    Button? Lit()
    {
        if (_phase != Phase.Menu || _card is not null || _launching || _world is null) return null;
        if (!_byPad) return _hovered;
        return GetViewport().GuiGetFocusOwner() is Button b && _items.Any(it => it.Button == b) ? b : null;
    }

    /// <summary>Keep the beam on the chosen word through the shot, wake rings and dissolve.</summary>
    bool Dissolving => _phase == Phase.Choosing && WakeTime < WakeLead + DissolveSeconds;

    void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseTime = 0f;
    }

    void StepPhase()
    {
        switch (_phase)
        {
            case Phase.Revealing: StepReveal(); break;
            case Phase.Menu: StepMenu(); break;
            case Phase.Choosing: StepChoose(); break;
            case Phase.Returning: StepReturn(); break;
        }
    }

    static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp(t, 0f, 1f));

    // ───────────────────────── the opening ─────────────────────────

    /// <summary>
    /// The opening (a second): the loader whitens and starts to glow; then it is the opening, in its own shape at first,
    /// growing, with a round one spreading from it in a white glow until the whole screen is uncovered.
    /// </summary>
    void StepReveal()
    {
        float t = Reduced ? RevealSeconds : _phaseTime;
        var size = GetViewport().GetVisibleRect().Size;
        var centre = size * 0.5f;
        float half = (_bootLoader?.Texture?.GetSize().X ?? 64f) * 0.5f;
        var m = (ShaderMaterial)_reveal.Material;
        m.SetShaderParameter("centre", centre);
        float w = Ease(t / Whiten), e = Mathf.Clamp((t - Whiten) / (RevealSeconds - Whiten), 0f, 1f);
        if (_bootLoader is { } loader)
        {
            _loaderLook.SetShaderParameter("white", w);
            loader.Scale = Vector2.One * (1f + 0.2f * w);
            loader.Visible = t < Whiten;
        }
        float diagonal = centre.Length();
        // Its glow: starting round the whitening loader, spreading with the opening, gone as it is done.
        m.SetShaderParameter("glow", w * (1f - Ease((t - 0.8f) / 0.2f)));
        m.SetShaderParameter("glow_px", 18f + 260f * e * e);
        m.SetShaderParameter("gonad_px", t < Whiten ? 0f : half * 1.2f * Mathf.Pow(40f, e));
        m.SetShaderParameter("open_px", diagonal * 1.15f * Mathf.Pow(e, 1.6f));
        m.SetShaderParameter("fill", t < Whiten ? 0f : 1f - Ease(e / 0.45f));
        if (t < RevealSeconds) return;
        _reveal.Visible = false;
        _bootLoader?.QueueFree();
        _bootLoader = null;
        SetPhase(Phase.Menu);
    }

    // ───────────────────────── the menu ─────────────────────────

    void StepMenu()
    {
        // (Review: --title-pick chooses its item after a moment in her beam.)
        if (_pickPending && _phaseTime > 1.2f && _autoPick is { } pick && _items.Any(it => it.Id == pick))
        {
            _pickPending = false;
            Item(pick).Button.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    // ───────────────────────── choosing ─────────────────────────

    /// <summary>
    /// Fire at the chosen word. Its outline wakes at impact, then its text dissolves along the beam as her wave clears the menu.
    /// </summary>
    void Choose(string id, Action pressed)
    {
        if (_phase != Phase.Menu || _launching || _world is null) return;
        var item = _items.First(it => it.Id == id);
        _chosen = item;
        _chosenAction = pressed;
        _shotArrived = -1f;
        _shotQueued = true;
        var her = HerOnPage() * UiScale;
        var centre = MenuTarget(item.Button);
        _strikeFrom = her;
        _strikeDir = (centre - her).LengthSquared() > 1f ? (centre - her).Normalized() : Vector2.Up;
        foreach (var m in new[] { (ShaderMaterial)item.Button.Material, (ShaderMaterial)item.Detail.Material, _lettering[item.Button].Material })
        {
            if (m is null) continue;
            m.SetShaderParameter("origin", _strikeFrom);
            m.SetShaderParameter("dir", _strikeDir);
        }
        SetFront(item, Intact);
        SetPhase(Phase.Choosing);
    }

    /// <summary>Choosing, a frame on: the dissolve's front across the item, the push wave's throw; then what it does.</summary>
    void StepChoose()
    {
        if (_chosen is not { } item) return;
        float wake = WakeTime;
        if (wake < WakeLead) return;
        if (_dissolveFront == Intact && !Reduced) _pushWave.Wave(HerOnPage());
        float t = Reduced ? 10f : wake - WakeLead;
        // The front runs along her beam across the item's rect, past both ends.
        var rect = item.Button.GetGlobalRect().Merge(item.Detail.GetGlobalRect());
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var corner in new[] { rect.Position, rect.Position + new Vector2(rect.Size.X, 0f), rect.End, rect.Position + new Vector2(0f, rect.Size.Y) })
        {
            float along = (corner - _strikeFrom).Dot(_strikeDir);
            lo = Mathf.Min(lo, along);
            hi = Mathf.Max(hi, along);
        }
        float p = Mathf.Clamp(t / DissolveSeconds, 0f, 1f);
        float front = Mathf.Lerp(lo - 30f, hi + 30f, p);
        SetFront(item, front);
        float q = Mathf.Clamp(t / PushSeconds, 0f, 1f);
        _push = q * q;
        if (t < Mathf.Max(DissolveSeconds, PushSeconds) + 0.05f) return;
        SetPhase(Phase.Below);
        _chosenAction?.Invoke();
    }

    void SetFront(( Button Button, Label Detail, string Id) item, float front)
    {
        _dissolveFront = front;
        ((ShaderMaterial)item.Button.Material).SetShaderParameter("front", front);
        ((ShaderMaterial)item.Detail.Material).SetShaderParameter("front", front);
        _lettering[item.Button].Material?.SetShaderParameter("front", front);
    }

    /// <summary>Where a part pushed off by her wave stands off its place (page units): away from her, as far as the wave threw it.</summary>
    Vector2 Pushed(Control part, Vector2 at)
    {
        bool chosen = _chosen is { } c && c.Button.GetParent<Control>() == part;
        float push = chosen ? 0f : _push;
        part.Modulate = new Color(1f, 1f, 1f, 1f - push);
        if (push <= 0f) return Vector2.Zero;
        var her = HerOnPage();
        var away = (at - her).LengthSquared() > 1f ? (at - her).Normalized() : Vector2.Up;
        return away * push * 1400f;
    }

    readonly Dictionary<Control, Vector2> _partAt = new();

    /// <summary>The logo (and the footer) pushed off as the items are, from where they stand.</summary>
    void PushPart(Control part, Vector2 home)
    {
        if (!_partAt.ContainsKey(part)) _partAt[part] = home;
        var at = _partAt[part];
        part.Position = at + Pushed(part, at + part.Size * 0.5f);
        if (_footer is { } footer)
        {
            if (!_partAt.ContainsKey(footer)) _partAt[footer] = footer.Position;
            var fat = _partAt[footer];
            footer.Position = fat + Pushed(footer, fat + footer.Size * 0.5f);
        }
    }

    /// <summary>The menu comes back: the pushed-off parts return to their places, the chosen item whole again.</summary>
    void StepReturn()
    {
        float t = Reduced ? 10f : _phaseTime;
        float q = 1f - Mathf.Clamp(t / ReturnSeconds, 0f, 1f);
        _push = q * q;
        if (_chosen is { } item)
        {
            SetFront(item, Intact);
            item.Button.GetParent<Control>().Modulate = new Color(1f, 1f, 1f, 1f - q);
        }
        if (t < ReturnSeconds) return;
        _push = 0f;
        if (_chosen is { } was) was.Button.GetParent<Control>().Modulate = Colors.White;
        _chosen = null;
        _fish.Visible = true;
        SetPhase(Phase.Menu);
        _items.FirstOrDefault(it => it.Button.GetParent<Control>().Visible).Button?.GrabFocus();
    }
}
