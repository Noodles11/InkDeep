using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>
/// The shape of a biome's water on one depth, known from its black-and-white map alone (docs/superpowers/specs/
/// 2026-12-24-ink-deep-v2-plan.md, stage 3). In go the cells it may carve and the sites it must reach, out comes the density
/// FiniteReef works with: negative is water, about a cell to the unit. All lengths are cells of ReefField.Cell metres.
/// </summary>
public sealed class BiomeStructure
{
    const float Solid = 3f, InView = 8f;
    /// <summary>The open water round her landing, and round a way down (0.434.0: its whole mouth), in cells.</summary>
    public const float LandingRadius = 3.55f, MouthRadius = OpenSea.ShaftUseRadius / ReefField.Cell + 0.55f;
    /// <summary>Half the narrowest neck (4.6 m across): she fits through at her largest. Water with that much room round it is clear.</summary>
    const float Neck = 4.6f / 2f / ReefField.Cell;
    /// <summary>Half the width no wall's grain may take from a passage: its clear middle is found on the half-cell grid (Room).</summary>
    const float Core = Neck + 0.35f;
    /// <summary>Pieces of clear water with fewer points of that grid are not joined, but filled in.</summary>
    const int Scrap = 24;
    /// <summary>How far either side of a border two biomes reach into each other.</summary>
    const float Meeting = 8f;

    readonly bool[] _area;
    readonly int _width, _height;
    readonly float[] _density, _grain;
    /// <summary>How far each cell is from the edge of what may be carved.</summary>
    readonly float[] _edge;
    readonly Rng _rng;
    readonly uint _noise;
    /// <summary>The middle of the area, its longer axis and how far it reaches along and across that.</summary>
    readonly Vector2 _centre, _long, _half;
    readonly int _cells;
    /// <summary>The spots its biome is known by: a clearing, the keel's ends, the middle court, the largest grottos, a cluster's last
    /// caves, the void's hollows. Its landmark stands at one.</summary>
    readonly List<Vector2> _features = new();
    /// <summary>How rough the biome's walls are (a share of the rock's grain).</summary>
    float _rough = 1f;

    /// <summary>A biome's map: `area` row by row, `width` cells to the row; `sites` in the map's own cells. `features` takes
    /// each biome's own spots, with the way its area is longest (an Atlantis is mirrored along and across it).</summary>
    public static float[] Plan(string biome, bool[] area, int width, IReadOnlyList<(Vector2 At, float Radius)> sites, ulong seed, List<(string Biome, Vector2 At, Vector2 Along)>? features = null)
    {
        var plan = new BiomeStructure(area, width, new Rng(seed).Stream(biome));
        plan.Shape(biome);
        features?.AddRange(plan._features.Select(f => (biome, f, plan._long)));
        return plan.Finish(sites, _ => biome != "abyss");
    }

    /// <summary>
    /// The map of a depth two biomes share; `past` is how far each cell lies past the border between them (cells; negative
    /// in the first). Round the border the first's channels run on into the second, and the second's walls and pillars
    /// stand in the first's wide water, the fewer the farther out: a wreck in kelp, courts broken off into the void.
    /// </summary>
    public static float[] Plan(string first, string second, float[] past, bool[] area, int width, IReadOnlyList<(Vector2 At, float Radius)> sites, ulong seed,
        List<(string Biome, Vector2 At, Vector2 Along)>? features = null)
    {
        var rng = new Rng(seed);
        BiomeStructure Part(string biome, float side)
        {
            var part = new BiomeStructure(area.Select((a, i) => a && past[i] * side < Meeting).ToArray(), width, rng.Stream(biome));
            part.Shape(biome);
            features?.AddRange(part._features.Select(f => (biome, f, part._long)));
            return part;
        }
        BiomeStructure one = Part(first, 1f), two = Part(second, -1f), both = new(area, width, rng.Stream("border"));
        float[] room = one.Distances(i => one._density[i] < 0f), wall = two.Distances(i => two._density[i] >= 0f);
        for (int i = 0; i < area.Length; i++)
        {
            if (!area[i]) continue;
            float into = Math.Clamp(past[i] / Meeting, -1f, 1f);
            float a = one._density[i] + 2.4f * MathF.Max(into, 0f), b = two._density[i] + 2.4f * MathF.Max(-into, 0f);
            both._density[i] = into <= -1f ? one._density[i] : into >= 1f ? two._density[i] : SdfMath.SMin(a, b, 0.85f);
            // (Not in a narrow channel of the first's: those stay open.)
            if (into is > -1f and < 0f && wall[i] is > 0f and < 2.5f && room[i] is 0f or > 2.6f
                && SdfMath.Noise(new Vector3(i % width, 0f, i / width) / 4f, both._noise) > -0.35f - into * 0.8f)
                both._density[i] = MathF.Max(both._density[i], 1.2f);
        }
        return both.Finish(sites, i => (past[i] < 0f ? first : second) != "abyss");
    }

    void Shape(string biome)
    {
        switch (biome)
        {
            case "sunlit-reef": Bays(); break;
            case "kelp-forest": Channels(); break;
            case "shipwreck-graveyard": Wreck(); break;
            case "lost-atlantis": Courts(); break;
            case "spore-grottos": Grottos(); break;
            case "treasure-shoals": Clusters(); break;
            case "abyss": Void(); break;
            default: throw new InvalidOperationException($"No structure for the biome '{biome}'.");
        }
    }

    /// <summary>One piece of water that holds every site; rock in view of all of it that is `bound`.</summary>
    float[] Finish(IReadOnlyList<(Vector2 At, float Radius)> sites, Func<int, bool> bound)
    {
        foreach (var (at, radius) in sites) Round(at, new Vector2(radius), rough: 0.25f);
        Join();
        KeepRockInView(sites, bound);
        return _density;
    }

    BiomeStructure(bool[] area, int width, Rng rng)
    {
        (_area, _width, _height, _rng) = (area, width, area.Length / width, rng);
        _noise = (uint)rng.NextU64();
        _density = new float[area.Length];
        _grain = new float[area.Length];
        Array.Fill(_density, Solid);
        Vector2 sum = default;
        for (int i = 0; i < area.Length; i++)
        {
            if (!area[i]) continue;
            var p = Point(i);
            sum += p;
            _cells++;
            var at = new Vector3(p.X, 0f, p.Y);
            _grain[i] = SdfMath.Noise(at / 14f, _noise ^ 0x5ca7) * 0.92f + SdfMath.Noise(at / 4.5f, _noise ^ 0xe820) * 0.67f;
        }
        if (_cells == 0) throw new ArgumentException("A biome needs cells to carve.", nameof(area));
        _edge = Distances(i => area[i]);
        _centre = sum / _cells;
        float xx = 0f, yy = 0f, xy = 0f;
        for (int i = 0; i < area.Length; i++)
        {
            if (!area[i]) continue;
            var d = Point(i) - _centre;
            (xx, yy, xy) = (xx + d.X * d.X, yy + d.Y * d.Y, xy + d.X * d.Y);
        }
        float angle = 0.5f * MathF.Atan2(2f * xy, xx - yy), mean = (xx + yy) / 2f, spread = MathF.Sqrt((xx - yy) * (xx - yy) / 4f + xy * xy);
        _long = Unit(angle);
        // (An ellipse's half axis is twice the deviation along it.)
        _half = new Vector2(2f * MathF.Sqrt((mean + spread) / _cells), 2f * MathF.Sqrt(MathF.Max(mean - spread, 1f) / _cells));
    }

    // ---- The seven ----------------------------------------------------------------------------------------------------

    /// <summary>Sunlit Reef: wide bays that run into each other round headlands, few islets, some a gap apart (an arch spans it).</summary>
    void Bays()
    {
        _rough = 1.3f;
        var bays = Scatter(Math.Max(5, _cells / 270), 14f, 0.82f);
        foreach (var bay in bays)
            Round(bay, new Vector2(_rng.Range(7.5f, 11f), _rng.Range(5.6f, 7.6f)), _rng.Range(0f, MathF.Tau));
        foreach (var (a, b) in Web(bays, 0.3f)) Passage(bays[a], bays[b], _rng.Range(3.4f, 5.4f), _rng.Range(3.4f, 5.4f));
        foreach (var islet in Scatter(_cells / 210, 11f, 0.8f))
        {
            float size = _rng.Range(0f, 1f), angle = _rng.Range(0f, MathF.Tau);
            var radii = new Vector2(1.3f + 3.4f * size * size, 1.1f + 1.7f * size * size);
            Rock(islet, radii, angle, 0.9f);
            if (_rng.NextFloat() < 0.35f) Rock(islet + Unit(angle) * (radii.X + 4.4f), radii * 0.8f, angle + 0.5f, 0.8f);
        }
    }

    /// <summary>Kelp Forest: long channels side by side, bending together, with a few slanting cross-cuts and long clearings.</summary>
    void Channels()
    {
        _rough = 0.5f;
        float bearing = MathF.Atan2(_long.Y, _long.X) + _rng.Range(-0.8f, 0.8f);
        Vector2 along = Unit(bearing), across = Turned(along);
        float pitch = _rng.Range(7.4f, 8.6f), sway = _rng.Range(2.6f, 4.6f), wave = _rng.Range(11f, 16f), phase = _rng.Range(0f, MathF.Tau);
        float reach = _half.X + _half.Y;
        int lanes = (int)(reach / pitch) + 1;
        // Where each rib of rock between two channels is cut through (cells along, and its slant), and how far each channel
        // stops short of the reef's edge at either end.
        var cuts = new List<(float At, float Slant)>[2 * lanes + 1];
        var ends = new (float Fore, float Aft)[2 * lanes + 1];
        for (int rib = 0; rib < cuts.Length; rib++)
        {
            cuts[rib] = new();
            for (float u = -reach + _rng.Range(0f, 30f); u < reach; u += _rng.Range(24f, 44f)) cuts[rib].Add((u, _rng.Range(-1.1f, 1.1f)));
            ends[rib] = (_rng.Range(0f, 9f), _rng.Range(0f, 9f));
        }
        Carve(p =>
        {
            var d = p - _centre;
            float u = Vector2.Dot(d, along), v = Vector2.Dot(d, across) - sway * MathF.Sin(u / wave + phase);
            int lane = (int)MathF.Floor(v / pitch), rib = (int)MathF.Round(v / pitch);
            float breath = 0.75f * SdfMath.Noise(new Vector3(u / 8f, lane * 7f, 0f), _noise ^ 0x31);
            float cut = MathF.Abs(v - (lane + 0.5f) * pitch) - 2.2f - breath;
            if (rib + lanes >= 0 && rib + lanes < cuts.Length)
                foreach (var (at, slant) in cuts[rib + lanes])
                    cut = MathF.Min(cut, MathF.Max((MathF.Abs(u - at - slant * (v - rib * pitch)) - 1.9f) / MathF.Sqrt(1f + slant * slant), MathF.Abs(v - rib * pitch) - pitch / 2f));
            if (lane + lanes >= 0 && lane + lanes < ends.Length)
                cut = MathF.Max(cut, (u > 0f ? ends[lane + lanes].Fore : ends[lane + lanes].Aft) - _edge[Index(p)]);
            return cut;
        }, _centre, reach);
        foreach (var clearing in Scatter(2 + _cells / 3500, 24f, 0.62f))
        {
            Round(clearing, new Vector2(_rng.Range(8f, 11f), _rng.Range(4.6f, 5.8f)), bearing);
            _features.Add(clearing);
        }
    }

    /// <summary>Shipwreck Graveyard: one long straight keel, ribs off both sides like a hull's, square holds.</summary>
    void Wreck()
    {
        _rough = 0.16f;
        float bearing = MathF.Atan2(_long.Y, _long.X) + _rng.Range(-0.14f, 0.14f);
        Vector2 keel = Unit(bearing), side = new(-keel.Y, keel.X);
        float length = _half.X * 0.93f, beam = _half.Y * 0.86f, pitch = _rng.Range(8f, 9.2f);
        Vector2 At(float u, float v) => _centre + keel * u + side * v;
        Passage(At(-length, 0f), At(length, 0f), 2.9f, 2.9f);
        _features.AddRange([At(-length, 0f), At(length, 0f)]);
        for (float u = -length + _rng.Range(5f, 8f); u < length - 4f; u += pitch)
            foreach (int hand in new[] { -1, 1 })
            {
                if (_rng.NextFloat() < 0.1f) continue;
                // A hull's outline: widest amidships, drawn in to both ends.
                float rib = beam * MathF.Pow(1f - u * u / (length * length * 1.06f), 0.6f) * _rng.Range(0.82f, 1f);
                if (rib < 5f) continue;
                Box(At(u, hand * rib / 2f), new Vector2(1.75f, rib / 2f), bearing);
                float roll = _rng.NextFloat();
                if (rib > 9f && roll < 0.42f)
                    Box(At(u, hand * (rib - 2.6f)), new Vector2(3.1f, 3.1f), bearing);
                else if (rib > 15f && roll < 0.72f)
                    Box(At(u + pitch / 2f, hand * rib * _rng.Range(0.42f, 0.58f)), new Vector2(pitch / 2f, 3f), bearing);
            }
    }

    /// <summary>
    /// Lost Atlantis: a court in the middle, straight avenues, smooth walls, everything mirrored both ways. Three plans: round
    /// rings, square ones, or a long avenue with courts in pairs. Parts of the round rings have fallen in, on every side alike.
    /// </summary>
    void Courts()
    {
        _rough = 0.05f;
        float bearing = MathF.Atan2(_long.Y, _long.X), roll = _rng.NextFloat();
        Vector2 ahead = Unit(bearing), side = Turned(ahead);
        Vector2 At(float u, float v) => _centre + ahead * u + side * v;
        bool square = roll is > 0.4f and < 0.7f || roll > 0.85f, procession = roll >= 0.7f;
        // On both sides of both axes.
        void Mirrored(float u, float v, Action<Vector2> put)
        {
            foreach (int a in u == 0f ? new[] { 1 } : new[] { -1, 1 })
            foreach (int b in v == 0f ? new[] { 1 } : new[] { -1, 1 }) put(At(a * u, b * v));
        }
        void Hollow(Vector2 at, float radius) { if (square) Box(at, new Vector2(radius), bearing); else Round(at, new Vector2(radius)); }
        void Pillar(Vector2 at, float radius) { if (square) Block(at, new Vector2(radius), bearing); else Rock(at, new Vector2(radius), 0f, 0f); }

        float court = _rng.Range(5.2f, 6.6f), gap = _rng.Range(7.6f, 9f), end = _half.X * 0.86f;
        Passage(At(-end, 0f), At(end, 0f), 2.1f, 2.1f);
        if (procession)
        {
            // Courts in pairs along the avenue, the nearer the middle the larger, a lane from pair to pair behind them.
            float step = _rng.Range(12.5f, 14.5f), lane = _half.Y * _rng.Range(0.5f, 0.6f);
            Passage(At(0f, -_half.Y * 0.84f), At(0f, _half.Y * 0.84f), 2f, 2f);
            Vector2? before = null;
            for (float u = step; u < _half.X * 0.8f; u += step)
            {
                float side2 = lane * MathF.Sqrt(MathF.Max(1f - u * u / (_half.X * _half.X), 0.1f)) + 1.5f, size = MathUtil.Lerp(4.6f, 3.2f, u / _half.X);
                Mirrored(u, side2, at => Hollow(at, size));
                foreach (int a in new[] { -1, 1 }) Passage(At(a * u, -side2), At(a * u, side2), 1.6f, 1.6f);
                var from = before ?? new Vector2(0f, side2);
                foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 }) Passage(At(a * from.X, b * from.Y), At(a * u, b * side2), 1.6f, 1.6f);
                Mirrored(u, side2, at => Pillar(at, 1.2f));
                before = new Vector2(u, side2);
            }
            Mirrored(0f, _half.Y * 0.74f, at => Hollow(at, 4f));
        }
        else
        {
            var rings = new List<float>();
            for (float radius = court + gap; radius < _half.Y * (square ? 0.8f : 0.92f); radius += gap) rings.Add(radius);
            float Far(Vector2 d) => square ? MathF.Max(MathF.Abs(Vector2.Dot(d, ahead)), MathF.Abs(Vector2.Dot(d, side))) : d.Length();
            foreach (float radius in rings)
            {
                // What has fallen in: a stretch between the two axes (angle from the long one).
                float from = _rng.Range(0.25f, 0.8f), to = from + _rng.Range(0.25f, 0.55f);
                bool fallen = !square && radius != rings[0] && _rng.NextFloat() < 0.6f;
                Carve(p =>
                {
                    var d = p - _centre;
                    float angle = MathF.Atan2(MathF.Abs(Vector2.Dot(d, side)), MathF.Abs(Vector2.Dot(d, ahead)));
                    return fallen && angle > from && angle < to ? Solid : MathF.Abs(Far(d) - radius) - 1.95f;
                }, _centre, (radius + 2f) * 1.5f);
            }
            float reach = rings.Count > 0 ? rings[^1] : court, slant = square ? MathF.PI / 4f : _rng.Range(0.6f, 0.95f);
            Passage(At(0f, -_half.Y * 0.88f), At(0f, _half.Y * 0.88f), 2.1f, 2.1f);
            // Four slanting avenues from the first ring out to courts on the diagonals, now and then left out.
            float lesser = _rng.Range(3.8f, 4.8f);
            if (rings.Count > 0 && _rng.NextFloat() < 0.8f)
            {
                var way = new Vector2(MathF.Cos(slant), MathF.Sin(slant)) * (square ? 1.41f : 1f);
                var last = way * MathF.Max(reach, 0.84f / (way / _half).Length() - (square ? 1.5f : 0f));
                foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                    Passage(At(a * way.X * rings[0], b * way.Y * rings[0]), At(a * last.X, b * last.Y), 1.7f, 1.7f);
                Mirrored(last.X, last.Y, at => Hollow(at, lesser));
                Mirrored(last.X, last.Y, at => Pillar(at, 1.3f));
            }
            // Where the short avenue meets the last ring, and a ringed court in each of the reef's wide ends.
            Mirrored(0f, reach, at => Hollow(at, 3.8f));
            if (_half.X * 0.74f > reach + 7f)
            {
                Mirrored(_half.X * 0.74f, 0f, at => Hollow(at, 5.8f));
                Mirrored(_half.X * 0.74f, 0f, at => Pillar(at, 2.3f));
            }
        }
        Hollow(_centre, court);
        _features.Add(_centre);
        Pillar(_centre, 2f);
        Mirrored(court * 0.55f, court * 0.55f, at => Pillar(at, 0.8f));
    }

    /// <summary>Spore Grottos: round rooms of many sizes, close together, joined by narrow necks.</summary>
    void Grottos()
    {
        _rough = 0.24f;
        var rooms = new List<(Vector2 At, float Radius)>();
        for (float radius = 7f; radius >= 3.2f; radius -= 0.42f)
            for (int tries = 0; tries < 70; tries++)
            {
                var at = Spot(0.93f);
                if (rooms.Any(o => Vector2.Distance(o.At, at) < o.Radius + radius + 1.7f) || !Fits(at, radius)) continue;
                rooms.Add((at, radius));
            }
        _features.AddRange(rooms.Take(3).Select(o => o.At));
        foreach (var (at, radius) in rooms) Round(at, new Vector2(radius), k: 0.25f);
        foreach (var (a, b) in Web(rooms.Select(o => o.At).ToList(), 0.3f, (a, b) => rooms[a].Radius + rooms[b].Radius))
            Passage(rooms[a].At, rooms[b].At, Core, Core, k: 0.25f);
    }

    /// <summary>Treasure Shoals: many small caves hanging in branching clusters off thin trunks.</summary>
    void Clusters()
    {
        _rough = 0.4f;
        var hubs = Scatter(Math.Max(4, _cells / 330), 17f, 0.8f);
        var caves = hubs.Select(h => (At: h, Radius: 3.2f)).ToList();
        foreach (var (a, b) in Web(hubs, 0.1f))
        {
            var bend = Vector2.Lerp(hubs[a], hubs[b], 0.5f) + Turned(hubs[b] - hubs[a]) * _rng.Range(-0.2f, 0.2f);
            Passage(hubs[a], bend, Core, Core);
            Passage(bend, hubs[b], Core, Core);
            for (int s = 1; s < 4; s++)
            {
                caves.Add((Vector2.Lerp(hubs[a], bend, s / 3f), 0.6f));
                caves.Add((Vector2.Lerp(bend, hubs[b], s / 4f), 0.6f));
            }
        }
        foreach (var hub in hubs)
        {
            Round(hub, new Vector2(3.4f, 2.9f), _rng.Range(0f, MathF.Tau));
            float turn = _rng.Range(0f, MathF.Tau);
            for (int i = 0; i < 6; i++) Branch(hub, turn + i * MathF.Tau / 6f + _rng.Range(-0.3f, 0.3f), 3);
        }

        void Branch(Vector2 from, float angle, int left)
        {
            float radius = _rng.Range(2.2f, 3.1f);
            var at = from + Unit(angle) * (radius + _rng.Range(4.2f, 5.4f));
            if (caves.Any(c => c.At != from && Vector2.Distance(c.At, at) < c.Radius + radius + 1.6f) || !Fits(at, radius)) return;
            caves.Add((at, radius));
            Passage(from, at, Core, Core, k: 0.4f);
            Round(at, new Vector2(radius, radius * 0.86f), angle, k: 0.4f);
            if (left <= 1) _features.Add(at);
            if (left == 0) return;
            Branch(at, angle + _rng.Range(0.3f, 0.9f), left - 1);
            if (_rng.NextFloat() < 0.7f) Branch(at, angle - _rng.Range(0.3f, 0.9f), left - 1);
        }
    }

    /// <summary>Abyss: one great void with a few lone pillars; deep clefts, no two alike, run out of it into the rock.</summary>
    void Void()
    {
        _rough = 1.7f;
        float bearing = MathF.Atan2(_long.Y, _long.X), turn = _rng.Range(0f, MathF.Tau);
        Vector2 At(Vector2 unit) => _centre + _long * (unit.X * _half.X) + Turned(_long) * (unit.Y * _half.Y);
        // The void: three great hollows run together, off its middle.
        for (int i = 0; i < 3; i++)
        {
            var hollow = At(Unit(turn + i * MathF.Tau / 3f) * _rng.Range(0.18f, 0.34f));
            Round(hollow, _half * new Vector2(_rng.Range(0.46f, 0.6f), _rng.Range(0.48f, 0.62f)), bearing + _rng.Range(-0.4f, 0.4f), k: 3f);
            _features.Add(hollow);
        }
        int clefts = 5 + _cells / 1500;
        for (int i = 0; i < clefts; i++)
        {
            var way = Unit(turn + (i + _rng.Range(-0.42f, 0.42f)) * MathF.Tau / clefts);
            Vector2 from = At(way * 0.5f), to = At(way * _rng.Range(0.9f, 1.04f));
            var bend = Vector2.Lerp(from, to, _rng.Range(0.45f, 0.65f)) + Turned(to - from) * _rng.Range(-0.3f, 0.3f);
            float mouth = _rng.Range(2.6f, 4.6f);
            Passage(from, bend, mouth, mouth * 0.62f, 0.8f);
            Passage(bend, to, mouth * 0.62f, 0.8f, 0.6f);
            if (_rng.NextFloat() < 0.45f) Passage(bend, bend + (to - bend).Length() * Unit(MathF.Atan2(to.Y - bend.Y, to.X - bend.X) + _rng.Range(0.6f, 1f) * (_rng.Int(2) * 2 - 1)), mouth * 0.5f, 0.8f, 0.6f);
        }
        foreach (var pillar in Scatter(2 + _cells / 800, 14f, 0.58f))
            Rock(pillar, new Vector2(_rng.Range(1.5f, 3.4f), _rng.Range(1.3f, 2.3f)), _rng.Range(0f, MathF.Tau), 0.4f);
    }

    // ---- Laying out ---------------------------------------------------------------------------------------------------

    /// <summary>A random spot in the area, within a share of its reach.</summary>
    Vector2 Spot(float share)
    {
        for (int tries = 0; ; tries++)
        {
            var unit = Unit(_rng.Range(0f, MathF.Tau)) * (MathF.Sqrt(_rng.NextFloat()) * share);
            var at = _centre + _long * (unit.X * _half.X) + new Vector2(-_long.Y, _long.X) * (unit.Y * _half.Y);
            if (Inside(at) || tries > 60) return at;
        }
    }

    /// <summary>Up to `count` spots at least `apart` from each other.</summary>
    List<Vector2> Scatter(int count, float apart, float share)
    {
        var spots = new List<Vector2>();
        for (int tries = 0; tries < count * 40 && spots.Count < count; tries++)
        {
            var at = Spot(share);
            if (Inside(at) && spots.All(o => Vector2.DistanceSquared(o, at) >= apart * apart)) spots.Add(at);
        }
        return spots;
    }

    /// <summary>The shortest links that join every spot, and a share more of the next shortest, so that some ways go round.</summary>
    List<(int A, int B)> Web(List<Vector2> spots, float more, Func<int, int, float>? less = null)
    {
        var links = new List<(int A, int B, float Far)>();
        for (int a = 0; a < spots.Count; a++)
        for (int b = a + 1; b < spots.Count; b++)
            links.Add((a, b, Vector2.Distance(spots[a], spots[b]) - (less?.Invoke(a, b) ?? 0f)));
        links.Sort((a, b) => a.Far.CompareTo(b.Far));
        var group = Enumerable.Range(0, spots.Count).ToArray();
        int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
        var chosen = new List<(int, int)>();
        var rest = new List<(int, int)>();
        foreach (var (a, b, _) in links)
        {
            if (Root(a) == Root(b)) { rest.Add((a, b)); continue; }
            group[Root(a)] = Root(b);
            chosen.Add((a, b));
        }
        chosen.AddRange(rest.Take((int)(spots.Count * more)));
        return chosen;
    }

    // ---- Cutting ------------------------------------------------------------------------------------------------------

    void Round(Vector2 at, Vector2 radii, float angle = 0f, float? rough = null, float k = 0.85f) =>
        Carve(p => (Local(p - at, angle) / radii).Length() * MathF.Min(radii.X, radii.Y) - MathF.Min(radii.X, radii.Y),
            at, MathF.Max(radii.X, radii.Y) + 3f, rough, k);

    void Passage(Vector2 a, Vector2 b, float radiusA, float radiusB, float? rough = null, float k = 0.85f)
    {
        var axis = b - a;
        float length = MathF.Max(axis.LengthSquared(), 0.01f), reach = axis.Length() / 2f + MathF.Max(radiusA, radiusB) + 3f;
        float Cut(Vector2 p, float most)
        {
            float t = Math.Clamp(Vector2.Dot(p - a, axis) / length, 0f, 1f);
            return (p - a - axis * t).Length() - MathF.Min(MathUtil.Lerp(radiusA, radiusB, t), most);
        }
        Carve(p => Cut(p, float.MaxValue), (a + b) / 2f, reach, rough, k);
        Carve(p => Cut(p, Core), (a + b) / 2f, reach, 0f, 0.1f);
    }

    void Box(Vector2 at, Vector2 half, float angle) => Carve(p => BoxCut(p - at, half, angle), at, half.Length() + 2f, k: 0.2f);

    void Block(Vector2 at, Vector2 half, float angle) => Fill(p => BoxCut(p - at, half, angle), at, half.Length() + 2f, 0f);

    void Rock(Vector2 at, Vector2 radii, float angle, float rough) =>
        Fill(p => (Local(p - at, angle) / radii).Length() * MathF.Min(radii.X, radii.Y) - MathF.Min(radii.X, radii.Y),
            at, MathF.Max(radii.X, radii.Y) + 2f, rough);

    static float BoxCut(Vector2 d, Vector2 half, float angle)
    {
        var q = Vector2.Abs(Local(d, angle)) - half;
        return Vector2.Max(q, Vector2.Zero).Length() + MathF.Min(MathF.Max(q.X, q.Y), 0f);
    }

    /// <summary>Opens water where `cut` is negative (cells inside), its edge roughened by the rock's grain.</summary>
    void Carve(Func<Vector2, float> cut, Vector2 at, float reach, float? rough = null, float k = 0.85f)
    {
        foreach (int i in Near(at, reach))
            _density[i] = SdfMath.SMin(_density[i], cut(Point(i)) + _grain[i] * (rough ?? _rough), k);
    }

    void Fill(Func<Vector2, float> cut, Vector2 at, float reach, float rough)
    {
        foreach (int i in Near(at, reach))
            _density[i] = MathF.Max(_density[i], -cut(Point(i)) + _grain[i] * rough);
    }

    IEnumerable<int> Near(Vector2 at, float reach)
    {
        int left = Math.Max(0, (int)MathF.Floor(at.X - reach)), right = Math.Min(_width - 1, (int)MathF.Ceiling(at.X + reach));
        int top = Math.Max(0, (int)MathF.Floor(at.Y - reach)), bottom = Math.Min(_height - 1, (int)MathF.Ceiling(at.Y + reach));
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
            if (_area[z * _width + x]) yield return z * _width + x;
    }

    // ---- Making it one reef -------------------------------------------------------------------------------------------

    /// <summary>Joins every piece of clear water by the shortest ways through rock, and fills in what no clear water touches.</summary>
    void Join()
    {
        // (A turn joins them all; a way squeezed by the reef's edge may want another.)
        for (int turn = 0; turn < 5 && Pieces() is var (piece, sizes) && sizes.Count(s => s >= Scrap) > 1; turn++)
        {
            // From every piece at once outward, keeping off the reef's edge, until they meet.
            var owner = new int[_density.Length];
            var from = new int[owner.Length];
            var far = new float[owner.Length];
            var queue = new PriorityQueue<int, float>();
            Array.Fill(far, float.MaxValue);
            for (int i = 0; i < owner.Length; i++)
            {
                int x = i % _width * 2, z = i / _width * 2, at = z * Fine + x;
                if (!_area[i] || x == 0 || z == 0 || x == Fine - 1 || at + Fine >= piece.Length) continue;
                foreach (int n in new[] { at, at - 1, at + 1, at - Fine, at + Fine })
                    if (piece[n] != 0 && sizes[piece[n]] >= Scrap) owner[i] = piece[n];
                if (owner[i] == 0) continue;
                (from[i], far[i]) = (i, 0f);
                queue.Enqueue(i, 0f);
            }
            var meetings = new List<(float Far, int A, int B)>();
            while (queue.TryDequeue(out int c, out float so))
            {
                if (so > far[c]) continue;
                foreach (int n in Beside(c))
                {
                    if (!_area[n]) continue;
                    if (owner[n] != 0 && owner[n] != owner[c]) meetings.Add((far[c] + far[n], c, n));
                    float next = so + 1f + 3f * MathF.Max(0f, Core + 0.7f - _edge[n]);
                    if (next >= far[n]) continue;
                    (owner[n], from[n], far[n]) = (owner[c], c, next);
                    queue.Enqueue(n, next);
                }
            }
            meetings.Sort((a, b) => a.Far.CompareTo(b.Far));
            var group = Enumerable.Range(0, sizes.Count).ToArray();
            int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
            foreach (var (_, a, b) in meetings)
            {
                if (Root(owner[a]) == Root(owner[b])) continue;
                group[Root(owner[a])] = Root(owner[b]);
                int endA = a, endB = b;
                while (from[endA] != endA) endA = from[endA];
                while (from[endB] != endB) endB = from[endB];
                // Straight across where the rock between is all its own, else along the way found.
                Vector2 start = Point(endA), end = Point(endB);
                if (Enumerable.Range(0, 65).All(s => Vector2.Lerp(start, end, s / 64f) is var p && Inside(p) && _edge[Index(p)] >= Core)) { Way(start, end); continue; }
                Way(Point(a), Point(b));
                foreach (int side in new[] { a, b })
                    for (int c = side; from[c] != c; c = from[c]) Way(Point(c), Point(from[c]));
            }
        }
        // Only the water round the joined clear water stays: no slivers along the rim, nothing behind a slit.
        var (clear, all) = Pieces();
        int reef = all.IndexOf(all.Max());
        var off = clear.Select(c => c == reef ? 0f : 1e6f).ToArray();
        Spread(off, Fine, 0.5f);
        for (int i = 0; i < _density.Length; i++)
            // (Neither barely rock nor deeper than rock is: either makes the smooth contour ring, and specks of water beside it.)
            if (_density[i] < 0f && off[i / _width * 2 * Fine + i % _width * 2] - Neck - 0.6f is > 0f and var past) _density[i] = Math.Clamp(past, 0.4f, 1f);

        void Way(Vector2 a, Vector2 b) => Passage(a, b, 1.7f, 1.7f, MathF.Min(_rough, 0.4f));
    }

    /// <summary>The points across a grid twice as fine as the cells'.</summary>
    int Fine => 2 * _width - 1;

    /// <summary>How far each point of the finer grid is from the nearest rock (cells; 0 in it).</summary>
    float[] Room()
    {
        var depth = new float[Fine * (2 * _height - 1)];
        for (int i = 0; i < depth.Length; i++)
        {
            int x = i % Fine, z = i / Fine, a = z / 2 * _width + x / 2, c = a + z % 2 * _width;
            depth[i] = (_density[a] + _density[a + x % 2] + _density[c] + _density[c + x % 2]) / 4f;
        }
        var far = new float[depth.Length];
        for (int i = Fine; i < far.Length - Fine; i++)
        {
            if (depth[i] >= 0f) continue;
            far[i] = 1e6f;
            // (Beside rock: where between the two points the wall runs.)
            foreach (int n in new[] { i - 1, i + 1, i - Fine, i + Fine })
                if (depth[n] >= 0f) far[i] = MathF.Min(far[i], 0.5f * depth[i] / (depth[i] - depth[n]));
        }
        Spread(far, Fine, 0.5f);
        return far;
    }

    /// <summary>The pieces of clear water on the finer grid: each point's piece (0 is none) and each piece's points.</summary>
    (int[] Piece, List<int> Sizes) Pieces()
    {
        var room = Room();
        var piece = new int[room.Length];
        var sizes = new List<int> { 0 };
        var queue = new Queue<int>();
        for (int i = 0; i < piece.Length; i++)
        {
            if (piece[i] != 0 || room[i] < Neck) continue;
            int size = 0, id = sizes.Count;
            piece[i] = id;
            queue.Enqueue(i);
            while (queue.TryDequeue(out int c))
            {
                size++;
                foreach (int n in new[] { c - 1, c + 1, c - Fine, c + Fine })
                    if (piece[n] == 0 && room[n] >= Neck) { piece[n] = id; queue.Enqueue(n); }
            }
            sizes.Add(size);
        }
        return (piece, sizes);
    }

    /// <summary>A pillar in the middle of any water farther than InView from rock, off the shafts.</summary>
    void KeepRockInView(IReadOnlyList<(Vector2 At, float Radius)> sites, Func<int, bool> bound)
    {
        for (int pass = 0; pass < 60; pass++)
        {
            var far = Distances(i => _density[i] < 0f);
            int widest = -1;
            for (int i = 0; i < far.Length; i++)
                if (far[i] > InView && bound(i) && (widest < 0 || far[i] > far[widest]) && sites.All(s => Vector2.Distance(s.At, Point(i)) > s.Radius + 2.6f)) widest = i;
            if (widest < 0) return;
            Rock(Point(widest), new Vector2(_rng.Range(1.6f, 2.4f), 1.6f), _rng.Range(0f, MathF.Tau), 0.4f * MathF.Min(_rough, 1f));
            _density[widest] = MathF.Max(_density[widest], 1f);
        }
    }

    /// <summary>How far each cell that is `open` is from the nearest that is not (cells; steps of 1 and √2).</summary>
    float[] Distances(Func<int, bool> open)
    {
        var far = new float[_density.Length];
        for (int i = 0; i < far.Length; i++) far[i] = open(i) ? 1e6f : 0f;
        Spread(far, _width, 1f);
        return far;
    }

    /// <summary>Lets distances run on over a grid: across a step and a corner's √2.</summary>
    internal static void Spread(float[] far, int across, float step)
    {
        float corner = 1.4142f * step;
        void Nearer(int i, int n, float further) => far[i] = MathF.Min(far[i], far[n] + further);
        // (The map's outermost cells are never open: a reef's footprint keeps off them.)
        for (int i = across + 1; i < far.Length - across - 1; i++)
        {
            Nearer(i, i - 1, step); Nearer(i, i - across, step); Nearer(i, i - across - 1, corner); Nearer(i, i - across + 1, corner);
        }
        for (int i = far.Length - across - 2; i > across; i--)
        {
            Nearer(i, i + 1, step); Nearer(i, i + across, step); Nearer(i, i + across + 1, corner); Nearer(i, i + across - 1, corner);
        }
    }

    // ---- Small things -------------------------------------------------------------------------------------------------

    Vector2 Point(int i) => new(i % _width, i / _width);
    int Index(Vector2 p) => (int)MathF.Round(p.Y) * _width + (int)MathF.Round(p.X);
    bool Inside(Vector2 p) => p.X >= 0f && p.Y >= 0f && p.X <= _width - 1 && p.Y <= _height - 1 && _area[Index(p)];
    bool Fits(Vector2 at, float radius) => Inside(at) && Enumerable.Range(0, 8).All(i => Inside(at + Unit(i * MathF.Tau / 8f) * (radius + 0.6f)));

    IEnumerable<int> Beside(int i)
    {
        int x = i % _width;
        if (x > 0) yield return i - 1;
        if (x < _width - 1) yield return i + 1;
        if (i >= _width) yield return i - _width;
        if (i < _density.Length - _width) yield return i + _width;
    }

    static Vector2 Unit(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    static Vector2 Turned(Vector2 v) => new(-v.Y, v.X);

    static Vector2 Local(Vector2 d, float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Vector2(d.X * c + d.Y * s, d.Y * c - d.X * s);
    }
}
