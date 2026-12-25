using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>(0.432.0) What lies in the water near a place and tells her it is near (FiniteReef.Clues).</summary>
public class PlaceClueTests
{
    [Fact]
    public void Clues_lie_in_the_water_by_their_place_and_thicken_toward_it()
    {
        int near = 0, far = 0;
        foreach (ulong seed in new ulong[] { 90000, 90001, 90002 })
        {
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < InkDeep.Core.Run.Crossover.FinalDepth; band++)
            {
                var clues = reef.Clues(band);
                Assert.Equal(clues, reef.Clues(band));
                foreach (var place in reef.Places(band).Where(p => p.Kind is PoiKind.TreasureCave or PoiKind.Shop or PoiKind.Nest or PoiKind.CrabDeal))
                {
                    var own = clues.Where(c => c.Place == place.Kind).ToList();
                    Assert.True(own.Count >= 5, $"seed {seed} depth {band}: {own.Count} clues of {place.Kind}");
                    foreach (var clue in own)
                    {
                        float off = Vector2.Distance(clue.At, place.At);
                        // (A shop's lie before its tunnel, however long that is.)
                        Assert.InRange(off, place.Radius, FiniteReef.ClueReach + 3f + (place.Kind == PoiKind.Shop ? 20f : 0f));
                        if (off < 0.6f * FiniteReef.ClueReach) near++;
                        else if (place.Kind != PoiKind.Shop) far++;
                        var cell = clue.At / ReefField.Cell;
                        Assert.True(reef.Sample((long)System.MathF.Round(cell.X), (long)System.MathF.Round(cell.Y), band * ReefField.Steps) < 0f);
                    }
                }
                Assert.DoesNotContain(clues, c => c.Place is PoiKind.Secret or PoiKind.Relic or PoiKind.ShellCache);
            }
        }
        Assert.True(near > far, $"{near} near, {far} far");
    }
}
