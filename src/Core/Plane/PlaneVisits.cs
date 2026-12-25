using System;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;

namespace InkDeep.Core.Plane;

public sealed partial class PlaneWorld
{
    /// <summary>How near a place (its clearing, or any of its cave's chambers) she must come to have been there.</summary>
    const float VisitReach = 1f;

    /// <summary>The places she has been to on this level (by index into the map's places).</summary>
    public bool[] Visited { get; private set; } = Array.Empty<bool>();

    /// <summary>
    /// A place is done: nothing left there for her (a cache's shells all gathered, a clam's pearl taken, every stand of a
    /// shop, a shrine or a crab's deal sold or crumbled). Its arrow and emblem are gone then. The way down is never done.
    /// </summary>
    public bool PoiDone(int index)
    {
        var poi = Map.Pois[index];
        bool Within(Vector2 at) => Vector2.Distance(at, poi.Position) <= poi.Radius + 1f;
        if (poi.Kind == PoiKind.ShellCache || index == _secretPoi)
            return !Shells.Exists(s => !s.Taken && Within(s.Position));
        return poi.Kind switch
        {
            PoiKind.TreasureCave => ClamDone(index),
            PoiKind.Nest => Nests.TrueForAll(n => n.Poi != index || n.Cleared),
            PoiKind.Shop or PoiKind.Shrine or PoiKind.CrabDeal => !Stands.Exists(s => !s.Sold && Within(s.Position)),
            _ => false,
        };
    }

    void PlaceVisits() => Visited = new bool[Map.Pois.Count];

    void StepVisits()
    {
        for (int i = 0; i < Map.Pois.Count; i++)
            if (i != _secretPoi && !Visited[i] && Near(Map.Pois[i], Player.Position)) Visited[i] = true;
    }

    /// <summary>She has been to the place: inside its clearing, or any of its cave's chambers.</summary>
    bool Near(Poi poi, Vector2 at)
    {
        if (Vector2.Distance(at, poi.Position) < poi.Radius + VisitReach) return true;
        if (poi.Cave < 0) return false;
        foreach (var (c, r) in Map.Caves[poi.Cave].Chambers)
            if (Vector2.Distance(at, c) < r + VisitReach) return true;
        return false;
    }
}
