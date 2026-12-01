using System;
using System.Collections.Generic;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>
/// The Reef Survey prototype's reef field (maps/reef_field.gd), ported as it is: one seeded scalar density over all
/// signed coordinates (cells of Cell metres; a slice's y in steps), coarse shelf noise for the reef's footprint, 3D masses,
/// lobes and detail, all bent by a slowly varying domain warp. Positive past the cutoff is rock; the cutoff is a
/// percentile of the seed's own sample (Calibration, Cutoff), so a rock fraction holds over many slices.
/// </summary>
public static class ReefField
{
    public const float Cell = 2f;
    public const int Steps = 3;
    public const float VerticalCell = 7f;
    public const float Band = Steps * VerticalCell;
    public const int TileCells = 24;
    public const float Tile = TileCells * Cell;
    public const double MinRock = 0.10, MaxRock = 0.85;

    // (shift: the lattice's spacing as a power of two in cells; y shift, −1 for 2D; seed offset)
    static readonly (int Shift, int YShift, long Seed) WarpX = (5, 4, 13), WarpZ = (5, 4, 29), Shelf = (5, -1, 41),
        Masses = (4, 3, 61), Lobes = (3, 2, 79), Detail = (2, 1, 103);

    public static long Hash(long x, long z, long y, long seed)
    {
        unchecked
        {
            long h = (x * 3935559000370003845L) ^ (z * 2691343689449507681L) ^ (y * 4768777513237032717L) ^ (seed * 1442695040888963407L);
            h = (h ^ ((h >> 33) & 0x7fffffff)) * -49064778989728563L;
            h = (h ^ ((h >> 33) & 0x7fffffff)) * -4265267296055464877L;
            return (h ^ ((h >> 33) & 0x7fffffff)) & 0x7fffffff;
        }
    }

    static double Value(long x, long z, long y, long seed) => Hash(x, z, y, seed) * (2.0 / 2147483647.0) - 1.0;

    static double Fade(double t) => t * t * t * (t * (6.0 * t - 15.0) + 10.0);

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    static double Smoothstep(double from, double to, double x)
    {
        double t = Math.Clamp((x - from) / (to - from), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    /// <summary>Value noise at a cell (x, z, with the warp's offsets ox, oz), y in steps; 2D when the y shift is -1.</summary>
    static double Noise(long x, long z, long y, (int Shift, int YShift, long Seed) config, long seed, double ox = 0, double oz = 0)
    {
        long mask = (1L << config.Shift) - 1;
        double scale = mask + 1;
        double tx = ((x & mask) + ox) / scale, tz = ((z & mask) + oz) / scale;
        double dx = Math.Floor(tx), dz = Math.Floor(tz);
        long ix = (x >> config.Shift) + (long)dx, iz = (z >> config.Shift) + (long)dz;
        tx = Fade(tx - dx);
        tz = Fade(tz - dz);
        long s = seed + config.Seed;
        double Plane(long iy) => Lerp(Lerp(Value(ix, iz, iy, s), Value(ix + 1, iz, iy, s), tx), Lerp(Value(ix, iz + 1, iy, s), Value(ix + 1, iz + 1, iy, s), tx), tz);
        if (config.YShift < 0) return Plane(0);
        long iy0 = y >> config.YShift, yMask = (1L << config.YShift) - 1;
        return Lerp(Plane(iy0), Plane(iy0 + 1), Fade((double)(y & yMask) / (yMask + 1)));
    }

    static double Blend(double shelf, double masses, double lobes, double detail) => 0.37 * shelf + 0.31 * masses + 0.23 * lobes + 0.09 * detail;

    /// <summary>The density at a point (x, z in cells, y in steps): the prototype's blend, warped.</summary>
    public static double Density(long x, long z, long y, long seed)
    {
        double ox = Noise(x, z, y, WarpX, seed) * 8.0, oz = Noise(x, z, y, WarpZ, seed) * 8.0;
        return Blend(Noise(x, z, y, Shelf, seed, ox, oz), Noise(x, z, y, Masses, seed, ox, oz),
            Noise(x, z, y, Lobes, seed, ox, oz), Noise(x, z, y, Detail, seed, ox, oz));
    }

    /// <summary>One noise's hashed lattice corners over a tile (the prototype's NoisePatch), shared by thousands of samples.</summary>
    sealed class Patch
    {
        readonly int _shift, _yShift;
        readonly long _mask, _yMask, _minX, _minZ, _minY;
        readonly double _scale, _yScale;
        readonly int _rowSize, _planeSize;
        readonly double[] _values;

        public Patch(long x0, long z0, long y0, (int Shift, int YShift, long Seed) config, long seed, int reach)
        {
            _shift = config.Shift;
            _yShift = config.YShift;
            _mask = (1L << _shift) - 1;
            _scale = _mask + 1;
            _minX = (x0 - reach) >> _shift;
            _minZ = (z0 - reach) >> _shift;
            _rowSize = (int)(((x0 + TileCells + reach) >> _shift) - _minX) + 2;
            int rows = (int)(((z0 + TileCells + reach) >> _shift) - _minZ) + 2;
            _planeSize = _rowSize * rows;
            int planes = 1;
            if (_yShift >= 0)
            {
                _yMask = (1L << _yShift) - 1;
                _yScale = _yMask + 1;
                _minY = (y0 - 1) >> _yShift;
                planes = (int)(((y0 + Steps + 1) >> _yShift) - _minY) + 2;
            }
            _values = new double[planes * _planeSize];
            for (int y = 0; y < planes; y++)
                for (int z = 0; z < rows; z++)
                    for (int x = 0; x < _rowSize; x++)
                        _values[y * _planeSize + z * _rowSize + x] = Value(_minX + x, _minZ + z, _minY + y, seed + config.Seed);
        }

        public double Interpolate(long x, long z, long y, double ox = 0, double oz = 0)
        {
            double tx = ((x & _mask) + ox) / _scale, tz = ((z & _mask) + oz) / _scale;
            double dx = Math.Floor(tx), dz = Math.Floor(tz);
            long a = ((z >> _shift) - _minZ + (long)dz) * _rowSize + ((x >> _shift) - _minX + (long)dx);
            tx = Fade(tx - dx);
            tz = Fade(tz - dz);
            if (_yShift >= 0) a += ((y >> _yShift) - _minY) * _planeSize;
            int i = (int)a;
            double top = Lerp(Lerp(_values[i], _values[i + 1], tx), Lerp(_values[i + _rowSize], _values[i + _rowSize + 1], tx), tz);
            if (_yShift < 0) return top;
            i += _planeSize;
            double bottom = Lerp(Lerp(_values[i], _values[i + 1], tx), Lerp(_values[i + _rowSize], _values[i + _rowSize + 1], tx), tz);
            return Lerp(top, bottom, Fade((double)(y & _yMask) / _yScale));
        }
    }

    /// <summary>The lattice caches of a tile's six noises: Density here is exactly ReefField.Density, for points in the tile and its halo.</summary>
    public sealed class NoisePatches
    {
        readonly Patch _warpX, _warpZ, _shelf, _masses, _lobes, _detail;

        internal NoisePatches(long x0, long z0, long y0, long seed, int halo)
        {
            _warpX = new Patch(x0, z0, y0, WarpX, seed, halo);
            _warpZ = new Patch(x0, z0, y0, WarpZ, seed, halo);
            _shelf = new Patch(x0, z0, y0, Shelf, seed, halo + 8);
            _masses = new Patch(x0, z0, y0, Masses, seed, halo + 8);
            _lobes = new Patch(x0, z0, y0, Lobes, seed, halo + 8);
            _detail = new Patch(x0, z0, y0, Detail, seed, halo + 8);
        }

        public double Density(long x, long z, long y)
        {
            double ox = _warpX.Interpolate(x, z, y) * 8.0, oz = _warpZ.Interpolate(x, z, y) * 8.0;
            return Blend(_shelf.Interpolate(x, z, y, ox, oz), _masses.Interpolate(x, z, y, ox, oz),
                _lobes.Interpolate(x, z, y, ox, oz), _detail.Interpolate(x, z, y, ox, oz));
        }
    }

    /// <summary>The caches for the tile of TileCells cells from (x0, z0) at slice y0 (steps y0 - 1 to y0 + Steps), with a halo of cells around it.</summary>
    public static NoisePatches Patches(long x0, long z0, long y0, long seed, int halo) => new(x0, z0, y0, seed, halo);

    /// <summary>A point of the field forced to its habitat: water (Sign -1) or rock (+1) within Radius cells, fading over four more.</summary>
    public readonly record struct Nudge(long X, long Z, long Y, float Radius, float Sign);

    /// <summary>The field past the cutoff (positive is rock) with the nudges applied; from the patches when given (as Density).</summary>
    public static float Sample(long x, long z, long y, long seed, double cutoff, IReadOnlyList<Nudge> nudges, NoisePatches? patches = null)
    {
        double baseValue = (patches?.Density(x, z, y) ?? Density(x, z, y, seed)) - cutoff, delta = 0.0;
        foreach (var n in nudges)
        {
            long dy = Math.Abs(y - n.Y);
            if (dy >= Steps) continue;
            long dx = x - n.X, dz = z - n.Z;
            double falloff = n.Radius + 4.0;
            if (Math.Abs(dx) >= falloff || Math.Abs(dz) >= falloff) continue;
            double mask = (1.0 - Smoothstep(n.Radius + 1.5, falloff, Math.Sqrt((double)(dx * dx + dz * dz)))) * (1.0 - Smoothstep(0.0, Steps, dy));
            double constrained = baseValue + n.Sign * Math.Max(0.14 - n.Sign * baseValue, 0.0);
            delta += (constrained - baseValue) * mask;
        }
        return (float)(baseValue + delta);
    }

    /// <summary>The seed's own sample of the field, sorted (for Cutoff).</summary>
    public static float[] Calibration(long seed)
    {
        // (Single precision, as the prototype's PackedFloat32Array: the same cutoff to the last digit.)
        var values = new float[4096];
        for (int i = 0; i < values.Length; i++)
            values[i] = (float)Density((Hash(i, 19, 0, seed) & 8191) - 4096, (Hash(i, 43, 0, seed) & 8191) - 4096, ((Hash(i, 91, 0, seed) & 255) - 128) * Steps, seed);
        Array.Sort(values);
        return values;
    }

    /// <summary>The density past which a point is rock, for a share of rock over many slices.</summary>
    public static double Cutoff(float[] values, double rockFraction)
    {
        double rank = (1.0 - Math.Clamp(rockFraction, MinRock, MaxRock)) * (values.Length - 1);
        int lower = (int)Math.Floor(rank);
        return Lerp(values[lower], values[Math.Min(lower + 1, values.Length - 1)], rank - lower);
    }
}
