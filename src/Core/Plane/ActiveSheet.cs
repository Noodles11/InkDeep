using System;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>What the active pearls do beyond their own time, reach and cost (those are in items.json). (tune)</summary>
public static class ActivePearls
{
    /// <summary>Prism Pearl: the share of a shot's damage each of the three does.</summary>
    public const float PrismShare = 0.45f;
    /// <summary>Sounding: the ping turns hunters this near (m); Whole Chart's reach (m: past any reef's edge).</summary>
    public const float PingHeard = 20f, PingWhole = 10000f;
}

/// <summary>
/// What a use of her active pearl is, its modifier counted in (docs/PEARLS.md, "Active"). The one place both the game and
/// a pearl's card read it from.
/// </summary>
public sealed record ActiveSheet(string Id, string Name, float Cost, float Reach, float Time)
{
    /// <summary>Bubble Shield: she can shoot inside; it throws off what touches it.</summary>
    public bool Shoots { get; init; }
    public bool Throws { get; init; }
    /// <summary>Prism Pearl: each one's share of a shot's damage.</summary>
    public float Share { get; init; }
    /// <summary>Daybreak wakes nobody, or no hunter hears a Sounding.</summary>
    public bool Quiet { get; init; }
    /// <summary>Sounding: how long creatures stay on the map (s).</summary>
    public float Marks { get; init; }

    public static ActiveSheet? Of(Loadout loadout)
    {
        if (loadout.Active is not { Active: { } spec } pearl) return null;
        float B(Boost boost) => loadout.Boosted(boost);
        return new ActiveSheet(pearl.Id, pearl.Name, MathF.Max(0f, spec.Cost + B(Boost.UseCost)),
            B(Boost.PingWhole) > 0f ? ActivePearls.PingWhole : spec.Radius + B(Boost.UseReach), spec.Duration + B(Boost.UseTime))
        {
            Shoots = B(Boost.FilmOpen) > 0f,
            Throws = B(Boost.FilmThrow) > 0f,
            Share = spec.Action == ActiveAction.Prism ? ActivePearls.PrismShare + B(Boost.PrismShare) : 0f,
            Quiet = B(Boost.UseQuiet) > 0f,
            Marks = B(Boost.PingMarks),
        };
    }
}
