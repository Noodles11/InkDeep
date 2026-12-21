using System;
using System.IO;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Items;
using OctoShoots.Core.Plane;
using Xunit;

namespace OctoShoots.Core.Tests;

/// <summary>Bodies that never pass through each other: hers and the murklings' shells (PlaneBodies.cs, 0.230.0).</summary>
public class BodyTests
{
    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static PlaneWorld World()
    {
        var w = new PlaneWorld(TestLevels.Get(TestLevels.Find(p => TestLevels.General(p) && !p.HasBoss && p.Id.Level > 1)), new Tuning(),
            new PlaneRun(Catalog.Value, new Tuning()), new PlaneOptions { Corruption = true, Pufferlings = false });
        foreach (var area in w.Areas) area.Spent = true;
        w.Murklings.Clear();
        w.Blotters.Clear();
        w.Bombs.Clear();
        w.ChargeStones.Clear();
        return w;
    }

    static Vector2 Open(PlaneWorld w)
    {
        var her = w.Player.Position;
        for (int i = 0; i < 64; i++)
        {
            float a = i * MathF.Tau / 64f;
            var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
            bool open = true;
            for (float s = 0.5f; s <= 6f && open; s += 0.5f) open = w.Clear(her + d * s, 1.5f);
            if (open) return d;
        }
        throw new InvalidOperationException("no open way");
    }

    /// <summary>A still, dormant murkling (never wakes, never throws) here.</summary>
    static Murkling Still(PlaneWorld w, Vector2 at)
    {
        var m = w.DebugBud(at, prime: false);
        m.Bud = 0f;
        m.ThrowTimer = 1000f;
        m.Kind = MurkKind.Thrower;
        return m;
    }

    [Fact]
    public void She_cannot_swim_into_a_murklings_shell()
    {
        var w = World();
        var d = Open(w);
        var m = Still(w, w.Player.Position + d * 3f);
        float nearest = float.MaxValue;
        for (int i = 0; i < 90; i++)
        {
            w.Step(new PlaneInput { Move = d, Aim = -d });
            nearest = MathF.Min(nearest, Vector2.Distance(w.Player.Position, m.Position));
        }
        Assert.True(nearest >= w.OffHer(m) - 0.02f, $"{nearest} < {w.OffHer(m)}");
    }

    [Fact]
    public void A_crowd_pressed_round_her_stays_outside_her_bell()
    {
        var w = World();
        var her = w.Player.Position;
        var crowd = new System.Collections.Generic.List<Murkling>();
        // Eight still murklings piled onto her and onto each other.
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.Tau / 8f;
            crowd.Add(Still(w, her + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 0.3f));
        }
        for (int i = 0; i < 10; i++) w.Step(new PlaneInput { Aim = new Vector2(1f, 0f) });
        foreach (var m in crowd.Where(m => m.Present && !m.Budding))
        {
            float d = Vector2.Distance(w.Player.Position, m.Position);
            Assert.True(d >= w.OffHer(m) - 0.02f, $"{d} < {w.OffHer(m)}");
        }
    }

    [Fact]
    public void Murklings_do_not_overlap_and_do_not_hurt_each_other()
    {
        var w = World();
        var d = Open(w);
        var at = w.Player.Position + d * 4f;
        var a = Still(w, at);
        var b = Still(w, at + new Vector2(0.05f, 0f));
        float ha = a.Corruption.Value, hb = b.Corruption.Value;
        for (int i = 0; i < 5; i++) w.Step(new PlaneInput { Aim = -d });
        float apart = Vector2.Distance(a.Position, b.Position);
        Assert.True(apart >= w.HullOf(a) + w.HullOf(b) - 0.02f, $"{apart} < {w.HullOf(a) + w.HullOf(b)}");
        Assert.Equal(ha, a.Corruption.Value);
        Assert.Equal(hb, b.Corruption.Value);
    }

    [Fact]
    public void Her_light_stops_at_a_murklings_shell_edge()
    {
        var w = World();
        var d = Open(w);
        var m = Still(w, w.Player.Position + d * 4f);
        for (int i = 0; i < 3; i++) w.Step(new PlaneInput { Aim = d, Beam = true });
        float shell = Vector2.Distance(w.Player.Position, m.Position) - w.HullOf(m);
        float reach = w.LineReach(w.Player.Position, d, 10f, out bool hit);
        Assert.True(hit);
        Assert.InRange(reach, shell - 0.05f, shell + 0.05f);
        // Her beam ends there too, not inside the shell.
        Assert.InRange(Vector2.Distance(w.Player.Position, w.BeamStop(w.Beam)), shell - 0.05f, shell + 0.05f);
    }
}
