using System;
using System.Collections.Generic;
using System.Numerics;

namespace OctoShoots.Core.Gen.TopDown;

/// <summary>One meshed tile of the reef volume: its density lattice, wall mesh (the last quad is the cap) and her band plane's map.</summary>
public sealed class ReefTile
{
    /// <summary>The tile's place (in tiles of Tile metres) and its depth band.</summary>
    public int X, Z, Band;

    /// <summary>The density lattice, ReefMesher.Points values (positive is rock), indexed by ReefMesher.Index.</summary>
    public float[] Density = Array.Empty<float>();

    /// <summary>Wall vertices in tile metres (x, z from 0 to Tile, y from 0 at the band's top down to -Band), then the cap quad's four.</summary>
    public Vector3[] Vertices = Array.Empty<Vector3>();

    /// <summary>Outward normals of the vertices.</summary>
    public Vector3[] Normals = Array.Empty<Vector3>();

    /// <summary>The colour mark of the vertices: red for the cap, green for the sealed reef wall.</summary>
    public Vector4[] Colors = Array.Empty<Vector4>();

    /// <summary>Triangle indices; the last ReefMesher.CapIndices are the cap quad's.</summary>
    public int[] Indices = Array.Empty<int>();

    /// <summary>The count of rock cells on her band plane.</summary>
    public int Rock;

    /// <summary>The map of her band plane, TileCells squared bytes (rock above 127) and a last byte, the rock share in 255ths.</summary>
    public byte[] Pixels = Array.Empty<byte>();
}

/// <summary>The Reef Survey prototype's mesher (maps/reef_mesher.gd) at stride 1: marching tetrahedra over a tile's density lattice.</summary>
public static class ReefMesher
{
    public const int Row = ReefField.TileCells + 3;
    public const int Plane = Row * Row;
    public const int Points = Plane * (ReefField.Steps + 3);
    public const int CapIndices = 6;

    // Every shared face has the same diagonal when seen from either tile.
    static readonly int[][] Tets =
    {
        new[] { 0, 5, 1, 6 }, new[] { 0, 1, 2, 6 }, new[] { 0, 2, 3, 6 },
        new[] { 0, 3, 7, 6 }, new[] { 0, 7, 4, 6 }, new[] { 0, 4, 5, 6 },
    };

    /// <summary>The lattice index of the point at x, z cells and y steps from the band's top (each from -1 to one past the tile's edge).</summary>
    public static int Index(int x, int z, int y) => (y + 1) * Plane + (z + 1) * Row + x + 1;

    /// <summary>The tile at (x, z) in the depth band: from the field, but the planes a neighbour already holds (above is the band
    /// shallower, below the deeper) are copied from its density.</summary>
    public static ReefTile Build(int x, int z, int band, long seed, double cutoff, IReadOnlyList<ReefField.Nudge> nudges,
        float[]? above = null, float[]? below = null, FiniteReef? finite = null, bool buildWalls = true)
    {
        const int Steps = ReefField.Steps, Cells = ReefField.TileCells;
        var field = new float[Points];
        long x0 = (long)x * Cells, z0 = (long)z * Cells, y0 = (long)band * Steps;
        ReefField.NoisePatches? patches = null;
        for (int y = -1; y <= Steps + 1; y++)
        {
            // Neighbouring bands share their boundary plane and two halo planes.
            int first = (y + 1) * Plane;
            if (y <= 1 && above != null) { Array.Copy(above, first + Steps * Plane, field, first, Plane); continue; }
            if (y >= Steps - 1 && below != null) { Array.Copy(below, first - Steps * Plane, field, first, Plane); continue; }
            if (finite is null) patches ??= ReefField.Patches(x0, z0, y0, seed, 1);
            for (int j = -1; j <= Cells + 1; j++)
                for (int i = -1; i <= Cells + 1; i++)
                    field[Index(i, j, y)] = finite is not null ? finite.Sample(x0 + i, z0 + j, y0 + y)
                        : ReefField.Sample(x0 + i, z0 + j, y0 + y, seed, cutoff, nudges, patches);
        }

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        var edges = new Dictionary<long, int>();
        var rim = finite is not null ? new List<int>() : null;

        Vector3 PositionOf(int index) => new((index % Row - 1) * ReefField.Cell, -(index / Plane - 1) * ReefField.VerticalCell, (index / Row % Row - 1) * ReefField.Cell);
        Vector3 Outward(int i) => new((field[i - 1] - field[i + 1]) / ReefField.Cell, (field[i + Plane] - field[i - Plane]) / ReefField.VerticalCell,
            (field[i - Row] - field[i + Row]) / ReefField.Cell);

        int EdgePoint(int first, int second)
        {
            int a = Math.Min(first, second), b = Math.Max(first, second);
            long key = (long)a * Points + b;
            if (edges.TryGetValue(key, out int found)) return found;
            float t = field[a] / (field[a] - field[b]);
            vertices.Add(Vector3.Lerp(PositionOf(a), PositionOf(b), t));
            var outward = Vector3.Lerp(Outward(a), Outward(b), t);
            // (A flat gradient has no direction: zero, as GDScript's normalized(), not NaN.)
            normals.Add(outward.LengthSquared() > 0f ? Vector3.Normalize(outward) : Vector3.Zero);
            if (finite is not null)
            {
                int rock = field[a] >= 0f ? a : b;
                if (finite.IsBoundary(x0 + rock % Row - 1, z0 + rock / Row % Row - 1, y0 + rock / Plane - 1))
                    rim!.Add(vertices.Count - 1);
            }
            return edges[key] = vertices.Count - 1;
        }

        void Triangle(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }

        void WallTriangle(int a, int b, int c, int solid)
        {
            var cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (cross.LengthSquared() <= 1e-16f) return;
            if (Vector3.Dot(cross, PositionOf(solid) - vertices[a]) >= 0f) Triangle(a, b, c); else Triangle(a, c, b);
        }

        var inside = new int[4];
        var outside = new int[4];
        void Tetrahedron(int p, int q, int r, int s)
        {
            int ins = 0, outs = 0;
            foreach (int index in new[] { p, q, r, s })
                if (field[index] >= 0f) inside[ins++] = index; else outside[outs++] = index;
            switch (ins)
            {
                case 1:
                    WallTriangle(EdgePoint(inside[0], outside[0]), EdgePoint(inside[0], outside[1]), EdgePoint(inside[0], outside[2]), inside[0]);
                    break;
                case 2:
                    int a = EdgePoint(inside[0], outside[0]), b = EdgePoint(inside[0], outside[1]);
                    int c = EdgePoint(inside[1], outside[0]), d = EdgePoint(inside[1], outside[1]);
                    WallTriangle(a, b, c, inside[0]);
                    WallTriangle(b, d, c, inside[0]);
                    break;
                case 3:
                    WallTriangle(EdgePoint(inside[0], outside[0]), EdgePoint(inside[1], outside[0]), EdgePoint(inside[2], outside[0]), inside[0]);
                    break;
            }
        }

        bool SameSign(int p, int bottom)
        {
            bool rock = field[p] >= 0f;
            return (field[p + 1] >= 0f) == rock && (field[p + Row] >= 0f) == rock && (field[p + Row + 1] >= 0f) == rock
                && (field[bottom] >= 0f) == rock && (field[bottom + 1] >= 0f) == rock && (field[bottom + Row] >= 0f) == rock
                && (field[bottom + Row + 1] >= 0f) == rock;
        }

        var cube = new int[8];
        for (int j = 0; buildWalls && j < Cells; j++)
            for (int i = 0; i < Cells; i++)
            {
                int p = Index(i, j, 0);
                for (int k = 0; k < Steps; k++)
                {
                    int bottom = p + Plane;
                    if (!SameSign(p, bottom))
                    {
                        cube[0] = p; cube[1] = p + 1; cube[2] = p + Row + 1; cube[3] = p + Row;
                        cube[4] = bottom; cube[5] = bottom + 1; cube[6] = bottom + Row + 1; cube[7] = bottom + Row;
                        foreach (var t in Tets) Tetrahedron(cube[t[0]], cube[t[1]], cube[t[2]], cube[t[3]]);
                    }
                    p = bottom;
                }
            }

        // The shader positions the cap at the top of the viewing volume.
        int cap = vertices.Count;
        vertices.Add(new Vector3(0, 0, 0));
        vertices.Add(new Vector3(ReefField.Tile, 0, 0));
        vertices.Add(new Vector3(ReefField.Tile, 0, ReefField.Tile));
        vertices.Add(new Vector3(0, 0, ReefField.Tile));
        var colors = new Vector4[vertices.Count];
        if (rim is not null)
            foreach (int i in rim) colors[i] = new Vector4(0, 1, 0, 0);
        for (int i = cap; i < cap + 4; i++) { normals.Add(Vector3.UnitY); colors[i] = new Vector4(1, 0, 0, 0); }
        Triangle(cap, cap + 1, cap + 2);
        Triangle(cap, cap + 2, cap + 3);

        // Her band plane's map: each cell's centre is its four corners' blend on the prototype's triangle split.
        var pixels = new byte[Cells * Cells + 1];
        int rockCells = 0;
        for (int j = 0; j < Cells; j++)
            for (int i = 0; i < Cells; i++)
            {
                int p = Index(i, j, 0);
                float center = (field[p] + field[p + Row + 1]) * 0.5f;
                pixels[j * Cells + i] = center >= 0f ? (byte)(128 + Math.Min((int)(center * 165f), 127)) : (byte)(127 - Math.Min((int)(-center * 165f), 127));
                if (center >= 0f) rockCells++;
            }
        pixels[^1] = (byte)Math.Round(255.0 * rockCells / (Cells * Cells), MidpointRounding.AwayFromZero);

        return new ReefTile
        {
            X = x, Z = z, Band = band, Density = field, Vertices = vertices.ToArray(), Normals = normals.ToArray(), Colors = colors,
            Indices = indices.ToArray(), Rock = rockCells, Pixels = pixels,
        };
    }

    /// <summary>The density at a point of the lattice's own units (x, z in cells, y in steps from the band's top), interpolated over its tetrahedra.</summary>
    public static float Interpolate(float[] density, Vector3 grid)
    {
        var floor = new Vector3(MathF.Floor(grid.X), MathF.Floor(grid.Y), MathF.Floor(grid.Z));
        var f = grid - floor;
        int[] cell = { (int)floor.X, (int)floor.Y, (int)floor.Z };
        float[] w = { f.X, f.Y, f.Z };
        int[] axes = { 0, 1, 2 };
        Array.Sort(axes, (a, b) => w[b].CompareTo(w[a]));
        float result = density[Index(cell[0], cell[2], cell[1])] * (1f - w[axes[0]]);
        for (int i = 0; i < 3; i++)
        {
            cell[axes[i]]++;
            float next = i < 2 ? w[axes[i + 1]] : 0f;
            result += density[Index(cell[0], cell[2], cell[1])] * (w[axes[i]] - next);
        }
        return result;
    }
}
