using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.311.0) The lumens as clouds of light's particles (lumen_particle.gdshader): each LightSpeck a cloud of the magic
/// particles' "+" and "*" drawings, glowing on their own, spread through its Spread. They never move of themselves: the
/// cloud moves only as the sim carries it (the current, a blast). A freed creature's cloud bursts out from its middle as
/// its shell's shards fly; drunk, it thins; gathered, its particles are sucked into her. Cosmetic only.
/// </summary>
public partial class LumenClouds : Node3D
{
    /// <summary>A particle's worth (lumens: how many a cloud holds), the fewest and most in one, their size (m), how fast a
    /// burst slows (the shards' drag), and how long a gathered one takes to reach her (s).</summary>
    const float ParticleWorth = 0.012f, Burst = 3.4f, SuckTime = 0.3f;
    const int Fewest = 4, Most = 40, Capacity = 4096;

    sealed class Cloud
    {
        public SVec[] Offsets = Array.Empty<SVec>();
        public float[] Size = Array.Empty<float>();
        public int[] Shape = Array.Empty<int>();
        public Color[] Ink = Array.Empty<Color>();
        public float Worth, Age;
        public bool Bursting;
        public SVec Position;
    }

    struct Flying
    {
        public Vector3 From;
        public float T, Size;
        public int Shape;
        public Color Ink;
    }

    readonly Dictionary<LightSpeck, Cloud> _clouds = new();
    readonly HashSet<LightSpeck> _seen = new();
    readonly List<Flying> _flying = new();
    GlyphBatch _glyphs = null!;

    public override void _Ready() => _glyphs = new GlyphBatch(this, Capacity, lumens: true);

    public void Clear()
    {
        _clouds.Clear();
        _flying.Clear();
        _glyphs?.Clear();
    }

    static Cloud Make(LightSpeck s)
    {
        var random = new Random(BitConverter.SingleToInt32Bits(s.Seed) ^ (int)(s.Position.X * 131f) ^ (int)(s.Position.Y * 7919f));
        int n = Math.Clamp((int)MathF.Round(s.Value / ParticleWorth), Fewest, Most);
        var tint = LightMote.HueTint(s.Hue);
        bool white = s.Hue == LightHue.White;
        var cloud = new Cloud
        {
            Offsets = new SVec[n], Size = new float[n], Shape = new int[n], Ink = new Color[n], Worth = MathF.Max(s.Value, 1e-4f),
            Bursting = s.Spread >= SpeckTuning.DropSpread, Position = s.Position,
        };
        for (int i = 0; i < n; i++)
        {
            float a = (float)random.NextDouble() * MathF.Tau;
            float r = s.Spread * MathF.Pow((float)random.NextDouble(), 0.65f);
            cloud.Offsets[i] = new SVec(MathF.Cos(a), MathF.Sin(a)) * r;
            cloud.Size[i] = 0.14f + 0.1f * (float)random.NextDouble();
            cloud.Shape[i] = random.NextDouble() < 0.55 ? 1 : 0;
            var ink = white ? (random.NextDouble() < 0.5 ? Fx.MagicParticles.White : Fx.MagicParticles.Ecru) : tint;
            cloud.Ink[i] = ink with { A = 0.9f };
        }
        return cloud;
    }

    /// <summary>The clouds this frame, facing the camera; those gathered near her are sucked into her.</summary>
    public void Sync(PlaneWorld world, Basis facing, float dt)
    {
        float height = LevelMap.SwimBand + LightMote.Lift;
        var her = new Vector3(world.Player.Position.X, height, world.Player.Position.Y);
        _glyphs.Begin();

        _seen.Clear();
        foreach (var s in world.Specks)
        {
            _seen.Add(s);
            if (!_clouds.TryGetValue(s, out var cloud)) _clouds[s] = cloud = Make(s);
            cloud.Age += dt;
            cloud.Position = s.Position;
            float spread = cloud.Bursting ? 1f - MathF.Exp(-Burst * cloud.Age) : 1f;
            // Drunk, it thins: as many particles as its worth left.
            int shown = Math.Clamp((int)MathF.Ceiling(cloud.Offsets.Length * s.Value / cloud.Worth), 0, cloud.Offsets.Length);
            for (int i = 0; i < shown; i++)
            {
                var o = s.Position + cloud.Offsets[i] * spread;
                _glyphs.Add(new Vector3(o.X, height, o.Y), facing, cloud.Size[i] * 2f, cloud.Shape[i], cloud.Ink[i]);
            }
        }
        List<LightSpeck>? gone = null;
        foreach (var (s, cloud) in _clouds)
        {
            if (_seen.Contains(s)) continue;
            (gone ??= new()).Add(s);
            // Gathered: every particle is sucked into her (it went within her reach of the cloud).
            if (SVec.Distance(cloud.Position, world.Player.Position) > world.Radius + s.Spread + SpeckTuning.Gather + 1f) continue;
            for (int i = 0; i < cloud.Offsets.Length; i++)
            {
                var o = cloud.Position + cloud.Offsets[i];
                _flying.Add(new Flying { From = new Vector3(o.X, height, o.Y), Size = cloud.Size[i], Shape = cloud.Shape[i], Ink = cloud.Ink[i] });
            }
        }
        if (gone is not null) foreach (var s in gone) _clouds.Remove(s);

        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            var f = _flying[i];
            f.T += dt / SuckTime;
            if (f.T >= 1f)
            {
                _flying[i] = _flying[^1];
                _flying.RemoveAt(_flying.Count - 1);
                continue;
            }
            _flying[i] = f;
            // Sucked in: slow at first, quicker as it nears her, shrinking into her.
            float e = f.T * f.T;
            _glyphs.Add(f.From.Lerp(her, e), facing, f.Size * 2f * (1f - 0.6f * e), f.Shape, f.Ink);
        }
        _glyphs.Draw();
    }
}
