using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>A pocket in the reef and its thin approach, in absolute reef metres.</summary>
public sealed record ReefSecret(Vector2 Centre, Vector2 Outside, Vector2 Inward)
{
    public const float Radius = 4.85f;
    public const float InnerLanding = 5.2f;

    public float Along(Vector2 at) => Vector2.Dot(at - Outside, Inward);
    public float Across(Vector2 at) => MathF.Abs(Vector2.Dot(at - Outside, new Vector2(-Inward.Y, Inward.X)));
    public bool Contains(Vector2 at) => Along(at) > 2.1f && Vector2.DistanceSquared(at, Centre) < (Radius + 0.85f) * (Radius + 0.85f);
    public bool Reserves(Vector2 at) => Contains(at) || Vector2.DistanceSquared(Outside, at) < 2.2f * 2.2f;
}

public sealed partial class FiniteReef
{
    readonly ReefSecret?[] _secrets = new ReefSecret?[Bands + 1];
    readonly Dictionary<int, float> _beforeSecrets = new();

    public bool HasSecretChambers { get; }
    public ReefSecret? SecretAt(int band) => _secrets[Math.Clamp(band, 1, Bands)];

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
            int y = band * Steps, offset = Layer(y);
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
            var rolls = rng.Stream($"depth {band}");
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                int j = rolls.Int(i + 1);
                var (outside, inward) = candidates[j];
                candidates[j] = candidates[i];
                var centre = outside + 4f * inward;
                var secret = new ReefSecret(Meters(centre), Meters(outside), inward);
                if (!SecretSpace(secret, band) || !SecretFits(centre, y)) continue;
                CarveSecret(secret, centre, y);
                _secrets[band] = secret;
                _places[band] = _places[band].Append(new ReefPlace(PoiKind.Secret, secret.Centre, ReefSecret.Radius) { Facing = -inward }).ToArray();
                break;
            }
        }
    }

    bool SecretApproachFits(Vector2 at, Vector2 inward, int y)
    {
        // The dash needs room to land on the open side even when Clementine has gathered a large light pool.
        var side = new Vector2(-inward.Y, inward.X);
        for (int across = -1; across <= 1; across++)
            if (!Water(at + side * across, y) || !Water(at - inward + side * across, y)) return false;
        return true;
    }

    bool SecretSpace(ReefSecret secret, int band)
    {
        if (Vector2.DistanceSquared(secret.Outside, Start(band)) < 14f * 14f) return false;
        if (band == Bands && Vector2.DistanceSquared(secret.Centre, Boss) < (RunFinale.Radius + 7f) * (RunFinale.Radius + 7f)) return false;
        bool NearShaft(Vector2 shaft) => Vector2.DistanceSquared(secret.Centre, shaft) < 13f * 13f;
        if (_dives[band].Any(NearShaft) || band > 1 && _dives[band - 1].Any(NearShaft)) return false;
        foreach (var place in _places[band])
        {
            float apart = place.Radius + 9f;
            if (Vector2.DistanceSquared(secret.Centre, place.At) < apart * apart) return false;
        }
        foreach (var site in BiomeLandmarks(band))
            if (Vector2.DistanceSquared(secret.Centre, site.At) < 15f * 15f) return false;
        return true;
    }

    bool SecretFits(Vector2 centre, int y)
    {
        (int left, int right, int top, int bottom) = TileBounds(centre - new Vector2(4f), centre + new Vector2(4f));
        if (left > centre.X - 4f || right < centre.X + 4f || top > centre.Y - 4f || bottom < centre.Y + 4f) return false;
        const float reach = ReefSecret.Radius / ReefField.Cell + 0.16f;
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var point = new Vector2(x, z);
            if (Vector2.DistanceSquared(point, centre) > reach * reach) continue;
            if (!CanCarve(Index(x, z, y)) || Sample(x, z, y) <= 0.22f || Sample(x, z, y - 1) <= 0.35f
                || Sample(x, z, y + 1) <= 0.35f) return false;
            // Leave a full lattice point of solid rock round the pocket, including at the crack.
            foreach (var (dx, dz) in Directions)
                if (Sample(x + dx, z + dz, y) <= 0.15f) return false;
        }
        return true;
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
        // The middle of the entry lip remains rock even after the surrounding cuts.
        int lip = At(Cell(secret.Outside) + secret.Inward, y);
        if (_density[lip] > 0.82f) Cut(lip, 0.82f);

        void Cut(int i, float density)
        {
            _beforeSecrets.Add(i, _density[i]);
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
