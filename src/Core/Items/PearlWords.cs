namespace InkDeep.Core.Items;

/// <summary>
/// The four families of pearls (docs/PEARLS.md): what part of her a pearl changes. They do not overlap: Shots change her
/// shots only, Optics her beam only, Biology her body, and an Active one is used by hand, one carried at a time.
/// </summary>
public enum PearlFamily { Shots, Optics, Biology, Active }

public static class PearlWords
{
    /// <summary>Where a pool is, in words.</summary>
    public static string Pool(string pool) => pool switch
    {
        "treasure" => "clam rooms",
        "shop" => "shops",
        "boss" => "elites",
        "crab" => "Crab Deals",
        "start" => "every run's start",
        _ => pool,
    };
}
