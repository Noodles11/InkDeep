using System;

namespace OctoShoots.Core.Plane;

/// <summary>The colours of her light (her pearls' and her split light's), each a share of white (red, green, blue) mixed as light mixes.</summary>
[Flags]
public enum LightHue : byte
{
    None = 0, Red = 1, Green = 2, Blue = 4,
    Yellow = Red | Green, Magenta = Red | Blue, Cyan = Green | Blue, White = Red | Green | Blue,
}
