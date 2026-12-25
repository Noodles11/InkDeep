using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Plane;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>(0.420.0) A depth's light spring (reef metres): under a round hole in the overhang, in a chamber
/// <paramref name="Chamber"/> m round at the end of a tunnel from <paramref name="Mouth"/>.
/// <paramref name="DeadEnd"/> false: no rock had room for the chamber, only the holed overhang hangs over open water.</summary>
public sealed record ReefWell(Vector2 At, float Chamber, Vector2 Mouth, bool DeadEnd)
{
    /// <summary>As ReefPlace.Loose.</summary>
    public int Loose { get; init; }

    /// <summary>In its chamber or its tunnel, a metre into their walls: kept dark, so its own light leads her in.</summary>
    public bool Contains(Vector2 at)
    {
        var way = Mouth - At;
        float t = DeadEnd ? Math.Clamp(Vector2.Dot(at - At, way) / way.LengthSquared(), 0f, 1f) : 0f;
        return Vector2.DistanceSquared(at, At) < (Chamber + 1f) * (Chamber + 1f) || Vector2.DistanceSquared(at, At + way * t) < 2.8f * 2.8f;
    }
}

public sealed partial class FiniteReef
{
    /// <summary>The tunnel's half width and the rock kept round it and round the chamber; the roof's reach past them (cells).</summary>
    const float WellTunnel = 0.9f, WellWall = 1.1f, WellRoof = 1.6f;
    /// <summary>The hole's radius a step over her plane (cells): the highest sheet over her (a step and a quarter up, a
    /// quarter of the solid roof over the hole in it) is then cut SpringTuning.Radius round.</summary>
    const float WellHole = SpringTuning.Radius / ReefField.Cell + 0.35f;
    /// <summary>How far from her landing it is best met (metres), and how much the dice may move that.</summary>
    const float WellAway = 38f, WellAwayDice = 16f;

    readonly ReefWell?[] _wells = new ReefWell?[Bands + 1];

    /// <summary>The depth's light spring (none on the last).</summary>
    public ReefWell? Well(int band) => _wells[Math.Clamp(band, 1, Bands)];

    /// <summary>The rock a spring's chamber and its walls take (cells round its middle).</summary>
    const float WellRock = 6f;

    /// <summary>Where a depth's spring is: a chamber at the end of a tunnel, or the holed overhang where no rock takes one.</summary>
    void PlanWell(int band, Rng dice)
    {
        for (int loose = 0; loose < 3; loose++)
            foreach (var (radius, space) in new[] { (3f, 1f), (2.5f, 1f), (3f, 0f), (2.5f, 0f) })
                if (FindWell(band, radius, space, dice, loose) is { } site)
                {
                    _wells[band] = new ReefWell(Meters(site.Centre), radius * ReefField.Cell, Meters(site.Mouth), DeadEnd: true) { Loose = loose };
                    return;
                }
        _wells[band] = HungWell(band);
    }

    /// <summary>A spot for a place's rock: within a share of the reef's reach, off the shafts and what is kept already, about
    /// `away` from her landing (0: wherever there is room).</summary>
    Vector2? KeptSpot(int band, float share, float radius, float away, IReadOnlyList<(Vector2 At, float Radius)> kept, Rng dice)
    {
        Vector2? best = null;
        float least = float.PositiveInfinity;
        for (int i = 0; i < 80; i++)
        {
            var at = Spot(_shapes[band], share, dice);
            float off = away > 0f ? MathF.Abs(Vector2.Distance(at, Cell(_starts[band])) - away) : i;
            if (off >= least || Shafts(band).Any(s => Vector2.Distance(s, at) < radius + ShaftRadius + Wider + 2.5f)
                || kept.Any(k => Vector2.Distance(k.At, at) < k.Radius + radius + 3f)) continue;
            (best, least) = (at, off);
        }
        return best;
    }

    /// <summary>A quiet branch off a junction, in the reef's middle (loose 1: either of the two; 2: anywhere).</summary>
    bool WellRoom(int band, Vector2 mouth, int loose)
    {
        if (loose == 2) return true;
        if (_topology[band] is not { } reef || RoomOf(reef, mouth) is not { } room) return false;
        bool central = ((mouth - _shapes[band].Center) / _shapes[band].Radii).Length() <= Central;
        bool quiet = !room.Junction && room.Exits.Any(e => reef.Rooms[e].Junction);
        return loose == 0 ? central && quiet : central || quiet;
    }

    (Vector2 Mouth, Vector2 Centre)? FindWell(int band, float radius, float space, Rng dice, int loose)
    {
        int y = band * Steps, offset = Layer(y);
        var start = Cell(_starts[band]);
        (Vector2, Vector2)? best = null;
        float least = float.PositiveInfinity;
        for (int cell = 0; cell < Plane; cell++)
        {
            float roll = dice.NextFloat() * WellAwayDice / ReefField.Cell;
            // (Not out of a shop.)
            if (_density[offset + cell] >= 0f || _keep[offset + cell]) continue;
            var mouth = Point(cell);
            if (!WellRoom(band, mouth, loose)) continue;
            foreach (var (dx, dz) in Directions)
            {
                var inward = new Vector2(dx, dz);
                if (Water(mouth + inward, y) || !Water(mouth - inward, y)) continue;
                for (int steps = (int)MathF.Ceiling(radius) + 1; steps <= 10; steps++)
                {
                    var centre = mouth + inward * steps;
                    if (steps * inward.Length() < radius + 2f) continue;
                    float score = MathF.Abs(Vector2.Distance(centre, start) - WellAway / ReefField.Cell) + roll;
                    if (score >= least || !WellApart(centre, band, radius, space) || !WellFits(mouth, centre, y, radius)) continue;
                    (best, least) = ((mouth, centre), score);
                }
            }
        }
        return best;
    }

    /// <summary>Clear of her landing, the shafts into and out of the depth and its places.</summary>
    bool WellApart(Vector2 centre, int band, float radius, float space)
    {
        float reach = radius + WellRoof + space;
        bool Near(Vector2 at, float room) => Vector2.DistanceSquared(Cell(at), centre) < (reach + room) * (reach + room);
        if (Near(_starts[band], ShaftRadius + 1f) || _dives[band].Any(d => Near(d, ShaftRadius + Wider + 1f))
            || band > 1 && _dives[band - 1].Any(d => Near(d, ShaftRadius + 1f))) return false;
        // (No Murkling's nest in its clear water.)
        return !_places[band].Any(p => Near(p.At, p.Kind == PoiKind.Nest ? MurkHabitatTuning.ClearRadius / ReefField.Cell + 1f - reach : p.Radius / ReefField.Cell + 0.5f));
    }

    static float Along(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        var axis = b - a;
        t = Math.Clamp(Vector2.Dot(p - a, axis) / axis.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + axis * t);
    }

    /// <summary>Rock for it: round the chamber, and round the tunnel past its mouth (its first cells may sit in a ragged edge).</summary>
    bool WellFits(Vector2 mouth, Vector2 centre, int y, float radius)
    {
        var reach = new Vector2(radius + WellRoof);
        var (lo, hi) = (Vector2.Min(mouth, centre - reach), Vector2.Max(mouth, centre + reach));
        (int left, int right, int top, int bottom) = TileBounds(lo, hi);
        float length = Vector2.Distance(mouth, centre);
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var p = new Vector2(x, z);
            bool chamber = Vector2.Distance(p, centre) <= radius + WellWall;
            float off = Along(p, mouth, centre, out float t);
            if (!chamber && (off > WellTunnel + WellWall || t * length < 1.5f)) continue;
            int i = Index(x, z, y);
            if (!CanCarve(i) || !CanCarve(i - Plane) || !CanCarve(i + Plane) || _density[i] <= 0.1f || _keep[i]) return false;
        }
        return true;
    }

    /// <summary>Before the sky is cut: the chamber and its tunnel (or the overhang alone), roofed and kept from the sky.</summary>
    void CarveWell(int band)
    {
        int y = band * Steps;
        var well = _wells[band]!;
        Vector2 mouth = Cell(well.Mouth), centre = Cell(well.At);
        float radius = well.Chamber / ReefField.Cell;
        var reach = new Vector2(radius + WellRoof + 1f);
        (int left, int right, int top, int bottom) = TileBounds(Vector2.Min(mouth, centre) - reach, Vector2.Max(mouth, centre) + reach);
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var p = new Vector2(x, z);
            int i = Index(x, z, y);
            float round = Vector2.Distance(p, centre) - radius;
            if (!well.DeadEnd)
            {
                if (round < WellRoof) Roof(i);
                continue;
            }
            float off = Along(p, mouth, centre, out float t) - WellTunnel;
            // (No deeper than a passage: its floor then lies level under her, not in a pit under the middle.)
            float cut = MathF.Max(MathF.Min(round, off), -1.1f) + 0.18f * SdfMath.Noise(new Vector3(x, y, z) / 2.6f, _noiseSeed ^ 0x3e11);
            if (CanCarve(i)) _density[i] = MathF.Min(_density[i], cut);
            // (The mouth's end opens on the reef's own water: roofed from a little way in.)
            if (round < WellRoof || off < WellRoof && t > 0.15f) Roof(i);
        }
    }

    /// <summary>Rock a step over her plane and under it, and no sky cut down through it.</summary>
    void Roof(int i)
    {
        _keep[i] = true;
        if (CanCarve(i - Plane)) _density[i - Plane] = MathF.Max(_density[i - Plane], 1.6f);
        // (Thick, so its floor lies on the first sheet under her and her light has something to fall on.)
        if (CanCarve(i + Plane)) _density[i + Plane] = MathF.Max(_density[i + Plane], 4.2f);
    }

    /// <summary>No rock takes the chamber: the holed overhang alone, over the water clear of everything else.</summary>
    ReefWell HungWell(int band)
    {
        const float radius = 2.5f;
        int y = band * Steps, offset = Layer(y);
        var start = Cell(_starts[band]);
        Vector2? best = null;
        float least = float.PositiveInfinity;
        foreach (float space in new[] { 1f, 0f, -1.5f })
        {
            for (int cell = 0; cell < Plane; cell++)
            {
                if (_density[offset + cell] >= 0f) continue;
                var at = Point(cell);
                float score = MathF.Abs(Vector2.Distance(at, start) - WellAway / ReefField.Cell);
                if (score >= least || !WellApart(at, band, radius, space)) continue;
                bool open = true;
                for (int dz = -2; dz <= 2 && open; dz++)
                for (int dx = -2; dx <= 2 && open; dx++)
                    open = dx * dx + dz * dz > 5 || _density[offset + cell + dx + dz * Width] < 0f;
                if (open) (best, least) = (at, score);
            }
            if (best is not null) break;
        }
        if (best is not { } centre) throw new InvalidOperationException($"No water for the light spring on depth {band}.");
        return new ReefWell(Meters(centre), radius * ReefField.Cell, Meters(centre), DeadEnd: false) { Loose = 2 };
    }

    /// <summary>After the sky is cut: the round hole through the roof over each spring, shut again a step higher.</summary>
    void OpenWells()
    {
        for (int band = 1; band < Bands; band++)
        {
            if (_wells[band] is not { } well) continue;
            var centre = Cell(well.At);
            int y = band * Steps;
            const float reach = WellHole + 2f;
            (int left, int right, int top, int bottom) = TileBounds(centre - new Vector2(reach), centre + new Vector2(reach));
            for (int z = top; z <= bottom; z++)
            for (int x = left; x <= right; x++)
            {
                float off = Vector2.Distance(new Vector2(x, z), centre);
                if (off > reach) continue;
                int over = Index(x, z, y - 1);
                _density[over] = MathF.Min(off - WellHole, 1.6f);
                // (Exactly 1: the highest sheet over her reads a quarter of it, as WellHole allows for.)
                _density[over - Plane] = 1f;
            }
        }
    }
}
