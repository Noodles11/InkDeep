using System;
using System.Collections.Generic;

namespace InkDeep.Core.Items;

/// <summary>
/// How a pearl looks (docs/PEARLS.md, "Reading a pearl"): a colour for what it does (its light, in the middle of the
/// pearl, with any others beside it) and an icon of its own engraved on it.
/// </summary>
public static class PearlKey
{
    const string Force = "#e63946", Rhythm = "#ff9f1c", Way = "#3fd0e8", Volley = "#8a5cf6", Shove = "#b07040",
        Swim = "#f4f6f8", Guard = "#a9b8c9", Her = "#ffc56b", HerPale = "#fff2cf", HerDeep = "#e08a3c";

    /// <summary>Each pearl's colours (one to three, the strongest first) and its icon.</summary>
    static readonly Dictionary<string, (string[] Colours, PearlIcon Icon)> Looks = new()
    {
        ["triple_tentacle"] = (new[] { Volley }, PearlIcon.TriShot),
        ["hammerhead"] = (new[] { Volley }, PearlIcon.Shotgun),
        ["double_helix"] = (new[] { Volley }, PearlIcon.Helix),
        ["sardine_run"] = (new[] { Rhythm }, PearlIcon.MachineGun),
        ["pearl_diver"] = (new[] { Rhythm }, PearlIcon.Rifle),
        ["mirror_scale"] = (new[] { Way }, PearlIcon.Ricochet),
        ["swordfish_bill"] = (new[] { Way }, PearlIcon.Piercing),
        ["mitosis"] = (new[] { Way }, PearlIcon.Split),
        ["cannonball"] = (new[] { Shove, Force, Volley }, PearlIcon.Heavy),
        ["longshot_lens"] = (new[] { Force }, PearlIcon.Longshot),
        ["pistol_shrimp"] = (new[] { Rhythm }, PearlIcon.Concussion),
        ["grenade_launcher"] = (new[] { Force }, PearlIcon.Grenade),
        ["tide_pulse"] = (new[] { Shove, Guard }, PearlIcon.Star),
        ["maelstrom"] = (new[] { Way, Swim }, PearlIcon.Whirl),
        ["bubble_shield"] = (new[] { Guard }, PearlIcon.Shield),
        ["prism_pearl"] = (new[] { Her, HerPale, HerDeep }, PearlIcon.Star),
    };

    public static bool Knows(string id) => Looks.ContainsKey(id);

    /// <summary>The pearl's look: three colours, the strongest in the middle, and its icon.</summary>
    public static PearlLook? Look(ItemDef item)
    {
        if (!Looks.TryGetValue(item.Id, out var look)) return null;
        var c = look.Colours;
        return new PearlLook
        {
            Icon = look.Icon,
            Colors = c.Length switch
            {
                1 => new() { Shade(c[0], 0.45f), c[0], Shade(c[0], -0.45f) },
                2 => new() { Shade(c[0], 0.25f), c[0], c[1] },
                _ => new() { c[1], c[0], c[2] },
            },
        };
    }

    /// <summary>A colour lightened toward white (amount > 0) or darkened toward black (amount < 0).</summary>
    static string Shade(string hex, float amount)
    {
        int r = Convert.ToInt32(hex.Substring(1, 2), 16), g = Convert.ToInt32(hex.Substring(3, 2), 16), b = Convert.ToInt32(hex.Substring(5, 2), 16);
        int To(int c) => (int)MathF.Round(amount >= 0f ? c + (255 - c) * amount : c * (1f + amount));
        return $"#{To(r):x2}{To(g):x2}{To(b):x2}";
    }
}
