using System;
using System.Collections.Generic;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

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
    /// <summary>(0.362.0) Now and then one particle of a cloud flashes (shape 3): once every FlashMin–FlashMax s, for FlashTime
    /// s, growing to FlashSize m and shrinking again as it turns FlashTurn rad clockwise.</summary>
    const float FlashMin = 5f, FlashMax = 10f, FlashTime = 0.3f, FlashSize = 1.4f, FlashTurn = MathF.PI;

    sealed class Cloud
    {
        public float[] Size = Array.Empty<float>(), Phase = Array.Empty<float>(), Rate = Array.Empty<float>();
        public int[] Shape = Array.Empty<int>();
        public Color[] Ink = Array.Empty<Color>();
        /// <summary>Where each particle was last frame, and whether it was still there (to blink those she gathered).</summary>
        public SVec[] Last = Array.Empty<SVec>();
        public bool[] Live = Array.Empty<bool>();
        /// <summary>How much of its light is left (1 for one that stays).</summary>
        public float Left = 1f;
        /// <summary>(0.386.0) Each drawn particle's afterimage's key (made as her magnet first takes it).</summary>
        public object?[] Trail = Array.Empty<object?>();
        /// <summary>Its flashes' period (s) and where in it the cloud starts.</summary>
        public float Every, Start;
    }

    struct Blink
    {
        public SVec At;
        public float T, Size;
        public int Shape;
        public Color Ink;
    }

    /// <summary>(0.359.0) A sleeping Murkling's disguise: DisguiseGlyphs lumen particles within DisguiseSpread m of it, that
    /// gather into its core over GatherTime s once her light finds it (or it wakes), and scatter as it sleeps.</summary>
    const int DisguiseGlyphs = 12;
    const float DisguiseSpread = 0.55f, GatherTime = 0.5f;
    static readonly Dictionary<Murkling, float> Gathered = new();
    readonly HashSet<Murkling> _murks = new();

    /// <summary>How far its particles have gathered into its core: 0 a lumen cloud, 1 its core (BlightView fades it in).</summary>
    public static float GatherOf(Murkling m) => Gathered.TryGetValue(m, out float g) ? g : 1f;

    readonly Dictionary<LightSpeck, Cloud> _clouds = new();
    readonly HashSet<LightSpeck> _seen = new();
    readonly List<Blink> _blinks = new();
    /// <summary>(0.372.0) Single flashes asked for from outside (a collectible shell her beam has just found: CombatView),
    /// each as a lumen's own, then gone.</summary>
    static readonly List<(SVec At, Color Ink, float U)> Sparks = new();
    public static void Spark(SVec at, Color ink) => Sparks.Add((at, ink, 0f));
    GlyphBatch _glyphs = null!;
    /// <summary>(0.386.0) A drawn particle leaves the afterimage her shots do (LightTrails' neon): its width (a share of a
    /// shot's), how long it lasts (s), how bright, and how near white its ink goes.</summary>
    const float TrailWidth = 0.7f, TrailLife = 0.3f, TrailStrength = 1.3f, TrailWhite = 0.6f;
    LightTrails _trails = null!;
    float _clock;

    public override void _Ready()
    {
        _glyphs = new GlyphBatch(this, Capacity, lumens: true);
        AddChild(_trails = new LightTrails());
    }

    /// <summary>An open level's window moved on by <paramref name="by"/> (sea metres): the particles' last places, blinks and afterimages go with the world.</summary>
    public void Shift(SVec by)
    {
        foreach (var cloud in _clouds.Values)
            for (int i = 0; i < cloud.Last.Length; i++) cloud.Last[i] -= by;
        for (int i = 0; i < _blinks.Count; i++) _blinks[i] = _blinks[i] with { At = _blinks[i].At - by };
        for (int i = 0; i < Sparks.Count; i++) Sparks[i] = Sparks[i] with { At = Sparks[i].At - by };
        _trails?.Shift(new Vector3(-by.X, 0f, -by.Y));
    }

    public void Clear()
    {
        _clouds.Clear();
        _blinks.Clear();
        Sparks.Clear();
        Gathered.Clear();
        _glyphs?.Clear();
        _trails?.Clear();
    }

    static Cloud Make(LightSpeck s, int n)
    {
        var random = new Random(BitConverter.SingleToInt32Bits(s.Seed));
        var tint = LightMote.HueTint(s.Hue);
        bool white = s.Hue == LightHue.White;
        var cloud = new Cloud
        {
            Size = new float[n], Phase = new float[n], Rate = new float[n], Shape = new int[n], Ink = new Color[n],
            Last = new SVec[n], Live = new bool[n], Trail = new object?[n],
            Every = FlashMin + (FlashMax - FlashMin) * (float)random.NextDouble(),
        };
        cloud.Start = cloud.Every * (float)random.NextDouble();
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

    /// <summary>Which particle of n flashes now (-1 none) and how far through its flash (0..1).</summary>
    int FlashOf(float every, float start, int n, out float u)
    {
        float t = _clock + start;
        float cycle = MathF.Floor(t / every);
        u = (t - cycle * every) / FlashTime;
        if (u >= 1f || n == 0) return -1;
        uint hash = unchecked((uint)(int)cycle * 2654435761u ^ (uint)(start * 1000f));
        return (int)(hash % (uint)n);
    }

    /// <summary>A flash: it grows and shrinks again, turning clockwise all the while (on the screen: the camera's up toward its right).</summary>
    void Flash(Vector3 at, Basis facing, float u, Color ink)
    {
        float size = FlashSize * MathF.Sin(MathF.PI * u);
        if (size <= 0.01f) return;
        _glyphs.Add(at, facing * new Basis(Vector3.Back, -FlashTurn * u), size, 3, ink with { A = 1f });
    }

    void DrawDisguises(PlaneWorld world, Basis facing, float height, float dt)
    {
        _murks.Clear();
        foreach (var m in world.Murklings)
        {
            if (!m.Present || m.Budding || m.Fish is not null) continue;
            _murks.Add(m);
            float want = m.Activated || m.Illuminated || m.Dividing ? 1f : 0f;
            float g = Mathf.MoveToward(Gathered.TryGetValue(m, out float was) ? was : want, want, dt / GatherTime);
            Gathered[m] = g;
            if (g >= 1f) continue;
            var random = new Random(BitConverter.SingleToInt32Bits(m.Seed));
            float spread = DisguiseSpread * (1f - g) * (1f - g), shown = 1f - g;
            float every = FlashMin + (FlashMax - FlashMin) * (float)random.NextDouble(), start = every * (float)random.NextDouble();
            int flashing = FlashOf(every, start, DisguiseGlyphs, out float u);
            for (int i = 0; i < DisguiseGlyphs; i++)
            {
                float a = (float)random.NextDouble() * MathF.Tau, r = MathF.Sqrt((float)random.NextDouble());
                float size = 0.14f + 0.1f * (float)random.NextDouble(), phase = (float)random.NextDouble() * MathF.Tau;
                int shape = random.NextDouble() < 0.55 ? 1 : 0;
                var ink = (random.NextDouble() < 0.5 ? Fx.MagicParticles.White : Fx.MagicParticles.Ecru) with { A = 0.9f };
                // (Its particles drift a little round their places, as a lumen cloud's.)
                a += 0.25f * MathF.Sin(_clock * 0.7f + phase);
                float pulse = 0.5f + 0.5f * MathF.Sin(_clock * Pulse + phase);
                var at = new Vector3(m.Position.X + MathF.Cos(a) * r * spread, height, m.Position.Y + MathF.Sin(a) * r * spread);
                _glyphs.Add(at, facing, size * 2f * Halo * (0.9f + 0.1f * pulse), 2, ink with { A = (0.35f + 0.65f * pulse) * shown });
                _glyphs.Add(at, facing, size * 2f, shape, ink with { A = ink.A * (0.8f + 0.2f * pulse) * shown });
                // (It flashes now and then as a lumen does, while it is a cloud.)
                if (i == flashing && g <= 0f) Flash(at, facing, u, ink);
            }
        }
        List<Murkling>? gone = null;
        foreach (var m in Gathered.Keys) if (!_murks.Contains(m)) (gone ??= new()).Add(m);
        if (gone is not null) foreach (var m in gone) Gathered.Remove(m);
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
            // (Her own light, knocked out of her, dims till it is gone: Regrowth.)
            cloud.Left = MathF.Sqrt(s.Left);
            for (int i = 0; i < motes.Length; i++)
            {
                if (motes[i].Worth <= 0f)
                {
                    if (cloud.Live[i]) Gone(cloud, i);
                    continue;
                }
                cloud.Live[i] = true;
                cloud.Last[i] = motes[i].Position;
                // Drawn to her: a short bright line behind it, as her shots leave.
                if (motes[i].Free)
                    _trails.Follow(cloud.Trail[i] ??= new object(), new Vector3(motes[i].Position.X, height, motes[i].Position.Y),
                        cloud.Ink[i].Lerp(Colors.White, TrailWhite) with { A = 1f }, TrailStrength, TrailWidth, TrailLife);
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
                    if (pass == 0) _glyphs.Add(at, facing, cloud.Size[i] * 2f * Halo * (0.9f + 0.1f * pulse), 2, cloud.Ink[i] with { A = (0.35f + 0.65f * pulse) * cloud.Left });
                    else _glyphs.Add(at, facing, cloud.Size[i] * 2f, cloud.Shape[i], cloud.Ink[i] with { A = cloud.Ink[i].A * (0.8f + 0.2f * pulse) * cloud.Left });
                }

        foreach (var cloud in _clouds.Values)
        {
            int i = FlashOf(cloud.Every, cloud.Start, cloud.Live.Length, out float u);
            if (i >= 0 && cloud.Live[i]) Flash(new Vector3(cloud.Last[i].X, height, cloud.Last[i].Y), facing, u, cloud.Ink[i]);
        }
        for (int i = Sparks.Count - 1; i >= 0; i--)
        {
            var (at, ink, u) = Sparks[i];
            if (u >= 1f) { Sparks.RemoveAt(i); continue; }
            Flash(new Vector3(at.X, height, at.Y), facing, u, ink);
            Sparks[i] = (at, ink, u + dt / FlashTime);
        }
        DrawDisguises(world, facing, height, dt);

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
        _trails.Step(dt, _clock, GetViewport().GetCamera3D());
    }
}
