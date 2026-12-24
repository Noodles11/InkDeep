using System;
using Godot;
using InkDeep.Core.Items;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// Her active pearl on the HUD (0.409.0): it hangs from the middle of the lumens bar, where its cost is hatched, in a thin
/// rim of the hatching's colour. While she cannot pay for a use the pearl, its rim and the hatching are grey; once she can
/// again they flash and take their colour back. Held (<see cref="TopDownMain"/>'s StepPearlLook), it slides clear of the
/// bar and grows down over the stilled sea, its light spreading from the top of the screen in the pattern it lays round it in a clam,
/// with what it does written under it.
/// </summary>
public partial class ActivePearlView : Control
{
    /// <summary>The pearl across, at rest (px) and in its close look (a share of the screen's height); its rim (px).</summary>
    const float Small = 52f, Large = 0.27f, Rim = 2f;
    /// <summary>Its light's reach over the floor (m, as out of a clam), and down the screen (a share of its height).</summary>
    const float Reach = 12f, Spread = 1.05f, Strength = 1.2f;
    const float TextWidth = 640f, FlashTime = 0.45f, ColourTime = 0.2f, FlashSwell = 0.16f;
    /// <summary>The cost's hatching on the white bar, and spent out.</summary>
    static readonly Color Ink = new(0.08f, 0.06f, 0.12f), Grey = new(0.5f, 0.5f, 0.54f);

    ColorRect _light = null!, _face = null!;
    ShaderMaterial _glow = null!;
    ShaderMaterial? _pearl;
    VBoxContainer _text = null!;
    string? _id;
    bool _ready;
    float _colour, _flash, _time;

    /// <summary>1 while she can use it, 0 while she cannot (eased between).</summary>
    public float Colour => _colour;
    /// <summary>The rim's colour and the hatching's this frame.</summary>
    public Color Hatch => Grey.Lerp(Ink, _colour).Lerp(Colors.White, _flash);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _glow = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/pearl_glow_card.gdshader") };
        _light = new ColorRect { Material = _glow, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _light.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_light);
        _face = new ColorRect { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_face);
        _text = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(TextWidth, 0f), Visible = false };
        _text.AddThemeConstantOverride("separation", 6);
        AddChild(_text);
    }

    /// <summary>Each frame: the pearl she holds (null: none), whether she can pay for a use, how close it is looked at
    /// (0 on the bar → 1), and where its top is on the bar and in its close look.</summary>
    public void Step(ItemDef? item, bool ready, float look, float rest, float close, float dt)
    {
        Visible = item is not null;
        if (item is null)
        {
            _id = null;
            return;
        }
        if (item.Key != _id) Take(item, ready);
        if (ready && !_ready) _flash = 1f;
        _ready = ready;
        _time += dt;
        _flash = Mathf.MoveToward(_flash, 0f, dt / FlashTime);
        _colour = Mathf.MoveToward(_colour, ready ? 1f : 0f, dt / ColourTime);

        float across = Mathf.Lerp(Small, Large * Size.Y, look), swell = across * FlashSwell * _flash * _flash;
        float top = Mathf.Lerp(rest, close, look);
        _face.Size = Vector2.One * (across + swell);
        _face.Position = new Vector2((Size.X - across - swell) * 0.5f, top - swell * 0.5f);
        _pearl!.SetShaderParameter(SN.Of("rim"), Rim * 2f / across);
        _pearl.SetShaderParameter(SN.Of("rim_colour"), Hatch);
        _pearl.SetShaderParameter(SN.Of("grey"), 1f - _colour);
        _pearl.SetShaderParameter(SN.Of("flash"), 0.85f * _flash);
        _pearl.SetShaderParameter(SN.Of("spin"), _time);
        // (At rest on the bar it does not flash: a flash there says it can be used again.)
        _pearl.SetShaderParameter(SN.Of("class_flash"), look > 0f ? PearlMaterials.FlashRate(item.Class) : 0f);

        _light.Visible = _text.Visible = look > 0f;
        if (look <= 0f) return;
        // The light spreads out with the pearl, from its place at the top.
        _glow.SetShaderParameter(SN.Of("centre"), new Vector2(Size.X * 0.5f, rest + Small * 0.5f));
        _glow.SetShaderParameter(SN.Of("metres_per_px"), Reach / (Spread * Size.Y));
        _glow.SetShaderParameter(SN.Of("reach"), Reach * look);
        _glow.SetShaderParameter(SN.Of("glow_strength"), Strength * look);
        _text.Size = new Vector2(TextWidth, 0f);
        _text.Position = new Vector2((Size.X - TextWidth) * 0.5f, top + across + 18f);
        _text.Modulate = new Color(1f, 1f, 1f, Mathf.SmoothStep(0.5f, 1f, look));
    }

    void Take(ItemDef item, bool ready)
    {
        _id = item.Key;
        _ready = ready;
        _colour = ready ? 1f : 0f;
        _flash = 0f;
        _face.Material = _pearl = PearlMaterials.Flat(item.Pearl, item.Class);
        ClamRoomView.Colour(item, _glow);
        foreach (var child in _text.GetChildren()) child.QueueFree();
        Line(item.Name, 34, new Color(1f, 0.93f, 0.85f));
        if (!string.IsNullOrEmpty(item.Tagline)) Line(item.Tagline, 18, new Color(0.78f, 0.86f, 0.88f));
        if (item.Modifier is { } m)
        {
            Line(item.Class.ToString().ToUpperInvariant(), 16, PearlMaterials.ClassColour(item.Class));
            Line($"{m.Name}: {ItemCaption.Modifier(m)}", 22, PearlMaterials.ClassColour(item.Class));
        }
        foreach (string line in ItemCaption.Describe(item)) Line(line, 20, new Color(0.9f, 0.98f, 0.94f));
    }

    void Line(string text, int size, Color colour)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.75f));
        label.AddThemeConstantOverride("outline_size", Math.Max(6, size / 3));
        _text.AddChild(label);
    }
}
