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
/// The well (0.256.0, docs/GAME.md §8 "The lumen bank"): before a new dive, the lumens her jelly banked at the springs
/// buy a random starter pearl for this dive, or a level of a stat for good. Each stat shows its level as pips, with the
/// real change it makes beside them and the price of its next level. Dive starts the dive; Back returns to the jellies.
/// Every purchase is saved at once.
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
        AddThemeStyleboxOverride("panel", DrawerStyle.Panel());
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        _box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _box.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(_box);
        Fill();
    }

    static string L(float lumens) => lumens.ToString("0.00", Inv);

    /// <summary>Whether her bank buys anything here (0.260.0): if not, a new dive skips the well.</summary>
    public static bool CanBuy(Jelly jelly) => jelly.Lumens + 1e-4f >= WellTuning.Stats
        .Select(s => WellTuning.CostOrNull(jelly.Levels.GetValueOrDefault(s.Id)) ?? float.MaxValue)
        .Append(WellTuning.PearlCost).Min();

    /// <summary>Lays the card out afresh (after each purchase), keeping the focus on the button that was pressed.</summary>
    void Fill(string? focus = null)
    {
        foreach (var child in _box.GetChildren()) child.QueueFree();
        _box.AddChild(DrawerStyle.Title("The Well"));
        _box.AddChild(DrawerStyle.Line($"Banked light: {L(_jelly.Lumens)} lumens", DrawerStyle.Gold, 22));
        _box.AddChild(DrawerStyle.Line("Lumens she banked at the springs. Spend them here before she dives; what is left stays banked.", DrawerStyle.Soft, 15, wrap: true));

        _box.AddChild(DrawerStyle.Line("Starter pearl", DrawerStyle.Text, 20));
        var pearlRow = new HBoxContainer();
        pearlRow.AddThemeConstantOverride("separation", 16);
        var what = DrawerStyle.Line(_jelly.Starters.Count == 0 ? "A random pearl to begin this dive with."
            : "This dive begins with: " + string.Join(", ", _jelly.Starters.Select(Name)), DrawerStyle.Soft, 16, wrap: true);
        what.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        pearlRow.AddChild(what);
        var buyPearl = Buy("pearl", $"{L(WellTuning.PearlCost)}  Buy", WellTuning.PearlCost, BuyPearl);
        pearlRow.AddChild(buyPearl);
        _box.AddChild(pearlRow);

        _box.AddChild(DrawerStyle.Line("Her light, for good", DrawerStyle.Text, 20));
        var grid = new GridContainer { Columns = 5 };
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
            float? cost = WellTuning.CostOrNull(level);
            grid.AddChild(DrawerStyle.Line(cost is { } c ? $"next {WellTuning.Effect(stat.Id, level + 1)}" : "top level", DrawerStyle.Soft, 14));
            grid.AddChild(Buy(stat.Id, cost is { } price ? $"{L(price)}  +1" : "Full", cost ?? float.MaxValue, () => BuyLevel(stat.Id)));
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
        var again = focus is null ? null : _box.FindChild(focus, true, false) as Button;
        (again is { Disabled: false } ? again : dive).CallDeferred(Control.MethodName.GrabFocus);
    }

    string Name(string id) => _catalog is not null && _catalog.TryGet(id, out var item) ? item.Name : id;

    Button Buy(string name, string text, float cost, Action buy)
    {
        var b = DrawerStyle.Button(text, 15);
        b.Name = name;
        b.CustomMinimumSize = new Vector2(120f, 36f);
        b.Disabled = _jelly.Lumens + 1e-4f < cost;
        b.Pressed += () =>
        {
            buy();
            GameSave.Write();
            Fill(name);
        };
        return b;
    }

    void BuyLevel(string id)
    {
        int level = _jelly.Levels.GetValueOrDefault(id);
        if (WellTuning.CostOrNull(level) is not { } cost || _jelly.Lumens + 1e-4f < cost) return;
        _jelly.Lumens = MathF.Max(0f, _jelly.Lumens - cost);
        _jelly.Levels[id] = level + 1;
    }

    void BuyPearl()
    {
        if (_catalog is null || _jelly.Lumens + 1e-4f < WellTuning.PearlCost) return;
        var taken = new HashSet<string>(PlaneRun.StartingPearls.Concat(_jelly.Starters));
        var rng = new Rng((ulong)Time.GetTicksUsec());
        if (ItemPools.Draw(_catalog, "treasure", rng, _unlocked, taken) is not { } pearl) return;
        _jelly.Lumens = MathF.Max(0f, _jelly.Lumens - WellTuning.PearlCost);
        _jelly.Starters.Add(pearl.Id);
    }
}
