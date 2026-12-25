using Godot;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;

namespace InkDeep.Game.TopDown;

/// <summary>
/// A pearl, told before she takes it, wherever it lies (in a clam room, on a shop's or the crab's stand, or loose on the
/// reef): as she nears it the absorbing banner's card (PearlBanner), smaller, floats up over it with what the pearl does,
/// what it would change in her numbers now, its price and the synergies it leads to (PearlCard), bobbing a little, and
/// fades as she leaves or begins to absorb it.
/// </summary>
public partial class PearlHint : Control
{
    /// <summary>How near the pearl she must be (metres).</summary>
    public const float Reach = 6f;
    const float Size_ = 0.72f, Width = 560f, Margin = 16f, Rise = 14f, InTime = 0.2f, OutTime = 0.3f, Bob = 3f;

    /// <summary>What a pearl makes better, her gold, and worse, a cool grey (each also says so in words).</summary>
    internal static readonly Color Better = new(1f, 0.84f, 0.5f), Worse = new(0.66f, 0.74f, 0.82f);

    PanelContainer _card = null!;
    VBoxContainer _body = null!;
    string? _id;
    Loadout? _hers;
    PearlClass _class;
    float _shown, _time, _since;
    Vector2 _at;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _card = PearlBanner.Card(Width);
        _card.Scale = Vector2.One * Size_;
        AddChild(_card);
        _body = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _body.AddThemeConstantOverride("separation", 8);
        _card.AddChild(_body);
    }

    /// <summary>Each frame: the pearl near her (null: none) and where over its shell the card floats, on the screen.</summary>
    public void Step(float dt, ItemDef? item, Vector2 over, PlaneRun run)
    {
        _time += dt;
        if (item is not null)
        {
            _at = over;
            if (item.Key != _id || run.Loadout != _hers) Show(item, run);
        }
        _shown = Mathf.MoveToward(_shown, item is not null ? 1f : 0f, dt / (item is not null ? InTime : OutTime));
        if (_shown <= 0f)
        {
            _id = null;
            _card.Visible = false;
            return;
        }
        float ease = 1f - (1f - _shown) * (1f - _shown);
        _card.Modulate = new Color(1f, 1f, 1f, ease);
        _card.Size = new Vector2(Width, 0f);
        _card.ResetSize();
        PearlBanner.Foil(_card, _class, _since += dt);
        var size = _card.Size * Size_;
        var place = _at - new Vector2(size.X * 0.5f, size.Y) + Vector2.Up * (Rise * ease + Bob * Mathf.Sin(_time * 2f));
        _card.Position = new Vector2(Mathf.Clamp(place.X, Margin, Mathf.Max(Size.X - size.X - Margin, Margin)), Mathf.Clamp(place.Y, Margin, Mathf.Max(Size.Y - size.Y - Margin, Margin)));
    }

    void Show(ItemDef item, PlaneRun run)
    {
        if (item.Key != _id) _shown = _since = 0f;
        _id = item.Key;
        _hers = run.Loadout;
        _class = item.Class;
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
        _body.AddChild(PauseMenu.Row(item, price: false));
        var card = PearlCard.Of(run, item);
        if (card.Lines.Count > 0)
        {
            _body.AddChild(new HSeparator());
            var lines = new GridContainer { Columns = 4 };
            lines.AddThemeConstantOverride("h_separation", 14);
            foreach (var line in card.Lines)
            {
                var colour = line.Better ? Better : Worse;
                Cell(lines, line.Name, new Color(0.82f, 0.9f, 0.92f), HorizontalAlignment.Left, wide: true);
                Cell(lines, line.Before, Worse, HorizontalAlignment.Right);
                Cell(lines, $"→  {line.After}", colour, HorizontalAlignment.Left);
                Cell(lines, line.Better ? "better" : "worse", colour, HorizontalAlignment.Left);
            }
            _body.AddChild(lines);
        }
        if (card.Price.Length > 0 || card.Builds.Count > 0) _body.AddChild(new HSeparator());
        if (card.Price.Length > 0) _body.AddChild(PauseMenu.Price(card.Price));
        foreach (string build in card.Builds)
        {
            var label = new Label { Text = build, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeColorOverride("font_color", Better);
            _body.AddChild(label);
        }
        _card.Visible = true;
    }

    static void Cell(Container into, string text, Color colour, HorizontalAlignment side, bool wide = false)
    {
        var label = new Label { Text = text, HorizontalAlignment = side, SizeFlagsHorizontal = wide ? SizeFlags.ExpandFill : SizeFlags.Fill };
        label.AddThemeColorOverride("font_color", colour);
        into.AddChild(label);
    }
}
