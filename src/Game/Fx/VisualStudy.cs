using System;
using Godot;

namespace OctoShoots.Game.Fx;

public static class VisualStudy
{
    public const string LaunchFlag = "--visual-style=";
    public static bool Active { get; } = ReadStyle();

    public static readonly Color Panel = new("#0a1018");
    public static readonly Color Rule = new("#8d9ca5");
    public static readonly Color Paper = new("#d6e7ea");
    public static readonly Color Accent = new("#39697b");

    public static readonly Color Ice = new("#91d8ec");

    static bool ReadStyle()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (!arg.StartsWith(LaunchFlag, StringComparison.Ordinal)) continue;
            string value = arg[LaunchFlag.Length..].ToLowerInvariant();
            if (value == "original") return false;
            if (value != "lantern") GD.PushWarning($"Unknown visual style '{value}'. Using Lantern Passage.");
            break;
        }
        return true;
    }
}
