using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>Accumulates the coloured light and total intensity on the two-dimensional swim plane.
/// The simulation still supplies every ray stop. Each GPU tile visits only the lights whose bounds touch it.</summary>
sealed class PaperLightField(int size)
{
    const int Tile = 8, MaxRays = 80, Header = 12, Stride = Header + (MaxRays + 1) * 2;
    internal readonly record struct Ray(float Stop, float Feather);
    internal readonly record struct Bounds(int Left, int Top, int Right, int Bottom);

    const string Kernel = """
        #version 450
        layout(local_size_x = 8, local_size_y = 8) in;
        layout(rgba16f, set = 0, binding = 0) uniform restrict writeonly image2D field;
        layout(std430, set = 0, binding = 1) readonly restrict buffer Lights { float light[]; };
        layout(std430, set = 0, binding = 2) readonly restrict buffer Tiles { int indices[]; };
        layout(push_constant, std430) uniform Settings { float cell; int stride; int header; int crystal_rays; } settings;
        const float pi = 3.141592653589793;

        float transmission(vec2 limit, float distance, float from) {
            return 1.0 - smoothstep(limit.x - from, limit.x + limit.y, distance);
        }

        vec2 ray_at(int first, int sector) {
            int i = first + 2 * sector;
            return vec2(light[i], light[i + 1]);
        }

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            ivec2 size = imageSize(field);
            if (any(greaterThanEqual(pixel, size))) return;
            int tile = int(gl_WorkGroupID.y * gl_NumWorkGroups.x + gl_WorkGroupID.x);
            vec2 point = vec2(pixel) * settings.cell;
            vec4 value = vec4(0.0);
            for (int j = indices[tile]; j < indices[tile + 1]; j++) {
                int at = indices[j] * settings.stride;
                if (pixel.x < int(light[at + 8]) || pixel.y < int(light[at + 9]) ||
                    pixel.x > int(light[at + 10]) || pixel.y > int(light[at + 11])) continue;
                vec2 delta = point - vec2(light[at], light[at + 1]);
                float radius = light[at + 2];
                float d2 = dot(delta, delta);
                if (d2 >= radius * radius) continue;
                float distance = sqrt(d2);
                int rays = int(light[at + 3]);
                float angle = delta.x == 0.0 ? sign(delta.y) * pi * 0.5 : atan(delta.y, delta.x);
                float ray = (angle + pi) * float(rays) / (2.0 * pi);
                int s = clamp(int(ray), 0, rays - 1);
                float t = ray - float(s);
                int first = at + settings.header;
                vec2 r0 = ray_at(first, s);
                vec2 r1 = ray_at(first, s + 1);
                float edge;
                if (rays == settings.crystal_rays) {
                    float u = 1.0 - t, t2 = t * t, t3 = t2 * t;
                    float a = transmission(ray_at(first, (s + rays - 1) % rays), distance, 0.34);
                    float b = transmission(r0, distance, 0.34);
                    float c = transmission(r1, distance, 0.34);
                    float d = transmission(ray_at(first, (s + 2) % rays), distance, 0.34);
                    edge = (a * u * u * u + b * (4.0 - 6.0 * t2 + 3.0 * t3)
                        + c * (1.0 + 3.0 * (t + t2 - t3)) + d * t3) / 6.0;
                } else {
                    edge = transmission(mix(r0, r1, t), distance, 0.17);
                }
                float fade = 1.0 - smoothstep(radius * 0.22, radius, distance);
                float energy = fade * edge * light[at + 7];
                value += vec4(light[at + 4], light[at + 5], light[at + 6], 1.0) * energy;
            }
            imageStore(field, pixel, value);
        }
        """;

    readonly int _tiles = (size + Tile - 1) / Tile;
    readonly List<Bounds> _bounds = new();
    float[] _lights = Array.Empty<float>();
    int[] _offsets = Array.Empty<int>(), _indices = Array.Empty<int>();
    readonly Texture2Drd _texture = new();
    Rid _shader, _pipeline, _target, _lightBuffer, _tileBuffer;
    uint _lightCapacity, _tileCapacity;
    volatile bool _ready, _failed, _closed;

    internal bool Ready => _ready && !_failed;
    internal bool Failed => _failed;
    internal Texture2D Texture => _texture;

    internal void Begin() => _bounds.Clear();

    internal void Add(SVec at, float radius, float intensity, Color colour, Bounds bounds, ReadOnlySpan<Ray> rays)
    {
        int first = _bounds.Count * Stride;
        if (_lights.Length < first + Stride)
            Array.Resize(ref _lights, Math.Max(first + Stride, Math.Max(Stride * 16, 2 * _lights.Length)));
        var data = _lights.AsSpan(first, Stride);
        data[0] = at.X;
        data[1] = at.Y;
        data[2] = radius;
        data[3] = rays.Length - 1;
        data[4] = colour.R;
        data[5] = colour.G;
        data[6] = colour.B;
        data[7] = intensity;
        data[8] = bounds.Left;
        data[9] = bounds.Top;
        data[10] = bounds.Right;
        data[11] = bounds.Bottom;
        MemoryMarshal.Cast<Ray, float>(rays).CopyTo(data[Header..]);
        _bounds.Add(bounds);
    }

    internal void Submit(float cell, int crystalRays)
    {
        if (_failed || _closed) return;
        int tileCount = _tiles * _tiles;
        if (_offsets.Length == 0) _offsets = new int[tileCount];
        Array.Clear(_offsets);
        foreach (var b in _bounds)
            for (int y = b.Top / Tile; y <= b.Bottom / Tile; y++)
                for (int x = b.Left / Tile; x <= b.Right / Tile; x++)
                    _offsets[y * _tiles + x]++;

        int next = tileCount + 1;
        for (int i = 0; i < tileCount; i++)
        {
            int count = _offsets[i];
            _offsets[i] = next;
            next += count;
        }
        if (_indices.Length < next) Array.Resize(ref _indices, Math.Max(next, 2 * _indices.Length));
        _offsets.CopyTo(_indices, 0);
        _indices[tileCount] = next;
        for (int i = 0; i < _bounds.Count; i++)
        {
            var b = _bounds[i];
            for (int y = b.Top / Tile; y <= b.Bottom / Tile; y++)
                for (int x = b.Left / Tile; x <= b.Right / Tile; x++)
                    _indices[_offsets[y * _tiles + x]++] = i;
        }

        // A submitted frame owns its bytes until the render thread has uploaded them.
        var lightData = MemoryMarshal.AsBytes(_lights.AsSpan(0, _bounds.Count * Stride));
        var tileData = MemoryMarshal.AsBytes(_indices.AsSpan(0, next));
        int lightBytes = lightData.Length, tileBytes = tileData.Length;
        var lights = ArrayPool<byte>.Shared.Rent(lightBytes);
        var tiles = ArrayPool<byte>.Shared.Rent(tileBytes);
        lightData.CopyTo(lights);
        tileData.CopyTo(tiles);
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            try { Render(lights.AsSpan(0, lightBytes), tiles.AsSpan(0, tileBytes), cell, crystalRays); }
            finally
            {
                ArrayPool<byte>.Shared.Return(lights);
                ArrayPool<byte>.Shared.Return(tiles);
            }
        }));
    }

    void Render(ReadOnlySpan<byte> lights, ReadOnlySpan<byte> tiles, float cell, int crystalRays)
    {
        if (_closed || _failed || RenderingServer.GetRenderingDevice() is not { } rd) return;
        if (!_pipeline.IsValid && !Create(rd)) return;
        if (!Upload(rd, ref _lightBuffer, ref _lightCapacity, lights) ||
            !Upload(rd, ref _tileBuffer, ref _tileCapacity, tiles))
        {
            _failed = true;
            return;
        }
        using var output = Uniform(0, RenderingDevice.UniformType.Image, _target);
        using var emitters = Uniform(1, RenderingDevice.UniformType.StorageBuffer, _lightBuffer);
        using var cells = Uniform(2, RenderingDevice.UniformType.StorageBuffer, _tileBuffer);
        var bindings = UniformSetCacheRD.GetCache(_shader, 0, [output, emitters, cells]);
        if (!bindings.IsValid) { _failed = true; return; }
        Span<int> args = stackalloc int[] { BitConverter.SingleToInt32Bits(cell), Stride, Header, crystalRays };
        long work = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(work, _pipeline);
        rd.ComputeListBindUniformSet(work, bindings, 0);
        rd.ComputeListSetPushConstant(work, MemoryMarshal.AsBytes(args), 16);
        rd.ComputeListDispatch(work, (uint)_tiles, (uint)_tiles, 1);
        rd.ComputeListEnd();
        _ready = true;
    }

    bool Create(RenderingDevice rd)
    {
        using var source = new RDShaderSource { SourceCompute = Kernel };
        using var words = rd.ShaderCompileSpirVFromSource(source);
        string error = words.GetStageCompileError(RenderingDevice.ShaderStage.Compute);
        if (error.Length > 0)
        {
            GD.PushWarning($"Paper light field: {error}");
            _failed = true;
            return false;
        }
        _shader = rd.ShaderCreateFromSpirV(words);
        if (_shader.IsValid) _pipeline = rd.ComputePipelineCreate(_shader);
        using var format = new RDTextureFormat
        {
            Width = (uint)size, Height = (uint)size, Format = RenderingDevice.DataFormat.R16G16B16A16Sfloat,
            UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit,
        };
        if (!rd.TextureIsFormatSupportedForUsage(format.Format, format.UsageBits))
        {
            _failed = true;
            return false;
        }
        using var view = new RDTextureView();
        _target = rd.TextureCreate(format, view);
        _failed = !_pipeline.IsValid || !_target.IsValid;
        if (!_failed) _texture.TextureRdRid = _target;
        return !_failed;
    }

    static RDUniform Uniform(int binding, RenderingDevice.UniformType type, Rid id)
    {
        var uniform = new RDUniform { Binding = binding, UniformType = type };
        uniform.AddId(id);
        return uniform;
    }

    static bool Upload(RenderingDevice rd, ref Rid buffer, ref uint capacity, ReadOnlySpan<byte> data)
    {
        if (!buffer.IsValid || data.Length > capacity)
        {
            if (buffer.IsValid) rd.FreeRid(buffer);
            capacity = Math.Max(16, Math.Max((uint)data.Length, 2 * capacity));
            buffer = rd.StorageBufferCreate(capacity);
        }
        return buffer.IsValid && (data.Length == 0 || rd.BufferUpdate(buffer, 0, (uint)data.Length, data) == Error.Ok);
    }

    internal void Release()
    {
        _closed = true;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            if (RenderingServer.GetRenderingDevice() is { } rd)
            {
                _texture.TextureRdRid = default;
                if (_target.IsValid) rd.FreeRid(_target);
                if (_lightBuffer.IsValid) rd.FreeRid(_lightBuffer);
                if (_tileBuffer.IsValid) rd.FreeRid(_tileBuffer);
                if (_pipeline.IsValid) rd.FreeRid(_pipeline);
                if (_shader.IsValid) rd.FreeRid(_shader);
            }
            _texture.Dispose();
        }));
    }
}
