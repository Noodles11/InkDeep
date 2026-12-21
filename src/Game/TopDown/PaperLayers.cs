using Godot;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.401.0) What the canvas draws on a reef layer of its own rather than at her plane (fish, a plankton bloom's copies):
/// layer 0 her plane, 1 to Deepest the sheets under her (ReefField.Band / PaperReefMask.Sheets apart), −1 to −Highest
/// the sheets over her (ReefStreamer.OverStep apart). Such a thing is drawn as its layer is: with the sheets' parallax
/// (here, on its transform), and in its shader (paper_layer.gdshaderinc) hidden by rock over it, fogged and out of
/// focus as a sheet there is.
/// </summary>
public static class PaperLayers
{
    public const int Highest = ReefStreamer.OverSheets, Deepest = 5;

    /// <summary>How far under her plane the layer lies (metres; over it, negative).</summary>
    public static float Under(int layer) =>
        layer >= 0 ? layer * ReefField.Band / PaperReefMask.Sheets : layer * ReefStreamer.OverStep;

    /// <summary>A layer from <paramref name="low"/> to <paramref name="high"/> (both in), steady for its seed.</summary>
    public static int Pick(float seed, int low, int high)
    {
        float h = Mathf.Sin(seed * 91.345f + 47.853f) * 43758.547f;
        return low + Mathf.Min((int)((h - Mathf.Floor(h)) * (high - low + 1)), high - low);
    }

    /// <summary>Its parallax scale: a thing <paramref name="under"/> m under her plane drawn toward the eye as the sheets are.</summary>
    public static float Scale(float under) =>
        PaperSeaCanvas.Parallax > 0f ? PaperSeaCanvas.Parallax / (PaperSeaCanvas.Parallax + Mathf.Clamp(under, -30f, 40f)) : 1f;

    /// <summary>A transform on the canvas (sea metres) seen on its layer: scaled toward the eye.</summary>
    public static Transform2D Seen(Transform2D t, float under)
    {
        float s = Scale(under);
        if (s == 1f) return t;
        var eye = PaperSeaCanvas.Eye;
        return new Transform2D(t.X * s, t.Y * s, eye + (t.Origin - eye) * s);
    }

    /// <summary>Its blur's radius on its layer (metres; paper_layer.gdshaderinc's layer_blur, the fog's end taken as out
    /// from under an overhang) on a screen <paramref name="viewMetres"/> high.</summary>
    public static float Blur(float under, float viewMetres)
    {
        const float step = ReefField.Band / PaperReefMask.Sheets, fogEnd = 10.5f;
        if (under >= 0f) return Mathf.Pow(Mathf.Clamp((under - step) / (fogEnd - step), 0f, 1f), 1.3f) * 0.16f * viewMetres;
        return 0.45f * Mathf.Pow(Mathf.Clamp((-under - ReefStreamer.OverStep) / (2f * ReefStreamer.OverStep), 0f, 1f), 1.5f);
    }

    /// <summary>The ZIndex of a thing on its layer among the canvas's actors: under her plane under them, over it over them.</summary>
    public static int Order(int layer, int atPlane = 0) => layer > 0 ? -1 : layer < 0 ? 7 : atPlane;
}
