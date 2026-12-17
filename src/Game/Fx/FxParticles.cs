using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Fx;

/// <summary>
/// A small CPU particle system drawn as camera-facing quads in one MultiMesh.
/// Used for ink puffs, sparks and sand: cosmetic only, never read by the simulation.
/// </summary>
public partial class FxParticles : Node3D
{
    struct Particle
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Life;
        public float MaxLife;
        public float Size0;
        public float Size1;
        public Color Color0;
        public Color Color1;
        public float Drag;
        public float Buoyancy;
        /// <summary>Its turn on the screen (radians) and how fast it turns (a flake's, a leaf's tumble).</summary>
        public float Angle;
        public float Spin;
    }

    readonly Particle[] _particles;
    int _count;
    MultiMesh _multimesh = null!;
    QuadMesh _spatialQuad = null!;
    bool _planar;
    const int InstanceFloats = 16;
    float[]? _burstBuffer;
    readonly bool _additive;
    List<PlanarEffectBatch.Mark>? _canvasMarks;
    Texture2D _brush = null!;
    readonly Random _random = new(1234);
    internal bool CanvasCombat { get; set; }

    public FxParticles() : this(512, false) { }

    readonly Texture2D? _texture;

    /// <param name="texture">The sprite (a soft dot by default; <see cref="Bubble"/> for bubbles).</param>
    public FxParticles(int capacity, bool additive, Texture2D? texture = null)
    {
        _particles = new Particle[capacity];
        _additive = additive;
        _texture = texture;
    }

    static Texture2D? _bubble;

    /// <summary>
    /// A bubble: nearly clear inside, a bright thin film at its rim and a soft halo past it, so it reads as a bubble
    /// of air in water rather than a dot of light.
    /// </summary>
    public static Texture2D Bubble()
    {
        if (_bubble is not null) return _bubble;
        var gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.55f, 0.78f, 0.9f, 1f },
            Colors = new[] { new Color(1, 1, 1, 0.06f), new Color(1, 1, 1, 0.14f), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0.95f), new Color(1, 1, 1, 0) },
        };
        return _bubble = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
        };
    }

    public static Texture2D SoftCircle()
    {
        var gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.55f, 1f },
            Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0) },
        };
        return new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
        };
    }

    public override void _Ready()
    {
        _brush = _texture ?? SoftCircle();
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = _additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = _brush,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _spatialQuad = new QuadMesh { Size = Vector2.One };
        _multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = _spatialQuad,
            InstanceCount = _particles.Length,
            VisibleInstanceCount = 0,
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _multimesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-500, -500, -500), new Vector3(1000, 1000, 1000)),
        });
    }

    public float RandRange(float a, float b) => a + (b - a) * (float)_random.NextDouble();

    public Vector3 RandDir()
    {
        while (true)
        {
            var v = new Vector3(RandRange(-1, 1), RandRange(-1, 1), RandRange(-1, 1));
            float l = v.LengthSquared();
            if (l > 0.01f && l <= 1f) return v / Mathf.Sqrt(l);
        }
    }

    public void Emit(Vector3 position, Vector3 velocity, float life, float size0, float size1, Color color0, Color color1, float drag = 2f, float buoyancy = 0f, float spin = 0f)
    {
        if (_count >= _particles.Length) return;
        _particles[_count++] = new Particle
        {
            Position = position,
            Velocity = velocity,
            Life = life,
            MaxLife = life,
            Size0 = size0,
            Size1 = size1,
            Color0 = color0,
            Color1 = color1,
            Drag = drag,
            Buoyancy = buoyancy,
            Angle = spin != 0f ? RandRange(0f, Mathf.Tau) : 0f,
            Spin = spin,
        };
    }

    /// <summary>A burst of particles flying out from a point, biased along a direction.</summary>
    public void Burst(Vector3 position, Vector3 dir, int count, float speed, float spread, float life, float size0, float size1, Color color0, Color color1, float drag = 3f, float buoyancy = 0f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 v = (dir * (1f - spread) + RandDir() * spread).Normalized() * speed * RandRange(0.4f, 1f);
            Emit(position, v, life * RandRange(0.7f, 1.2f), size0 * RandRange(0.7f, 1.3f), size1 * RandRange(0.7f, 1.3f), color0, color1, drag, buoyancy);
        }
    }

    public void Clear() => _count = 0;

    public void Tick(float dt, Basis cameraBasis, bool planar = false)
    {
        bool canvas = CanvasCombat && PaperActorCanvas.ActiveFor(this);
        var worldFromOwner = canvas ? GlobalTransform : Transform3D.Identity;
        if (canvas)
        {
            _canvasMarks ??= new List<PlanarEffectBatch.Mark>(_particles.Length);
            _canvasMarks.Clear();
        }
        if (_planar != planar)
        {
            _planar = planar;
            _multimesh.Mesh = planar ? PlanarEffects.Quad : _spatialQuad;
        }
        // Sparse effects update their visible quads. Dense bursts use one render-server upload.
        bool bulk = !canvas && _count >= Math.Max(32, _particles.Length / 5);
        var buffer = bulk ? _burstBuffer ??= new float[_particles.Length * InstanceFloats] : null;
        int i = 0;
        while (i < _count)
        {
            ref var p = ref _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _particles[i] = _particles[--_count];
                continue;
            }
            p.Velocity *= Mathf.Max(0f, 1f - p.Drag * dt);
            p.Velocity.Y += p.Buoyancy * dt;
            p.Position += p.Velocity * dt;

            float t = 1f - p.Life / p.MaxLife;
            float size = Mathf.Lerp(p.Size0, p.Size1, t);
            var facing = cameraBasis;
            if (p.Spin != 0f)
            {
                p.Angle += p.Spin * dt;
                facing = cameraBasis * new Basis(Vector3.Back, p.Angle);
            }
            var transform = new Transform3D(facing.Scaled(Vector3.One * size), p.Position);
            var color = p.Color0.Lerp(p.Color1, t);
            if (canvas) _canvasMarks!.Add(new PlanarEffectBatch.Mark(worldFromOwner * transform, Vector4.Zero, color));
            else if (buffer is not null) WriteInstance(buffer.AsSpan(i * InstanceFloats, InstanceFloats), transform, color);
            else
            {
                _multimesh.SetInstanceTransform(i, transform);
                _multimesh.SetInstanceColor(i, color);
            }
            i++;
        }
        if (canvas)
            PaperActorCanvas.DrawBatch(this, _additive ? PaperActorCanvas.BatchKind.AdditiveParticle :
                PaperActorCanvas.BatchKind.Particle, _canvasMarks!, _brush);
        if (buffer is not null && _count > 0) _multimesh.Buffer = buffer;
        int visible = canvas ? 0 : _count;
        if (_multimesh.VisibleInstanceCount != visible) _multimesh.VisibleInstanceCount = visible;
    }

    internal static void WriteInstance(Span<float> slot, Transform3D transform, Color color)
    {
        // Godot's MultiMesh buffer stores transform rows, followed by linear RGBA.
        var (basis, origin) = (transform.Basis, transform.Origin);
        slot[0] = basis.X.X;
        slot[1] = basis.Y.X;
        slot[2] = basis.Z.X;
        slot[3] = origin.X;
        slot[4] = basis.X.Y;
        slot[5] = basis.Y.Y;
        slot[6] = basis.Z.Y;
        slot[7] = origin.Y;
        slot[8] = basis.X.Z;
        slot[9] = basis.Y.Z;
        slot[10] = basis.Z.Z;
        slot[11] = origin.Z;
        slot[12] = color.R;
        slot[13] = color.G;
        slot[14] = color.B;
        slot[15] = color.A;
    }
}
