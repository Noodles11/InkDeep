using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>One row per active beam. The renderer uses the same ray stops for the beam, its shadows and reef contact.</summary>
sealed class ReefBeamField
{
    const int Header = 4, MaxSegments = 128, Width = Header + MaxSegments + 1;
    const float RaySpacing = 0.17f;
    const int SurfaceWidth = FiniteReef.MaxCellX - FiniteReef.MinCellX + 3;
    const int SurfaceHeight = FiniteReef.MaxCellZ - FiniteReef.MinCellZ + 3;
    static readonly StringName FieldName = "reef_beam_field", CountName = "reef_beam_count", BoundsName = "reef_beam_bounds";

    readonly List<LightEmitter> _active = new();
    readonly float[] _surface = new float[SurfaceWidth * SurfaceHeight];
    byte[] _packed = Array.Empty<byte>();
    Image? _image;
    ImageTexture? _texture;
    int _capacity, _count;
    bool? _surfaceOpened;

    public void Sync(PlaneWorld world, FiniteReef? reef, int band)
    {
        _active.Clear();
        foreach (var light in world.Lights.All)
            if (light.Shape == LightShape.Cone && light.Shining && light.Range > 0.1f) _active.Add(light);
        if (_active.Count == 0)
        {
            Hide();
            return;
        }

        var map = world.Map;
        if (reef is not null && _surfaceOpened != map.SecretFound) LoadSurface(reef, band, map.SecretFound);
        Func<SVec, bool>? terrain = reef is null ? null : at => at.X < 0f || at.Y < 0f || at.X > map.Size || at.Y > map.Size
            || SurfaceDensity(at + map.SeaOrigin) >= 0f;

        EnsureCapacity(_active.Count);
        var data = MemoryMarshal.Cast<byte, float>(_packed.AsSpan());
        var low = new SVec(float.PositiveInfinity);
        var high = new SVec(float.NegativeInfinity);
        for (int row = 0; row < _active.Count; row++)
        {
            var beam = _active[row];
            var values = data.Slice(row * Width * 4, Width * 4);
            float span = beam.LineRadius > 0f ? MathF.Atan2(beam.LineRadius * 1.3f, 0.28f) : beam.HalfAt(beam.Range) * 1.10f;
            span = Math.Clamp(span, 0.001f, MathF.PI * 0.5f);
            // An even number of segments keeps one ray along the beam axis, including for a narrow lance.
            int segments = Math.Clamp(2 * (int)MathF.Ceiling(span * beam.Range / RaySpacing), 12, MaxSegments);
            var hue = world.RayHue(beam);
            var tint = (world.LightSet || hue == LightHue.None ? HerColor.Light : LightColour.Of(hue)).SrgbToLinear();

            Put(values, 0, beam.Position.X, beam.Position.Y, beam.Direction.X, beam.Direction.Y);
            Put(values, 1, beam.Range, beam.HalfAngle, beam.Flare, beam.LineRadius);
            Put(values, 2, tint.R, tint.G, tint.B, Math.Clamp(beam.Intensity / LightTuning.BeamIntensity, 0f, 1f));
            Put(values, 3, span, segments, 0f, 0f);

            low = SVec.Min(low, beam.Position);
            high = SVec.Max(high, beam.Position);
            for (int i = 0; i <= segments; i++)
            {
                float angle = span * (2f * i / segments - 1f);
                var (sin, cos) = MathF.SinCos(angle);
                var direction = new SVec(cos * beam.Direction.X - sin * beam.Direction.Y, sin * beam.Direction.X + cos * beam.Direction.Y);
                float reach = world.LineReach(beam.Position, direction, beam.Range, out bool hit, terrain);
                var at = beam.Position + direction * reach;
                bool wall = hit && (terrain?.Invoke(at + direction * 0.07f) ?? world.StopsLight(at + direction * 0.07f));
                Put(values, Header + i, reach, wall ? 1f : 0f, 0f, 0f);
                low = SVec.Min(low, at);
                high = SVec.Max(high, at);
            }
        }

        _image!.SetData(Width, _capacity, false, Image.Format.Rgbaf, _packed);
        _texture!.Update(_image);
        RenderingServer.GlobalShaderParameterSet(BoundsName, new Vector4(low.X - 0.6f, low.Y - 0.6f, high.X + 0.6f, high.Y + 0.6f));
        _count = _active.Count;
        RenderingServer.GlobalShaderParameterSet(CountName, _count);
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

    void LoadSurface(FiniteReef reef, int band, bool opened)
    {
        for (int z = 0; z < SurfaceHeight; z++)
        for (int x = 0; x < SurfaceWidth; x++)
            _surface[z * SurfaceWidth + x] = reef.VisiblePlaneSample(FiniteReef.MinCellX + x - 1, FiniteReef.MinCellZ + z - 1, band, opened);
        _surfaceOpened = opened;
    }

    // The same Catmull-Rom section as reef_plane_line, read in absolute reef metres.
    float SurfaceDensity(SVec absolute)
    {
        var cell = absolute / ReefField.Cell - new SVec(FiniteReef.MinCellX - 1, FiniteReef.MinCellZ - 1);
        int x = (int)MathF.Floor(cell.X), z = (int)MathF.Floor(cell.Y);
        if (x < 1 || x + 2 >= SurfaceWidth || z < 1 || z + 2 >= SurfaceHeight) return OpenSea.Top;
        float u = cell.X - x, v = cell.Y - z;
        return Cubic(Row(z - 1), Row(z), Row(z + 1), Row(z + 2), v);

        float Row(int j)
        {
            int i = j * SurfaceWidth + x;
            return Cubic(_surface[i - 1], _surface[i], _surface[i + 1], _surface[i + 2], u);
        }
    }

    static float Cubic(float a, float b, float c, float d, float t) =>
        b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));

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
        _surfaceOpened = null;
    }
}
