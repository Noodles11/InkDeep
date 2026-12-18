using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// (0.311.0) The lumens as clouds of light's particles (lumen_particle.gdshader): the magic particles' "+" and "*"
/// drawings, glowing on their own. (0.348.0) Each particle is the sim's own (LightSpeck.Motes): it sits in its cloud
/// until her magnet draws it, then drifts to her, and she gathers each on its own. Each has a big soft additive halo
/// (Halo × its drawing) that pulses on its own phase, and blinks out as she gathers it; a drunk one just goes. Cosmetic only.
/// </summary>
public partial class LumenClouds : Node3D
{
    /// <summary>A halo's quad against its glyph's (the glyph's drawing is half its quad: the halo ten times the drawing),
    /// the pulse's rate (rad/s, each ±Jitter), and a gathered particle's blink (s).</summary>
    const float Halo = 5f, Pulse = 2.6f, Jitter = 0.12f, BlinkTime = 0.3f;
    const int Capacity = 8192;

    sealed class Cloud
    {
        public float[] Size = Array.Empty<float>(), Phase = Array.Empty<float>(), Rate = Array.Empty<float>();
        public int[] Shape = Array.Empty<int>();
        public Color[] Ink = Array.Empty<Color>();
        /// <summary>Where each particle was last frame, and whether it was still there (to blink those she gathered).</summary>
        public SVec[] Last = Array.Empty<SVec>();
        public bool[] Live = Array.Empty<bool>();
    }

    struct Blink
    {
        public SVec At;
        public float T, Size;
        public int Shape;
        public Color Ink;
    }

    readonly Dictionary<LightSpeck, Cloud> _clouds = new();
    readonly HashSet<LightSpeck> _seen = new();
    readonly List<Blink> _blinks = new();
    GlyphBatch _glyphs = null!;
    float _clock;

    public override void _Ready() => _glyphs = new GlyphBatch(this, Capacity, lumens: true);

    public void Clear()
    {
        _clouds.Clear();
        _blinks.Clear();
        _glyphs?.Clear();
    }

    static Cloud Make(LightSpeck s, int n)
    {
        var random = new Random(BitConverter.SingleToInt32Bits(s.Seed));
        var tint = LightMote.HueTint(s.Hue);
        bool white = s.Hue == LightHue.White;
        var cloud = new Cloud
        {
            Size = new float[n], Phase = new float[n], Rate = new float[n], Shape = new int[n], Ink = new Color[n],
            Last = new SVec[n], Live = new bool[n],
        };
        for (int i = 0; i < n; i++)
        {
            cloud.Size[i] = 0.14f + 0.1f * (float)random.NextDouble();
            cloud.Phase[i] = (float)random.NextDouble() * MathF.Tau;
            cloud.Rate[i] = Pulse * (1f + Jitter * (2f * (float)random.NextDouble() - 1f));
            cloud.Shape[i] = random.NextDouble() < 0.55 ? 1 : 0;
            var ink = white ? (random.NextDouble() < 0.5 ? Fx.MagicParticles.White : Fx.MagicParticles.Ecru) : tint;
            cloud.Ink[i] = ink with { A = 0.9f };
        }
        return cloud;
    }

    /// <summary>The particles this frame, facing the camera; those she gathered blink out.</summary>
    public void Sync(PlaneWorld world, Basis facing, float dt)
    {
        _clock += dt;
        float height = LevelMap.SwimBand + LightMote.Lift;
        var her = world.Player.Position;
        // A particle gone this near her was gathered (else drunk: it just goes).
        float gathered = world.Radius + SpeckTuning.Gather + 0.4f;
        _glyphs.Begin();

        void Gone(Cloud cloud, int i)
        {
            if (SVec.Distance(cloud.Last[i], her) <= gathered)
                _blinks.Add(new Blink { At = cloud.Last[i], Size = cloud.Size[i], Shape = cloud.Shape[i], Ink = cloud.Ink[i] });
            cloud.Live[i] = false;
        }

        _seen.Clear();
        foreach (var s in world.Specks)
        {
            if (s.Motes is not { } motes) continue;
            _seen.Add(s);
            if (!_clouds.TryGetValue(s, out var cloud))
            {
                _clouds[s] = cloud = Make(s, motes.Length);
                for (int i = 0; i < motes.Length; i++) cloud.Live[i] = motes[i].Worth > 0f;
            }
            for (int i = 0; i < motes.Length; i++)
            {
                if (motes[i].Worth <= 0f)
                {
                    if (cloud.Live[i]) Gone(cloud, i);
                    continue;
                }
                cloud.Live[i] = true;
                cloud.Last[i] = motes[i].Position;
            }
        }
        List<LightSpeck>? left = null;
        foreach (var (s, cloud) in _clouds)
        {
            if (_seen.Contains(s)) continue;
            (left ??= new()).Add(s);
            for (int i = 0; i < cloud.Live.Length; i++)
                if (cloud.Live[i]) Gone(cloud, i);
        }
        if (left is not null) foreach (var s in left) _clouds.Remove(s);

        // Halos first (additive, under every drawing), then the drawings; each pulsing on its own phase.
        for (int pass = 0; pass < 2; pass++)
            foreach (var cloud in _clouds.Values)
                for (int i = 0; i < cloud.Live.Length; i++)
                {
                    if (!cloud.Live[i]) continue;
                    float pulse = 0.5f + 0.5f * MathF.Sin(_clock * cloud.Rate[i] + cloud.Phase[i]);
                    var at = new Vector3(cloud.Last[i].X, height, cloud.Last[i].Y);
                    if (pass == 0) _glyphs.Add(at, facing, cloud.Size[i] * 2f * Halo * (0.9f + 0.1f * pulse), 2, cloud.Ink[i] with { A = 0.35f + 0.65f * pulse });
                    else _glyphs.Add(at, facing, cloud.Size[i] * 2f, cloud.Shape[i], cloud.Ink[i] with { A = cloud.Ink[i].A * (0.8f + 0.2f * pulse) });
                }

        // Gathered: a blink (it swells and flares, then is gone), each on its own.
        for (int i = _blinks.Count - 1; i >= 0; i--)
        {
            var b = _blinks[i];
            b.T += dt / BlinkTime;
            if (b.T >= 1f)
            {
                _blinks[i] = _blinks[^1];
                _blinks.RemoveAt(_blinks.Count - 1);
                continue;
            }
            _blinks[i] = b;
            float fade = (1f - b.T) * (1f - b.T);
            var at = new Vector3(b.At.X, height, b.At.Y);
            _glyphs.Add(at, facing, b.Size * 2f * Halo * (1f + 0.3f * b.T), 2, b.Ink with { A = 1.6f * fade });
            _glyphs.Add(at, facing, b.Size * 2f * (1f + 1.2f * b.T), b.Shape, b.Ink with { A = MathF.Min(1f, 1.5f * fade) });
        }
        _glyphs.Draw();
    }
}
