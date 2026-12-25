using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

/// <summary>A pocket in the reef and its thin approach, in absolute reef metres.</summary>
public sealed record ReefSecret(Vector2 Centre, Vector2 Outside, Vector2 Inward)
{
    public const float Radius = 4.85f;
    public const float InnerLanding = 5.2f;

    public float Along(Vector2 at) => Vector2.Dot(at - Outside, Inward);
    public float Across(Vector2 at) => MathF.Abs(Vector2.Dot(at - Outside, new Vector2(-Inward.Y, Inward.X)));
    public bool Contains(Vector2 at) => Along(at) > 2.1f && Vector2.DistanceSquared(at, Centre) < (Radius + 0.85f) * (Radius + 0.85f);
    public bool Reserves(Vector2 at) => Contains(at) || Vector2.DistanceSquared(Outside, at) < 2.2f * 2.2f;
    /// <summary>In its seal: the entry lip between the water outside (from SealFrom in) and the pocket (0.263.0).</summary>
    public bool InSeal(Vector2 at) => Across(at) < 1.9f && Along(at) is > SealFrom and < 3.9f;
    public const float SealFrom = 1f;
}

public sealed partial class FiniteReef
{
    readonly ReefSecret?[] _secrets = new ReefSecret?[Bands + 1];
    readonly Dictionary<int, float> _beforeSecrets = new();

    public bool HasSecretChambers { get; }
    public ReefSecret? SecretAt(int band) => _secrets[Math.Clamp(band, 1, Bands)];

    readonly ReefContour?[] _contours = new ReefContour?[Bands + 1];

    /// <summary>A depth's rock edge as drawn.</summary>
    public ReefContour Contour(int band)
    {
        band = Math.Clamp(band, 1, Bands);
        return _contours[band] ??= new ReefContour(this, band);
    }

    /// <summary>The swim plane's density as drawn, with a hidden chamber's original rock in place.</summary>
    public float VisiblePlaneSample(int x, int z, int band, bool secretFound)
    {
        int y = band * Steps;
        if (!secretFound && InLattice(x, z, y) && _beforeSecrets.TryGetValue(Index(x, z, y), out float cover)) return cover;
        return Sample(x, z, y);
    }

    void CarveSecretChambers(Rng rng)
    {
        for (int band = 1; band <= Bands; band++)
        {
            int y = band * Steps;
            var rolls = rng.Stream($"depth {band}");
            // (0.262.0) Every level keeps one: where none fits apart from the band's places, a second pass lets it stand
            // closer to them; where still none fits (the small deep bands, thin rock), a third thickens the roof and floor
            // over a pocket whose own layer is rock enough, and a last raises a small round outcrop of rock in open water
            // to hold it.
            var candidates = SecretCandidates(y);
            // (0.432.0) First of all in the rock between two or three rooms.
            var between = candidates.Where(c => Between(band, c.Outside + 4f * c.Inward)).ToList();
            // (0.433.0) In Lost Atlantis, of those, where the court's symmetry wants a room.
            var twins = Twins(band).ToList();
            var twin = between.Where(c => twins.Any(t => Vector2.Distance(t, c.Outside + 4f * c.Inward) <= TwinReach)).ToList();
            int loose = -1;
            foreach (var here in new[] { twin, between, candidates })
            {
                if (TryPlaceSecret(band, y, here, rolls, relaxed: false) || TryPlaceSecret(band, y, here, rolls, relaxed: true)
                    || TryPlaceSecret(band, y, here, rolls, relaxed: true, thicken: true)) break;
                loose++;
            }
            if (loose == 2) RaiseSecretRock(band, y, rolls);
            if (loose > 0 && _secrets[band] is not null) _places[band] = _places[band].SkipLast(1).Append(_places[band][^1] with { Loose = loose }).ToArray();
        }
    }

    /// <summary>Whether the rock round a chamber's middle parts two rooms or more (all of the last depth is one).</summary>
    bool Between(int band, Vector2 centre) =>
        _topology[band] is not { } reef || reef.RoomsNear(centre - new Vector2(MinCellX, MinCellZ), SecretReach).Count >= 2;
    const float SecretReach = 6.5f;

    List<(Vector2 Outside, Vector2 Inward)> SecretCandidates(int y)
    {
        int offset = Layer(y);
        var candidates = new List<(Vector2 Outside, Vector2 Inward)>();
        for (int cell = 0; cell < Plane; cell++)
        {
            if (_density[offset + cell] >= -0.5f) continue;
            var at = Point(cell);
            foreach (var (dx, dz) in Cardinal)
            {
                var inward = new Vector2(dx, dz);
                if (Sample((long)at.X + dx, (long)at.Y + dz, y) <= 0.15f) continue;
                if (!SecretApproachFits(at, inward, y)) continue;
                candidates.Add((at, inward));
            }
        }
        return candidates;
    }

    bool TryPlaceSecret(int band, int y, List<(Vector2 Outside, Vector2 Inward)> candidates, Rng rolls, bool relaxed, bool thicken = false)
    {
        var order = candidates.ToList();
        for (int i = order.Count - 1; i >= 0; i--)
        {
            int j = rolls.Int(i + 1);
            var (outside, inward) = order[j];
            order[j] = order[i];
            var centre = outside + 4f * inward;
            var secret = new ReefSecret(Meters(centre), Meters(outside), inward);
            if (!SecretSpace(secret, band, relaxed) || !SecretFits(centre, y, coverToo: !thicken)) continue;
            if (thicken) ThickenCover(centre, y);
            CarveSecret(secret, centre, y);
            _secrets[band] = secret;
            _places[band] = _places[band].Append(new ReefPlace(PoiKind.Secret, secret.Centre, ReefSecret.Radius) { Facing = -inward }).ToArray();
            return true;
        }
        return false;
    }

    /// <summary>An outcrop's rock (cells round its centre); its chamber's centre stands a cell off its own, toward the crack just outside it.</summary>
    const float OutcropCells = 4.8f;
    const int OutcropTries = 400;

    /// <summary>
    /// Raises a small round outcrop through the band's swim layers (clear of her landing, the shafts and the band's
    /// places) and carves the chamber into it, its walls a cell or more thick; spot after spot until one takes (an
    /// outcrop that takes none, or would cut water off from her landing, is taken away again).
    /// </summary>
    void RaiseSecretRock(int band, int y, Rng rolls)
    {
        int offset = Layer(y), reach = (int)OutcropCells;
        var spots = new List<Vector2>();
        for (int cell = 0; cell < Plane; cell++)
        {
            var at = Point(cell);
            if (_density[offset + cell] >= 0f || !OutcropAway(at, band)
                || !SecretSpace(new ReefSecret(Meters(at), Meters(at), Vector2.UnitX), band, relaxed: true)) continue;
            bool fits = true;
            for (int dz = -reach; dz <= reach && fits; dz++)
            for (int dx = -reach; dx <= reach && fits; dx++)
            {
                if (dx * dx + dz * dz > OutcropCells * OutcropCells) continue;
                long x = (long)at.X + dx, z = (long)at.Y + dz;
                fits = InLattice(x, z, y - 1) && InLattice(x, z, y + 1) && CanCarve(Index((int)x, (int)z, y))
                    && CanCarve(Index((int)x, (int)z, y - 1)) && CanCarve(Index((int)x, (int)z, y + 1)) && ShutBelow(x, z, y);
            }
            if (fits) spots.Add(at);
        }
        for (int left = spots.Count, tries = 0; left > 0 && tries < OutcropTries; left--, tries++)
        {
            int pick = rolls.Int(left);
            var centre = spots[pick];
            spots[pick] = spots[left - 1];
            var before = new List<(int I, float Was)>();
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                if (dx * dx + dz * dz > OutcropCells * OutcropCells) continue;
                int i = Index((int)centre.X + dx, (int)centre.Y + dz, y + dy);
                before.Add((i, _density[i]));
                _density[i] = MathF.Max(_density[i], 0.9f);
            }
            var cracks = Cardinal.Select(d => (Outside: centre + 5f * new Vector2(d.X, d.Z), Inward: -new Vector2(d.X, d.Z)))
                .Where(c => InLattice((long)c.Outside.X, (long)c.Outside.Y, y) && Sample((long)c.Outside.X, (long)c.Outside.Y, y) < -0.5f
                    && SecretApproachFits(c.Outside, c.Inward, y)).ToList();
            if (cracks.Count > 0 && WaterJoined(band, y) && TryPlaceSecret(band, y, cracks, rolls, relaxed: true)) return;
            foreach (var (i, was) in before) _density[i] = was;
        }
    }

    /// <summary>Rock somewhere under the swim layer before the next one: an outcrop here roofs no deeper water that saw the sky.</summary>
    bool ShutBelow(long x, long z, int y)
    {
        if (Sample(x, z, y) >= 0f) return true;
        for (int below = y + 2; below <= y + Steps; below++)
            if (Sample(x, z, below) >= 0f) return true;
        return false;
    }

    /// <summary>An outcrop stays clear of her landing and of the shafts into and out of the band.</summary>
    bool OutcropAway(Vector2 cell, int band)
    {
        const float gap = OutcropCells + 2.5f;
        if (Vector2.Distance(Cell(_starts[band]), cell) < gap) return false;
        foreach (var shaft in band > 1 ? _dives[band].Concat(_dives[band - 1]) : _dives[band])
            if (Vector2.Distance(Cell(shaft), cell) < gap + Wider) return false;
        return true;
    }

    /// <summary>All the band's swim-plane water still reaches her landing (an outcrop cuts no channel off).</summary>
    bool WaterJoined(int band, int y)
    {
        int offset = Layer(y), root = At(Cell(_starts[band]), y) - offset;
        var reached = new bool[Plane];
        var water = new Queue<int>();
        reached[root] = true;
        water.Enqueue(root);
        while (water.TryDequeue(out int cell))
        {
            int x = cell % Width;
            foreach (var (dx, dz) in Cardinal)
            {
                int next = cell + dx + dz * Width;
                if (x + dx < 0 || x + dx >= Width || next < 0 || next >= Plane || reached[next] || _density[offset + next] >= 0f) continue;
                reached[next] = true;
                water.Enqueue(next);
            }
        }
        for (int i = 0; i < Plane; i++)
            if (!reached[i] && _density[offset + i] < 0f) return false;
        return true;
    }

    bool SecretApproachFits(Vector2 at, Vector2 inward, int y)
    {
        // The dash needs room to land on the open side even when Clementine has gathered a large light pool.
        var side = new Vector2(-inward.Y, inward.X);
        for (int across = -1; across <= 1; across++)
            if (!Water(at + side * across, y) || !Water(at - inward + side * across, y)) return false;
        return true;
    }

    /// <summary>Room for it: away from her start, the shafts and the band's places (relaxed: nearer, 0.262.0).</summary>
    bool SecretSpace(ReefSecret secret, int band, bool relaxed = false)
    {
        float start = relaxed ? 10f : 14f, shaftGap = relaxed ? 9f : 13f, placeGap = relaxed ? 8f : 9f;
        if (Vector2.DistanceSquared(secret.Outside, Start(band)) < start * start) return false;
        if (band == Bands && Vector2.DistanceSquared(secret.Centre, Boss) < (RunFinale.Radius + 7f) * (RunFinale.Radius + 7f)) return false;
        bool NearShaft(Vector2 shaft) => Vector2.DistanceSquared(secret.Centre, shaft) < shaftGap * shaftGap;
        const float wider = Wider * ReefField.Cell;
        if (_dives[band].Any(s => Vector2.Distance(secret.Centre, s) < shaftGap + wider) || band > 1 && _dives[band - 1].Any(NearShaft)) return false;
        if (_wells[band] is { } well)
        {
            float apart = well.Chamber + ReefSecret.Radius + 3f;
            if (Vector2.DistanceSquared(secret.Centre, well.At) < apart * apart || Vector2.DistanceSquared(secret.Outside, well.At) < apart * apart) return false;
        }
        foreach (var place in _places[band])
        {
            float apart = place.Radius + placeGap;
            if (Vector2.DistanceSquared(secret.Centre, place.At) < apart * apart) return false;
        }
        return true;
    }

    /// <summary>Rock enough round the pocket: on its layer, a rim round it, and (coverToo) its roof and floor.</summary>
    bool SecretFits(Vector2 centre, int y, bool coverToo = true)
    {
        const float plane = 0.22f, cover = 0.35f, rim = 0.15f;
        (int left, int right, int top, int bottom) = TileBounds(centre - new Vector2(4f), centre + new Vector2(4f));
        if (left > centre.X - 4f || right < centre.X + 4f || top > centre.Y - 4f || bottom < centre.Y + 4f) return false;
        const float reach = ReefSecret.Radius / ReefField.Cell + 0.16f;
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var point = new Vector2(x, z);
            if (Vector2.DistanceSquared(point, centre) > reach * reach) continue;
            if (!CanCarve(Index(x, z, y)) || Sample(x, z, y) <= plane) return false;
            if (coverToo && (Sample(x, z, y - 1) <= cover || Sample(x, z, y + 1) <= cover)) return false;
            if (!coverToo && (!CanCarve(Index(x, z, y - 1)) || !CanCarve(Index(x, z, y + 1)))) return false;
            // Leave a full lattice point of solid rock round the pocket, including at the crack.
            foreach (var (dx, dz) in Directions)
                if (Sample(x + dx, z + dz, y) <= rim) return false;
        }
        return true;
    }

    /// <summary>Raises the roof and floor over a pocket's reach to solid rock.</summary>
    void ThickenCover(Vector2 centre, int y)
    {
        (int left, int right, int top, int bottom) = TileBounds(centre - new Vector2(4f), centre + new Vector2(4f));
        const float reach = ReefSecret.Radius / ReefField.Cell + 0.16f;
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            if (Vector2.DistanceSquared(new Vector2(x, z), centre) > reach * reach) continue;
            foreach (int dy in new[] { -1, 1 })
            {
                int i = Index(x, z, y + dy);
                _density[i] = MathF.Max(_density[i], 0.6f);
            }
            // (Its floor is a ceiling over the depth below.)
            if (HasPlannedSky) _sky[Math.Min(Bands, y / Steps + 1)][Index(x, z, y) % Plane] = 0;
        }
    }

    void CarveSecret(ReefSecret secret, Vector2 centre, int y)
    {
        (int left, int right, int top, int bottom) = TileBounds(centre - new Vector2(3f), centre + new Vector2(3f));
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var p = new Vector3(x, y, z);
            float edge = ReefSecret.Radius - Vector2.Distance(new Vector2(x, z), centre) * ReefField.Cell
                + 0.32f * SdfMath.Noise(p / 2.8f, _noiseSeed ^ 0x49ad);
            if (edge > 0f) Cut(Index(x, z, y), -MathF.Min(3.2f, edge * 1.12f + 0.16f));
        }
        // (0.263.0) Its seal: the entry lip is carved through as a round mouth, hidden (the rock kept in _beforeSecrets)
        // and held shut for her (LevelMap.InChamberSeal) till the chamber is opened, by a dash through it or a bomb at it.
        Cut(At(Cell(secret.Outside) + secret.Inward, y), -1.1f);

        void Cut(int i, float density)
        {
            _beforeSecrets.TryAdd(i, _density[i]);
            _density[i] = density;
        }
    }

    /// <summary>Pairs the actual tile density with the rock removed for hidden chambers where the tile touches one.</summary>
    public float[]? SecretCoverDensity(ReefTile tile)
    {
        const int Cells = ReefField.TileCells;
        int x0 = tile.X * Cells, z0 = tile.Z * Cells, y0 = tile.Band * Steps;
        float[]? paired = null;
        foreach (var (index, original) in _beforeSecrets)
        {
            var p = Point(index);
            int x = (int)p.X - x0, z = (int)p.Y - z0, y = index / Plane + MinSampleDepth - y0;
            if (x < -1 || x > Cells + 1 || z < -1 || z > Cells + 1 || y < -1 || y > Steps + 1) continue;
            if (paired is null)
            {
                paired = new float[tile.Density.Length * 2];
                for (int i = 0; i < tile.Density.Length; i++) paired[i * 2] = tile.Density[i];
            }
            int sample = ReefMesher.Index(x, z, y) * 2;
            paired[sample + 1] = original - paired[sample];
        }
        return paired;
    }
}
