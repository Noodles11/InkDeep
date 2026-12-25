using System;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>Each biome plays by a rule of its own (BIOMES.md "How each one plays", PlaneBiomeRules.cs).</summary>
public class BiomeRuleTests
{
    const int Size = 80;

    static PlaneWorld Open(Biome biome, Func<Vector2, bool>? rock = null, bool shots = false)
    {
        var map = new LevelMap(Size) { Templated = true, Biome = biome, Seed = 11 };
        for (int z = 0; z < map.Samples; z++)
        for (int x = 0; x < map.Samples; x++)
            map[x, z] = rock?.Invoke(new Vector2(x, z) * ((float)Size / (map.Samples - 1))) == true ? 1f : -2f;
        var start = new Vector2(Size / 2f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = start });
        return new PlaneWorld(map, new Tuning(), options: new PlaneOptions
        {
            Adventure = true, OpenSea = true, InkMurklings = false, Specks = false, Shots = shots, Gun = shots, FastShots = shots, Optics = true,
            Glow = false, BeamOnly = true, RubyMurklings = true, BeamBurn = 0f, Hunters = true,
        });
    }

    static Vector2 Spot(PlaneWorld w, bool kelp)
    {
        for (float z = 20f; z < Size - 20f; z++)
        for (float x = 20f; x < Size - 20f; x++)
        {
            var at = new Vector2(x, z);
            // (Well inside the one or the other.)
            if (Enumerable.Range(0, 8).All(i => w.InKelp(at + 2f * new Vector2(MathF.Cos(i * MathF.Tau / 8f), MathF.Sin(i * MathF.Tau / 8f))) == kelp)) return at;
        }
        throw new InvalidOperationException($"No {(kelp ? "grove" : "clearing")}.");
    }

    static Murkling Beside(PlaneWorld w, float distance, bool woken, bool hunter = true)
    {
        var m = new Murkling { Position = w.Player.Position + Vector2.UnitX * distance, Bud = 0f, Hunter = hunter, Full = 0.8f };
        w.Murklings.Add(m);
        var (her, its) = (w.Player.Position, m.Position);
        for (int i = 0; woken && i < PlaneWorld.MurklingWakeTicks + 2 && !m.Activated; i++)
        {
            Stand(w, her);
            m.Position = its;
            w.Step(new PlaneInput { Beam = true, Aim = Vector2.UnitX });
        }
        Assert.Equal(woken, m.Activated);
        return m;
    }

    static void Stand(PlaneWorld w, Vector2 at) => (w.Player.Position, w.Player.PrevPosition, w.Player.Velocity) = (at, at, Vector2.Zero);

    /// <summary>Both held where they are for a time.</summary>
    static void Hold(PlaneWorld w, Murkling m, float seconds, PlaneInput input = default)
    {
        Vector2 her = w.Player.Position, its = m.Position;
        for (int i = 0; i < seconds * PlaneWorld.TickRate; i++)
        {
            Stand(w, her);
            m.Position = its;
            m.Shaken = 1f;
            w.Step(input);
        }
    }

    [Theory]
    [InlineData(true, 7f, false, false)] // Dark among the kelp: lost.
    [InlineData(false, 7f, false, true)] // Dark in a clearing: hunted still.
    [InlineData(true, 7f, true, true)] // Her light on among the kelp: seen.
    [InlineData(true, 2f, false, true)] // Beside her it does not lose her.
    public void Hunters_lose_her_where_she_is_dark_among_the_kelp(bool kelp, float distance, bool light, bool awake)
    {
        var w = Open(Biome.KelpForest);
        Stand(w, Spot(w, kelp));
        var m = Beside(w, distance, woken: true);
        Hold(w, m, HabitatTuning.KelpLose + 0.5f, new PlaneInput { Beam = light, Aim = -Vector2.UnitX });
        Assert.Equal(kelp && !light, w.DarkInKelp);
        Assert.Equal(awake, m.Activated);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void A_murkling_in_the_kelp_lies_in_wait_for_her_light(bool kelp, bool light, bool wakes)
    {
        var w = Open(Biome.KelpForest);
        Stand(w, Spot(w, kelp));
        var m = Beside(w, HabitatTuning.KelpAmbush - 0.5f, woken: false);
        // (Her beam points away from it: it is not lit.)
        Hold(w, m, 0.5f, new PlaneInput { Beam = light, Aim = -Vector2.UnitX });
        Assert.Equal(wakes, m.Activated);
    }

    [Theory]
    [InlineData(Biome.Shipwreck, 1f, 1f)]
    [InlineData(Biome.SunlitReef, 0f, 0.4f)]
    public void Her_shots_first_meeting_with_a_wreck_s_iron_is_a_bounce(Biome biome, float least, float most)
    {
        var w = Open(biome, at => at.X > 46f, shots: true);
        // (Each shot flies five metres to the wall; one that bounced is counted once, one drunk by the rock is gone there.)
        var flying = new System.Collections.Generic.HashSet<PlaneShot>();
        var bounced = new System.Collections.Generic.HashSet<PlaneShot>();
        int gone = 0;
        for (int i = 0; i < 12 * PlaneWorld.TickRate; i++)
        {
            Stand(w, new Vector2(41f, 40f));
            w.Step(new PlaneInput { Aim = Vector2.UnitX, Fire = true, Beam = true });
            foreach (var s in w.Shots.Where(s => s.FromPlayer))
            {
                flying.Add(s);
                if (s.Velocity.X < 0f) bounced.Add(s);
            }
            gone += flying.RemoveWhere(s => !w.Shots.Contains(s) && !bounced.Contains(s));
        }
        int met = bounced.Count + gone;
        Assert.True(met > 8, $"{met} shots met the wall");
        Assert.InRange(bounced.Count / (float)met, least, most);
    }

    [Fact]
    public void Lit_spores_open_and_slow_whatever_is_in_the_cloud_her_too()
    {
        var w = Open(Biome.AlienWreckage);
        var puff = new SporePuff { Position = w.Player.Position + Vector2.UnitX * 4f };
        w.Spores.Add(puff);
        var m = new Murkling { Position = puff.Position + Vector2.UnitY * 1.5f, Bud = 0f };
        w.Murklings.Add(m);
        float free = w.MurkSwimSpeed(m);
        w.Step(new PlaneInput { Aim = Vector2.UnitX });
        Assert.False(puff.Open);
        for (int i = 0; i < 2 * PlaneWorld.TickRate && !puff.Open; i++) w.Step(new PlaneInput { Aim = Vector2.UnitX, Beam = true });
        Assert.True(puff.Open);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.SporeBloomReleased);
        Assert.InRange(w.MurkSwimSpeed(m) / free, 0.3f, 0.6f);
        Assert.False(w.Player.SlowTimer > 0f);
        Stand(w, puff.Position);
        w.Step(default);
        Assert.True(w.Player.SlowTimer > 0f);
        // It closes, rests, and can open again.
        for (int i = 0; i < (HabitatTuning.CloudTime + HabitatTuning.CloudRest + 0.5f) * PlaneWorld.TickRate; i++) w.Step(default);
        Assert.False(puff.Open);
        Assert.Equal(0f, puff.Rest);
    }

    /// <summary>The first seed's reef with a depth of this biome, and that depth.</summary>
    static (FiniteReef Reef, int Band) With(Biome biome, int from = 1)
    {
        for (ulong seed = 40; seed < 72; seed++)
        {
            var reef = FiniteReef.For(seed);
            for (int band = from; band < Crossover.ApproachDepth; band++)
                if (reef.BiomeAt(reef.Start(band), band) == biome) return (reef, band);
        }
        throw new InvalidOperationException($"No reef of the {biome}.");
    }

    /// <summary>(0.434.0) A funnel is a window on the depth below: nothing loose lies in its mouth.</summary>
    [Fact]
    public void Nothing_loose_drifts_over_a_way_down()
    {
        int seen = 0;
        for (ulong seed = 60; seed < 64; seed++)
        {
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.ApproachDepth; band += 2)
                foreach (var shaft in reef.DiveSites(band))
                {
                    var w = On(reef, band, seed);
                    // (A few tiles about it, each laid as if anew.)
                    var middle = shaft - w.Map.SeaOrigin;
                    for (int i = 0; i < 6; i++)
                    {
                        var min = middle - new Vector2(ReefField.Tile / 2f) + new Vector2(i % 3 - 1, i / 3);
                        w.AddSeaLife(min, min + new Vector2(ReefField.Tile), shaft + new Vector2(1000f * i, 0f), null);
                    }
                    var loose = w.Pockets.Select(p => (What: $"{p.Kind}", At: p.Centre)).Concat(w.OpticWalls.Select(o => (What: "pane", At: o.Centre)))
                        .Concat(w.Fauna.Select(f => (What: $"{f.Kind}", At: f.Home))).ToList();
                    seen += loose.Count;
                    Assert.All(loose, l => Assert.True(Vector2.Distance(l.At + w.Map.SeaOrigin, shaft) > OpenSea.ShaftUseRadius, $"seed {seed} depth {band}: {l.What} over the funnel at {shaft}"));
                }
        }
        Assert.True(seen > 50, $"only {seen} seen");
    }

    internal static PlaneWorld On(FiniteReef reef, int band, ulong seed = 40, PlaneRun? run = null)
    {
        const int size = 300;
        var origin = new Vector2(-size / 2f);
        var map = new LevelMap(size) { Seed = seed, Id = Crossover.AtDepth(band), Templated = true };
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = reef.Start(band) - origin, Radius = 2f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = reef.Start(band) - origin, Radius = 2f });
        new OpenSea(seed, reef.BiomeAt(reef.Start(band), band), reef: seed, slice: band, finite: reef).Fill(map, origin);
        return new PlaneWorld(map, new Tuning(), run, new PlaneOptions
        {
            OpenSea = true, Adventure = true, InkMurklings = true, BeamOnly = true, Glow = false, RubyMurklings = true, Hunters = true, Leeches = false, Optics = true, Pockets = true, Fauna = true, Tidy = true,
        });
    }

    [Fact]
    public void Murklings_lie_in_the_kelp_s_groves()
    {
        var (reef, band) = With(Biome.KelpForest);
        var w = On(reef, band);
        Assert.InRange(w.Posts.Count, 3, HabitatTuning.KelpPosts);
        Assert.All(w.Posts, p => Assert.True(w.InKelp(p.At)));
        w.Step(default);
        Assert.All(w.Posts, p => Assert.True(p.Guard is { Alive: true, Activated: false }));
        // One she breaks leaves its place empty.
        var post = w.Posts[0];
        post.Guard!.Alive = false;
        w.Step(default);
        w.Step(default);
        Assert.True(post.Cleared);
    }

    [Fact]
    public void The_shoals_side_branches_end_in_guarded_finds()
    {
        var (reef, band) = With(Biome.SunkenRuins);
        var hoards = reef.Hoards(band);
        Assert.InRange(hoards.Count, 2, HabitatTuning.Hoards);
        var w = On(reef, band);
        w.Step(default);
        foreach (var at in hoards.Select(h => h - w.Map.SeaOrigin))
        {
            Assert.Equal(Biome.SunkenRuins, w.Map.BiomeAt(at));
            Assert.InRange(w.Shells.Count(s => Vector2.Distance(s.Position, at) < 3f), HabitatTuning.HoardLeast, HabitatTuning.HoardMost);
            Assert.Contains(w.Posts, p => Vector2.Distance(p.At, at) < 4f && p.Guard is { Activated: false });
        }
        Assert.Empty(FiniteReef.For(40).Hoards(1));
    }

    [Theory]
    [InlineData(Biome.DrownedTemple, 20f, false, true)]
    [InlineData(Biome.DrownedTemple, 20f, true, false)] // Behind rock.
    [InlineData(Biome.DrownedTemple, 5f, false, false)] // Near enough for her light.
    [InlineData(Biome.SunlitReef, 20f, false, false)]
    public void In_the_abyss_what_moves_far_off_stirs_the_water(Biome biome, float distance, bool rock, bool seen)
    {
        var w = Open(biome, at => rock && at.X is > 46f and < 50f);
        var m = Beside(w, distance, woken: false);
        w.Step(new PlaneInput { Aim = -Vector2.UnitX, Beam = true });
        Assert.Equal(seen, w.FarThreats().Contains(m));
    }

    [Fact]
    public void The_abyss_s_lone_pillars_are_known()
    {
        var (reef, band) = With(Biome.DrownedTemple);
        var pillars = reef.Pillars(band);
        Assert.InRange(pillars.Count, 2, 60);
        Assert.All(pillars, p =>
        {
            Assert.Equal(Biome.DrownedTemple, reef.BiomeAt(p.At, band));
            // Water all round it.
            for (int i = 0; i < 12; i++)
            {
                var way = new Vector2(MathF.Cos(i * MathF.Tau / 12f), MathF.Sin(i * MathF.Tau / 12f));
                Assert.Contains(Enumerable.Range(0, 5), k => reef.Contour(band).At(p.At + way * (p.Radius + k * 0.75f), opened: false) < 0f);
            }
        });
        var (sunny, one) = With(Biome.SunlitReef);
        Assert.Empty(sunny.Pillars(one));
    }

    [Fact]
    public void Mirrors_stand_all_over_atlantis()
    {
        var (reef, band) = With(Biome.Atlantis);
        var w = On(reef, band);
        const float tile = ReefField.Tile;
        int tiles = 0, with = 0;
        for (float z = -3f * tile; z < 3f * tile; z += tile)
        for (float x = -4f * tile; x < 4f * tile; x += tile)
        {
            var min = new Vector2(x, z) - w.Map.SeaOrigin;
            if (min.X < 0f || min.Y < 0f || min.X + tile > w.Map.Size || min.Y + tile > w.Map.Size || w.Map.BiomeAt(min + new Vector2(tile / 2f)) != Biome.Atlantis) continue;
            // (Only where a good part of it is open water.)
            if (Enumerable.Range(0, 576).Count(i => w.Map.IsOpen(min + 2f * new Vector2(i % 24, i / 24))) < 170) continue;
            int had = w.OpticWalls.Count(o => o.Kind == OpticKind.Mirror);
            w.AddSeaLife(min, min + new Vector2(tile), new Vector2(x, z), null);
            tiles++;
            if (w.OpticWalls.Count(o => o.Kind == OpticKind.Mirror) > had) with++;
        }
        Assert.True(tiles >= 4 && with >= tiles * 0.6f, $"mirrors in {with} of {tiles} tiles");
    }

    [Fact]
    public void Symmetry_tells_where_atlantis_hides_its_room()
    {
        int courts = 0, told = 0;
        for (ulong seed = 40; seed < 64; seed++)
        {
            var reef = FiniteReef.For(seed);
            for (int band = 1; band < Crossover.ApproachDepth; band++)
            {
                if (reef.BiomeAt(reef.Start(band), band) != Biome.Atlantis) continue;
                courts++;
                if (reef.SecretIsTwin(band)) told++;
            }
        }
        Assert.True(courts > 10 && told >= courts * 0.6f, $"{told} of {courts} hidden rooms lie where the court's symmetry says");
    }

    [Fact]
    public void A_cache_in_the_shoals_is_half_again_as_rich()
    {
        int Shells(Biome biome)
        {
            var w = Open(biome);
            for (int i = 0; i < 60; i++)
            {
                w.Map.Pois.RemoveAll(p => p.Kind == PoiKind.ShellCache);
                w.AddSeaPlace(PoiKind.ShellCache, new Vector2(30f, 30f), new Vector2(i * 50f, 0f));
            }
            return w.Shells.Count;
        }
        Assert.InRange(Shells(Biome.SunkenRuins) / (float)Shells(Biome.SunlitReef), 1.35f, 1.65f);
    }
}
