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
        foreach (var p in all.Append(places.Lair))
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
    public void Lair_is_about_90m_out()
    {
        for (ulong s = 1; s <= 20; s++)
        {
            var lair = new ReefPlaces(s * 7919, Reef, Slice, Cutoff).Lair;
            Assert.InRange(lair.At.Length(), 70f, 130f);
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
