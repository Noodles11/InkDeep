using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Her shots as a gun (PlaneGun.cs): fast and straight, a hard shove, a kick back; her pearls shape how it fires.</summary>
public class GunTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World(bool gun, params string[] pearls)
    {
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, 1, 2));
        var run = new PlaneRun(Catalog.Value, new Tuning());
        foreach (var p in pearls) run.Add(p);
        var w = new PlaneWorld(map, new Tuning(), run, new PlaneOptions { Adventure = true, Glow = false, Gun = gun });
        w.Murklings.Clear();
        return w;
    }

    /// <summary>The way from her start with the most open water ahead.</summary>
    static Vector2 OpenWay(PlaneWorld w)
    {
        Vector2 best = Vector2.UnitX;
        float far = 0f;
        for (int k = 0; k < 32; k++)
        {
            var d = new Vector2(MathF.Cos(k * MathF.Tau / 32f), MathF.Sin(k * MathF.Tau / 32f));
            float r = w.LineReach(w.Map.Start.Position, d, 40f, out _);
            if (r > far) (far, best) = (r, d);
        }
        return best;
    }

    static PlaneShot FireOne(PlaneWorld w, Vector2 aim)
    {
        for (int i = 0; i < 30 && w.Shots.Count(s => s.FromPlayer) == 0; i++)
        {
            w.Player.Position = w.Player.PrevPosition = w.Map.Start.Position;
            w.Player.Velocity = Vector2.Zero;
            w.Step(new PlaneInput { Fire = true, Aim = aim });
        }
        return w.Shots.First(s => s.FromPlayer);
    }

    [Fact]
    public void A_gun_s_shot_flies_straight_and_fast_and_goes_out_at_its_range()
    {
        var w = World(gun: true);
        var aim = OpenWay(w);
        var shot = FireOne(w, aim);
        Assert.True(shot.Gun);
        float speed = shot.Velocity.Length();
        Assert.True(speed > PlaneCombatTuning.ShotSpeed * 2f, $"speed {speed}");
        for (int i = 0; i < 5 && w.Shots.Contains(shot); i++) w.Step(default);
        if (w.Shots.Contains(shot)) Assert.Equal(speed, shot.Velocity.Length(), 2);
        for (int i = 0; i < 120 && w.Shots.Contains(shot); i++) w.Step(default);
        Assert.DoesNotContain(shot, w.Shots);
    }

    [Fact]
    public void A_fast_direct_shot_reaches_farther_and_finishes_with_an_impact()
    {
        var w = World(gun: true);
        var aim = OpenWay(w);
        var normal = FireOne(w, aim);
        var fastWorld = World(gun: true);
        fastWorld.Options.FastShots = true;
        var shot = FireOne(fastWorld, aim);
        Assert.True(shot.Fast);
        Assert.Equal(normal.Range * GunTuning.FastRange, shot.Range, 3);
        Assert.Equal(normal.Damage, shot.Damage, 3);
        Assert.Equal(normal.Velocity.Length() * GunTuning.FastSpeed, shot.Velocity.Length(), 2);
        Assert.Equal(1f, Vector2.Dot(Vector2.Normalize(shot.Velocity), aim), 4);

        int ticksToRange = (int)MathF.Ceiling(shot.Range / shot.Speed0 * PlaneWorld.TickRate) + 2;
        for (int tick = 0; tick < ticksToRange && fastWorld.Shots.Contains(shot); tick++)
            fastWorld.Step(default);

        Assert.DoesNotContain(shot, fastWorld.Shots);
        Assert.Equal(shot.Range, shot.Traveled, 3);
        Assert.Contains(fastWorld.Events, e => e.Type == PlaneEventType.FastShotImpact);
    }

    [Fact]
    public void A_fast_direct_shot_hits_a_creature_beyond_the_old_range()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        var start = new Vector2(14f, 25f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = start, Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(50f, 25f), Radius = 4f });
        var tuning = new Tuning();
        var w = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Corruption = false, Glow = false, Gun = true, FastShots = true });
        var distant = new PlaneMob { Position = start + Vector2.UnitX * 22f, Wait = 1f, Rng = new Rng(1) };
        w.Mobs.Add(distant);

        var shot = FireOne(w, Vector2.UnitX);
        for (int tick = 0; tick < 20 && w.Shots.Contains(shot); tick++) w.Step(default);

        Assert.True(distant.Hp < PlaneCombatTuning.MobHp);
        Assert.True(shot.Traveled > PlaneCombatTuning.BubbleRange * GunTuning.Range);
    }

    [Fact]
    public void A_fast_step_checks_the_creature_in_front_of_the_wall()
    {
        var map = new LevelMap(60);
        Array.Fill(map.Heights, -1f);
        map.Pois.Add(new Poi { Kind = PoiKind.Start, Position = new Vector2(14f, 25f), Radius = 4f });
        map.Pois.Add(new Poi { Kind = PoiKind.Exit, Position = new Vector2(45f, 25f), Radius = 4f });
        for (int y = 0; y < map.Samples; y++) map[17, y] = 1f;
        var tuning = new Tuning();
        var w = new PlaneWorld(map, tuning, new PlaneRun(Catalog.Value, tuning),
            new PlaneOptions { Corruption = false, Glow = false, Gun = true, FastShots = true });
        var front = new PlaneMob { Position = new Vector2(15.9f, 25f), Wait = 1f, Rng = new Rng(1) };
        var behind = new PlaneMob { Position = new Vector2(18.0f, 25f), Wait = 1f, Rng = new Rng(2) };
        w.Mobs.Add(front);
        w.Mobs.Add(behind);

        w.Step(new PlaneInput { Fire = true, Aim = Vector2.UnitX });

        Assert.True(front.Hp < PlaneCombatTuning.MobHp);
        Assert.Equal(PlaneCombatTuning.MobHp, behind.Hp, 3);
        Assert.Contains(w.Events, e => e.Type == PlaneEventType.FastShotImpact && e.Position.X < 16.5f);
    }

    [Fact]
    public void A_steered_pearl_keeps_its_existing_flight()
    {
        var w = World(gun: true, "boomerang_shrimp");
        w.Options.FastShots = true;
        var shot = FireOne(w, OpenWay(w));
        Assert.True(shot.Boomerang);
        Assert.False(shot.Fast);
    }

    [Fact]
    public void Her_shots_stir_no_water_behind_them()
    {
        var map = TopDownGenerator.Generate(new RunStreams(TestLevels.Seed), new LevelId(1, 1, 2));
        var w = new PlaneWorld(map, new Tuning(), new PlaneRun(Catalog.Value, new Tuning()),
            new PlaneOptions { Adventure = true, Glow = false, Gun = true, LocalWater = true });
        w.Murklings.Clear();
        var aim = OpenWay(w);
        var shot = FireOne(w, aim);
        // (Light only: where it has passed, well clear of her own wake, the water is still.)
        for (int i = 0; i < 6 && shot.Life > 0f; i++) w.Step(default);
        var behind = shot.Position - aim * 0.6f;
        Assert.True(Vector2.Distance(behind, w.Player.Position) > 3f, "the shot is clear of her");
        Assert.True(w.LocalFlowAt(behind).Length() < 0.01f, $"flow {w.LocalFlowAt(behind)} behind her shot");
    }

    [Fact]
    public void Each_shot_kicks_her_back_against_her_aim()
    {
        var w = World(gun: true);
        var aim = OpenWay(w);
        FireOne(w, aim);
        // (Barely: a touch back, never more than RecoilMost however strong the volley.)
        float back = -Vector2.Dot(w.Player.Velocity, aim);
        Assert.True(back > 0.05f && back <= GunTuning.RecoilMost + 1e-3f, $"her velocity {w.Player.Velocity} after a shot along {aim}");
        // (Noted for the camera, which leans the way she was kicked.)
        Assert.True(-Vector2.Dot(w.Player.Pushed, aim) > 0.05f, $"pushed {w.Player.Pushed}");
        var still = World(gun: false);
        FireOne(still, aim);
        Assert.True(Vector2.Dot(still.Player.Velocity, aim) > -0.5f, "a light bubble kicks her back too");
    }

    [Fact]
    public void A_gun_s_shot_shoves_a_murkling_far_harder_than_a_bubble()
    {
        float Shoved(bool gun)
        {
            var w = World(gun);
            var aim = OpenWay(w);
            var at = w.Map.Start.Position + aim * 4f;
            var m = w.DebugBud(at, prime: false);
            m.Bud = 0f;
            m.Corruption.Max = m.Corruption.Value = 1000f;
            float most = 0f;
            for (int i = 0; i < 40; i++)
            {
                w.Player.Position = w.Player.PrevPosition = w.Map.Start.Position;
                m.Position = at;
                w.Step(new PlaneInput { Fire = i < 3, Aim = aim });
                most = MathF.Max(most, Vector2.Dot(m.Knock, aim));
            }
            return most;
        }
        float bubble = Shoved(gun: false), gun = Shoved(gun: true);
        Assert.True(gun > bubble * 2.5f, $"gun {gun}, bubble {bubble}");
    }

    [Fact]
    public void Her_pearls_make_it_a_shotgun_short_and_scattered_with_a_bigger_kick()
    {
        var pistol = World(gun: true);
        var aim = OpenWay(pistol);
        FireOne(pistol, aim);
        float pistolKick = -Vector2.Dot(pistol.Player.Velocity, aim);
        float pistolRange = pistol.Shots.First(s => s.FromPlayer).Range;

        var shotgun = World(gun: true, "triple_tentacle");
        FireOne(shotgun, aim);
        var pellets = shotgun.Shots.Where(s => s.FromPlayer).ToList();
        Assert.True(pellets.Count >= 3);
        Assert.All(pellets, s => Assert.True(s.Range < pistolRange * 0.7f));
        Assert.True(-Vector2.Dot(shotgun.Player.Velocity, aim) > pistolKick * 1.5f);
    }

    [Fact]
    public void Her_kicks_summed_over_a_burst_stay_under_KickMost()
    {
        var w = World(true, "hammerhead");
        var aim = OpenWay(w);
        float kicked = 0f;
        for (int i = 0; i < 60; i++)
        {
            w.Player.Position = w.Player.PrevPosition = w.Map.Start.Position;
            w.Step(new PlaneInput { Fire = true, Aim = aim });
            kicked += MathF.Max(0f, -Vector2.Dot(w.Player.Pushed, aim));
        }
        // (A second of fire: at most KickMost at once, and KickBack more for each second after.)
        Assert.True(kicked > GunTuning.RecoilMost, $"kicked {kicked}");
        Assert.True(kicked <= GunTuning.KickMost + GunTuning.KickBack + 1e-3f, $"kicked {kicked}");
    }

    [Fact]
    public void The_Hammerhead_is_a_shotgun_of_ten_to_sixteen_short_pellets_that_kicks_her_back_hard()
    {
        for (int k = 0; k < 2; k++)
        {
            var w = World(true, "hammerhead");
            Assert.Equal(10, w.NominalVolleySize);
            var aim = OpenWay(w);
            var plain = FireOne(World(true), aim);
            FireOne(w, aim);
            var pellets = w.Shots.Where(s => s.FromPlayer).ToList();
            Assert.InRange(pellets.Count, 10, 16);
            Assert.Equal(pellets.Count, Assert.Single(w.Events, e => e.Type == PlaneEventType.Shot).Size);
            // Scattered at random within its cone, and short.
            Assert.All(pellets, s => Assert.True(MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(s.Velocity), aim), -1f, 1f)) * 180f / MathF.PI
                <= GunTuning.PelletSpreadDeg + GunTuning.Scatter + 0.5f));
            Assert.All(pellets, s => Assert.True(s.Range < plain.Range * 0.6f));
            // A real kick back against her aim.
            Assert.True(Vector2.Dot(w.Player.Velocity, aim) < -GunTuning.RecoilMost);
        }
        // From volley to volley in one dive, the count varies.
        var one = World(true, "hammerhead");
        var way = OpenWay(one);
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int v = 0; v < 8; v++)
        {
            one.Shots.Clear();
            for (int i = 0; i < 300 && one.ShotLoad < 1f; i++) one.Step(default);
            FireOne(one, way);
            seen.Add(one.Shots.Count(s => s.FromPlayer));
        }
        Assert.True(seen.Count > 1, "the pellets vary from volley to volley");
    }

    [Fact]
    public void A_heavier_shot_shape_fires_slower_and_her_next_shot_loads_from_nothing()
    {
        var spec = new ShotSpec();
        Assert.Equal(1f, PlaneCombatTuning.ShotDelay(spec, 1));
        Assert.True(PlaneCombatTuning.ShotDelay(spec, 3) > 1f);
        Assert.True(PlaneCombatTuning.ShotDelay(new ShotSpec { SizeMult = 1.5f }, 1) > 1f);
        Assert.True(PlaneCombatTuning.ShotDelay(spec, 13) > PlaneCombatTuning.ShotDelay(spec, 3));
        Assert.True(PlaneCombatTuning.ShotDelay(spec, 99) <= PlaneCombatTuning.DelayMost);

        var w = World(true, "hammerhead");
        Assert.Equal(1f, w.ShotLoad);
        FireOne(w, OpenWay(w));
        Assert.True(w.ShotLoad < 0.1f);
        // (A shotgun waits about twice a plain shot's wait.)
        Assert.True(w.Player.ShotWait > PlaneCombatTuning.ShotInterval * 1.8f);
        for (int i = 0; i < 300 && w.ShotLoad < 1f; i++) w.Step(default);
        Assert.Equal(1f, w.ShotLoad);
    }
}
