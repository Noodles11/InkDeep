using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>
/// (0.434.0) A funnel is a window on the depth below (DiveHint), and it never lies: all it shows is read again here from
/// that depth itself. INKDEEP_SEEDS=500 for the long run.
/// </summary>
public sealed class DiveHintTests
{
    [Fact]
    public void All_a_funnel_shows_is_so_on_the_depth_below()
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("INKDEEP_SEEDS"), out int asked) ? asked : 16;
        var wrong = new ConcurrentBag<string>();
        int rare = 0, nests = 0, all = 0;
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 3 / 4) }, i =>
        {
            ulong seed = 70_000 + (ulong)i;
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                int below = band + 1;
                foreach (var shaft in reef.DiveSites(band))
                {
                    void Check(bool so, string what) { if (!so) wrong.Add($"seed {seed} depth {band} at {shaft}: {what}"); }
                    var hint = reef.HintAt(band, shaft);
                    System.Threading.Interlocked.Increment(ref all);
                    bool finale = below == Crossover.FinalDepth;
                    Check(hint.Finale == finale, "the last arena");
                    if (finale)
                    {
                        Check(hint is { Animal: null, Throwers: false, Rare: null, NestNear: false, Danger: 1f }, "nothing but danger over the arena");
                        continue;
                    }
                    var biome = reef.BiomeBlendAt(shaft, below).Dominant;
                    Check(hint.BiomeId == biome.Id, "its biome");
                    // (What the game puts there: no animal that is kept out of it, no shoal.)
                    var animals = biome.Fauna.Where(f => !FaunaTuning.Dormant(f.Kind)).Select(f => f.Kind).ToList();
                    Check(hint.Animal is { } animal ? animals.Contains(animal) : animals.Count == 0, $"{hint.Animal} does not live in {biome.Id}");
                    float throwers = biome.Mobs.Where(m => m.Kind == MurkKind.Thrower).Sum(m => m.Weight);
                    Check(hint.Throwers == throwers > biome.Mobs.Sum(m => m.Weight) - throwers, "which murklings are the most there");
                    var near = reef.Places(below).Where(p => p.Kind is PoiKind.Nest or PoiKind.CrabDeal).Select(p => (p.At, What: $"{p.Kind}"))
                        .Concat(reef.BiomeLandmarks(below).Select(l => (l.At, What: $"{l.Definition.Kind}")))
                        .Where(s => Vector2.Distance(s.At, shaft) <= 45f).OrderBy(s => Vector2.Distance(s.At, shaft)).ToList();
                    Check(hint.NestNear == near.Any(n => n.What == "Nest"), "a nest near the landing");
                    Check((hint.Rare is null) == (near.Count == 0), "something rare, or nothing");
                    if (hint.Rare is { } sight && near.Count > 0)
                        Check(sight.At == near[0].At && $"{sight.Place}{sight.Landmark}" == near[0].What, "which rare thing");
                    float menace = (below - 1) / 9f;
                    Check(hint.Danger >= 0.6f * menace && hint.Danger <= 1f && (hint.NestNear ? hint.Danger > 0.6f * menace + 0.2f : hint.Danger <= 0.7f * menace), "how dangerous");
                    if (hint.Rare is not null) System.Threading.Interlocked.Increment(ref rare);
                    if (hint.NestNear) System.Threading.Interlocked.Increment(ref nests);
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count} wrong:\n" + string.Join("\n", wrong.Order().Take(20)));
        // Each worth looking for: neither always there nor never.
        Assert.InRange(rare / (float)all, 0.25f, 0.95f);
        Assert.InRange(nests / (float)all, 0.1f, 0.8f);
    }

    [Fact]
    public void The_rock_in_a_funnel_is_the_rock_she_lands_among()
    {
        for (ulong seed = 70_000; seed < 70_004; seed++)
        {
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.FinalDepth; band++)
            {
                var maps = reef.DiveSites(band).Select(s => (At: s, Rock: reef.RockBelow(band, s))).ToList();
                foreach (var (shaft, rock) in maps)
                {
                    int agree = 0, asked = 0;
                    for (int i = 0; i < rock.Length; i++)
                    {
                        var at = shaft + (new Vector2(i % DiveHint.Side + 0.5f, i / DiveHint.Side + 0.5f) / DiveHint.Side * 2f - Vector2.One) * DiveHint.Reach;
                        float truth = reef.Sample((int)MathF.Round(at.X / ReefField.Cell), (int)MathF.Round(at.Y / ReefField.Cell), (band + 1) * ReefField.Steps);
                        // (A hidden chamber stays hidden.)
                        if (reef.SecretAt(band + 1) is { } secret && Vector2.Distance(secret.Centre, at) < ReefSecret.Radius + 3f) continue;
                        // (Well inside rock or water: the rock's edge as drawn is smoother than the lattice.)
                        if (MathF.Abs(truth) < 1f || MathF.Abs(rock[i]) < 0.5f) continue;
                        asked++;
                        if (truth < 0f == rock[i] < 0f) agree++;
                    }
                    Assert.True(asked > 500 && agree > asked * 0.97f, $"seed {seed} depth {band} at {shaft}: {agree} of {asked}");
                    Assert.True(rock[DiveHint.Side * DiveHint.Side / 2 + DiveHint.Side / 2] < 0f, "she lands in water");
                }
                // Two funnels of one depth do not look alike.
                for (int a = 0; a < maps.Count; a++)
                for (int b = a + 1; b < maps.Count; b++)
                    Assert.True(maps[a].Rock.Zip(maps[b].Rock).Count(p => p.First < 0f != p.Second < 0f) > maps[a].Rock.Length / 20, $"seed {seed} depth {band}: two funnels alike");
            }
        }
    }
}
