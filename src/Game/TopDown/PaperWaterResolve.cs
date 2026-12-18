using System;
using System.Runtime.InteropServices;
using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>Composites the lit 2D water image into the HDR scene before the transparent draw. The depth
/// and roughness holdouts leave opaque props and higher surfaces for the compatibility post pass.</summary>
internal partial class PaperWaterResolve : CompositorEffect
{
    internal static readonly bool Requested = PaperActorCanvas.Requested;
    static readonly StringName Forward = "forward_clustered", Roughness = "normal_roughness";

    const string Kernel = """
        #version 450
        layout(local_size_x = 8, local_size_y = 8) in;
        layout(rgba16f, set = 0, binding = 0) uniform restrict writeonly image2D scene;
        layout(r8, set = 0, binding = 1) uniform restrict writeonly image2D ownership;
        layout(set = 0, binding = 2) uniform sampler2D paper_image;
        layout(set = 0, binding = 3) uniform sampler2D scene_depth;
        layout(set = 0, binding = 4) uniform sampler2D normal_roughness;
        layout(push_constant, std430) uniform View { vec4 depths; vec4 status; } view;

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            if (any(greaterThanEqual(pixel, imageSize(scene)))) return;
            vec4 paper = texelFetch(paper_image, pixel, 0);
            float depth = texelFetch(scene_depth, pixel, 0).r;
            bool use_paper = false;
            if (depth <= 1e-6) {
                use_paper = paper.a > 0.05 && paper.a < 0.2;
            } else if (paper.a > 0.2) {
                float height = view.depths.x + depth * view.depths.y;
                float paper_y = view.depths.z + (paper.a - 0.75) * view.depths.w;
                if (abs(height - paper_y) < 0.09) {
                    // Convert the raw Forward+ roughness as Godot does for hint_normal_roughness_texture.
                    float raw = texelFetch(normal_roughness, pixel, 0).a;
                    float roughness = min(raw, 1.0 - raw) / (127.0 / 255.0);
                    use_paper = roughness <= 0.5 / 255.0 || roughness >= 254.5 / 255.0;
                }
            }
            imageStore(ownership, pixel, vec4(use_paper ? view.status.x : 0.0));
            if (use_paper) imageStore(scene, pixel, vec4(paper.rgb, 1.0));
        }
        """;

    sealed record Frame(Rid Paper, Vector2I Size, float Floor, float DepthSpan, float Plane, float SheetSpan, float Marker);
    volatile Frame? _frame, _completed;
    readonly Texture2Drd _mask = new();
    Rid _shader, _pipeline, _sampler, _target;
    Vector2I _size;
    Rid _scene;
    volatile bool _failed, _closed;

    internal Texture2D Mask => _mask;

    public PaperWaterResolve()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PreTransparent;
        AccessResolvedDepth = true;
        NeedsNormalRoughness = true;
        Enabled = false;
    }

    internal bool Present(Texture2D paper, Vector2I size, Camera3D camera, float plane, float span, out float marker)
    {
        marker = (Engine.GetProcessFrames() % 255 + 1) / 255f;
        var eye = camera.GetCameraTransform();
        // The reconstruction in the resolve assumes parallel vertical rays.
        if (_failed || eye.Basis.Z.Y < 0.9999999f)
        {
            Stop();
            return false;
        }
        var source = paper.GetRid();
        _frame = new Frame(source, size, eye.Origin.Y - camera.Far, camera.Far - camera.Near, plane, span, marker);
        if (!Enabled) Enabled = true;
        return _completed is { } shown && shown.Paper == source && shown.Size == size;
    }

    internal void Stop()
    {
        if (Enabled) Enabled = false;
        _frame = null;
        _completed = null;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (_closed || _failed || _frame is not { } frame || RenderingServer.GetRenderingDevice() is not { } rd ||
            renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers) return;
        var size = buffers.GetInternalSize();
        if (size != frame.Size || buffers.GetViewCount() != 1 || buffers.GetTextureSamples() != RenderingDevice.TextureSamples.Samples1)
        {
            _completed = null;
            return;
        }
        var scene = buffers.GetColorTexture();
        var depth = buffers.GetDepthTexture();
        var normals = buffers.GetTexture(Forward, Roughness);
        var paper = RenderingServer.TextureGetRdTexture(frame.Paper);
        if (!scene.IsValid || !depth.IsValid || !normals.IsValid || !paper.IsValid) { _completed = null; return; }
        if (_scene != scene)
        {
            using var format = rd.TextureGetFormat(scene);
            if (format.Format != RenderingDevice.DataFormat.R16G16B16A16Sfloat ||
                (format.UsageBits & RenderingDevice.TextureUsageBits.StorageBit) == 0) { _completed = null; return; }
            _scene = scene;
        }
        if (!_pipeline.IsValid && !Create(rd)) return;
        if (_size != size && !Resize(rd, size)) { _completed = null; return; }

        using var output = Image(0, scene);
        using var mask = Image(1, _target);
        using var wash = Sample(2, paper);
        using var heights = Sample(3, depth);
        using var surfaces = Sample(4, normals);
        var set = UniformSetCacheRD.GetCache(_shader, 0, [output, mask, wash, heights, surfaces]);
        if (!set.IsValid) { _completed = null; return; }
        Span<float> view = stackalloc float[] { frame.Floor, frame.DepthSpan, frame.Plane, 2f * frame.SheetSpan, frame.Marker, 0f, 0f, 0f };
        long work = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(work, _pipeline);
        rd.ComputeListBindUniformSet(work, set, 0);
        rd.ComputeListSetPushConstant(work, MemoryMarshal.AsBytes(view), 32);
        rd.ComputeListDispatch(work, (uint)(size.X + 7) / 8, (uint)(size.Y + 7) / 8, 1);
        rd.ComputeListEnd();
        _completed = frame;
    }

    bool Create(RenderingDevice rd)
    {
        using var source = new RDShaderSource { SourceCompute = Kernel };
        using var spirv = rd.ShaderCompileSpirVFromSource(source);
        string error = spirv.GetStageCompileError(RenderingDevice.ShaderStage.Compute);
        if (error.Length > 0)
        {
            GD.PushWarning($"Paper post resolve: {error}");
            _failed = true;
            return false;
        }
        _shader = rd.ShaderCreateFromSpirV(spirv);
        if (_shader.IsValid) _pipeline = rd.ComputePipelineCreate(_shader);
        using var sampler = new RDSamplerState();
        _sampler = rd.SamplerCreate(sampler);
        _failed = !_pipeline.IsValid || !_sampler.IsValid;
        return !_failed;
    }

    bool Resize(RenderingDevice rd, Vector2I size)
    {
        using var format = new RDTextureFormat
        {
            Width = (uint)size.X, Height = (uint)size.Y, Format = RenderingDevice.DataFormat.R8Unorm,
            UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit,
        };
        using var view = new RDTextureView();
        var target = rd.TextureCreate(format, view);
        if (!target.IsValid) return false;
        var old = _target;
        _target = target;
        _size = size;
        _mask.TextureRdRid = target;
        if (old.IsValid) rd.FreeRid(old);
        return true;
    }

    static RDUniform Image(int binding, Rid image)
    {
        var uniform = new RDUniform { Binding = binding, UniformType = RenderingDevice.UniformType.Image };
        uniform.AddId(image);
        return uniform;
    }

    RDUniform Sample(int binding, Rid texture)
    {
        var uniform = new RDUniform { Binding = binding, UniformType = RenderingDevice.UniformType.SamplerWithTexture };
        uniform.AddId(_sampler);
        uniform.AddId(texture);
        return uniform;
    }

    internal void Release()
    {
        _closed = true;
        Stop();
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            if (RenderingServer.GetRenderingDevice() is { } rd)
            {
                _mask.TextureRdRid = default;
                if (_target.IsValid) rd.FreeRid(_target);
                if (_pipeline.IsValid) rd.FreeRid(_pipeline);
                if (_shader.IsValid) rd.FreeRid(_shader);
                if (_sampler.IsValid) rd.FreeRid(_sampler);
            }
            _mask.Dispose();
        }));
    }
}
