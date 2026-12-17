using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Shares the visible solid surfaces with canvas actors in rooms whose terrain is still spatial.</summary>
internal partial class PaperSceneDepth : CompositorEffect
{
    const string CopyShader = """
        #version 450
        layout(local_size_x = 8, local_size_y = 8) in;
        layout(set = 0, binding = 0) uniform sampler2D scene_depth;
        layout(r32f, set = 0, binding = 1) uniform restrict writeonly image2D actor_depth;
        void main() {
            ivec2 at = ivec2(gl_GlobalInvocationID.xy);
            if (any(greaterThanEqual(at, imageSize(actor_depth)))) return;
            imageStore(actor_depth, at, vec4(texelFetch(scene_depth, at, 0).r));
        }
        """;

    static readonly StringName DepthParameter = SN.Of("paper_actor_scene_depth");
    readonly Texture2Drd _texture = new();
    Rid _shader, _pipeline, _sampler, _source, _target, _uniforms;
    Vector2I _size;
    bool _failed;
    volatile bool _ready, _closing;
    internal bool Ready => _ready;
    internal void Present() => RenderingServer.GlobalShaderParameterSet(DepthParameter, _texture);

    public PaperSceneDepth()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        AccessResolvedDepth = true;
        Enabled = false;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (_closing || _failed || RenderingServer.GetRenderingDevice() is not { } rd ||
            renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers) return;
        var source = buffers.GetDepthTexture();
        var size = buffers.GetInternalSize();
        if (!source.IsValid || size.X <= 0 || size.Y <= 0) return;
        if (!_pipeline.IsValid && !CreatePipeline(rd)) return;
        if (_size != size && !Resize(rd, size)) return;
        if (_source != source || !_uniforms.IsValid)
        {
            using var input = new RDUniform { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 0 };
            input.AddId(_sampler);
            input.AddId(source);
            using var output = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = 1 };
            output.AddId(_target);
            _uniforms = UniformSetCacheRD.GetCache(_shader, 0, [input, output]);
            _source = source;
        }
        if (!_uniforms.IsValid) return;
        long work = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(work, _pipeline);
        rd.ComputeListBindUniformSet(work, _uniforms, 0);
        rd.ComputeListDispatch(work, (uint)(size.X + 7) / 8, (uint)(size.Y + 7) / 8, 1);
        rd.ComputeListEnd();
        _ready = true;
    }

    bool CreatePipeline(RenderingDevice rd)
    {
        using var source = new RDShaderSource { SourceCompute = CopyShader };
        using var words = rd.ShaderCompileSpirVFromSource(source);
        string error = words.GetStageCompileError(RenderingDevice.ShaderStage.Compute);
        if (error.Length > 0)
        {
            GD.PushError($"Paper scene depth: {error}");
            _failed = true;
            return false;
        }
        _shader = rd.ShaderCreateFromSpirV(words);
        _pipeline = rd.ComputePipelineCreate(_shader);
        using var sampler = new RDSamplerState();
        _sampler = rd.SamplerCreate(sampler);
        _failed = !_pipeline.IsValid || !_sampler.IsValid;
        return !_failed;
    }

    bool Resize(RenderingDevice rd, Vector2I size)
    {
        using var format = new RDTextureFormat
        {
            Width = (uint)size.X, Height = (uint)size.Y,
            Format = RenderingDevice.DataFormat.R32Sfloat,
            UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit,
        };
        using var view = new RDTextureView();
        var target = rd.TextureCreate(format, view);
        if (!target.IsValid) return false;
        var old = _target;
        _target = target;
        _size = size;
        _uniforms = default;
        _texture.TextureRdRid = target;
        if (old.IsValid) rd.FreeRid(old);
        return true;
    }

    internal void Release()
    {
        _closing = true;
        Enabled = false;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            if (RenderingServer.GetRenderingDevice() is not { } rd) return;
            _texture.TextureRdRid = default;
            if (_target.IsValid) rd.FreeRid(_target);
            if (_pipeline.IsValid) rd.FreeRid(_pipeline);
            if (_shader.IsValid) rd.FreeRid(_shader);
            if (_sampler.IsValid) rd.FreeRid(_sampler);
        }));
    }
}
