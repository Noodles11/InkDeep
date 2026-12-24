using System;
using System.Collections.Generic;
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

    /// <summary>Sky visible straight above this spot, using the same samples as the view.</summary>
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
        var priority = new int[Plane];
        for (int i = 0; i < rank.Length; i++) priority[rank[i].Cell] = i;
        var openToSky = new bool[Plane];
        var fixedRoof = new int[Plane];
        Array.Fill(fixedRoof, int.MaxValue);
        // Deeper openings also open the same vertical column on every shallower reef.
        // Reserve a ceiling for covered water before any shallower cuts are made.
        for (int band = Bands; band >= 1; band--)
        {
            int y = band * Steps;
            JoinSkyPockets(y, Cell(_starts[band]));
            // (A shaft from below into a nook the kept walls shut in on every side has no way out: filled.)
            ClosePockets(y, Cell(_starts[band]));
            int offset = Layer(y), water = 0, alreadyOpen = 0;
            for (int cell = 0; cell < Plane; cell++)
            {
                if (_density[offset + cell] >= 0f) continue;
                water++;
                if (openToSky[cell]) alreadyOpen++;
            }

            float target = SkyTarget(band);
            int minimumWater = target > 0f ? (int)MathF.Ceiling(alreadyOpen / target) : water;
            if (water < minimumWater)
                water += ExtendCoveredWater(y, minimumWater - water, priority);

            int left = (int)MathF.Round(water * target) - alreadyOpen;
            foreach (var (cell, _) in rank)
            {
                if (left <= 0) break;
                if (_density[offset + cell] >= 0f || openToSky[cell] || fixedRoof[cell] < y || _skyKeep[cell]) continue;
                bool fits = !_shopKeep.Contains(offset + cell);
                for (int upper = MinSampleDepth; upper < y && fits; upper++)
                    fits = CanCarve(Layer(upper) + cell) && !_shopKeep.Contains(Layer(upper) + cell);
                if (!fits) continue;
                for (int upper = MinSampleDepth; upper < y; upper++)
                {
                    int i = Layer(upper) + cell;
                    _density[i] = MathF.Min(_density[i], -1.15f);
                }
                openToSky[cell] = true;
                left--;
            }
            for (int cell = 0; cell < Plane; cell++)
                if (!openToSky[cell] && fixedRoof[cell] >= y && _density[offset + cell] < 0f)
                    fixedRoof[cell] = ReserveCeiling(cell, y);
        }
    }

    int ReserveCeiling(int cell, int y)
    {
        var point = Point(cell);
        for (int upper = y - 1; upper >= MinSampleDepth; upper--)
        {
            if (upper % Steps == 0) continue;
            int i = Layer(upper) + cell;
            if (_density[i] >= 0f) return upper;
            if (WithinDiveShaft(point, upper / Steps)) continue;
            _density[i] = 1.15f;
            return upper;
        }
        return int.MaxValue;
    }

    bool WithinDiveShaft(Vector2 point, int band)
    {
        if (band < 1) return false;
        const float reach = ShaftRadius + 0.6f;
        foreach (var shaft in _dives[band])
            if (Vector2.DistanceSquared(point, Cell(shaft)) <= reach * reach) return true;
        return false;
    }

    // Broaden covered galleries when the shafts from below already occupy this band's sky allowance.
    int ExtendCoveredWater(int y, int needed, int[] priority)
    {
        int offset = Layer(y), made = 0;
        var waiting = new PriorityQueue<int, int>();
        var offered = new bool[Plane];
        for (int cell = 0; cell < Plane; cell++)
            if (_density[offset + cell] < 0f) OfferNeighbors(cell);
        while (made < needed && waiting.TryDequeue(out int cell, out _))
        {
            _density[offset + cell] = -1.1f;
            made++;
            OfferNeighbors(cell);
        }
        return made;

        void OfferNeighbors(int cell)
        {
            foreach (var (dx, dz) in Cardinal)
            {
                int next = cell + dx + dz * Width;
                // Keep a full layer of roof here so carving the next shallower depth cannot open this column.
                if (offered[next] || _density[offset + next] < 0f || _density[offset - Plane + next] < 0f
                    || !CanCarve(offset + next) || _skyKeep[next] || _shopKeep.Contains(offset + next)) continue;
                offered[next] = true;
                waiting.Enqueue(next, priority[next]);
            }
        }
    }

    void JoinSkyPockets(int y, Vector2 start)
    {
        int offset = Layer(y), root = At(start, y) - offset;
        var reached = new bool[Plane];
        var water = new Queue<int>();
        Fill(root);

        bool hasPocket = false;
        for (int i = 0; i < Plane && !hasPocket; i++) hasPocket = !reached[i] && _density[offset + i] < 0f;
        if (!hasPocket) return;

        // Find the shortest route back to the existing reef for each newly cut, isolated patch of water.
        var route = new int[Plane];
        Array.Fill(route, -1);
        var search = new Queue<int>();
        for (int i = 0; i < Plane; i++)
        {
            if (!reached[i]) continue;
            route[i] = i;
            search.Enqueue(i);
        }
        while (search.TryDequeue(out int cell))
        {
            foreach (var (dx, dz) in Cardinal)
            {
                int next = cell + dx + dz * Width;
                if (!CanCarve(offset + next) || _skyKeep[next] || _shopKeep.Contains(offset + next) || route[next] >= 0) continue;
                route[next] = cell;
                search.Enqueue(next);
            }
        }
        for (int cell = 0; cell < Plane; cell++)
        {
            if (reached[cell] || route[cell] < 0 || _density[offset + cell] >= 0f) continue;
            int next = cell;
            while (!reached[next])
            {
                _density[offset + next] = MathF.Min(_density[offset + next], -1.1f);
                next = route[next];
            }
            Fill(cell);
        }

        void Fill(int first)
        {
            reached[first] = true;
            water.Enqueue(first);
            while (water.TryDequeue(out int cell))
            {
                foreach (var (dx, dz) in Cardinal)
                {
                    int next = cell + dx + dz * Width;
                    if (reached[next] || _density[offset + next] >= 0f) continue;
                    reached[next] = true;
                    water.Enqueue(next);
                }
            }
        }
    }

    void ReadSky()
    {
        for (int band = 1; band <= Bands; band++)
        {
            var sky = _sky[band] = new byte[Plane];
            if (!HasPlannedSky && band >= Bands - 1) continue;
            int y = band * Steps, water = 0, open = 0;
            for (int cell = 0; cell < Plane; cell++)
            {
                // Old saved reefs keep their shape. Their local ceilings still decide how the level is lit.
                bool clear = HasPlannedSky ? OpenColumn(cell, y) : _density[Layer(y - 1) + cell] < 0f;
                if (clear) sky[cell] = 255;
                if (_density[Layer(y) + cell] >= 0f) continue;
                water++;
                if (clear) open++;
            }
            _skyShares[band] = water > 0 ? (float)open / water : 0f;
        }
    }

    bool OpenColumn(int cell, int y)
    {
        for (int upper = MinSampleDepth; upper < y; upper++)
            if (_density[Layer(upper) + cell] >= 0f) return false;
        return true;
    }

    static int Layer(int y) => (y - MinSampleDepth) * Plane;
}
