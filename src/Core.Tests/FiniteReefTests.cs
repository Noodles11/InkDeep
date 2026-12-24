using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

public sealed class FiniteReefTests
{
    const int Steps = ReefField.Steps;
    static readonly (int X, int Z)[] Cardinal = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    [Theory]
    [InlineData(0L)]
    [InlineData(17L)]
    [InlineData(4321L)]
    [InlineData(21555082L)]
    [InlineData(59862L)]
    // The reef prototype (the crossover's rock, the plan cut into it) keeps every rule of the plan.
    [InlineData(0L, true)]
    [InlineData(4321L, true)]
    [InlineData(59862L, true)]
    public void TheRunNarrowsAndAllSwimPlanesLeadToTheBoss(long seed, bool crossoverRock = false)
    {
        var reef = FiniteReef.For((ulong)seed, crossoverRock: crossoverRock);
        int previousArea = int.MaxValue;
        int chambers = 0;
        var biomes = new HashSet<Biome>();
        for (int band = 1; band <= Crossover.FinalDepth; band++)
        {
            int height = band * Steps;
            (int sx, int sz) = Cells(reef.Start(band));
            Assert.True(reef.Sample(sx, sz, height) < 0f, $"Depth {band} starts in water.");
            var wet = Flood(reef, (sx, sz), height);
            var secret = reef.SecretAt(band);
            int area = 0, isolated = 0;
            for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
            for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
            {
                if (reef.Contains(x, z, height)) area++;
                if (reef.Sample(x, z, height) >= 0f) continue;
                var at = new Vector2(x, z) * ReefField.Cell;
                biomes.Add(reef.BiomeAt(at, band));
                if (wet.Contains((x, z))) continue;
                Assert.True(secret?.Contains(at) == true, $"Unreachable water at {at}, depth {band}.");
                Assert.True(reef.Sample(x, z, height - 1) > 0f);
                isolated++;
            }
            // (A hidden room's floor shades a little of the depth below.)
            Assert.InRange(reef.SkyShare(band), FiniteReef.SkyTarget(band) - 0.03f, FiniteReef.SkyTarget(band) + 0.012f);
            foreach (var (x, z) in wet)
            {
                // (A chamber's roofed pocket, joined through its seal since 0.263.0, is not the sky's.)
                if (secret?.Reserves(new Vector2(x, z) * ReefField.Cell) == true || secret?.InSeal(new Vector2(x, z) * ReefField.Cell) == true) continue;
                // Under the sky nothing hangs over her, up to the depth above; elsewhere rock does, but in the shafts.
                bool openOver = Enumerable.Range(1, Steps - 1).All(up => height - up < FiniteReef.MinSampleDepth || reef.Sample(x, z, height - up) < 0f);
                bool sky = reef.SkyAt(new Vector2(x, z) * ReefField.Cell, band) >= 0.5f;
                bool shaft = band > 1 && reef.DiveSites(band - 1).Any(s => Vector2.Distance(s, new Vector2(x, z) * ReefField.Cell) < 7.5f);
                Assert.True(sky ? openOver : !openOver || shaft, $"Depth {band} at {(x, z)}: sky {sky}, open over it {openOver}.");
            }
            Assert.True(area < previousArea, $"The footprint shrinks at depth {band}.");
            previousArea = area;
            var places = reef.Places(band);
            foreach (var place in places.Where(p => p.Kind != PoiKind.Secret)) Assert.Contains(Cells(place.At), wet);
            if (secret is not null)
            {
                chambers++;
                Assert.Equal(0, isolated);
                Assert.Contains(Cells(secret.Outside), wet);
                // (0.263.0) Its seal is carved through, so the pocket is joined to the reef's water, but hidden: the rock
                // shown in it till it is opened.
                Assert.Contains(Cells(secret.Centre), wet);
                var (lx, lz) = Cells(secret.Outside + secret.Inward * ReefField.Cell);
                Assert.True(reef.Sample(lx, lz, height) < 0f);
                Assert.True(reef.VisiblePlaneSample(lx, lz, band, secretFound: false) > 0f);
                var (rx, rz) = Cells(secret.Centre);
                Assert.True(reef.VisiblePlaneSample(rx, rz, band, secretFound: false) > 0f);
                Assert.Equal(reef.Sample(rx, rz, height), reef.VisiblePlaneSample(rx, rz, band, secretFound: true));
                Assert.Equal(secret.Centre, Assert.Single(places, p => p.Kind == PoiKind.Secret).At);
            }

            var dives = reef.DiveSites(band);
            if (band == Crossover.FinalDepth)
            {
                Assert.Empty(dives);
                Assert.All(places, p => Assert.Equal(PoiKind.Secret, p.Kind));
                Assert.Contains(Cells(reef.Boss), wet);
                float screens = wet.Count * ReefField.Cell * ReefField.Cell / (48f * 32f);
                Assert.InRange(screens, 2.4f, 3.7f);
                continue;
            }

            Assert.InRange(dives.Count, 2, 3);
            for (int i = 0; i < dives.Count; i++)
            for (int j = i + 1; j < dives.Count; j++)
                Assert.True(Vector2.Distance(dives[i], dives[j]) >= PlaceRules.SameKindApart);
            Assert.True(places.Any(p => p.Kind == PoiKind.Shop && p.Facing is not null), $"Depth {band} has a carved shop.");
            Assert.Single(places, p => p.Kind == PoiKind.Shop);
            Assert.True(places.Any(p => p.Kind == PoiKind.TreasureCave && p.Facing is not null), $"Depth {band} has a carved clam shelf.");
            foreach (var site in dives)
            {
                (int x, int z) shaft = Cells(site);
                Assert.Contains(shaft, wet);
                for (int y = height; y <= height + Steps; y++)
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    Assert.True(reef.Sample(shaft.x + dx, shaft.z + dz, y) < 0f,
                        $"Shaft at {site} stays clear through depth {band}.");
            }
        }
        Assert.True(chambers > 0);
        Assert.True(biomes.Count >= 5);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(4321L)]
    [InlineData(59862L)]
    [InlineData(1L << 30)]
    // (0.267.0) A clam carved into a pocket of the rock lay under its roof and her plane's rock cap: out of sight.
    public void TheClamStandsInOpenWaterAgainstTheRockOnAShelf(long seed)
    {
        var reef = FiniteReef.For((ulong)seed);
        for (int band = 1; band < Crossover.FinalDepth; band++)
        {
            int y = band * Steps;
            var place = Assert.Single(reef.Places(band), p => p.Kind == PoiKind.TreasureCave);
            var facing = Assert.NotNull(place.Facing);
            var at = place.At / ReefField.Cell;
            var side = new Vector2(-facing.Y, facing.X);
            bool Water(Vector2 c) => reef.Sample((long)MathF.Round(c.X), (long)MathF.Round(c.Y), y) < 0f;
            string where = $"depth {band} at {place.At}";
            // Its own place and the water before it and to both sides are open: not a pocket.
            Assert.True(Water(at) && Water(at + facing * 2f) && Water(at + facing * 3f), $"{where}: open before it");
            Assert.True(Water(at + side * 2f) || Water(at - side * 2f), $"{where}: open along the wall");
            // Rock behind it within two cells (4 m): it stands against the wall, half a clam off it.
            Assert.False(Water(at - facing * 2f), $"{where}: against the rock");
            // And a shelf of rock right under it, at the step below her plane.
            Assert.True(reef.Sample((long)MathF.Round(at.X), (long)MathF.Round(at.Y), y + 1) > 0f, $"{where}: on a shelf");
        }
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(4321L)]
    [InlineData(59862L)]
    [InlineData(1L << 30)]
    // (0.292.0) The shop is a round chamber deep in the rock, reached only by a very narrow tunnel from the sea.
    public void TheShopIsARoundChamberInTheRockAtTheEndOfANarrowTunnel(long seed)
    {
        var reef = FiniteReef.For((ulong)seed);
        int chambers = 0;
        for (int band = 1; band < Crossover.FinalDepth; band++)
        {
            int y = band * Steps;
            var place = Assert.Single(reef.Places(band), p => p.Kind == PoiKind.Shop);
            // (The rare alcove, where no tunnel fits, is 7.2 or 5.7 m.)
            if (MathF.Abs(place.Radius - 6f) > 0.01f && MathF.Abs(place.Radius - 5f) > 0.01f) continue;
            chambers++;
            var facing = Assert.NotNull(place.Facing);
            var at = place.At / ReefField.Cell;
            float radius = place.Radius / ReefField.Cell;
            var side = new Vector2(-facing.Y, facing.X);
            float Density(Vector2 c) => reef.Sample((long)MathF.Round(c.X), (long)MathF.Round(c.Y), y);
            string where = $"depth {band} at {place.At}";
            // Round: open water to within a cell of its rim all round; rock a cell past it but at its tunnel.
            for (int i = 0; i < 24; i++)
            {
                float a = i * MathF.Tau / 24f;
                var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
                Assert.True(Density(at + way * (radius - 1f)) < 0f, $"{where}: open at {a:0.00}");
                if (Vector2.Dot(way, facing) < 0.8f) Assert.True(Density(at + way * (radius + 1f)) > 0f, $"{where}: walled at {a:0.00}");
            }
            // Its tunnel: water out along its line, rock a cell to each side, two cells of it at least, to the sea.
            int narrow = 0;
            var cell = at + facing * MathF.Ceiling(radius);
            for (; narrow < 12 && Density(cell + side) > 0f && Density(cell - side) > 0f; narrow++, cell += facing)
                Assert.True(Density(cell) < 0f, $"{where}: the tunnel is open {narrow} cells out");
            Assert.True(narrow >= 2, $"{where}: a tunnel {narrow} cells long");
            Assert.True(Density(cell) < 0f, $"{where}: the tunnel opens on the sea");
        }
        Assert.True(chambers >= 7, $"{chambers} chambers");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RockReservesTheOuterShellAcrossAllSlices(bool crossoverRock)
    {
        var reef = FiniteReef.For(0x5EAUL, crossoverRock: crossoverRock);
        for (int y = FiniteReef.MinSampleDepth; y <= FiniteReef.MaxSampleDepth; y++)
        for (int z = FiniteReef.MinCellZ; z <= FiniteReef.MaxCellZ; z++)
        for (int x = FiniteReef.MinCellX; x <= FiniteReef.MaxCellX; x++)
        {
            if (reef.Sample(x, z, y) >= 0f) continue;
            Assert.True(y < FiniteReef.MaxSampleDepth);
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                if (y + dy >= FiniteReef.MinSampleDepth && !reef.Contains(x + dx, z + dz, y + dy))
                    Assert.Fail($"Water at {(x, z, y)} opens through the shell.");
        }
        Assert.True(reef.Sample(1000L, 0L, Steps) > 0f);
        Assert.True(reef.Sample(long.MaxValue, long.MaxValue, long.MaxValue) > 0f);
    }

    [Fact]
    public void SeedReplaysAfterItsCachedVolumeIsEvicted()
    {
        const ulong Seed = 0x311C1UL;
        var before = FiniteReef.For(Seed);
        // (Tests run side by side and share the cache: another may push it out between two calls, but not every time.)
        Assert.True(Enumerable.Range(0, 20).Any(_ => ReferenceEquals(FiniteReef.For(Seed), FiniteReef.For(Seed))));
        for (ulong i = 0; i < 5; i++) _ = FiniteReef.For(Seed + i + 1);
        var replay = FiniteReef.For(Seed);
        Assert.NotSame(before, replay);
        Assert.Equal(before.DiveSites(1), replay.DiveSites(1));
        var different = FiniteReef.For(Seed + 6);
        bool differentSample = false;
        for (int y = FiniteReef.MinSampleDepth; y <= FiniteReef.MaxSampleDepth; y += 2)
        for (int z = -44; z <= 44; z += 4)
        for (int x = -64; x <= 64; x += 4)
        {
            float value = before.Sample(x, z, y);
            Assert.Equal(value, replay.Sample(x, z, y));
            differentSample |= different.Sample(x, z, y) != value;
        }
        Assert.True(differentSample);
    }

    static (int, int) Cells(Vector2 at) => ((int)(at.X / ReefField.Cell), (int)(at.Y / ReefField.Cell));

    static HashSet<(int X, int Z)> Flood(FiniteReef reef, (int X, int Z) start, int depth)
    {
        var found = new HashSet<(int, int)> { start };
        var queue = new Queue<(int X, int Z)>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var at))
        {
            foreach (var (dx, dz) in Cardinal)
            {
                var next = (at.X + dx, at.Z + dz);
                if (reef.Sample(next.Item1, next.Item2, depth) < 0f && found.Add(next))
                    queue.Enqueue(next);
            }
        }
        return found;
    }
}
