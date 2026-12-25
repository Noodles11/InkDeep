using System.Linq;
using System;
using System.Collections.Generic;
using Godot;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using InkDeep.Game.Controls;

namespace InkDeep.Game.TopDown;

/// <summary>
/// The pause menu (Esc or Start; DESIGN-TOPDOWN §9): over the ink overlay (the sea slowing to a stop, blurred and dark,
/// the HUD sharp over it), its contents fade in in the middle of the screen with no panel of their own, on a soft radial
/// shadow (0.282.0; it was a drawer sliding in from the right while the camera closed in on her). Four tabs, changed with LB and RB or the mouse: the level-up
/// (the modifiers a skill point can go to, each with her value now, what a point adds and how many it holds), her stats
/// as they stand (PlaneStatSheet: each against her bare base, better in green, worse in red), every pearl she has absorbed
/// with its name, tagline and exact effects (the item caption lines), and the achievements. Under them resume, restart
/// the run (a new random seed, level 1, no pearls, full HP), save and quit. It opens on the level-up
/// while a point waits.
/// </summary>
public partial class PauseMenu : Control
{
    public event Action? ResumePressed;
    public event Action? RestartPressed;
    public event Action? QuitPressed;
    public event Action<bool>? AimAssistChanged;
    CheckButton _aimAssist = null!;

    public bool AimAssist { set => _aimAssist.SetPressedNoSignal(value); }
    /// <summary>Whether the run can be started again from here (not a jelly's dive).</summary>
    public bool Restartable { get; set; } = true;
    /// <summary>The brightness calibration moved (ViewOptions.Brightness).</summary>
    public event Action<float>? BrightnessChanged;
    HSlider _bright = null!;

    /// <summary>The brightness the slider shows (set from the options, without raising BrightnessChanged).</summary>
    public float Brightness
    {
        set
        {
            _bright?.SetValueNoSignal(value);
            ShowMarks(value);
        }
    }

    /// <summary>The three marks of near-black, as the picture's brightness would show them.</summary>
    readonly List<(ColorRect Mark, float Value)> _marks = new();

    void ShowMarks(float b)
    {
        foreach (var (mark, v) in _marks) mark.Color = new Color(v * b, v * b, v * 1.15f * b);
    }


    const float Width = 640f, SlideSeconds = InkDeep.Game.Ui.DrawerStyle.SlideSeconds;
    /// <summary>The right stick scrolls the list (pixels a second, pushed all the way).</summary>
    const float ScrollSpeed = 900f;
    const int StatTab = 0, PearlTab = 1, AchievementTab = 2, Tabs = 3;

    static readonly Color Gold = InkDeep.Game.Ui.DrawerStyle.Gold;
    static readonly Color Soft = InkDeep.Game.Ui.DrawerStyle.Soft;


    PanelContainer _panel = null!;
    TextureRect _shade = null!;
    ScrollContainer _scroll = null!;
    VBoxContainer _pearls = null!, _achievements = null!;
    GridContainer _stats = null!;
    readonly Button[] _tabs = new Button[Tabs];
    Label _summary = null!, _tabLeft = null!, _tabRight = null!;
    Button _resume = null!, _restart = null!;
    int _tab = StatTab;
    float _open;
    bool _opening;

    /// <summary>Open, or sliding in.</summary>
    public bool IsOpen => _opening;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;

        _shade = new TextureRect { Texture = UpgradePopup.Shade, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_shade);
        _panel = new PanelContainer { CustomMinimumSize = new Vector2(Width, 0f) };
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        AddChild(_panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(box);

        var title = new Label { Text = "Paused" };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.AddThemeColorOverride("font_color", Gold);
        box.AddChild(title);

        _summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _summary.AddThemeColorOverride("font_color", Soft);
        box.AddChild(_summary);

        // The tabs, a controller's shoulder buttons either side (they take no focus: LB and RB change them).
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 8);
        box.AddChild(tabs);
        _tabLeft = TabHint();
        tabs.AddChild(_tabLeft);
        string[] names = { "Stats", "Pearls", "Achievements" };
        for (int i = 0; i < Tabs; i++)
        {
            int tab = i;
            _tabs[i] = new Button { Text = names[i], ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0f, 34f), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _tabs[i].Pressed += () => ShowList(tab);
            tabs.AddChild(_tabs[i]);
        }
        _tabRight = TabHint();
        tabs.AddChild(_tabRight);

        _scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        box.AddChild(_scroll);
        var lists = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(lists);
        // Her stats: two columns of name and value.
        _stats = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stats.AddThemeConstantOverride("h_separation", 18);
        _stats.AddThemeConstantOverride("v_separation", 8);
        lists.AddChild(_stats);
        _pearls = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        _pearls.AddThemeConstantOverride("separation", 14);
        lists.AddChild(_pearls);
        _achievements = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        _achievements.AddThemeConstantOverride("separation", 14);
        lists.AddChild(_achievements);

        box.AddChild(new HSeparator());
        // Brightness: a slider, and three marks of near-black beside it; set it so the faintest is just to be seen (the
        // dark reef, outside her light, is meant to be almost not).
        var bright = new HBoxContainer();
        bright.AddThemeConstantOverride("separation", 12);
        box.AddChild(bright);
        var brightLabel = new Label { Text = "Brightness", VerticalAlignment = VerticalAlignment.Center };
        brightLabel.AddThemeColorOverride("font_color", Gold);
        bright.AddChild(brightLabel);
        _bright = new HSlider
        {
            MinValue = 0.6, MaxValue = 1.8, Step = 0.02, Value = 1.0, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0f, 24f),
            TooltipText = "Set it so the left mark is only just to be seen.",
        };
        _bright.ValueChanged += v =>
        {
            ShowMarks((float)v);
            BrightnessChanged?.Invoke((float)v);
        };
        bright.AddChild(_bright);
        foreach (float v in new[] { 0.03f, 0.06f, 0.12f })
        {
            var mark = new ColorRect { CustomMinimumSize = new Vector2(26f, 26f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            bright.AddChild(mark);
            _marks.Add((mark, v));
        }
        ShowMarks(1f);
        var brightHint = new Label { Text = "Set it so the left mark is only just to be seen.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        brightHint.AddThemeFontSizeOverride("font_size", 14);
        brightHint.AddThemeColorOverride("font_color", Soft);
        box.AddChild(brightHint);
        _aimAssist = new CheckButton { Text = "Aim assist", TooltipText = "Gently steers attacks toward nearby enemies when you aim close to them." };
        _aimAssist.Toggled += on => AimAssistChanged?.Invoke(on);
        box.AddChild(_aimAssist);
        _resume = new Button { CustomMinimumSize = new Vector2(0f, 40f) };
        _resume.Pressed += () => ResumePressed?.Invoke();
        box.AddChild(_resume);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 10);
        box.AddChild(buttons);
        var restart = _restart = new Button { Text = "Restart run", CustomMinimumSize = new Vector2(0f, 40f), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        restart.Pressed += () => RestartPressed?.Invoke();
        buttons.AddChild(restart);
        var quit = new Button { Text = "Save & quit to title", CustomMinimumSize = new Vector2(0f, 40f), SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = "You'll resume right where you are." };
        quit.Pressed += () => QuitPressed?.Invoke();
        buttons.AddChild(quit);
        Place();
    }

    static Label TabHint()
    {
        var hint = new Label { VerticalAlignment = VerticalAlignment.Center };
        hint.AddThemeFontSizeOverride("font_size", 15);
        hint.AddThemeColorOverride("font_color", Gold);
        return hint;
    }

    /// <summary>Verification: opens on a tab.</summary>
    public void ShowTab(int tab) => ShowList(Math.Clamp(tab, 0, Tabs - 1));

    /// <summary>The next tab shown, this way round from the open one.</summary>
    int NextShown(int way)
    {
        int tab = _tab;
        for (int i = 0; i < Tabs; i++)
        {
            tab = (tab + way + Tabs) % Tabs;
            if (_tabs[tab].Visible) return tab;
        }
        return _tab;
    }

    /// <summary>0 her stats, 1 the absorbed pearls, 2 the achievements.</summary>
    void ShowList(int tab)
    {
        _tab = tab;
        _stats.Visible = tab == StatTab;
        _pearls.Visible = tab == PearlTab;
        _achievements.Visible = tab == AchievementTab;
        for (int i = 0; i < Tabs; i++) _tabs[i].ButtonPressed = tab == i;
        _scroll.ScrollVertical = 0;
        if (_opening && InputSetup.UsingPad) FocusFirst();
    }

    /// <summary>Takes a list's rows away at once (a row only queued to go could still be given the focus).</summary>
    static void Empty(Node list)
    {
        foreach (var child in list.GetChildren())
        {
            list.RemoveChild(child);
            child.QueueFree();
        }
    }


    /// <summary>Her stats now: each value, and how far it is from her bare base (better green, worse red).</summary>
    /// <summary>
    /// Her light in physical terms in this water (PlaneOptics.cs, LIGHT-WORLD.md §2.6), shown above her stats: its colour,
    /// wavelength and frequency, its reach, punch and halo here against the reef's, and the water and rock it meets. Null:
    /// no card (the game without optics).
    /// </summary>
    public (LightPhysics Light, string Water, string Rock)? LightCard { get; set; }

    void FillLightCard()
    {
        if (LightCard is not { } card) return;
        var l = card.Light;
        var c = l.Colour;
        void Pair(string name, string value, Color? colour = null)
        {
            var n = new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            n.AddThemeColorOverride("font_color", Gold);
            _stats.AddChild(n);
            var v = new Label { Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            v.AddThemeColorOverride("font_color", colour ?? new Color(1f, 0.95f, 0.88f));
            _stats.AddChild(v);
        }
        static string Times(float k) => $"× {k:0.00}";
        Pair("Her light", $"● {l.Wavelength:0} nm · {l.Frequency:0} THz", new Color(c.X, c.Y, c.Z));
        Pair("The water", card.Water);
        Pair("Reach here", Times(l.Reach));
        Pair("Punch here", Times(l.Punch));
        Pair("Halo here", Times(l.Halo));
        Pair("The rock", card.Rock);
        _stats.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 10f) });
        _stats.AddChild(new Control());
        _stats.AddChild(new Control());
        _stats.AddChild(new Control());
    }

    void FillStats(PlaneRun run)
    {
        Empty(_stats);
        FillLightCard();
        // The synergies she has, then her stats.
        if (PlaneStatSheet.Builds(run) is { Count: > 0 } builds)
        {
            var k = new Label { Text = "Synergies", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            k.AddThemeColorOverride("font_color", Gold);
            _stats.AddChild(k);
            var w = new Label { Text = string.Join(", ", builds), SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            w.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.88f));
            _stats.AddChild(w);
        }
        _stats.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 10f) });
        _stats.AddChild(new Control());
        foreach (var line in PlaneStatSheet.Of(run))
        {
            var name = new Label { Text = line.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            name.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.75f));
            _stats.AddChild(name);
            bool better = line.LowerIsBetter ? line.Change < 0f : line.Change > 0f;
            string change = MathF.Abs(line.Change) < 0.005f ? "" : $"  ({(line.Change > 0f ? "+" : "−")}{MathF.Abs(line.Change) * 100f:0}%)";
            // Luck changes by a number, not a share.
            if (line.Name == "Luck") change = "";
            var value = new Label { Text = line.Value + change, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            value.AddThemeColorOverride("font_color", MathF.Abs(line.Change) < 0.005f ? new Color(1f, 0.95f, 0.88f) : better ? new Color(0.55f, 0.95f, 0.65f) : new Color(1f, 0.55f, 0.5f));
            _stats.AddChild(value);
        }
    }

    /// <summary>
    /// Every achievement, earned or not: an earned one shows the pearl it unlocked and its line; an unearned one a dark
    /// pearl silhouette, its title and how to earn it.
    /// </summary>
    void FillAchievements(AchievementCatalog? data, ISet<string> earned, ItemCatalog? catalog)
    {
        Empty(_achievements);
        if (data is null) return;
        int got = data.All.Count(a => earned.Contains(a.Id));
        var count = new Label { Text = $"{got} of {data.All.Count} earned" };
        count.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.75f));
        _achievements.AddChild(count);
        foreach (var a in data.All)
        {
            bool has = earned.Contains(a.Id);
            ItemDef? pearl = catalog is not null && catalog.TryGet(a.Pearl, out var p) ? p : null;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            row.AddChild(new PearlDot(has ? pearl?.Pearl : null, dark: !has));
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 2);
            row.AddChild(text);
            var title = new Label { Text = a.Title };
            title.AddThemeFontSizeOverride("font_size", 19);
            title.AddThemeColorOverride("font_color", has ? new Color(1f, 0.93f, 0.85f) : new Color(0.62f, 0.68f, 0.7f));
            text.AddChild(title);
            var line = new Label { Text = has ? $"\u201c{a.Line}\u201d" : a.Hint, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            line.AddThemeColorOverride("font_color", has ? new Color(0.82f, 0.95f, 0.88f) : new Color(0.55f, 0.62f, 0.65f));
            text.AddChild(line);
            var unlock = new Label { Text = has && pearl is not null ? $"Unlocked {pearl.Name}" : "Unlocks a pearl" };
            unlock.AddThemeColorOverride("font_color", has ? new Color(0.44f, 0.89f, 0.76f) : new Color(0.45f, 0.52f, 0.55f));
            text.AddChild(unlock);
            _achievements.AddChild(row);
        }
    }

    /// <summary>Fills the menu from the run (and the profile's achievements) and shows it.</summary>
    public void Open(PlaneRun run, ItemCatalog? catalog, string seed, string where, float hp, AchievementCatalog? achievements = null)
    {
        ShowHints();
        FillAchievements(achievements, run.Unlocked, catalog);
        FillStats(run);
        _summary.Text = $"Seed {seed} · {where} · {Mathf.RoundToInt(Mathf.Clamp(1f - hp / Mathf.Max(run.MaxHp, 1f), 0f, 1f) * 100f)}% corrupted · {run.Items.Count} pearl{(run.Items.Count == 1 ? "" : "s")}";
        FillPearls(run, catalog);
        // A jelly's dive has no restart: it goes on till she dims (docs/DIVE.md).
        _restart.Visible = Restartable;
        _opening = true;
        Visible = true;
        ShowList(StatTab);
    }

    /// <summary>

    /// <summary>
    /// The pearls tab. On a run: every pearl she has absorbed, newest first. On the open reef: her three active slots (each
    /// with its key), the actives she keeps in her stash, and the passives in her bell; in Lantern Bay a slot can be
    /// changed and a pearl sold to the shell shop for silver shells (an active its worth, a passive half).
    /// </summary>
    public void FillPearls(PlaneRun run, ItemCatalog? catalog)
    {
        Empty(_pearls);
        if (catalog is null) return;
        _pearls.AddChild(Heading("In her bell"));
        if (run.Items.Count == 0) _pearls.AddChild(Note("None yet. Shops, secret places and bosses hold them."));
        foreach (string id in Enumerable.Reverse(run.Items).Distinct())
            if (catalog.TryGet(id, out var item)) _pearls.AddChild(Row(item));
    }


    static Label Heading(string text)
    {
        var l = new Label { Text = text.ToUpperInvariant() };
        l.AddThemeFontSizeOverride("font_size", 14);
        l.AddThemeColorOverride("font_color", Gold);
        return l;
    }

    static Label Note(string text)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeColorOverride("font_color", new Color(0.6f, 0.7f, 0.72f));
        return l;
    }

    /// <summary>Slides away.</summary>
    public void Close()
    {
        _opening = false;
        GetViewport()?.GuiReleaseFocus();
    }

    /// <summary>Gone at once (a new level, a new run).</summary>
    public void Shut()
    {
        Close();
        _open = 0f;
        Visible = false;
    }

    /// <summary>A controller in hand: the focus on Resume, so the D-pad and A work the menu.</summary>
    public void FocusFirst() => _resume.GrabFocus();

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _open = Mathf.MoveToward(_open, _opening ? 1f : 0f, dt / SlideSeconds);
        Visible = _opening || _open > 0f;
        Place();
        if (!_opening) return;
        if (Input.IsActionJustPressed(InputSetup.MenuTabLeft)) ShowList(NextShown(-1));
        else if (Input.IsActionJustPressed(InputSetup.MenuTabRight)) ShowList(NextShown(1));
        if (!InputSetup.UsingPad) return;
        float scroll = Input.GetAxis(InputSetup.AimUp, InputSetup.AimDown);
        if (Mathf.Abs(scroll) > 0.2f) _scroll.ScrollVertical += Mathf.RoundToInt(scroll * ScrollSpeed * dt);
        // On a controller something always holds the focus, or nothing it presses reaches the menu.
        if (GetViewport().GuiGetFocusOwner() is null) FocusFirst();
    }

    void Place()
    {
        var size = GetViewportRect().Size;
        // (Faded in as the level's name is, in the middle, no slide.)
        float e = _open * _open * (3f - 2f * _open);
        _panel.Position = new Vector2((size.X - Width) * 0.5f, size.Y * 0.08f);
        _panel.Size = new Vector2(Width, size.Y * 0.84f);
        _panel.Modulate = new Color(1f, 1f, 1f, e);
        var reach = new Vector2(Width * 1.5f, size.Y * 0.75f);
        _shade.Position = size * 0.5f - reach;
        _shade.Size = reach * 2f;
        _shade.Modulate = new Color(1f, 1f, 1f, e);
    }

    /// <summary>Resume's hint in the device's own buttons: Esc on the keyboard, the pause and back buttons on a controller.</summary>
    public void ShowHints()
    {
        if (_resume is null) return;
        _resume.Text = InputSetup.UsingPad
            ? $"Resume  ({InputSetup.Hint(InputSetup.Pause, true)} · {InputSetup.Hint(InputSetup.MenuBack, true)})"
            : "Resume  (Esc)";
        _tabLeft.Text = InputSetup.Hint(InputSetup.MenuTabLeft, true);
        _tabRight.Text = InputSetup.Hint(InputSetup.MenuTabRight, true);
        _tabLeft.Visible = _tabRight.Visible = InputSetup.UsingPad;
    }

    /// <summary>A pearl as the menu lists it: the pearl in its colours, its name, its tagline, its effects (the HUD's PearlBanner shows the same).</summary>
    /// <param name="price">With what it costs her under what it does (PearlHint tells it under its numbers).</param>
    internal static Control Row(ItemDef item, bool price = true)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        row.AddChild(new PearlDot(item.Pearl, cls: item.Class));
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 2);
        row.AddChild(text);

        var name = new Label { Text = item.Name };
        name.AddThemeFontSizeOverride("font_size", 19);
        name.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.85f));
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var head = new HBoxContainer();
        head.AddChild(name);
        text.AddChild(head);
        if (item.Modifier is not null)
        {
            var cls = new Label { Text = item.Class.ToString().ToUpperInvariant() };
            cls.AddThemeFontSizeOverride("font_size", 13);
            cls.AddThemeColorOverride("font_color", InkDeep.Game.Fx.PearlMaterials.ClassColour(item.Class));
            head.AddChild(cls);
        }
        if (!string.IsNullOrEmpty(item.Tagline))
        {
            var tagline = new Label { Text = item.Tagline };
            tagline.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.75f));
            text.AddChild(tagline);
        }
        // (What this copy has over a Common one, first.)
        if (item.Modifier is { } m)
        {
            var modifier = new Label { Text = $"◆ {m.Name}: {ItemCaption.Modifier(m)}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            modifier.AddThemeColorOverride("font_color", InkDeep.Game.Fx.PearlMaterials.ClassColour(item.Class));
            text.AddChild(modifier);
        }
        var effect = new Label { Text = ItemCaption.Describe(item), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        effect.AddThemeColorOverride("font_color", new Color(0.82f, 0.95f, 0.88f));
        text.AddChild(effect);
        if (price && ItemCaption.Price(item) is { Length: > 0 } cost) text.AddChild(Price(cost));
        return row;
    }

    /// <summary>A pearl's price, in the cool grey of what is worse.</summary>
    internal static Label Price(string cost)
    {
        var label = new Label { Text = $"Price: {cost}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeColorOverride("font_color", PearlHint.Worse);
        return label;
    }

    /// <summary>The pearl in its own colours with its engraving, as in the world.</summary>
    partial class PearlDot : Control
    {
        /// <param name="dark">A pearl not yet unlocked: a dark silhouette.</param>
        public PearlDot(PearlLook? look, bool dark = false, PearlClass cls = PearlClass.Common)
        {
            CustomMinimumSize = new Vector2(44f, 44f);
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
            var material = InkDeep.Game.Fx.PearlMaterials.Flat(look, cls);
            material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("state"), dark ? 2 : 0);
            var face = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore };
            face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(face);
        }
    }
}
