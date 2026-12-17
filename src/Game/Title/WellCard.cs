using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using OctoShoots.Core;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Saves;
using OctoShoots.Game.Settings;
using OctoShoots.Game.Ui;

namespace OctoShoots.Game.Title;

/// <summary>
/// The well (0.256.0, docs/GAME.md §8 "The lumen bank"): before a new dive, her stat levels for good, each as pips with
/// the real change it makes and what its next level would make. Since 0.282.0 it sells nothing: the levels are chosen at
/// the springs as her banked lumens reach each threshold. Dive starts the dive; Back returns to the jellies.
/// </summary>
public partial class WellCard : PanelContainer
{
    readonly Jelly _jelly;
    readonly ItemCatalog? _catalog;
    readonly ISet<string> _unlocked;
    readonly Action _dive, _back;
    VBoxContainer _box = null!;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public WellCard(Jelly jelly, ItemCatalog? catalog, ISet<string> unlocked, Action dive, Action back)
    {
        _jelly = jelly;
        _catalog = catalog;
        _unlocked = unlocked;
        _dive = dive;
        _back = back;
    }

    public override void _Ready()
    {
        DrawerStyle.ApplyPanel(this);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        _box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _box.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(_box);
        Fill();
    }

    static string L(float lumens) => lumens.ToString("0.00", Inv);

    /// <summary>Whether the well has anything to show (0.282.0: a level of hers): if not, a new dive skips it.</summary>
    public static bool CanBuy(Jelly jelly) => WellTuning.Taken(jelly.Levels) > 0;

    /// <summary>Lays the card out.</summary>
    void Fill()
    {
        foreach (var child in _box.GetChildren()) child.QueueFree();
        _box.AddChild(DrawerStyle.Title("The Well"));
        float next = WellTuning.Threshold(WellTuning.Taken(_jelly.Levels));
        _box.AddChild(DrawerStyle.Line($"Banked light: {L(_jelly.Lumens)} of {L(next)} lumens to her next level", DrawerStyle.Gold, 22));
        _box.AddChild(DrawerStyle.Line("Lumens she banks at the springs: each time they reach the next threshold she picks a stat to raise, there and then.", DrawerStyle.Soft, 15, wrap: true));

        _box.AddChild(DrawerStyle.Line("Her light, for good", DrawerStyle.Text, 20));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 22);
        grid.AddThemeConstantOverride("v_separation", 8);
        _box.AddChild(grid);
        foreach (var stat in WellTuning.Stats)
        {
            int level = _jelly.Levels.GetValueOrDefault(stat.Id);
            var name = DrawerStyle.Line(stat.Name, DrawerStyle.Text, 17);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(name);
            // Her level as pips: lit up to it, the rest dim.
            grid.AddChild(DrawerStyle.Line(new string('●', level) + new string('○', WellTuning.MostLevel - level), DrawerStyle.Gold, 20));
            grid.AddChild(DrawerStyle.Line(level > 0 || stat.Id == "carry" ? WellTuning.Effect(stat.Id, level) : "—", DrawerStyle.Soft, 16));
            grid.AddChild(DrawerStyle.Line(level < WellTuning.MostLevel ? $"next {WellTuning.Effect(stat.Id, level + 1)}" : "top level", DrawerStyle.Soft, 14));
        }

        var go = new HBoxContainer();
        go.AddThemeConstantOverride("separation", 12);
        var dive = DrawerStyle.Button("Dive");
        dive.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        dive.Pressed += _dive;
        go.AddChild(dive);
        var back = DrawerStyle.Button("Back");
        back.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        back.Pressed += _back;
        go.AddChild(back);
        _box.AddChild(go);
        dive.CallDeferred(Control.MethodName.GrabFocus);
    }
}
