using System.Collections.Generic;

namespace InkDeep.Core.Items;

/// <summary>How likely a pearl is to be offered.</summary>
public static class ItemPools
{
    /// <summary>A pearl she holds comes back only better than hers, at this share of its weight.</summary>
    public const float RepeatWeight = 0.35f;
    /// <summary>A pearl that goes on a build of three she has begun: how much likelier it is to be offered.</summary>
    public const float BuildWeight = 2f;

    /// <summary>A pearl's weight in a draw: whole while she has none, a share of it for a better one than hers, else 0.</summary>
    public static float WeightFor(ItemDef item, bool held, bool better) => !held ? item.Weight : better ? item.Weight * RepeatWeight : 0f;

    public static bool IsUnlocked(ItemDef item, ISet<string> unlockedAchievements) =>
        item.Unlock is null || unlockedAchievements.Contains(item.Unlock);
}
