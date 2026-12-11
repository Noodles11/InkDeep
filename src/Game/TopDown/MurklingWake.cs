namespace OctoShoots.Game.TopDown;

/// <summary>Timing and shape of the expanding outlines when Clementine wakes a Murkling.</summary>
static class MurklingWake
{
    public const int RingCount = 3;
    public const float Life = 0.5f, Gap = 0.18f, LinePixels = 2f;
    public static float Progress(float elapsed, int beat) => (elapsed - beat * Gap) / Life;
    public static float Opacity(float progress) => (1f - progress) * (1f - progress);
    public static float Expansion(float progress) => 0.5f * (1f - Opacity(progress));
}
