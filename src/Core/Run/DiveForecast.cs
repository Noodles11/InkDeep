using System;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Core.Run;

public static class DiveForecast
{
    public static string Destination(LevelId level) => Crossover.IsFinale(level) ? "Bedrock"
        : Crossover.IsApproach(level) ? "The Silent Reef" : Biomes.Name(Biomes.Of(level));

    public static string Threat(LevelId level) => Crossover.IsFinale(level) ? "Final arena · sweeping tentacles"
        : Crossover.IsApproach(level) ? "Quiet water · no enemies or supplies"
        : Biomes.Of(level) switch
        {
            Biome.Shipwreck => "Watch for cannon fire near wreckage",
            Biome.SunkenRuins => "Watch for dart traps near walls",
            Biome.KelpForest => "Check the kelp for hidden murklings",
            Biome.AlienWreckage => "Watch for murklings in the dark",
            Biome.DrownedTemple => "Watch for murkling shots in narrow water",
            Biome.Atlantis => "Stronger murklings in open water",
            _ => "Murklings emerge from dark water",
        };

    public static bool LowLight(float health, float maxHealth) => LightPips.Halves(health) * 2 <= LightPips.MaxHalves(maxHealth);

    public static string LightLeft(float health)
    {
        int halves = LightPips.Halves(health);
        string whole = halves >= 2 ? (halves / 2).ToString() : "";
        string amount = halves % 2 == 0 ? (whole.Length == 0 ? "0" : whole) : whole + "½";
        return $"{amount} light pip{(halves == 2 ? "" : "s")} left";
    }
}
