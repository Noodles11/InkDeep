using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>The reef's rock is a hard wall to her, exactly where its line is drawn (0.408.0).</summary>
public class RockEdgeTests
{
    const ulong Seed = 4321;
    const float Size = 300f;

    static (PlaneWorld World, FiniteReef Reef, int Depth) Reef(int depth, float hp = 150f)
    {
        var finite = FiniteReef.For(Seed);
        var origin = new Vector2(-Size / 2f);
        var map = new LevelMap((int)Size) { Seed = Seed, Id = Crossover.AtDepth(depth), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = finite.Start(depth) - origin, Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = finite.Start(depth) - origin, Radius = 2f });
        new OpenSea(Seed, Biomes.Of(Crossover.AtDepth(depth)), reef: Seed, slice: depth, finite: finite).Fill(map, origin);
        var world = new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            OpenSea = true, Adventure = true, InkMurklings = false, LumenGrowth = true, BeamOnly = true, Glow = false, LumenSize = true,
        });
        world.Player.Hp = hp;
        return (world, finite, depth);
    }

    /// <summary>How near the drawn line comes to her middle (Reach: none within it).</summary>
    static float ToLine(PlaneWorld w, FiniteReef reef, int depth, float reach)
    {
        for (float r = 0.05f; r < reach; r += 0.05f)
            for (int k = 0; k < 32; k++)
            {
                float a = k * MathF.Tau / 32f;
                var at = w.Player.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                if (reef.Contour(depth).At(at + w.Map.SeaOrigin, w.Map.SecretFound) >= 0f) return r;
            }
        return reach;
    }

    [Theory]
    [InlineData(150f)]
    [InlineData(300f)]
    public void Swimming_into_the_rock_her_bell_stops_at_its_drawn_line(float hp)
    {
        int met = 0;
        for (int k = 0; k < 16; k++)
        {
            var (w, reef, depth) = Reef(3, hp);
            float a = k * MathF.Tau / 16f;
            var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
            for (int i = 0; i < 60 * 8; i++)
            {
                w.Player.Hp = hp;
                w.Step(new PlaneInput { Move = way, Dash = i % 90 == 0 });
                Assert.True(w.HerFits(w.Player.Position), $"in the rock at {w.Player.Position}");
                if (!w.Squeezed(w.Player.Position))
                    Assert.True(ToLine(w, reef, depth, w.Bell) > w.Bell - 0.1f, $"her bell over the line at {w.Player.Position}");
            }
            // (Held against it: no unseen wall in front of it either.)
            if (w.HerFits(w.Player.Position + way * 0.15f)) continue;
            met++;
            Assert.True(ToLine(w, reef, depth, 2f) < w.Bell + 0.2f, $"stopped {ToLine(w, reef, depth, 2f)} m short of the line");
        }
        Assert.True(met > 6, $"only {met} ways met rock");
    }

    [Theory]
    [InlineData(1, 150f)]
    [InlineData(5, 150f)]
    [InlineData(5, 300f)]
    [InlineData(7, 900f)]
    public void However_large_she_can_still_swim_to_all_the_reefs_water(int depth, float hp)
    {
        var (w, reef, _) = Reef(depth, hp);
        const int S = 4, N = (int)Size * S;
        Vector2 At(int i) => new Vector2(i % N + 0.5f, i / N + 0.5f) / S;
        bool[] Flood(Func<Vector2, bool> fits)
        {
            var open = new bool[N * N];
            System.Threading.Tasks.Parallel.For(0, N * N, i => open[i] = fits(At(i)));
            var seen = new bool[N * N];
            var queue = new Queue<int>();
            var start = w.Map.Start.Position * S;
            int from = (int)start.Y * N + (int)start.X;
            seen[from] = true;
            queue.Enqueue(from);
            while (queue.TryDequeue(out int i))
                foreach (int d in new[] { 1, -1, N, -N })
                    if (i + d >= 0 && i + d < open.Length && open[i + d] && !seen[i + d]) { seen[i + d] = true; queue.Enqueue(i + d); }
            return seen;
        }
        var hers = Flood(w.HerFits);
        var small = Flood(p => w.Clear(p, 0.35f));
        int cut = 0, all = 0;
        for (int i = 0; i < small.Length; i++)
            if (small[i] && w.HerFits(At(i))) { all++; if (!hers[i]) cut++; }
        Assert.True(cut <= all / 1000, $"{cut} of {all} spots she fits in are cut off from her");
    }

    [Fact]
    public void A_dash_does_not_take_her_through_the_rock()
    {
        var (w, _, _) = Reef(3);
        var rng = new Rng(5);
        var way = Vector2.UnitX;
        for (int i = 0; i < 60 * 60; i++)
        {
            if (i % 40 == 0) { float a = rng.Range(0f, MathF.Tau); way = new Vector2(MathF.Cos(a), MathF.Sin(a)); }
            var was = w.Player.Position;
            w.Player.Hp = 150f;
            w.Step(new PlaneInput { Move = way, Dash = true });
            for (float t = 0f; t <= 1f; t += 0.1f) Assert.True(w.Map.IsOpen(Vector2.Lerp(was, w.Player.Position, t)), $"through rock at {w.Player.Position}");
        }
    }
}
