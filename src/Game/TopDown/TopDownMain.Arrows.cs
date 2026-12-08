using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// What the emblems at the screen's edges show in the crossover (EdgeArrows, the cubes branch's: a ringed sign in its
/// place's colour that waits at the screen's edge and slides onto its place once that is on the screen, in place of the
/// minimap). The boss's arena while its boss waits and the shop are shown from the start; every other place (its caches,
/// clams, shrines, dens, holes down, light rooms, light springs) only once she has found it (been there) or a school of fish lit by her has shown it her (PlaneWorld.Revealed); and none once it is done
/// (PlaneWorld.PoiDone: nothing left there; a light room opened; a spring spent with no energy of hers to lay).
/// </summary>
public partial class TopDownMain
{
    EdgeArrows _arrows = null!;

    static readonly Color SpringColour = new(1f, 0.93f, 0.7f), LightRoomColour = new(0.7f, 1f, 0.85f);

    /// <summary>How near (metres) counts as at a spring (its emblem fades: EdgeArrows).</summary>
    const float SpringReach = 3f;

    /// <summary>A place's sign on its emblem (the cubes' signs: "$" a shop, "*" a treasure cave, "o" a shell cache, "%" a crab's deal).</summary>
    static string Sign(PoiKind kind) => kind switch
    {
        PoiKind.TreasureCave => "*",
        PoiKind.Shop => "$",
        PoiKind.ShellCache => "o",
        PoiKind.CrabDeal => "%",
        PoiKind.Shrine => "^",
        PoiKind.Secret => "?",
        PoiKind.Hole => EdgeArrows.Down,
        _ => "!",
    };

    IEnumerable<(System.Numerics.Vector2 At, Color Colour, string Sign, float Reach)> ArrowTargets()
    {
        if (UsesSeaChart && _chart.Pin is { } pin)
        {
            var player = _world.Player.Position + ChartOrigin;
            var target = pin.Point.Position;
            if (_chartedRoute is { Points.Count: > 1 } route)
            {
                // Keep the aim point on this side of a bend until Clementine has rounded it.
                target = route.Points[1];
                foreach (var point in route.Points.Skip(1))
                {
                    float distance = System.Numerics.Vector2.Distance(player, point);
                    if (distance > 13f) break;
                    int steps = System.Math.Max(1, (int)System.MathF.Ceiling(distance));
                    if (Enumerable.Range(1, steps).Any(i => !_world.Clear(System.Numerics.Vector2.Lerp(player, point, (float)i / steps) - ChartOrigin, _world.Radius))) break;
                    target = point;
                }
            }
            yield return (target - ChartOrigin, new Color(0.56f, 0.89f, 0.85f), ">", 2f);
            yield break;
        }
        // (An open level shows the nearest shop she has not been to from the start, not every shop of its endless sea.)
        int nearestShop = -1;
        if (Sea is not null)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _map.Pois.Count; i++)
                if (_map.Pois[i].Kind == PoiKind.Shop && !_world.Visited[i] && System.Numerics.Vector2.Distance(_map.Pois[i].Position, _world.Player.Position) is var d && d < best)
                {
                    best = d;
                    nearestShop = i;
                }
        }
        for (int i = 0; i < _map.Pois.Count; i++)
        {
            var poi = _map.Pois[i];
            bool shown = i < _world.Revealed.Length && _world.Revealed[i];
            if (!_map.Shown(poi) || poi.Kind is PoiKind.Start or PoiKind.Relic) continue;
            // A secret only once a school has shown it her, until she has been in.
            if (poi.Kind == PoiKind.Secret && (!shown || _world.Visited[i])) continue;
            // A boss's arena while its boss waits; no other way out (she dives anywhere).
            if (poi.Kind == PoiKind.Exit)
            {
                if (_map.HasBoss && _world.Boss is { Freed: false }) yield return (poi.Position, ReefKinds.Colour(ReefKind.Boss), "X", poi.Radius);
                continue;
            }
            bool found = poi.Kind == PoiKind.Shop && (Sea is null || i == nearestShop) || shown || i < _world.Visited.Length && _world.Visited[i];
            if (!found || _world.PoiDone(i)) continue;
            yield return (poi.Position, LevelView.PoiColor(poi.Kind), poi.RouteLandmark ? "!" : Sign(poi.Kind), Mathf.Max(poi.Radius, SpringReach));
        }
        // Its boss arena: shown from the start, until its boss is freed.
        if (Sea?.Arena is { } arena && !_seaBossFreed) yield return (arena.At - _seaW, ReefKinds.Colour(ReefKind.Boss), "X", 3f);
        // Light rooms while they are shut ("~").
        foreach (var room in _world.LightRooms)
            if (room.Found && !room.Opened) yield return (room.Centre, LightRoomColour, "~", FloraTuning.Ring + 1f);
        // Her light springs: where she heals and grows ("+"), once she has found one (before, it lies faint on the floor).
        foreach (var sp in _world.Springs)
            if ((sp.Found || sp.RouteLandmark) && (!sp.Spent || _world.Run.Energy > 0f)) yield return (sp.Position, SpringColour, "+", SpringReach);
    }

    /// <summary>Places show on the minimap alone (0.193.0): the screen's emblems stay hidden.</summary>
    const bool ArrowsOnScreen = false;

    /// <summary>The arrows each frame (the crossover's, in place of the minimap).</summary>
    void SyncArrows(float dt)
    {
        _arrows.Visible = ArrowsOnScreen && !_readingChart;
        if (!_arrows.Visible) return;
        _arrows.Reserved = _seaMini.Visible ? new Rect2(_seaMini.Position, _seaMini.Size) : default;
        _arrows.SetTargets(ArrowTargets().ToList());
        _arrows.Sync(_camera.Camera, Mathf.Max(_hudRoot.Scale.X, 0.01f), dt, _bell.GlobalPosition);
    }
}
