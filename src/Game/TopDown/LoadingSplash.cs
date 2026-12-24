using System.Collections.Generic;
using Godot;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// A dark screen between rooms: after the rift (what Clementine did in the room she left, and where she goes next) and
/// on her death (how far the run got). It shows "working…" and the loader (GonadLoader) while a room is generated, then a
/// pulsing prompt to go on.
/// Its opacity is set by the caller (brief fades in and out). <see cref="OverTheSea"/> leaves out its dark ground: the
/// title shows the page over Clementine swimming off.
/// </summary>
public partial class LoadingSplash : Control
{
    Label _title = null!, _next = null!, _working = null!;
    GridContainer _stats = null!;
    VBoxContainer _balance = null!;
    Control? _ground;
    Control _box = null!;
    GonadLoader _loader = null!;
    TextureRect? _frame;
    float _time;
    string _status = "";
    bool _prompt;

    public bool OverTheSea { get; init; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = OverTheSea ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        Visible = false;
        if (!OverTheSea)
        {
            _ground = new ColorRect { Color = new Color(0.01f, 0.025f, 0.035f), AnchorRight = 1f, AnchorBottom = 1f, MouseFilter = MouseFilterEnum.Ignore };
            AddChild(_ground);
        }

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(460f, 0f) };
        box.AddThemeConstantOverride("separation", 14);
        center.AddChild(box);

        _title = Text(36, new Color(1f, 0.82f, 0.62f));
        box.AddChild(_title);
        box.AddChild(new HSeparator());
        _stats = new GridContainer { Columns = 2 };
        _stats.AddThemeConstantOverride("h_separation", 40);
        _stats.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(_stats);
        _balance = new VBoxContainer { Visible = false };
        _balance.AddThemeConstantOverride("separation", 10);
        box.AddChild(_balance);
        box.AddChild(new HSeparator());
        _next = Text(24, new Color(0.75f, 0.9f, 0.95f));
        box.AddChild(_next);
        _working = Text(18, new Color(0.5f, 0.62f, 0.66f));
        box.AddChild(_working);
        _box = center;
        _loader = new GonadLoader();
        AddChild(_loader);
    }

    static Label Text(int size, Color color)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return Outlined(l);
    }

    /// <summary>A dark edge, so the words read over the sea.</summary>
    static Label Outlined(Label l)
    {
        l.AddThemeColorOverride("font_outline_color", new Color(0.01f, 0.05f, 0.07f, 0.85f));
        l.AddThemeConstantOverride("outline_size", 6);
        return l;
    }

    /// <summary>Fills the splash: the room just cleared, its numbers (label, value), and the next room.</summary>
    public void Fill(string title, IEnumerable<(string Label, string Value)> stats, string next)
    {
        _title.Text = title;
        foreach (var child in _stats.GetChildren()) child.QueueFree();
        foreach (var (label, value) in stats)
        {
            var l = Outlined(new Label { Text = label });
            l.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.75f));
            _stats.AddChild(l);
            var v = Outlined(new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            v.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.88f));
            _stats.AddChild(v);
        }
        _balance.Visible = false;
        _next.Text = next;
        _time = 0f;
        _frame?.QueueFree();
        _frame = null;
        if (_ground is not null) _ground.Visible = true;
        _box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _box.Visible = true;
        Working("Shaping the reef");
    }

    /// <summary>The colours of a dive's balance: what she banked in her gold, what she spent in tints of her light, what was taken from her in ink.</summary>
    static readonly (LightUse Use, string Name, Color Colour)[] Shares =
    {
        (LightUse.Banked, "Banked", new Color("f4bf4f")),
        (LightUse.Shots, "Shots", new Color("fff3d6")),
        (LightUse.Pearl, "Active pearl", new Color("7fcfd6")),
        (LightUse.Beam, "Beam", new Color("d9a066")),
        (LightUse.Faded, "Faded", new Color("7d8b92")),
        (LightUse.Cut, "Crab's price", new Color("c9705a")),
        (LightUse.Hit, "Lost to hits", new Color("08080d")),
    };

    /// <summary>(0.427.0) The dive's light under its numbers: all she had, a bar of where it went, and how it ended.</summary>
    public void Balance(LightLedger light, string? ending)
    {
        foreach (var child in _balance.GetChildren()) child.QueueFree();
        _balance.Visible = light.Gained > 0;
        if (light.Gained <= 0) return;
        static string Lumens(double hp) => $"{LumenTuning.Of((float)hp):0.00}";
        string healed = light.Of(LightUse.Healed) > 0.005 * LumenTuning.Hp ? $" · {Lumens(light.Of(LightUse.Healed))} healed" : "";
        _balance.AddChild(new HSeparator());
        var had = Text(18, new Color(1f, 0.95f, 0.88f));
        had.Text = $"Her light: {Lumens(light.Started ?? 0)} at first · {Lumens(light.Of(LightUse.Gathered))} gathered{healed}";
        _balance.AddChild(had);
        var bar = new HBoxContainer { CustomMinimumSize = new Vector2(0f, 18f) };
        bar.AddThemeConstantOverride("separation", 2);
        _balance.AddChild(bar);
        var legend = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
        legend.AddThemeConstantOverride("h_separation", 16);
        _balance.AddChild(legend);
        void Share(string name, double hp, Color colour)
        {
            // (Less than the least it shows: no share.)
            if (hp < 0.005 * LumenTuning.Hp) return;
            bar.AddChild(Swatch(colour, new Vector2(3f, 18f), (float)hp));
            var entry = new HBoxContainer();
            entry.AddThemeConstantOverride("separation", 6);
            var dot = Swatch(colour, new Vector2(11f, 11f), 0f);
            dot.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            entry.AddChild(dot);
            var label = Text(16, new Color(0.78f, 0.85f, 0.87f));
            label.Text = $"{name} {Lumens(hp)}";
            entry.AddChild(label);
            legend.AddChild(entry);
        }
        foreach (var (use, name, colour) in Shares) Share(name, light.Of(use), colour);
        Share("Still hers", light.Held, new Color("ffe9a8"));
        if (ending is null) return;
        var lost = Text(18, new Color(1f, 0.82f, 0.62f));
        lost.Text = $"{Lumens(light.Gained - light.Of(LightUse.Banked))} lumens are gone for good.";
        _balance.AddChild(lost);
        var how = Text(18, new Color(0.75f, 0.9f, 0.95f));
        how.Text = ending;
        how.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _balance.AddChild(how);
    }

    /// <summary>A flat piece of the balance's bar or its key; a thin violet rim keeps the ink one apart from the dark.</summary>
    static Panel Swatch(Color colour, Vector2 least, float share)
    {
        var box = new StyleBoxFlat { BgColor = colour };
        if (colour.Luminance < 0.05f)
        {
            box.BorderColor = new Color(0.55f, 0.45f, 0.75f);
            box.SetBorderWidthAll(1);
        }
        var panel = new Panel { CustomMinimumSize = least };
        panel.AddThemeStyleboxOverride("panel", box);
        if (share > 0f)
        {
            panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            panel.SizeFlagsStretchRatio = share;
        }
        return panel;
    }

    /// <summary>The death veil supplies the black background behind the summary.</summary>
    public void OverDeathVeil()
    {
        if (_ground is not null) _ground.Visible = false;
    }

    /// <summary>
    /// The title's loading screen goes on: its last frame (the sea, its page and its loader in it) stands in for this page
    /// while the game is put together, so there is only the one screen.
    /// </summary>
    public void Over(Texture2D frame)
    {
        _frame = new TextureRect { Texture = frame, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        _frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_frame);
        if (_ground is not null) _ground.Visible = false;
        _box.Visible = false;
        _loader.Visible = false;
    }

    /// <summary>Something is under way: the status line with animated dots.</summary>
    public void Working(string text)
    {
        _status = text;
        _prompt = false;
        _loader.Visible = true;
    }

    /// <summary>Ready: the status line becomes a pulsing prompt.</summary>
    public void Prompt(string text)
    {
        _status = text;
        _prompt = true;
        _loader.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _time += (float)delta;
        if (_prompt)
        {
            _working.Text = _status;
            float pulse = 0.55f + 0.45f * Mathf.Sin(_time * 3.5f);
            _working.AddThemeColorOverride("font_color", new Color(1f, 0.9f, 0.75f, pulse));
        }
        else
        {
            _working.Text = _status + new string('.', 1 + (int)(_time * 2.5f) % 3);
            _working.AddThemeColorOverride("font_color", new Color(0.5f, 0.62f, 0.66f));
        }
    }
}
