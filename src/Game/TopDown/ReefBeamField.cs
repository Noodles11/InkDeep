using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using InkDeep.Core;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// One row per drawn beam. The renderer uses the same ray stops for the beam, its shadows and reef contact. Her beam split
/// into rays by her pearls is drawn as one fan where its rays touch or nearly do: a single row across all of them, its
/// rays' colours blended along it, so no seam or dark gap shows between them (the rays still strike on their own).
/// </summary>
sealed class ReefBeamField(float raySpacing = 0.17f, float contactScale = 1f)
{
    public delegate float RayTrace(SVec from, SVec direction, float range, out bool hit);

    const int Header = 4, MaxSegments = 128, Width = Header + MaxSegments + 1;
    const float ShortContact = 0.4f, FullContact = 2.4f;
    /// <summary>Past this half-angle a row may open right round (her whirl's round light), else it stays in front of her.</summary>
    const float Wide = 1.5f, RoundThinner = 0.45f;
    static float HalfAt(LightEmitter beam, float distance) => MathF.Min(beam.HalfAngle > Wide ? MathF.PI : Wide, beam.HalfAt(distance));
    const float NeighbourDistance = 0.54f, MaxContactGap = 2.0f;
    static readonly StringName FieldName = "reef_beam_field", CountName = "reef_beam_count", BoundsName = "reef_beam_bounds";

    readonly List<LightEmitter> _active = new(), _drawn = new(), _group = new(), _fans = new();
    // Per drawn row, its rays' axes (radians from the row's own) and colours: First/Count into _axes; Count 0 for one ray.
    readonly List<(int First, int Count)> _fanOf = new();
    readonly List<(float Angle, Color Tint)> _axes = new();
    readonly List<bool> _taken = new();
    // Per drawn row, whether it is a ray born where her light met a wall (PlanePaths: drawn fainter, under her own).
    readonly List<bool> _bornRow = new();
    readonly SVec[] _hits = new SVec[MaxSegments + 1];
    readonly float[] _arcLength = new float[MaxSegments + 1];
    byte[] _packed = Array.Empty<byte>();
    Image? _image;
    ImageTexture? _texture;
    int _capacity, _count;

    public void Sync(PlaneWorld world, ReefLightContour? contour = null, Func<SVec, bool>? terrain = null,
        RayTrace? trace = null, Func<SVec, bool>? joinsContact = null)
    {
        _active.Clear();
        foreach (var light in world.Lights.All)
            if (light.Shape == LightShape.Cone && light.Shining && light.Range > 0.1f) _active.Add(light);
        if (_active.Count == 0)
        {
            Hide();
            return;
        }

        Gather(world);
        EnsureCapacity(_drawn.Count);
        var data = MemoryMarshal.Cast<byte, float>(_packed.AsSpan());
        var low = new SVec(float.PositiveInfinity);
        var high = new SVec(float.NegativeInfinity);
        for (int row = 0; row < _drawn.Count; row++)
        {
            var beam = _drawn[row];
            var (firstAxis, axisCount) = _fanOf[row];
            var values = data.Slice(row * Width * 4, Width * 4);
            float span = beam.LineRadius > 0f ? MathF.Atan2(beam.LineRadius * 1.3f, 0.28f) : beam.HalfAt(beam.Range) * 1.10f;
            span = Math.Clamp(span, 0.001f, beam.HalfAngle > Wide ? MathF.PI : MathF.PI * 0.5f);
            // An even number of segments keeps one ray along the beam axis, including for a narrow lance.
            int segments = Math.Clamp(2 * (int)MathF.Ceiling(span * beam.Range / raySpacing), 12, MaxSegments);
            var tint = axisCount > 0 ? _axes[firstAxis].Tint : Tint(world, beam);
            bool blend = false;
            for (int k = 1; k < axisCount; k++) blend |= _axes[firstAxis + k].Tint != tint;

            Put(values, 0, beam.Position.X, beam.Position.Y, beam.Direction.X, beam.Direction.Y);
            Put(values, 1, beam.Range, beam.HalfAngle, beam.Flare, beam.LineRadius);
            // (Run together all round her as she whirls, the same light is spread thinner.)
            float thin = 1f - RoundThinner * MathUtil.Smoothstep((beam.HalfAngle - Wide) / (MathF.PI - Wide));
            Put(values, 2, tint.R, tint.G, tint.B, Math.Clamp(beam.Intensity / LightTuning.BeamIntensity, 0f, 1f) * thin);
            Put(values, 3, span, segments, _bornRow[row] ? 1f : 0f, 0f);

            low = SVec.Min(low, beam.Position);
            high = SVec.Max(high, beam.Position);
            for (int i = 0; i <= segments; i++)
            {
                float angle = span * (2f * i / segments - 1f);
                var (sin, cos) = MathF.SinCos(angle);
                var direction = new SVec(cos * beam.Direction.X - sin * beam.Direction.Y, sin * beam.Direction.X + cos * beam.Direction.Y);
                bool hit;
                float reach = trace is not null ? trace(beam.Position, direction, beam.Range, out hit)
                    : world.LineReach(beam.Position, direction, beam.Range, out hit, terrain);
                var at = beam.Position + direction * reach;
                float side = beam.LineRadius > 0f ? MathF.Abs(sin) * reach / beam.LineRadius
                    : MathF.Abs(angle) / MathF.Max(1e-4f, HalfAt(beam, reach));
                var ahead = at + direction * 0.07f;
                // (A creature's body it stopped at takes its contact as the reef does: 0.234.0.)
                bool wall = side < 1.08f && hit && (trace is not null || (terrain?.Invoke(ahead) ?? world.StopsLight(ahead)) || AtBody(world, at));
                _hits[i] = at;
                Put(values, Header + i, reach, wall ? 1f : 0f, 0f, blend ? Pack(FanTint(firstAxis, axisCount, angle)) : 0f);
                low = SVec.Min(low, at);
                high = SVec.Max(high, at);
            }
            ShapeContacts(beam, values, segments, contour, joinsContact);
        }

        _image!.SetData(Width, _capacity, false, Image.Format.Rgbaf, _packed);
        _texture!.Update(_image);
        RenderingServer.GlobalShaderParameterSet(BoundsName, new Vector4(low.X - 0.6f, low.Y - 0.6f, high.X + 0.6f, high.Y + 0.6f));
        _count = _drawn.Count;
        RenderingServer.GlobalShaderParameterSet(CountName, _count);
    }

    /// <summary>Whether a ray's stop lies on the rim of a body in her light's way (PlaneWorld.LightBodies: the rays stop at 0.85 of one).</summary>
    static bool AtBody(PlaneWorld world, SVec at)
    {
        var bodies = world.LightBodies;
        for (int b = 0; b < bodies.Count; b++)
            if (SVec.Distance(at, bodies[b].At) <= bodies[b].R * 0.85f + 0.05f) return true;
        return false;
    }

    static Color Tint(PlaneWorld world, LightEmitter beam)
    {
        var hue = world.RayHue(beam);
        return (world.LightSet || hue == LightHue.None ? HerColor.Light : LightColour.Of(hue)).SrgbToLinear();
    }

    /// <summary>
    /// The rows to draw: each beam on its own, except her rays from one point that touch or nearly do (a gap narrower
    /// than the narrower one's half-width), which are drawn as one fan spanning them all.
    /// </summary>
    void Gather(PlaneWorld world)
    {
        _drawn.Clear();
        _fanOf.Clear();
        _bornRow.Clear();
        _axes.Clear();
        _taken.Clear();
        for (int i = 0; i < _active.Count; i++) _taken.Add(false);
        int fans = 0;
        for (int i = 0; i < _active.Count; i++)
        {
            if (_taken[i]) continue;
            var reference = _active[i];
            _group.Clear();
            for (int j = i; j < _active.Count; j++)
            {
                var ray = _active[j];
                if (_taken[j] || j != i && (ray.Position != reference.Position || ray.Owner != reference.Owner
                    || ray.LineRadius > 0f || reference.LineRadius > 0f || MathF.Abs(ray.Range - reference.Range) > 0.15f * reference.Range)) continue;
                _taken[j] = true;
                _group.Add(ray);
            }
            _group.Sort((a, b) => AngleFrom(reference, a).CompareTo(AngleFrom(reference, b)));
            for (int start = 0; start < _group.Count;)
            {
                int end = start;
                while (end + 1 < _group.Count)
                {
                    var (a, b) = (_group[end], _group[end + 1]);
                    float gap = AngleFrom(reference, b) - b.HalfAngle - (AngleFrom(reference, a) + a.HalfAngle);
                    if (gap >= MathF.Min(a.HalfAngle, b.HalfAngle)) break;
                    end++;
                }
                _bornRow.Add(world.BornOf(_group[start]) is not null);
                if (end == start)
                {
                    _drawn.Add(_group[start]);
                    _fanOf.Add((0, 0));
                }
                else _drawn.Add(Fan(world, reference, start, end, fans++));
                start = end + 1;
            }
        }
    }

    LightEmitter Fan(PlaneWorld world, LightEmitter reference, int start, int end, int index)
    {
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity, range = 0f, intensity = 0f;
        for (int k = start; k <= end; k++)
        {
            var ray = _group[k];
            float angle = AngleFrom(reference, ray);
            lo = MathF.Min(lo, angle - ray.HalfAngle);
            hi = MathF.Max(hi, angle + ray.HalfAngle);
            range = MathF.Max(range, ray.Range);
            intensity = MathF.Max(intensity, ray.Intensity);
        }
        float centre = (lo + hi) * 0.5f, half = (hi - lo) * 0.5f, flare = 0f;
        _fanOf.Add((_axes.Count, end - start + 1));
        for (int k = start; k <= end; k++)
        {
            var ray = _group[k];
            _axes.Add((AngleFrom(reference, ray) - centre, Tint(world, ray)));
            // Its outer rays widen along their length as before (Lean and Flare), so the fan's edges do too.
            flare = MathF.Max(flare, ray.Flare * ray.HalfAngle / MathF.Max(half, 1e-4f));
        }
        while (_fans.Count <= index) _fans.Add(new LightEmitter { Owner = reference.Owner, Shape = LightShape.Cone });
        if (_fans[index].Owner != reference.Owner) _fans[index] = new LightEmitter { Owner = reference.Owner, Shape = LightShape.Cone };
        var fan = _fans[index];
        var (sin, cos) = MathF.SinCos(centre);
        fan.Position = reference.Position;
        fan.Direction = new SVec(cos * reference.Direction.X - sin * reference.Direction.Y, sin * reference.Direction.X + cos * reference.Direction.Y);
        fan.HalfAngle = half;
        fan.Flare = flare;
        fan.Range = range;
        fan.Intensity = intensity;
        fan.Carry = reference.Carry;
        return fan;
    }

    static float AngleFrom(LightEmitter reference, LightEmitter ray) =>
        MathF.Atan2(reference.Direction.X * ray.Direction.Y - reference.Direction.Y * ray.Direction.X, SVec.Dot(reference.Direction, ray.Direction));

    /// <summary>A fan's colour at an angle from its axis: blended between the two rays either side of it.</summary>
    Color FanTint(int first, int count, float angle)
    {
        if (angle <= _axes[first].Angle) return _axes[first].Tint;
        for (int k = first; k < first + count - 1; k++)
        {
            var (a, b) = (_axes[k], _axes[k + 1]);
            if (angle <= b.Angle) return a.Tint.Lerp(b.Tint, (angle - a.Angle) / MathF.Max(b.Angle - a.Angle, 1e-4f));
        }
        return _axes[first + count - 1].Tint;
    }

    /// <summary>A colour packed in one float (8 bits a channel, exact in a float's 24-bit mantissa); 0 is none.</summary>
    static float Pack(Color c)
    {
        int r = (int)(Math.Clamp(c.R, 0f, 1f) * 255f + 0.5f), g = (int)(Math.Clamp(c.G, 0f, 1f) * 255f + 0.5f), b = (int)(Math.Clamp(c.B, 0f, 1f) * 255f + 0.5f);
        return (r << 16 | g << 8 | b) + 1;
    }

    static void Put(Span<float> row, int column, float x, float y, float z, float w)
    {
        int i = column * 4;
        row[i] = x;
        row[i + 1] = y;
        row[i + 2] = z;
        row[i + 3] = w;
    }

    void EnsureCapacity(int count)
    {
        if (count <= _capacity) return;
        _capacity = Math.Max(count, Math.Max(4, _capacity * 2));
        _packed = new byte[Width * _capacity * 4 * sizeof(float)];
        _image?.Dispose();
        _texture?.Dispose();
        _image = Image.CreateFromData(Width, _capacity, false, Image.Format.Rgbaf, _packed);
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(FieldName, _texture);
    }

    void ShapeContacts(LightEmitter beam, Span<float> row, int lastRay, ReefLightContour? contour, Func<SVec, bool>? joinsContact)
    {
        for (int first = 0; first <= lastRay;)
        {
            if (row[(Header + first) * 4 + 1] == 0f)
            {
                first++;
                continue;
            }

            int end = first;
            _arcLength[end] = 0f;
            while (end < lastRay && row[(Header + end + 1) * 4 + 1] > 0f)
            {
                var a = _hits[end];
                var b = _hits[end + 1];
                float gap = SVec.Distance(a, b);
                // Rays at either side of a shadow may hit different parts of the reef.
                var middle = (a + b) * 0.5f;
                bool linked = gap <= MaxContactGap * contactScale && (joinsContact?.Invoke(middle)
                    ?? (gap <= NeighbourDistance || contour?.NearEdge(middle, 0.28f) == true));
                if (!linked) break;
                _arcLength[end + 1] = _arcLength[end] + gap;
                end++;
            }

            float length = _arcLength[end];
            float size = MathUtil.Smoothstep((length / contactScale - ShortContact) / (FullContact - ShortContact));
            if (size > 0f)
            {
                float centre = length * 0.5f;
                int mid = first;
                while (_arcLength[mid + 1] < centre) mid++;
                float blend = (centre - _arcLength[mid]) / (_arcLength[mid + 1] - _arcLength[mid]);
                float peak = size * contactScale * ContactHeight(beam, SVec.Lerp(_hits[mid], _hits[mid + 1], blend));
                for (int i = first + 1; i < end; i++)
                    row[(Header + i) * 4 + 2] = peak * MathF.Sin(MathF.PI * _arcLength[i] / length);
            }
            first = end + 1;
        }
    }

    static float ContactHeight(LightEmitter beam, SVec at)
    {
        var delta = at - beam.Position;
        float distance = delta.Length();
        // (Opened right round her, as high everywhere as her light reaches.)
        if (beam.HalfAngle > Wide) return MathF.Min(4f, MathF.Sqrt(MathF.Max(0f, beam.Range * beam.Range - distance * distance)));
        float across = SVec.Dot(delta, new SVec(-beam.Direction.Y, beam.Direction.X));
        float radius = beam.LineRadius > 0f ? beam.LineRadius
            : SVec.Dot(delta, beam.Direction) * MathF.Tan(HalfAt(beam, distance));
        float heightSquared = MathF.Min(radius * radius - across * across, beam.Range * beam.Range - distance * distance);
        return MathF.Min(4f, MathF.Sqrt(MathF.Max(0f, heightSquared)));
    }

    public void Hide()
    {
        if (_count == 0) return;
        _count = 0;
        RenderingServer.GlobalShaderParameterSet(CountName, 0);
    }

    public void Release()
    {
        Hide();
        _image?.Dispose();
        _texture?.Dispose();
        _image = null;
        _texture = null;
        _packed = Array.Empty<byte>();
        _capacity = 0;
    }
}
