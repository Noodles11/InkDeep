using System;
using Godot;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The corruption field as a texture (docs/CORRUPTION.md): R its ink density, G the gold of corruption dying, one texel
/// per half-metre cell. The floor and map views read this texture.
/// The gold is worked out here, from how fast each cell's density falls: cleansing always reads as light spreading. Ink a
/// creature drinks (CorruptionField.Drunk) is not cleansed: it just goes, leaving the ground dark and empty.
/// It uploads at most 30 times a second, and only while something changes.
/// </summary>
public sealed class CorruptionTexture
{
    const int N = CorruptionField.N;
    /// <summary>The upload interval and the speed at which a cleansed cell lights up and fades.</summary>
    const float Interval = 1f / 30f, BurnFade = 6f, BurnGain = 4f;

    readonly Image _image;
    readonly byte[] _bytes = new byte[N * N * 2];
    readonly float[] _prev = new float[N * N];
    readonly float[] _burn = new float[N * N];
    readonly float[] _drunk = new float[N * N];
    int _version = -1;
    float _clock;
    bool _burning;

    public ImageTexture Texture { get; }

    /// <summary>The cells cleansed since the last upload, and by how much (InkVapour lifts ink off them).</summary>
    public readonly System.Collections.Generic.List<(int Cell, float Drop)> Drops = new();

    public CorruptionTexture(CorruptionField field)
    {
        Array.Copy(field.Density, _prev, _prev.Length);
        Array.Copy(field.Drunk, _drunk, _drunk.Length);
        Fill(field, 0f);
        _image = Image.CreateFromData(N, N, false, Image.Format.Rg8, _bytes);
        Texture = ImageTexture.CreateFromImage(_image);
        _version = field.Version;
    }

    public void Update(CorruptionField field, float dt)
    {
        _clock += dt;
        if (_clock < Interval || (field.Version == _version && !_burning)) return;
        Fill(field, _clock);
        _clock = 0f;
        _version = field.Version;
        _image.SetData(N, N, false, Image.Format.Rg8, _bytes);
        Texture.Update(_image);
    }

    void Fill(CorruptionField field, float dt)
    {
        var d = field.Density;
        bool burning = false;
        Drops.Clear();
        float fade = BurnFade * dt;
        for (int i = 0; i < d.Length; i++)
        {
            float v = d[i];
            // What a creature drank is gone without light.
            float drank = field.Drunk[i] - _drunk[i];
            _drunk[i] = field.Drunk[i];
            float drop = _prev[i] - v - drank;
            float b = _burn[i];
            if (drop > 0.02f && dt > 0f) Drops.Add((i, drop));
            b = drop > 0f ? MathF.Min(1f, b + drop * BurnGain) : MathF.Max(0f, b - fade);
            _burn[i] = b;
            _prev[i] = v;
            if (b > 0f) burning = true;
            _bytes[i * 2] = (byte)(MathF.Min(v, 1f) * 255f);
            _bytes[i * 2 + 1] = (byte)(b * 255f);
        }
        _burning = burning;
    }
}
