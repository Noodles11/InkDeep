using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// The active art direction and its reef_art shader global. The paper branch defaults to look 8.
/// </summary>
public static class ArtLook
{
    /// <summary>The drawn look: felt tip and highlighter (the game's until the Blue Hollow, `--showcase=0`).</summary>
    public const int Drawn = 6;
    /// <summary>The painted look (docs/VISUAL-SHOWCASE.md).</summary>
    public const int Painted = 0;
    /// <summary>
    /// The watercolour study (`--look=7`): the painted game seen from straight overhead, the reef a few simple washes on
    /// watercolour paper, the water under her plane dark and soft. Her light shows the reef as in the painted look.
    /// </summary>
    public const int Watercolour = 7;

    public static bool IsWatercolour => Current == Watercolour;

    /// <summary>
    /// The minimal reef (`--look=8`, 0.268.0): the painted game with its rock one flat colour (ashen as the depth's menace
    /// rises) told apart only by height, no decoration, the cut at her plane hatched, all on the ink look's paper.
    /// </summary>
    public const int Minimal = 8;

    public static bool IsMinimal => Current == Minimal;

    /// <summary>
    /// The minimal reef's stamps (0.270.0): a plant's or a fish's roughness there, which topdown_post reads back to paint
    /// it as a stamp on the paper (reef_fish, anemone, FloraView, FaunaView).
    /// </summary>
    public const float Stamp = 0.42f;

    /// <summary>A material's roughness, or the stamp's in the minimal reef.</summary>
    public static float Rough(float rough) => IsMinimal ? Stamp : rough;

    /// <summary>The look in use.</summary>
    public static int Current { get; private set; } = Minimal;

    public static bool IsDrawn => Current == Drawn;

    public static void Set(int look)
    {
        Current = look;
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_art"), look);
        ApplyGlobals();
    }

    /// <summary>The drawn look's own globals: no caustics (the surface's moving filaments of light) on anything.</summary>
    public static void ApplyGlobals() => RenderingServer.GlobalShaderParameterSet(SN.Of("sun_caustic"), VisualStudy.Active || IsDrawn ? 0f : 1f);

    /// <summary>
    /// The drawn look's light: no ambient occlusion (flat fills, not photographic contact shadows), the fluorescent
    /// glow stronger and wider, a little more saturation for the creatures' vivid colours.
    /// </summary>
    public static void Apply(Godot.Environment env)
    {
        ApplyGlobals();
        if (!IsDrawn) return;
        env.SsaoEnabled = false;
        env.GlowIntensity = 0.95f;
        env.GlowBloom = 0.12f;
        env.GlowHdrThreshold = 0.85f;
        env.AdjustmentSaturation = 1.12f;
    }
}
