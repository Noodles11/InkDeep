using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using Xunit;
using Xunit.Abstractions;

namespace OctoShoots.Core.Tests;

public class ReefMesherTests
{
    const long Seed = 714203;
    static readonly double Cutoff = ReefField.Cutoff(ReefField.Calibration(Seed), 0.43);
    static readonly ReefField.Nudge[] None = Array.Empty<ReefField.Nudge>();
    static readonly (int X, int Z, int Band)[] Spots = { (0, 0, 0), (-1, -1, 4), (0, -1, 4), (2000000001, -1800000001, 2000000000) };

    readonly ITestOutputHelper _out;

    public ReefMesherTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void PaperSectionsKeepTheVolumeAndChart()
    {
        foreach (var (x, z, band) in Spots)
        {
            var mesh = Make(x, z, band);
            var paper = ReefMesher.Build(x, z, band, Seed, Cutoff, None, buildWalls: false);
            Assert.Equal(mesh.Density, paper.Density);
            Assert.Equal(mesh.Pixels, paper.Pixels);
            Assert.Equal(mesh.Rock, paper.Rock);
            Assert.Equal(ReefMesher.CapIndices, paper.Indices.Length);
        }
    }

    [Fact]
    public void PaperMaskKeepsOvershootingCurvesAndBlendsBetweenLevels()
    {
        const int cells = ReefField.TileCells;
        var field = new float[ReefMesher.Points];
        for (int level = -1; level <= ReefField.Steps + 1; level++)
        for (int z = -1; z <= cells + 1; z++)
        for (int x = -1; x <= cells + 1; x++)
            field[ReefMesher.Index(x, z, level)] = level == 0 ? 1f : -1f;
        // The middle two columns are positive. Negative cubic weights on their
        // much taller neighbours still pull the curve below zero between them.
        for (int z = -1; z <= cells + 1; z++)
            foreach (int x in new[] { 4, 7 }) field[ReefMesher.Index(x, z, 0)] = 32f;

        var mask = PaperReefMask.Bake(field);
        var coverage = new byte[mask.Length];
        foreach (var patch in PaperReefMask.Patches(mask))
            for (int z = patch.Z; z < patch.Z + patch.Height; z++)
                for (int x = patch.X; x < patch.X + patch.Width; x++)
                {
                    int index = (patch.Sheet * cells + z) * cells + x;
                    Assert.Equal(mask[index] == PaperReefMask.Rock, patch.Solid);
                    coverage[index]++;
                }
        for (int i = 0; i < mask.Length; i++)
            Assert.Equal(mask[i] == PaperReefMask.Water ? 0 : 1, coverage[i]);
        byte At(int x, int sheet) => mask[(sheet * cells + 2) * cells + x];
        Assert.Equal(PaperReefMask.Boundary, At(5, 0));
        Assert.Equal(PaperReefMask.Rock, At(12, 0));
        Assert.Equal(PaperReefMask.Rock, At(12, 1));
        Assert.Equal(PaperReefMask.Boundary, At(12, 2));
        Assert.Equal(PaperReefMask.Water, At(12, 3));
        Assert.Equal(PaperReefMask.Water, At(5, PaperReefMask.Sheets - 1));
    }

    static ReefTile Make(int x, int z, int band, float[]? above = null, float[]? below = null) => ReefMesher.Build(x, z, band, Seed, Cutoff, None, above, below);

    /// <summary>The edges of the mesh lying on a face plane (axis 0 x, 1 y, 2 z), cap vertices left out, as the prototype's face_edges.</summary>
    static HashSet<string> FaceEdges(ReefTile tile, int axis, float plane)
    {
        float Axis(Vector3 v) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
        var found = new HashSet<string>();
        for (int i = 0; i < tile.Indices.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = tile.Indices[i + e], b = tile.Indices[i + (e + 1) % 3];
                if (tile.Colors[a].X > 0f || tile.Colors[b].X > 0f) continue;
                if (Math.Abs(Axis(tile.Vertices[a]) - plane) > 1e-4f || Math.Abs(Axis(tile.Vertices[b]) - plane) > 1e-4f) continue;
                string p = FacePoint(tile.Vertices[a], tile.Normals[a], axis), q = FacePoint(tile.Vertices[b], tile.Normals[b], axis);
                if (p != q) found.Add(string.CompareOrdinal(p, q) < 0 ? p + "/" + q : q + "/" + p);
            }
        return found;
    }

    static string FacePoint(Vector3 p, Vector3 normal, int axis)
    {
        if (axis == 0) p.X = 0; else if (axis == 1) p.Y = 0; else p.Z = 0;
        static int R(float v) => (int)MathF.Round(v * 1000f, MidpointRounding.AwayFromZero);
        return $"{R(p.X)},{R(p.Y)},{R(p.Z)},{R(normal.X)},{R(normal.Y)},{R(normal.Z)}";
    }

    [Fact]
    public void Seams_match_on_x_z_and_band()
    {
        int built = 0, edges = 0;
        var clock = Stopwatch.StartNew();
        foreach (var (x, z, band) in Spots)
        {
            var tile = Make(x, z, band);
            var seamX = FaceEdges(tile, 0, ReefField.Tile);
            var seamZ = FaceEdges(tile, 2, ReefField.Tile);
            var seamY = FaceEdges(tile, 1, -ReefField.Band);
            edges += seamX.Count + seamZ.Count + seamY.Count;
            Assert.True(seamX.SetEquals(FaceEdges(Make(x + 1, z, band), 0, 0f)));
            Assert.True(seamZ.SetEquals(FaceEdges(Make(x, z + 1, band), 2, 0f)));
            Assert.True(seamY.SetEquals(FaceEdges(Make(x, z, band + 1), 1, 0f)));
            built += 4;
        }
        Assert.True(edges > 0);
        _out.WriteLine($"{edges} seam edges; mean build {clock.Elapsed.TotalMilliseconds / built:0.0} ms");
    }

    [Fact]
    public void Shared_planes_give_the_same_field()
    {
        const int Cells = ReefField.TileCells;
        foreach (var (x, z, band) in Spots)
        {
            var tile = Make(x, z, band);
            var deeper = Make(x, z, band + 1);
            var east = Make(x + 1, z, band);
            var south = Make(x, z + 1, band);
            var fromBelow = Make(x, z, band, null, deeper.Density);
            Assert.Equal(tile.Density, fromBelow.Density);
            Assert.Equal(tile.Pixels, fromBelow.Pixels);
            Assert.Equal(deeper.Density, Make(x, z, band + 1, tile.Density).Density);
            for (int i = 0; i <= Cells; i++)
            {
                for (int y = 0; y <= ReefField.Steps; y++)
                {
                    Assert.Equal(tile.Density[ReefMesher.Index(Cells, i, y)], east.Density[ReefMesher.Index(0, i, y)]);
                    Assert.Equal(tile.Density[ReefMesher.Index(i, Cells, y)], south.Density[ReefMesher.Index(i, 0, y)]);
                }
                for (int j = 0; j <= Cells; j++)
                    Assert.Equal(tile.Density[ReefMesher.Index(i, j, ReefField.Steps)], deeper.Density[ReefMesher.Index(i, j, 0)]);
            }
        }
    }

    /// <summary>
    /// A nudge at a band's top (a place at her plane) reaches two steps down, into the plane the band under it shares as
    /// its plane -1: built in either order the pair's fields are the same, so long as both are given the nudge (the
    /// streamer's bands round her slice); the band under it built without, the order shows.
    /// </summary>
    [Fact]
    public void A_nudged_band_pair_is_the_same_built_in_either_order()
    {
        const int Cells = ReefField.TileCells, X = -1, Z = -1, Band = 4;
        var nudged = new[] { new ReefField.Nudge((long)X * Cells + 12, (long)Z * Cells + 12, (long)Band * ReefField.Steps, 4f, -1f) };
        ReefTile Build(int band, IReadOnlyList<ReefField.Nudge> nudges, float[]? above = null, float[]? below = null) =>
            ReefMesher.Build(X, Z, band, Seed, Cutoff, nudges, above, below);
        var topFirst = Build(Band, nudged);
        var underAfter = Build(Band + 1, nudged, topFirst.Density);
        var underFirst = Build(Band + 1, nudged);
        var topAfter = Build(Band, nudged, null, underFirst.Density);
        Assert.Equal(topFirst.Density, topAfter.Density);
        Assert.Equal(underFirst.Density, underAfter.Density);
        Assert.NotEqual(underFirst.Density, Build(Band + 1, None).Density);
    }

    [Fact]
    public void Vertices_lie_on_the_contour()
    {
        foreach (var (x, z, band) in Spots)
        {
            var tile = Make(x, z, band);
            Assert.True(tile.Vertices.Length > 100);
            for (int i = 0; i < tile.Vertices.Length - 4; i += 5)
            {
                var v = tile.Vertices[i];
                var grid = new Vector3(v.X / ReefField.Cell, -v.Y / ReefField.VerticalCell, v.Z / ReefField.Cell);
                Assert.True(Math.Abs(ReefMesher.Interpolate(tile.Density, grid)) < 1e-5f, $"vertex {i}");
            }
        }
    }

    [Fact]
    public void Cap_is_the_last_quad()
    {
        var tile = Make(0, 0, 0);
        int n = tile.Vertices.Length;
        Assert.All(tile.Indices[^ReefMesher.CapIndices..], i => Assert.InRange(i, n - 4, n - 1));
        Assert.All(tile.Vertices[^4..], v => Assert.Equal(0f, v.Y));
        Assert.All(tile.Colors[^4..], c => Assert.Equal(1f, c.X));
        Assert.True(tile.Rock > 0 && tile.Rock < ReefField.TileCells * ReefField.TileCells);
    }
}
