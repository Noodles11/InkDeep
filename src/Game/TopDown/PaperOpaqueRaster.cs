using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>Rasterizes the nearest opaque surface in screen space, with depth for overlapping limbs and props.</summary>
sealed class PaperOpaqueRaster
{
    internal sealed record Shape(float[] Vertices, int[] Indices, Aabb Bounds);
    internal readonly record struct Draw(Shape Shape, Transform3D Pose, int Style, bool TwoSided, float ShellRibs);
    internal const int StyleWidth = 5;
    const int Stride = 9;

    const string Vertex = """
        #version 450
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        layout(location = 2) in vec3 marks;
        layout(location = 0) out vec3 view_normal;
        layout(location = 1) out vec3 vertex_marks;
        layout(location = 2) flat out vec2 draw_style;
        layout(set = 0, binding = 0, std140) uniform Camera { mat4 clip; } camera;
        struct Pose { mat4 model; vec4 normal_x; vec4 normal_y; vec4 normal_z; vec4 style; };
        layout(set = 0, binding = 1, std430) readonly buffer Poses { Pose data[]; } poses;
        layout(push_constant, std430) uniform Batch { uint start; } batch;
        void main() {
            Pose pose = poses.data[batch.start + uint(gl_InstanceIndex)];
            vec3 point = position;
            vertex_marks = marks;
            draw_style = pose.style.xy;
            if (pose.style.z > 0.0) {
                vec2 hinge = point.xz - vec2(-1.0, 0.0);
                float rib = cos(atan(hinge.y, hinge.x) * pose.style.z * 2.0);
                point += normal * rib * 0.05 * smoothstep(0.1, 0.6, length(hinge) * 0.5);
                vertex_marks = position;
            }
            gl_Position = camera.clip * pose.model * vec4(point, 1.0);
            gl_Position.y = -gl_Position.y;
            view_normal = normalize(mat3(pose.normal_x.xyz, pose.normal_y.xyz, pose.normal_z.xyz) * normal);
        }
        """;
    const string Fragment = """
        #version 450
        layout(location = 0) in vec3 view_normal;
        layout(location = 1) in vec3 vertex_marks;
        layout(location = 2) flat in vec2 draw_style;
        layout(location = 0) out vec4 surface;
        layout(location = 1) out vec4 marks;
        void main() {
            if (!gl_FrontFacing && draw_style.y < 0.5) discard;
            surface = vec4(gl_FrontFacing ? view_normal : -view_normal, gl_FragCoord.z);
            marks = vec4(vertex_marks, draw_style.x);
        }
        """;

    sealed record Buffers(Rid Vertices, Rid Triangles, Rid VertexArray, Rid IndexArray)
    {
        internal readonly List<Draw> Instances = new();
        internal void Free(RenderingDevice rd)
        {
            rd.FreeRid(IndexArray);
            rd.FreeRid(VertexArray);
            rd.FreeRid(Triangles);
            rd.FreeRid(Vertices);
        }
    }

    internal readonly Texture2Drd Surface = new(), Marks = new(), Styles = new();
    readonly Dictionary<Shape, Buffers> _meshes = new();
    readonly HashSet<Shape> _used = new();
    readonly List<Shape> _expired = new();
    Rid _shader, _pipeline, _camera, _transforms, _bindings, _framebuffer, _surface, _marks, _styles, _depth;
    long _format;
    Vector2I _size;
    Vector4[] _palette = [];
    Vector4[] _poseData = [];
    int _paletteLength;
    volatile bool _ready, _failed, _closed;
    internal bool Ready => _ready;
    internal bool Failed => _failed;

    internal void Present(Vector2I size, Projection clip, Projection view, Draw[] draws, Vector4[] styles) =>
        RenderingServer.CallOnRenderThread(Callable.From(() => Render(size, clip, view, draws, styles)));

    void Render(Vector2I size, Projection clip, Projection view, Draw[] draws, Vector4[] styles)
    {
        if (_closed || _failed || RenderingServer.GetRenderingDevice() is not { } rd) return;
        if (!_shader.IsValid && !CreateShader(rd) || _size != size && !Resize(rd, size))
        {
            _failed = true;
            _ready = false;
            return;
        }
        if (_palette.Length < styles.Length)
        {
            var old = _styles;
            int rows = Math.Max(16, 2 * styles.Length / StyleWidth);
            _palette = new Vector4[rows * StyleWidth];
            _styles = Texture(rd, new Vector2I(StyleWidth, rows), false, true);
            Styles.TextureRdRid = _styles;
            if (old.IsValid) rd.FreeRid(old);
        }
        if (_paletteLength != styles.Length || !styles.AsSpan().SequenceEqual(_palette.AsSpan(0, styles.Length)))
        {
            styles.CopyTo(_palette, 0);
            rd.TextureUpdate(_styles, 0, MemoryMarshal.AsBytes(_palette.AsSpan()));
            _paletteLength = styles.Length;
        }

        Span<Vector4> camera = stackalloc Vector4[4] { clip.X, clip.Y, clip.Z, clip.W };
        var cameraBytes = MemoryMarshal.AsBytes(camera);
        rd.BufferUpdate(_camera, 0, (uint)cameraBytes.Length, cameraBytes);
        _used.Clear();
        foreach (var buffers in _meshes.Values) buffers.Instances.Clear();
        foreach (var draw in draws)
        {
            _used.Add(draw.Shape);
            if (!_meshes.TryGetValue(draw.Shape, out var buffers))
                _meshes.Add(draw.Shape, buffers = Upload(rd, draw.Shape));
            buffers.Instances.Add(draw);
        }
        _expired.Clear();
        foreach (var shape in _meshes.Keys)
            if (!_used.Contains(shape)) _expired.Add(shape);
        foreach (var shape in _expired)
        {
            _meshes[shape].Free(rd);
            _meshes.Remove(shape);
        }

        int floats4 = draws.Length * 8;
        if (_poseData.Length < floats4) ResizePoses(rd, Math.Max(128, 2 * floats4));
        Vector3 Axis(Vector4 axis) => new(axis.X, axis.Y, axis.Z);
        Vector4 Direction(Vector3 vector) => new(vector.X, vector.Y, vector.Z, 0f);
        var viewBasis = new Basis(Axis(view.X), Axis(view.Y), Axis(view.Z));
        int at = 0;
        foreach (var buffers in _meshes.Values)
        foreach (var draw in buffers.Instances)
        {
            var model = new Projection(draw.Pose);
            var basis = draw.Pose.Basis;
            var normal = viewBasis * (Mathf.Abs(basis.Determinant()) > 1e-8f ? basis.Inverse().Transposed() : basis);
            _poseData[at++] = model.X;
            _poseData[at++] = model.Y;
            _poseData[at++] = model.Z;
            _poseData[at++] = model.W;
            _poseData[at++] = Direction(normal.X);
            _poseData[at++] = Direction(normal.Y);
            _poseData[at++] = Direction(normal.Z);
            _poseData[at++] = new Vector4(draw.Style, draw.TwoSided ? 1f : 0f, draw.ShellRibs, 0f);
        }
        var matrices = MemoryMarshal.AsBytes(_poseData.AsSpan(0, at));
        rd.BufferUpdate(_transforms, 0, (uint)matrices.Length, matrices);

        Color[] clear = [Colors.Transparent, Colors.Transparent];
        long work = rd.DrawListBegin(_framebuffer, RenderingDevice.DrawFlags.ClearColorAll | RenderingDevice.DrawFlags.ClearDepth, clear, 0f);
        rd.DrawListBindRenderPipeline(work, _pipeline);
        rd.DrawListBindUniformSet(work, _bindings, 0);
        Span<uint> start = stackalloc uint[1];
        start[0] = 0;
        foreach (var buffers in _meshes.Values)
        {
            rd.DrawListSetPushConstant(work, MemoryMarshal.AsBytes(start), sizeof(uint));
            rd.DrawListBindVertexArray(work, buffers.VertexArray);
            rd.DrawListBindIndexArray(work, buffers.IndexArray);
            uint count = (uint)buffers.Instances.Count;
            rd.DrawListDraw(work, true, count);
            start[0] += count;
        }
        rd.DrawListEnd();
        _ready = true;
    }

    bool CreateShader(RenderingDevice rd)
    {
        using var source = new RDShaderSource { SourceVertex = Vertex, SourceFragment = Fragment };
        using var spirv = rd.ShaderCompileSpirVFromSource(source);
        var error = spirv.GetStageCompileError(RenderingDevice.ShaderStage.Vertex)
            + spirv.GetStageCompileError(RenderingDevice.ShaderStage.Fragment);
        if (error.Length != 0)
        {
            GD.PushError($"Paper opaque raster: {error}");
            return false;
        }
        _shader = rd.ShaderCreateFromSpirV(spirv);
        _camera = rd.UniformBufferCreate(64);
        using var position = Attribute(0, 0);
        using var normal = Attribute(1, 3);
        using var marks = Attribute(2, 6);
        _format = rd.VertexFormatCreate([position, normal, marks]);
        return _shader.IsValid && _camera.IsValid;
    }

    void ResizePoses(RenderingDevice rd, int capacity)
    {
        Free(rd, [_bindings, _transforms]);
        _poseData = new Vector4[capacity];
        _transforms = rd.StorageBufferCreate((uint)(capacity * 4 * sizeof(float)));
        using var camera = new RDUniform { UniformType = RenderingDevice.UniformType.UniformBuffer, Binding = 0 };
        camera.AddId(_camera);
        using var poses = new RDUniform { UniformType = RenderingDevice.UniformType.StorageBuffer, Binding = 1 };
        poses.AddId(_transforms);
        _bindings = rd.UniformSetCreate([camera, poses], _shader, 0);
    }

    static RDVertexAttribute Attribute(uint location, uint offsetFloats) => new()
    {
        Location = location, Offset = offsetFloats * sizeof(float), Stride = Stride * sizeof(float),
        Format = RenderingDevice.DataFormat.R32G32B32Sfloat
    };

    bool Resize(RenderingDevice rd, Vector2I size)
    {
        var old = new[] { _pipeline, _framebuffer, _depth, _marks, _surface };
        var surfaceTexture = Texture(rd, size, false);
        var marksTexture = Texture(rd, size, false);
        var depthTexture = Texture(rd, size, true);
        var framebuffer = rd.FramebufferCreate([surfaceTexture, marksTexture, depthTexture]);
        using var raster = new RDPipelineRasterizationState { FrontFace = RenderingDevice.PolygonFrontFace.Clockwise };
        using var multisample = new RDPipelineMultisampleState();
        using var depth = new RDPipelineDepthStencilState
        {
            EnableDepthTest = true, EnableDepthWrite = true,
            DepthCompareOperator = RenderingDevice.CompareOperator.GreaterOrEqual
        };
        using var surface = new RDPipelineColorBlendStateAttachment();
        using var marks = new RDPipelineColorBlendStateAttachment();
        using var blend = new RDPipelineColorBlendState { Attachments = [surface, marks] };
        var pipeline = framebuffer.IsValid ? rd.RenderPipelineCreate(_shader, rd.FramebufferGetFormat(framebuffer), _format,
            RenderingDevice.RenderPrimitive.Triangles, raster, multisample, depth, blend) : default;
        if (!pipeline.IsValid)
        {
            Free(rd, [framebuffer, depthTexture, marksTexture, surfaceTexture]);
            return false;
        }
        _pipeline = pipeline;
        _framebuffer = framebuffer;
        _depth = depthTexture;
        _surface = surfaceTexture;
        _marks = marksTexture;
        Surface.TextureRdRid = _surface;
        Marks.TextureRdRid = _marks;
        // The RenderingServer wraps both textures in a shared view. Replace those views before releasing the backings.
        Free(rd, old);
        _size = size;
        return true;
    }

    static Rid Texture(RenderingDevice rd, Vector2I size, bool depth, bool styles = false)
    {
        using var format = new RDTextureFormat
        {
            Width = (uint)size.X, Height = (uint)size.Y,
            Format = depth ? RenderingDevice.DataFormat.D32Sfloat : RenderingDevice.DataFormat.R32G32B32A32Sfloat,
            UsageBits = depth ? RenderingDevice.TextureUsageBits.DepthStencilAttachmentBit :
                RenderingDevice.TextureUsageBits.SamplingBit | (styles
                    ? RenderingDevice.TextureUsageBits.CanUpdateBit : RenderingDevice.TextureUsageBits.ColorAttachmentBit)
        };
        using var view = new RDTextureView();
        return rd.TextureCreate(format, view);
    }

    Buffers Upload(RenderingDevice rd, Shape shape)
    {
        var vertex = MemoryMarshal.AsBytes(shape.Vertices.AsSpan());
        var index = MemoryMarshal.AsBytes(shape.Indices.AsSpan());
        var verts = rd.VertexBufferCreate((uint)vertex.Length, vertex, 0);
        var tris = rd.IndexBufferCreate((uint)shape.Indices.Length, RenderingDevice.IndexBufferFormat.Uint32, index, false, 0);
        return new Buffers(verts, tris,
            rd.VertexArrayCreate((uint)(shape.Vertices.Length / Stride), _format, [verts, verts, verts]),
            rd.IndexArrayCreate(tris, 0, (uint)shape.Indices.Length));
    }

    static void Free(RenderingDevice rd, ReadOnlySpan<Rid> resources)
    {
        foreach (var rid in resources)
            if (rid.IsValid) rd.FreeRid(rid);
    }

    internal void Release()
    {
        _closed = true;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            if (RenderingServer.GetRenderingDevice() is not { } rd) return;
            Surface.TextureRdRid = default;
            Marks.TextureRdRid = default;
            Styles.TextureRdRid = default;
            foreach (var mesh in _meshes.Values) mesh.Free(rd);
            _meshes.Clear();
            Free(rd, [_pipeline, _framebuffer, _depth, _marks, _surface, _styles, _bindings, _transforms, _camera, _shader]);
        }));
    }
}
