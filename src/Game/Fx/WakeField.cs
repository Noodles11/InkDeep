using System;
using Godot;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.Fx;

/// <summary>Bakes the same water velocity strokes that carry nearby bodies into the refraction texture.</summary>
public sealed class WakeField
{
    const int Resolution = 192;
    readonly float[] _push = new float[Resolution * Resolution * 2];
    readonly byte[] _bytes = new byte[Resolution * Resolution * 2];
    Image? _image;
    float _cell;

    public ImageTexture? Texture { get; private set; }
    public Vector2 Origin { get; private set; }
    public float Span { get; private set; }
    public bool Active { get; private set; }

    public void Clear() => Active = false;

    public void Step(WaterMotion motion, SVec centre, SVec offset, float span)
    {
        Span = Math.Clamp(MathF.Ceiling(span / 8f) * 8f, 32f, 160f);
        _cell = Span / Resolution;
        var seaCentre = centre + offset;
        var corner = new SVec(MathF.Floor((seaCentre.X - Span * 0.5f) / _cell), MathF.Floor((seaCentre.Y - Span * 0.5f) / _cell)) * _cell - offset;
        Origin = new Vector2(corner.X, corner.Y);
        Active = false;
        Array.Clear(_push);
        foreach (var s in motion.Strokes)
        {
            if (s.Body is Murkling { Present: true, Illuminated: false }) continue;
            Stamp(s with { Head = s.Head - corner, Tail = s.Tail - corner });
        }
        if (!Active) return;

        for (int i = 0; i < _push.Length; i++)
            _bytes[i] = (byte)Math.Clamp(MathF.Round(128f + _push[i] * 127f), 0f, 255f);
        if (_image is null)
        {
            _image = Image.CreateFromData(Resolution, Resolution, false, Image.Format.Rg8, _bytes);
            Texture = ImageTexture.CreateFromImage(_image);
        }
        else
        {
            _image.SetData(Resolution, Resolution, false, Image.Format.Rg8, _bytes);
            Texture!.Update(_image);
        }
    }

    void Stamp(WakeStroke s)
    {
        var low = (SVec.Min(s.Head, s.Tail) - new SVec(s.Width)) / _cell;
        var high = (SVec.Max(s.Head, s.Tail) + new SVec(s.Width)) / _cell;
        for (int y = Math.Max(0, (int)MathF.Floor(low.Y)); y < Resolution && y <= high.Y; y++)
        for (int x = Math.Max(0, (int)MathF.Floor(low.X)); x < Resolution && x <= high.X; x++)
        {
            var point = new SVec((x + 0.5f) * _cell, (y + 0.5f) * _cell);
            var push = s.FlowAt(point);
            int i = (y * Resolution + x) * 2;
            if (push.LengthSquared() <= _push[i] * _push[i] + _push[i + 1] * _push[i + 1]) continue;
            _push[i] = push.X;
            _push[i + 1] = push.Y;
            Active = true;
        }
    }
}
