using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using Xunit;

namespace OctoShoots.Core.Tests;

public class ReefPlacesTests
{
    const ulong Seed = 0xC1E3;
    const long Reef = 4242;
    const int Slice = 0;
    static readonly double Cutoff = ReefField.Cutoff(ReefField.Calibration(Reef), 0.34);

    static ReefPlaces New() => new(Seed, Reef, Slice, Cutoff);

    [Fact]
    public void Places_are_36m_apart_and_deterministic()
    {
        var all = New().In(new Vector2(-500f), new Vector2(500f));
        Assert.NotEmpty(all);
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                Assert.True(Vector2.Distance(all[i].At, all[j].At) >= 36f, $"{all[i]} and {all[j]}");

        // Region by region, in reverse, from a fresh instance: the same places.
        var fresh = New();
        var reverse = new List<ReefPlace>();
        for (int z = 6; z >= -7; z--)
            for (int x = 6; x >= -7; x--)
                reverse.AddRange(fresh.In(new Vector2(x, z) * 72f, new Vector2(x + 1, z + 1) * 72f));
        var inSquare = reverse.Where(p => p.At.X is >= -500f and < 500f && p.At.Y is >= -500f and < 500f);
        Assert.Equal(Key(all), Key(inSquare));
    }

    static string Key(IEnumerable<ReefPlace> places) => string.Join(";", places.Select(p => p.ToString()).OrderBy(s => s));

    [Fact]
    public void Places_sit_in_reachable_water()
    {
        var places = New();
        var all = places.In(new Vector2(-400f), new Vector2(400f));
        Assert.NotEmpty(all);
        foreach (var p in all)
        {
            long x = (long)Math.Floor(p.At.X / ReefField.Cell), z = (long)Math.Floor(p.At.Y / ReefField.Cell);
            var nudges = places.Nudges(x - 12, z - 12, 1);
            Assert.True(ReefField.Sample(x, z, Slice * ReefField.Steps, Reef, Cutoff, nudges) < -0.139f, $"{p} not water");
            float Raw(long i, long k, int s) => (float)(ReefField.Density(i, k, s * ReefField.Steps, Reef) - Cutoff);
            bool Water(long i, long k) => Raw(i, k, Slice) < 0f;
            var r = ReefReach.Nearest(p.At, Water, (i, k) => Water(i, k) && Raw(i, k, Slice + 1) < -0.05f
                && Water(i + 1, k) && Water(i - 1, k) && Water(i, k + 1) && Water(i, k - 1) && Water(i + 1, k + 1), 24);
            Assert.NotNull(r);
            Assert.True(Vector2.Distance(r.Value, p.At) <= 2f, $"{p} reaches {r}");
        }
    }

    [Fact]
    public void Arena_IsSeededBySliceAndReef()
    {
        var a = new ReefPlaces(1, Reef, Slice, Cutoff).Arena;
        Assert.NotNull(a);
        Assert.Equal(a, new ReefPlaces(0xBEEF, Reef, Slice, Cutoff).Arena);
        Assert.Equal(a, ReefPlaces.ArenaOf(Reef, Slice, Cutoff));
        Assert.NotEqual(a, ReefPlaces.ArenaOf(Reef, Slice + 1, Cutoff));
        Assert.Null(new ReefPlaces(1, Reef, Slice, Cutoff, arena: false).Arena);
        Assert.InRange(a!.At.Length(), 70f, 130f);
    }

    [Fact]
    public void Arena_ShapedByNudges()
    {
        for (int slice = 0; slice < 4; slice++)
        {
            var places = new ReefPlaces(Seed, Reef, slice, Cutoff);
            var a = places.Arena!;
            float At(Vector2 p)
            {
                long x = (long)Math.Floor(p.X / ReefField.Cell), z = (long)Math.Floor(p.Y / ReefField.Cell);
                return ReefField.Sample(x, z, (long)slice * ReefField.Steps, Reef, Cutoff, places.Nudges(x - 12, z - 12, 1));
            }
            Assert.True(At(a.At) < 0f, $"slice {slice}: centre {At(a.At)}");
            float ring = a.Radius + ReefPlaces.RingWidth / 2f;
            // (Every 1.5 m round the ring's line: no way through it but the door.)
            for (int k = 0; k < 96; k++)
            {
                float t = k * MathF.Tau / 96f;
                var dir = new Vector2(MathF.Cos(t), MathF.Sin(t));
                Assert.True(At(a.At + dir * 0.8f * a.Radius) < 0f, $"slice {slice}: {dir} at 0.8 R is rock");
                // (Off the door's arc, half the door and the rock's spill either side.)
                if (Vector2.Dot(dir, a.Door) > 0f && MathF.Abs(dir.X * a.Door.Y - dir.Y * a.Door.X) * ring < CaveLayout.ArenaDoor / 2f + 8f) continue;
                Assert.True(At(a.At + dir * ring) > 0f, $"slice {slice}: {dir} on the ring is water");
            }
            Assert.True(At(a.At + a.Door * ring) < 0f, $"slice {slice}: the door is rock");
        }
    }

    [Fact]
    public void Arena_SealLeavesNoGapAtTheDoorsSides()
    {
        foreach (long reef in new long[] { Reef, 77, 9001 })
        {
            double cutoff = ReefField.Cutoff(ReefField.Calibration(reef), 0.34);
            for (int slice = 0; slice < 16; slice++)
            {
                var places = new ReefPlaces(Seed, reef, slice, cutoff);
                var a = places.Arena!;
                var seal = ReefPlaces.SealOf(a);
                Assert.Equal(ReefPlaces.SealHalf, seal.Radius);
                var across = new Vector2(-a.Door.Y, a.Door.X);
                float pad = seal.Radius + LevelValidator.BodyRadius;
                // (Round the ring's line either side of the door, past the seal and her body: rock.)
                float line = a.Radius + ReefPlaces.RingWidth / 2f;
                for (float t = pad; t <= pad + 6f; t += 0.5f)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float s = t / line;
                        var p = a.At + (a.Door * MathF.Sqrt(1f - s * s) + across * side * s) * line;
                        long x = (long)Math.Floor(p.X / ReefField.Cell), z = (long)Math.Floor(p.Y / ReefField.Cell);
                        float d = ReefField.Sample(x, z, (long)slice * ReefField.Steps, reef, cutoff, places.Nudges(x - 12, z - 12, 1));
                        Assert.True(d > 0f, $"reef {reef} slice {slice}: water {d} at {side * t} m beside the seal");
                    }
            }
        }
    }

    [Fact]
    public void Arena_OutsideReachesDiveableWater()
    {
        foreach (long reef in new long[] { Reef, 77, 9001 })
        for (int slice = 0; slice < 6; slice++)
        {
            double cutoff = ReefField.Cutoff(ReefField.Calibration(reef), 0.34);
            var a = ReefPlaces.ArenaOf(reef, slice, cutoff);
            Assert.Equal(a.At, new Vector2(MathF.Round(a.At.X / ReefField.Cell), MathF.Round(a.At.Y / ReefField.Cell)) * ReefField.Cell);
            var r = ReefPlaces.Reachable(a.Outside, reef, slice, cutoff, 4, arena: a);
            Assert.NotNull(r);
            Assert.True(Vector2.Distance(a.Outside, a.At) > a.Radius + ReefPlaces.RingWidth, $"slice {slice}: {a.Outside} inside the ring");
            Assert.True(Vector2.Distance(r!.Value, a.At) > a.Radius + ReefPlaces.RingWidth);
        }
    }

    [Fact]
    public void Places_KeepOffArena()
    {
        for (ulong s = 1; s <= 3; s++)
        {
            var places = new ReefPlaces(s * 7919, Reef, Slice, Cutoff);
            var a = places.Arena!;
            foreach (var p in places.In(new Vector2(-400f), new Vector2(400f)))
                Assert.True(Vector2.Distance(p.At, a.At) >= ReefPlaces.Apart + a.Radius + ReefPlaces.RingWidth, $"{p} near the arena at {a.At}");
        }
    }

    [Fact]
    public void Every_kind_appears_near_its_share()
    {
        const float Half = 750f;
        var all = New().In(new Vector2(-Half), new Vector2(Half));
        float regions = 4f * Half * Half / (ReefPlaces.Region * ReefPlaces.Region);
        foreach (var rule in OpenSea.PlaceRules)
        {
            float expected = regions * 4f / rule.OnceIn;
            int count = all.Count(p => p.Kind == rule.Kind);
            Assert.True(count >= 0.25f * expected && count <= 2f * expected, $"{rule.Kind}: {count}, unspaced {expected:0}");
        }
        Assert.Contains(all, p => all.Any(o => o != p && Math.Floor(o.At.X / ReefPlaces.Region) == Math.Floor(p.At.X / ReefPlaces.Region)
            && Math.Floor(o.At.Y / ReefPlaces.Region) == Math.Floor(p.At.Y / ReefPlaces.Region)));
        Assert.All(all, p => Assert.True(p.At.Length() >= 54f, $"{p} too near the origin"));
    }
}
