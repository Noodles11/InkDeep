using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;
using Xunit.Abstractions;

namespace InkDeep.Core.Tests;

/// <summary>
/// Each biome's structure (BiomeStructure) on the reef's real footprints: one piece of water that holds every shaft, and
/// a shape of its own. Run with INKDEEP_MAP_SHEET=folder to write the black-and-white maps (docs/superpowers/plans/2026-12-24-biome-first.md).
/// </summary>
public sealed class BiomeShapeTests
{
    const int Width = FiniteReef.MaxCellX - FiniteReef.MinCellX + 1, Height = FiniteReef.MaxCellZ - FiniteReef.MinCellZ + 1;
    readonly ITestOutputHelper _output;
    public BiomeShapeTests(ITestOutputHelper output) => _output = output;

    static readonly string[] Biomes = BiomeCatalog.BuiltIn.Definitions.Select(d => d.Id).ToArray();

    /// <summary>A depth's cells she may swim in, off the rim, and the shafts that come into it and lead out of it (in cells of the map).</summary>
    sealed record Footprint(bool[] Area, Vector2[] Sites, (Vector2, float)[] Shafts);

    static readonly ConcurrentDictionary<ulong, Lazy<Footprint[]>> Footprints = new();

    /// <summary>(A reef's depths all at once: it is made once, though the cache holds few.)</summary>
    static Footprint Of(ulong seed, int depth) => Footprints.GetOrAdd(seed, _ => new(() =>
    {
        var reef = FiniteReef.For(seed);
        return Enumerable.Range(1, Crossover.FinalDepth - 1).Select(d => Outline(reef, d)).ToArray();
    })).Value[depth - 1];

    static Footprint Outline(FiniteReef reef, int depth)
    {
        var area = new bool[Width * Height];
        for (int i = 0; i < area.Length; i++)
        {
            int x = i % Width + FiniteReef.MinCellX, z = i / Width + FiniteReef.MinCellZ, y = depth * ReefField.Steps;
            area[i] = reef.Contains(x, z, y) && !reef.IsBoundary(x, z, y);
        }
        var sites = (depth == 1 ? new[] { reef.Start(1) } : reef.DiveSites(depth - 1)).Concat(reef.DiveSites(depth));
        var cells = sites.Select(s => s / ReefField.Cell - new Vector2(FiniteReef.MinCellX, FiniteReef.MinCellZ)).ToArray();
        int down = cells.Length - reef.DiveSites(depth).Count;
        return new Footprint(area, cells, cells.Select((c, i) => (c, i < down ? BiomeStructure.LandingRadius : BiomeStructure.MouthRadius)).ToArray());
    }

    static float[] Map(string biome, ulong seed, int depth)
    {
        var footprint = Of(seed, depth);
        ulong roll = seed * 131 + (ulong)depth;
        if (biome.Split('+') is not [var first, var second]) return BiomeStructure.Plan(biome, footprint.Area, Width, footprint.Shafts, roll);
        // Two that meet: a border across the footprint, so that the second has from a tenth to nine tenths of it.
        var way = new Vector2(MathF.Cos(roll), MathF.Sin(roll));
        var past = Enumerable.Range(0, footprint.Area.Length).Select(i => Vector2.Dot(new Vector2(i % Width, i / Width), way)).ToArray();
        float border = past.Where((_, i) => footprint.Area[i]).Order().ElementAt((int)(footprint.Area.Count(a => a) * (0.1f + 0.8f * (roll * 7 % 10) / 9f)));
        return BiomeStructure.Plan(first, second, past.Select(p => p - border).ToArray(), footprint.Area, Width, footprint.Shafts, roll);
    }

    public static IEnumerable<object[]> All => Biomes.Select(b => new object[] { b });
    public static IEnumerable<object[]> Meeting => BiomeCatalog.BuiltIn.Definitions.SelectMany(a => a.Neighbors.Select(b => new object[] { $"{a.Id}+{b}" }));

    [Theory]
    [MemberData(nameof(All))]
    [MemberData(nameof(Meeting))]
    public void Its_water_is_one_piece_inside_the_footprint_and_holds_every_shaft(string biome)
    {
        Parallel.For(0, biome.Contains('+') ? 10 : 40, i =>
        {
            ulong seed = (ulong)i % 10;
            int depth = 1 + (i * 3 + i / 10) % 10;
            var footprint = Of(seed, depth);
            var map = Map(biome, seed, depth);
            string which = $"{biome}, seed {seed}, depth {depth}";
            Assert.DoesNotContain(Enumerable.Range(0, map.Length), c => map[c] < 0f && !footprint.Area[c]);
            var reached = Reached(map, Cell(footprint.Sites[0]));
            Assert.True(map.Count(d => d < 0f) == reached.Count(r => r), $"{which}: water in more than one piece");
            Assert.All(footprint.Sites, s => Assert.True(reached[Cell(s)], $"{which}: a shaft at {s} is in rock"));
            // (A quarter of the footprint at the least: enough to swim in.)
            Assert.True(reached.Count(r => r) > footprint.Area.Count(a => a) / 4, $"{which}: too little water");
        });
    }

    /// <summary>
    /// No neck is narrower than 4.6 m, so she fits through at her largest (docs/superpowers/plans/2026-12-24-biome-first.md).
    /// Measured four times finer than the map: from the first shaft, a disc as wide as that reaches every other shaft, and
    /// no water lies farther from where it can go than it is wide.
    /// </summary>
    [Theory]
    [MemberData(nameof(All))]
    [MemberData(nameof(Meeting))]
    public void Its_necks_let_her_through_at_her_largest(string biome)
    {
        const float neck = 4.6f / 2f / ReefField.Cell;
        // (Of each two that meet fewer: there are three times as many of them.)
        Parallel.For(0, biome.Contains('+') ? 5 : 40, i =>
        {
            ulong seed = (ulong)i % 10;
            int depth = 1 + (biome.Contains('+') ? i * 2 : (i + i / 10) % 10);
            var footprint = Of(seed, depth);
            var map = Map(biome, seed, depth);
            var (goes, across) = Disc(map, footprint.Sites[0], neck - 0.05f);
            string which = $"{biome}, seed {seed}, depth {depth}";
            Assert.All(footprint.Sites, s => Assert.True(goes[Fine(s, across)], $"{which}: the way to the shaft at {s} is too narrow"));
            for (int c = 0; c < map.Length; c++)
            {
                if (map[c] >= 0f) continue;
                int cx = c % Width * 4, cz = c / Width * 4, near = 9;
                bool beside = false;
                for (int dz = -near; dz <= near && !beside; dz++)
                for (int dx = -near; dx <= near && !beside; dx++)
                    beside = dx * dx + dz * dz <= near * near && cx + dx is >= 0 && cx + dx < across && cz + dz >= 0
                        && (cz + dz) * across + cx + dx is var n && n < goes.Length && goes[n];
                Assert.True(beside, $"{which}: water at cell {c % Width}, {c / Width} behind a neck she cannot pass");
            }
        });
    }

    static int Fine(Vector2 at, int across) => (int)MathF.Round(at.Y * 4f) * across + (int)MathF.Round(at.X * 4f);

    /// <summary>Where the middle of a disc of this radius (cells) can go from a point, on a grid four times as fine as the map.</summary>
    static (bool[] Goes, int Across) Disc(float[] map, Vector2 from, float radius)
    {
        int across = (Width - 1) * 4 + 1, down = (Height - 1) * 4 + 1, reach = (int)MathF.Ceiling(radius * 4f);
        float At(int x, int z)
        {
            int cx = Math.Min(x / 4, Width - 2), cz = Math.Min(z / 4, Height - 2), c = cz * Width + cx;
            float fx = x / 4f - cx, fz = z / 4f - cz;
            return MathUtil.Lerp(MathUtil.Lerp(map[c], map[c + 1], fx), MathUtil.Lerp(map[c + Width], map[c + Width + 1], fx), fz);
        }
        var shut = new bool[across * down];
        for (int z = 0; z < down; z++)
        for (int x = 0; x < across; x++)
        {
            if (At(x, z) < 0f) continue;
            // (Only rock beside water can touch the disc first.)
            bool edge = x == 0 || z == 0 || x == across - 1 || z == down - 1 || At(x - 1, z) < 0f || At(x + 1, z) < 0f || At(x, z - 1) < 0f || At(x, z + 1) < 0f;
            shut[z * across + x] = true;
            if (!edge) continue;
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
                if (dx * dx + dz * dz < radius * radius * 16f && x + dx >= 0 && x + dx < across && z + dz >= 0 && z + dz < down) shut[(z + dz) * across + x + dx] = true;
        }
        var goes = new bool[shut.Length];
        var queue = new Queue<int>();
        int start = Fine(from, across);
        if (!shut[start]) { goes[start] = true; queue.Enqueue(start); }
        while (queue.TryDequeue(out int c))
            foreach (int n in new[] { c - 1, c + 1, c - across, c + across })
                if (n >= 0 && n < goes.Length && !goes[n] && !shut[n]) { goes[n] = true; queue.Enqueue(n); }
        return (goes, across);
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Open_water_keeps_rock_in_view_but_in_the_abyss(string biome)
    {
        float farthest = Enumerable.Range(0, 20).AsParallel().Max(i => FromRock(Map(biome, (ulong)i % 10, 1 + i % 10)).Max());
        if (biome == "abyss") Assert.True(farthest > 9f, $"its void is only {farthest * 2f} m from rock to rock");
        else Assert.True(farthest <= 8.5f, $"{biome}: water {farthest * ReefField.Cell} m from rock");
    }

    [Fact]
    public void The_same_seed_gives_the_same_map_and_another_seed_another()
    {
        foreach (string biome in Biomes)
        {
            Assert.Equal(Map(biome, 3, 4), Map(biome, 3, 4));
            var footprint = Of(3, 4);
            Assert.NotEqual(Map(biome, 3, 4), BiomeStructure.Plan(biome, footprint.Area, Width, footprint.Shafts, 99));
        }
    }

    /// <summary>
    /// The biome is known from the black-and-white map alone: what to look for is learnt from 60 maps of each, then 500
    /// maps of 50 other reefs are named, each on a depth of its own. Every biome is tried on every depth, so the footprint's
    /// size gives nothing away.
    /// </summary>
    [Fact]
    public void The_black_and_white_map_alone_names_the_biome()
    {
        float[] Seen(int biome, int seed, int depth) => Features(Map(Biomes[biome], (ulong)seed, depth).Select(d => d < 0f).ToArray());
        var known = Enumerable.Range(0, Biomes.Length * 60).AsParallel().AsOrdered().Select(i =>
        {
            int biome = i % Biomes.Length, n = i / Biomes.Length;
            return (Biome: biome, Seen: Seen(biome, n % 20, 1 + (n + n / 20 * 3) % 10));
        }).ToArray();
        int size = known[0].Seen.Length;
        var mean = Enumerable.Range(0, size).Select(f => known.Average(k => k.Seen[f])).ToArray();
        var spread = Enumerable.Range(0, size).Select(f => MathF.Sqrt(known.Average(k => (k.Seen[f] - mean[f]) * (k.Seen[f] - mean[f]))) + 1e-4f).ToArray();
        float Apart(float[] a, float[] b) => Enumerable.Range(0, size).Sum(f => (a[f] - b[f]) * (a[f] - b[f]) / (spread[f] * spread[f]));
        var named = Enumerable.Range(0, 500).AsParallel().Select(i =>
        {
            int biome = i % Biomes.Length;
            var seen = Seen(biome, 100 + i / 10, 1 + i % 10);
            int guess = known.OrderBy(k => Apart(k.Seen, seen)).Take(5).GroupBy(k => k.Biome).OrderByDescending(g => g.Count()).First().Key;
            return (biome, guess);
        }).ToArray();
        var wrong = named.Where(n => n.biome != n.guess).GroupBy(n => $"{Biomes[n.biome]} taken for {Biomes[n.guess]}").Select(g => $"{g.Key}: {g.Count()}");
        int right = named.Count(n => n.biome == n.guess);
        _output.WriteLine($"{right} of 500 named right. {string.Join("; ", wrong)}");
        Assert.True(right >= 450, $"only {right} of 500 named right. {string.Join("; ", wrong)}");
    }

    /// <summary>What an eye takes from a black-and-white map: how wide its water is, how broken by rock, which way its walls run, how it mirrors.</summary>
    static float[] Features(bool[] water)
    {
        var cells = Enumerable.Range(0, water.Length).Where(i => water[i]).ToArray();
        var far = FromRock(water.Select(w => w ? -1f : 1f).ToArray());
        var seen = new List<float>();
        // The share of water in places at least so wide.
        foreach (float r in new[] { 1.5f, 2.5f, 3.5f, 5f, 7f })
        {
            var core = FromRock(far.Select(d => d > r ? 1f : -1f).ToArray());
            seen.Add(cells.Count(i => core[i] <= r) / (float)cells.Length);
        }
        // Islands of rock (closed in by water), for so much water, and how large.
        var outside = Reached(water.Select(w => w ? 1f : -1f).ToArray(), 0);
        var island = water.Select((w, i) => !w && !outside[i] ? -1f : 1f).ToArray();
        int islands = 0, ground = island.Count(d => d < 0f);
        for (int i = 0; i < island.Length; i++)
        {
            if (island[i] >= 0f) continue;
            islands++;
            var one = Reached(island, i);
            for (int c = 0; c < one.Length; c++) if (one[c]) island[c] = 1f;
        }
        seen.Add(1000f * islands / cells.Length);
        seen.Add(ground / (float)cells.Length);
        // How much its walls agree on one direction, and on two at right angles.
        float Soft(int i) => (water[i - Width - 1] ? 1 : 0) + (water[i - Width] ? 2 : 0) + (water[i - Width + 1] ? 1 : 0) + (water[i - 1] ? 2 : 0) + (water[i] ? 4 : 0)
            + (water[i + 1] ? 2 : 0) + (water[i + Width - 1] ? 1 : 0) + (water[i + Width] ? 2 : 0) + (water[i + Width + 1] ? 1 : 0);
        Vector2 two = default, four = default;
        float all = 0f;
        for (int i = 2 * Width + 2; i < water.Length - 2 * Width - 2; i++)
        {
            float gx = Soft(i + 1) - Soft(i - 1), gy = Soft(i + Width) - Soft(i - Width), g = gx * gx + gy * gy;
            if (g == 0f) continue;
            float angle = MathF.Atan2(gy, gx);
            two += g * new Vector2(MathF.Cos(2f * angle), MathF.Sin(2f * angle));
            four += g * new Vector2(MathF.Cos(4f * angle), MathF.Sin(4f * angle));
            all += g;
        }
        seen.Add(two.Length() / all);
        seen.Add(four.Length() / all);
        // How well it mirrors, at the best axis through its middle.
        var middle = new Vector2((float)cells.Average(i => i % Width), (float)cells.Average(i => i / Width));
        seen.Add(Enumerable.Range(0, 36).Max(a =>
        {
            var axis = new Vector2(MathF.Cos(a * MathF.PI / 36f), MathF.Sin(a * MathF.PI / 36f));
            int same = cells.Count(i =>
            {
                var d = new Vector2(i % Width, i / Width) - middle;
                var m = middle + 2f * Vector2.Dot(d, axis) * axis - d;
                return m.X >= 0f && m.Y >= 0f && m.X < Width - 1 && m.Y < Height - 1 && water[Cell(m)];
            });
            return same / (float)cells.Length;
        }));
        return seen.ToArray();
    }

    /// <summary>The maps for the sheet: each as its size, its depth and its densities (written only when asked for).</summary>
    [Fact]
    public void Write_the_sheet_when_asked()
    {
        if (Environment.GetEnvironmentVariable("INKDEEP_MAP_SHEET") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        Parallel.ForEach(BiomeCatalog.BuiltIn.Definitions, biome =>
        {
            for (int n = 0; n < 8; n++)
            {
                // (Each seed at another depth round the one the biome likes.)
                int depth = Math.Clamp((int)MathF.Round(biome.PreferredDepth) + new[] { 0, 1, -1, 2, 0, 3, 1, 4 }[n], 1, 10);
                ulong seed = 1 + (ulong)n;
                using var file = new BinaryWriter(File.Create(Path.Combine(folder, $"{biome.Id}_{n}.map")));
                file.Write(Width); file.Write(Height); file.Write(depth); file.Write((int)seed);
                foreach (float d in Map(biome.Id, seed, depth)) file.Write(d);
                foreach (bool a in Of(seed, depth).Area) file.Write(a);
            }
        });
        // The game's own depths, as finished: four dives from top to bottom.
        Parallel.For(0, 40, i =>
        {
            var reef = FiniteReef.For((ulong)(1 + i / 10));
            int depth = 1 + i % 10;
            var here = Enumerable.Range(0, Width * Height).Where(c => Of(1 + (ulong)i / 10, depth).Area[c])
                .GroupBy(c => reef.Layout.DominantAt(new Vector2(c % Width + FiniteReef.MinCellX, c / Width + FiniteReef.MinCellZ) * ReefField.Cell, depth).Name)
                .OrderByDescending(g => g.Count()).Select(g => g.Key);
            using var file = new BinaryWriter(File.Create(Path.Combine(folder, $"reef_{i / 10}_{depth}.map")));
            file.Write(Width); file.Write(Height); file.Write(depth); file.Write(1 + i / 10);
            for (int c = 0; c < Width * Height; c++) file.Write(reef.Sample(c % Width + FiniteReef.MinCellX, c / Width + FiniteReef.MinCellZ, depth * ReefField.Steps));
            foreach (bool a in Of(1 + (ulong)i / 10, depth).Area) file.Write(a);
            file.Write(string.Join(" + ", here));
        });
    }

    static int Cell(Vector2 at) => (int)MathF.Round(at.Y) * Width + (int)MathF.Round(at.X);

    static bool[] Reached(float[] map, int from)
    {
        var seen = new bool[map.Length];
        var queue = new Queue<int>();
        if (map[from] < 0f) { seen[from] = true; queue.Enqueue(from); }
        while (queue.TryDequeue(out int c))
            foreach (int n in new[] { c - 1, c + 1, c - Width, c + Width })
                if (n >= 0 && n < map.Length && !seen[n] && map[n] < 0f) { seen[n] = true; queue.Enqueue(n); }
        return seen;
    }

    /// <summary>How far each cell of water is from rock (cells; steps of 1 and √2).</summary>
    static float[] FromRock(float[] map)
    {
        var far = map.Select(d => d < 0f ? 1e6f : 0f).ToArray();
        void Near(int i, int n, float step) => far[i] = MathF.Min(far[i], far[n] + step);
        for (int i = Width + 1; i < far.Length - Width - 1; i++) { Near(i, i - 1, 1f); Near(i, i - Width, 1f); Near(i, i - Width - 1, 1.4142f); Near(i, i - Width + 1, 1.4142f); }
        for (int i = far.Length - Width - 2; i > Width; i--) { Near(i, i + 1, 1f); Near(i, i + Width, 1f); Near(i, i + Width + 1, 1.4142f); Near(i, i + Width - 1, 1.4142f); }
        return far;
    }
}
