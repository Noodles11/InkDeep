using System.Collections.Generic;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>One of her beams, against her plain one: its angle off her aim (radians), and its reach, width and brightness (×).</summary>
public readonly record struct BeamRay(float Offset, float Reach, float Width, float Bright);

/// <summary>
/// What her beam is with the optics pearls she holds (docs/PEARLS.md, "Optics"). The one place both the game and a
/// pearl's card read it from. Her shot pearls are not in it: the families do not overlap.
/// </summary>
public sealed record BeamSheet
{
    /// <summary>Her beams; the first is along her aim.</summary>
    public IReadOnlyList<BeamRay> Rays { get; init; } = new[] { new BeamRay(0f, 1f, 1f, 1f) };
    /// <summary>How often a beam of hers reflects off rock, and what share of its light each time.</summary>
    public int Mirrors { get; init; }
    public float MirrorShare { get; init; }
    /// <summary>The thickest wall her light passes through (m), and what share of it comes out.</summary>
    public float GhostThick { get; init; }
    public float GhostShare { get; init; }
    /// <summary>How long light stays where a beam of hers ended (s; 0: it does not), how wide (m), and how much it slows a creature.</summary>
    public float PoolLife { get; init; }
    public float PoolReach { get; init; }
    public float PoolSlow { get; init; }

    public static BeamSheet Of(Loadout loadout) => new();
}
