using System;
using System.Collections.Generic;
using Godot;
using InkDeep.Core.Items;

namespace InkDeep.Game.Fx;

/// <summary>One material per item pearl, built from its gradient and pattern (PearlKey: what it does; pearl.gdshader).</summary>
public static class PearlMaterials
{
    static readonly Dictionary<string, ShaderMaterial> Cache = new();
    static Shader? _shader;

    public static ShaderMaterial Get(ItemDef item)
    {
        // (One for each class of a pearl: its rim.)
        string key = $"{item.Id} {item.Class}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        _shader ??= GD.Load<Shader>("res://assets/shaders/pearl.gdshader");

        var look = item.Pearl ?? new PearlLook { Colors = { "#ffffff", "#dddddd" } };
        Color c0 = Color.FromHtml(look.Colors[0]);
        Color c1 = Color.FromHtml(look.Colors[Math.Min(1, look.Colors.Count - 1)]);
        Color c2 = Color.FromHtml(look.Colors[^1]);
        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c0"), c0);
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c1"), c1);
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c2"), c2);
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("icon"), (int)look.Icon);
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("seed"), (float)(StringComparer.Ordinal.GetHashCode(item.Id) % 97));
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("glow"), 1.2f);
        SetClass(material, item.Class, 0.13f);
        Cache[key] = material;
        return material;
    }

    /// <summary>A pearl class's colour: its rim and its lines on the cards (silver, gold; a Common one's text plain).</summary>
    public static Color ClassColour(PearlClass cls) => cls switch
    {
        PearlClass.Legendary => new Color(1f, 0.76f, 0.3f),
        PearlClass.Rare => new Color(0.78f, 0.86f, 0.95f),
        _ => new Color(0.62f, 0.72f, 0.75f),
    };

    /// <summary>How often a pearl of this class flashes, a second: at three places round its rim in turn, as a lumen does.</summary>
    public static float FlashRate(PearlClass cls) => cls switch { PearlClass.Legendary => 3f, PearlClass.Rare => 1f, _ => 0f };

    /// <summary>A Rare pearl's thin silver rim, a Legendary's gold one (rim: a share of its radius).</summary>
    static void SetClass(ShaderMaterial material, PearlClass cls, float rim)
    {
        if (cls == PearlClass.Common) return;
        material.SetShaderParameter(SN.Of("class_rim"), rim);
        material.SetShaderParameter(SN.Of("class_colour"), ClassColour(cls));
    }

    /// <summary>A pearl for a menu (pearl_icon.gdshader on a ColorRect): its colours, its engraving and its class's rim; null, a plain white one.</summary>
    public static ShaderMaterial Flat(PearlLook? look, PearlClass cls = PearlClass.Common)
    {
        var colors = look?.Colors ?? new List<string> { "#ffffff", "#dddddd" };
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/pearl_icon.gdshader") };
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c0"), Color.FromHtml(colors[0]));
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c1"), Color.FromHtml(colors[Math.Min(1, colors.Count - 1)]));
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("c2"), Color.FromHtml(colors[^1]));
        material.SetShaderParameter(InkDeep.Game.Fx.SN.Of("icon"), (int)(look?.Icon ?? PearlIcon.Star));
        SetClass(material, cls, 0.1f);
        material.SetShaderParameter(SN.Of("class_flash"), FlashRate(cls));
        return material;
    }

}
