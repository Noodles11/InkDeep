using System.Collections.Generic;
using Godot;
using OctoShoots.Game.Fx;
using OctoShoots.Game.Title;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The words while a dive loads (docs/TITLE-MENU.md, "Diving in"): the level she dives to at the bottom left, where the
/// game names it as she arrives (HudView.DrawPassageTitle), and the rest (her name, her dive, what she banked) small at
/// the bottom right. Laid out on the HUD's 1080-line page, so the hand-over to the HUD's title is in place. Shown is its
/// opacity.
/// </summary>
public partial class DiveCaption : Control
{
    string _title = "", _where = "";
    readonly List<string> _notes = new();
    float _shown;

    public float Shown
    {
        get => _shown;
        set
        {
            _shown = value;
            QueueRedraw();
        }
    }

    /// <summary>Its title handed over to the HUD's, in the same place (HudView.ShowTitle): only the rest is drawn, fading.</summary>
    public bool Handed
    {
        get => _handed;
        set
        {
            _handed = value;
            QueueRedraw();
        }
    }
    bool _handed;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public void Fill(string title, string where, IEnumerable<string> notes)
    {
        _title = title;
        _where = where;
        _notes.Clear();
        _notes.AddRange(notes);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var screen = GetViewportRect().Size;
        float s = HudView.ScaleFor(screen);
        Scale = new Vector2(s, s);
        Position = Vector2.Zero;
        Size = screen / s;
    }

    public override void _Draw()
    {
        if (_shown <= 0.01f) return;
        if (!_handed) HudView.DrawPassageTitle(this, ThemeDB.FallbackFont, Size, _title, _where, _shown);
        // The rest, right-aligned up from the bottom right corner, on the title's baseline.
        float y = Size.Y - 35f + (1f - _shown) * 8f;
        for (int i = _notes.Count - 1; i >= 0; i--)
        {
            HudView.Outlined(this, TitleStyle.Mono, new Vector2(29f, y), _notes[i], 13, VisualStudy.Rule with { A = _shown }, _shown,
                HorizontalAlignment.Right, Size.X - 58f);
            y -= 20f;
        }
    }
}
