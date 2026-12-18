using Godot;

namespace OctoShoots.Game.Fx;

/// <summary>
/// The game's one art direction, the minimal reef on paper (0.268.0): the stamp roughness its plants and fish carry,
/// and its environment globals. (The other looks and the reef_art global were removed in 0.353.0.)
/// </summary>
public static class ArtLook
{
    /// <summary>
    /// The minimal reef's stamps (0.270.0): a plant's or a fish's roughness there, which topdown_post reads back to paint
    /// it as a stamp on the paper (reef_fish, anemone, FloraView, FaunaView).
    /// </summary>
    public const float Stamp = 0.42f;

    /// <summary>A material's roughness: the minimal reef's stamp.</summary>
    public static float Rough(float rough) => Stamp;

    /// <summary>No caustics (the surface's moving filaments of light) on anything.</summary>
    public static void Set() => RenderingServer.GlobalShaderParameterSet(SN.Of("sun_caustic"), 0f);

    public static void Apply(Godot.Environment env) => Set();
}
