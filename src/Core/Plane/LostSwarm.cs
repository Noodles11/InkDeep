using System;
using System.Collections.Generic;
using System.Numerics;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>
/// (0.428.0) The lost swarm, seen only by its lights: her family's sink away as a dive begins (Family), and now and then
/// one of them shows far off in open water (Step), oftener the deeper; with her light out, sometimes one answers her, beat
/// for beat with her own bell. They are only drawn: nothing in the sim knows of them, and this class only looks at it.
/// Places are in the sea's metres.
/// </summary>
public sealed class LostSwarm
{
    /// <summary>The family's colours (linear): never gold (her light) nor red (the corruption's cores).</summary>
    public static readonly Vector3[] Tones =
    {
        new(0.95f, 0.05f, 0.75f), new(0.30f, 0.06f, 1f), new(0.03f, 0.20f, 1f), new(0.42f, 0.38f, 1f), new(0.05f, 0.85f, 0.22f),
    };

    /// <summary>A light's rise and fall (s), an answer's fall, and how long all of the family takes to go out as a dive begins.</summary>
    public const float Rise = 0.15f, Fall = 2.5f, AnswerFall = 1.1f, SinkSeconds = 6f;
    /// <summary>How long her light must be out before one may answer (s), how often one does, and how long until one may again (s).</summary>
    public const float DarkFor = 4f, AnswerChance = 1f / 3f, AnswerRest = 40f;

    public sealed class Light
    {
        public Vector2 At;
        public int Tone;
        /// <summary>How bright (0..1) and how wide (m) it is, how long it takes to go out, and its age (s).</summary>
        public float Strength, Size, Fall, Age;
        /// <summary>One beat of an answer to her.</summary>
        public bool Answers;
        public float Glow => Strength * LostSwarm.Glow(Age, Fall);
    }

    /// <summary>One of the family: its place about where she starts (m), its colour, brightness and width, and when it goes out (s in).</summary>
    public readonly record struct Kin(Vector2 Offset, int Tone, float Strength, float Size, float Out);

    /// <summary>The lights showing now.</summary>
    public readonly List<Light> Lights = new();

    readonly Rng _rng;
    readonly float _every;
    float _next, _dark, _rest;
    bool _asked;
    Light? _answer;
    int _beats;

    public LostSwarm(ulong seed, int depth)
    {
        _rng = new Rng(seed).Stream($"swarm:{depth}");
        _every = Every(depth);
        _next = _every * _rng.Range(0.4f, 1.2f);
    }

    /// <summary>The seconds between two pulses, about: 90 on Depth 1 to 25 on Depth 10; the last depth is silent.</summary>
    public static float Every(int depth) =>
        depth >= Crossover.FinalDepth ? float.PositiveInfinity : 90f - 65f * Math.Clamp((depth - 1) / 9f, 0f, 1f);

    /// <summary>A light's brightness (0..1) at an age: up at once, then slowly out.</summary>
    public static float Glow(float age, float fall)
    {
        if (age <= Rise) return Math.Clamp(age / Rise, 0f, 1f);
        float left = Math.Clamp(1f - (age - Rise) / fall, 0f, 1f);
        return left * left;
    }

    /// <summary>
    /// A frame. <paramref name="beat"/>: her bell begins to close; <paramref name="view"/>: half the screen's height (m);
    /// <paramref name="open"/>: open water there. True when a light has come (the last of Lights).
    /// </summary>
    public bool Step(float dt, Vector2 her, Vector2 velocity, bool dark, bool beat, float view, Func<Vector2, bool> open)
    {
        foreach (var light in Lights) light.Age += dt;
        Lights.RemoveAll(l => l.Age > Rise + l.Fall);
        if (float.IsInfinity(_every)) return false;

        _rest -= dt;
        _dark = dark ? _dark + dt : 0f;
        if (!dark)
        {
            _asked = false;
            _answer = null;
        }
        else if (!_asked && _dark >= DarkFor)
        {
            // Asked once each time her light goes out.
            _asked = true;
            if (_rest <= 0f && _rng.NextFloat() < AnswerChance && Place(her, velocity, view, open) is { } far)
            {
                _answer = Make(far, AnswerFall, answers: true);
                _beats = 3 + _rng.Int(3);
                _rest = AnswerRest;
            }
        }
        if (_answer is { } who && beat)
        {
            Lights.Add(new Light { At = who.At, Tone = who.Tone, Strength = who.Strength, Size = who.Size, Fall = who.Fall, Answers = true });
            if (--_beats == 0) _answer = null;
            return true;
        }

        _next -= dt;
        if (_next > 0f || _answer is not null) return false;
        if (Place(her, velocity, view, open) is not { } at)
        {
            // (No open water about her: tried again a little later.)
            _next = 2f;
            return false;
        }
        _next = _every * _rng.Range(0.5f, 1.5f);
        Lights.Add(Make(at, Fall, answers: false));
        return true;
    }

    Light Make(Vector2 at, float fall, bool answers) => new()
    {
        At = at, Tone = _rng.Int(Tones.Length), Strength = _rng.Range(0.45f, 1f), Size = _rng.Range(0.7f, 1.3f), Fall = fall, Answers = answers,
    };

    /// <summary>A place far off on the screen, in open water and off the way she swims.</summary>
    Vector2? Place(Vector2 her, Vector2 velocity, float view, Func<Vector2, bool> open)
    {
        var heading = velocity.LengthSquared() > 1f ? Vector2.Normalize(velocity) : Vector2.Zero;
        for (int i = 0; i < 24; i++)
        {
            float a = _rng.Range(0f, MathF.Tau);
            var toward = new Vector2(MathF.Cos(a), MathF.Sin(a));
            if (Vector2.Dot(toward, heading) > 0.7f) continue;
            var at = her + toward * (view * _rng.Range(0.62f, 0.95f));
            if (open(at)) return at;
        }
        return null;
    }

    /// <summary>The family of a dive, in the order they go out: the same lights leave the Hollow Moon at its end.</summary>
    public static IReadOnlyList<Kin> Family(ulong seed)
    {
        var rng = new Rng(seed).Stream("swarm:family");
        int count = 9 + rng.Int(4);
        float turn = rng.Range(0f, MathF.Tau);
        var family = new Kin[count];
        for (int i = 0; i < count; i++)
        {
            // Round her, evenly enough that no two lie on each other, near and far.
            float a = turn + (i * 5 % count + rng.Range(-0.25f, 0.25f)) * MathF.Tau / count, r = rng.Range(2.2f, 6.5f);
            float gone = 2.4f + (SinkSeconds - 2.4f) * (i + rng.Range(-0.2f, 0f)) / (count - 1);
            family[i] = new Kin(new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, i % Tones.Length, rng.Range(0.4f, 1f), rng.Range(0.6f, 1.2f), gone);
        }
        return family;
    }
}
