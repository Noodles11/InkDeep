using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace InkDeep.Core.Gen.TopDown;

public sealed partial class FiniteReef
{
    static readonly float[] SkyTargets = [0f, 0.70f, 0.62f, 0.54f, 0.47f, 0.39f, 0.31f, 0.23f, 0.16f, 0.08f, 0f, 0f];
    readonly byte[][] _sky = new byte[Bands + 1][];
    readonly float[] _skyShares = new float[Bands + 1];
    /// <summary>Columns the sky is not cut through: the rock a clam stands against (0.267.0, SetPlaces).</summary>
    readonly bool[] _skyKeep = new bool[Plane];

    public const int SkyWidth = Width, SkyHeight = Height;
    public static Vector2 SkyOrigin => new Vector2(MinCellX - 0.5f, MinCellZ - 0.5f) * ReefField.Cell;
    public bool HasPlannedSky { get; }
    public static float SkyTarget(int band) => SkyTargets[Math.Clamp(band, 1, Bands)];
    public float SkyShare(int band) => _skyShares[Math.Clamp(band, 1, Bands)];
    public ReadOnlyMemory<byte> SkySamples(int band) => _sky[Math.Clamp(band, 1, Bands)];

    /// <summary>How far this spot sees the sky, using the same samples as the view.</summary>
    public float SkyAt(Vector2 at, int band)
    {
        var point = at / ReefField.Cell - new Vector2(MinCellX, MinCellZ);
        int x = (int)MathF.Floor(point.X), z = (int)MathF.Floor(point.Y);
        if (x < 0 || z < 0 || x >= Width - 1 || z >= Height - 1) return 0f;
        var sky = _sky[Math.Clamp(band, 1, Bands)];
        int i = z * Width + x;
        float u = point.X - x, v = point.Y - z;
        return MathUtil.Lerp(MathUtil.Lerp(sky[i], sky[i + 1], u), MathUtil.Lerp(sky[i + Width], sky[i + Width + 1], u), v) / 255f;
    }

    /// <summary>
    /// Opens the rock over each depth where its water sees the sky, up to the depth above and no farther: that one's own
    /// water and rock stay as its biome shaped them. The rest of its water gets a ceiling.
    /// </summary>
    void CarveSkyOpenings()
    {
        var rank = new (int Cell, float Score)[Plane];
        for (int i = 0; i < Plane; i++)
        {
            var p = Point(i);
            var q = new Vector3(p.X, 0f, p.Y);
            rank[i] = (i, SdfMath.Noise(q / 17f, _noiseSeed ^ 0x7b15) + 0.28f * SdfMath.Noise(q / 5.5f, _noiseSeed ^ 0xc36a));
        }
        Array.Sort(rank, static (a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Cell.CompareTo(b.Cell));
        for (int band = 1; band <= Bands; band++)
        {
            int y = band * Steps, offset = Layer(y), roof = Math.Max(MinSampleDepth, y - Steps + 1);
            var sky = _sky[band] = new byte[Plane];
            int left = (int)MathF.Round(rank.Count(r => _density[offset + r.Cell] < 0f) * SkyTarget(band));
            foreach (var (cell, _) in rank)
            {
                if (_density[offset + cell] >= 0f) continue;
                bool open = left > 0 && !_skyKeep[cell];
                // (Nor through the walls and floor of a shop or a spring on the depth above.)
                for (int upper = Math.Max(MinSampleDepth, y - Steps); upper <= y && open; upper++)
                    open = CanCarve(Layer(upper) + cell) && !_shopKeep.Contains(Layer(upper) + cell);
                if (!open)
                {
                    ReserveCeiling(cell, y, roof);
                    continue;
                }
                for (int upper = roof; upper < y; upper++) _density[Layer(upper) + cell] = MathF.Min(_density[Layer(upper) + cell], -1.15f);
                sky[cell] = 255;
                left--;
            }
        }
    }

    void ReserveCeiling(int cell, int y, int roof)
    {
        for (int upper = y - 1; upper >= roof; upper--)
            if (_density[Layer(upper) + cell] >= 0f) return;
        // (The shaft she comes down by stays open.)
        if (!WithinDiveShaft(Point(cell), y / Steps - 1)) _density[Layer(y - 1) + cell] = 1.15f;
    }

    bool WithinDiveShaft(Vector2 point, int band)
    {
        if (band < 1) return false;
        const float reach = ShaftRadius + 0.6f;
        foreach (var shaft in _dives[band])
            if (Vector2.DistanceSquared(point, Cell(shaft)) <= reach * reach) return true;
        return false;
    }

    void ReadSky()
    {
        for (int band = 1; band <= Bands; band++)
        {
            // Old saved reefs keep their shape. Their local ceilings still decide how the level is lit.
            var sky = _sky[band] ??= new byte[Plane];
            int y = band * Steps, water = 0, open = 0;
            for (int cell = 0; cell < Plane; cell++)
            {
                if (!HasPlannedSky && band < Bands - 1 && _density[Layer(y - 1) + cell] < 0f) sky[cell] = 255;
                if (_density[Layer(y) + cell] >= 0f) continue;
                water++;
                if (sky[cell] != 0) open++;
            }
            _skyShares[band] = water > 0 ? (float)open / water : 0f;
        }
    }

    static int Layer(int y) => (y - MinSampleDepth) * Plane;
}
