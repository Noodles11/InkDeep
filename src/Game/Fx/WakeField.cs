using System;
using Godot;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.Fx;

/// <summary>
/// Bakes the same water velocity strokes that carry nearby bodies into the refraction texture. The stamping runs on a
/// worker thread (0.281.0: it cost 2-4 ms a frame on the main one) and is shown a frame later.
/// </summary>
public sealed class WakeField
{
    const int Resolution = 192;
    readonly float[] _push = new float[Resolution * Resolution * 2];
    readonly byte[] _bytes = new byte[Resolution * Resolution * 2];
    readonly System.Collections.Generic.List<WakeStroke> _strokes = new();
    Image? _image;
    float _cell;
    System.Threading.Tasks.Task<bool>? _job;
    // (The job's corner in sea coordinates, so it lands right even if the window has shifted since it set off.)
    SVec _jobCorner;
    float _jobSpan;

    public ImageTexture? Texture { get; private set; }
    public Vector2 Origin { get; private set; }
    public float Span { get; private set; }
    public bool Active { get; private set; }

    public void Clear()
    {
        Active = false;
        _job?.Wait();
        _job = null;
    }

    public void Step(WaterMotion motion, SVec centre, SVec offset, float span)
    {
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            Active = done.Result;
            if (Active) Show(_jobCorner - offset, _jobSpan);
        }
        if (_job is not null) return;
        float jobSpan = Math.Clamp(MathF.Ceiling(span / 8f) * 8f, 32f, 160f);
        float cell = jobSpan / Resolution;
        var seaCentre = centre + offset;
        var seaCorner = new SVec(MathF.Floor((seaCentre.X - jobSpan * 0.5f) / cell), MathF.Floor((seaCentre.Y - jobSpan * 0.5f) / cell)) * cell;
        var corner = seaCorner - offset;
        _strokes.Clear();
        foreach (var s in motion.Strokes)
        {
            if (s.Body is Murkling { Present: true, Illuminated: false }) continue;
            _strokes.Add(s with { Head = s.Head - corner, Tail = s.Tail - corner });
        }
        _jobCorner = seaCorner;
        _jobSpan = jobSpan;
        _cell = cell;
        _job = System.Threading.Tasks.Task.Run(Bake);
    }

    bool Bake()
    {
        Array.Clear(_push);
        bool any = false;
        foreach (var s in _strokes) any |= Stamp(s);
        if (!any) return false;
        for (int i = 0; i < _push.Length; i++)
            _bytes[i] = (byte)Math.Clamp(MathF.Round(128f + _push[i] * 127f), 0f, 255f);
        return true;
    }

    void Show(SVec origin, float span)
    {
        Origin = new Vector2(origin.X, origin.Y);
        Span = span;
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

    bool Stamp(WakeStroke s)
    {
        bool any = false;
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
            any = true;
        }
        return any;
    }
}
