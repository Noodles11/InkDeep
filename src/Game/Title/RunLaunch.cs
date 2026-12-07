using System;
using System.Threading.Tasks;
using OctoShoots.Core;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Core.Saves;
using OctoShoots.Game.Settings;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Title;

/// <summary>What the title screen asks the game scene to start: the chosen jelly's dive (the cube reef, the one game).</summary>
public static class RunLaunch
{
    public const string GameScene = "res://src/Game/TopDown/TopDownMain.tscn";
    public const string TitleScene = "res://src/Game/Title/TitleMain.tscn";

    /// <summary>Set by the title before it opens the game scene (a jelly dives); the game reads and clears it.</summary>
    public static bool Pending { get; set; }
    /// <summary>Which jelly dives (an index into the save's jellies, docs/DIVE.md §1).</summary>
    public static int Jelly { get; set; } = -1;
    public static SeedCode Seed { get; set; }
    /// <summary>The first level, shaped behind the title's own loading page; the game takes it instead of making it again.</summary>
    public static (SeedCode Seed, LevelId Id, float Luck, Task<LevelShape> Shape)? Shaping { get; set; }
    /// <summary>
    /// Diving in (docs/TITLE-MENU.md): the title's little world her bell is drawn from until the level is in, and how fast
    /// she is sinking (m/s) as the game takes over (TopDownMain.Boot).
    /// </summary>
    public static PlaneWorld? Diving { get; set; }
    public static float Sink { get; set; }
    /// <summary>How long she had been sinking (s): her plunge (TopDownMain.Plunge) carries on from there.</summary>
    public static float Sunk { get; set; }
    /// <summary>The title showed her caption (its level's own title): the game's carries on as it was.</summary>
    public static bool Captioned { get; set; }
    /// <summary>Where the water's motes were (the game's take their places, so none jump).</summary>
    public static Godot.Vector3[]? Snow { get; set; }
}
