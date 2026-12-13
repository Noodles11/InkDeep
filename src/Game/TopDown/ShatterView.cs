using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// A defeated creature's ink shell breaking apart (0.269.0): its outline cut into Voronoi shards (VoronoiCells), each a
/// slab domed like the shell, flung out and dithered away by shatter.gdshader. One mesh and one draw a burst, built
/// once; each frame only its age is set. The lumen it held is freed at its middle that same step (the sim's speck,
/// PlaneWorld.StepSpecks, left there to gather); here only its flare as the shell breaks (a LightMote over it), and its
/// light on the shards (shatter.gdshader's sh_lumen).
/// </summary>
public partial class ShatterView : Node3D
{
    const float Life = 1.2f;
    const int Most = 16, Rim = 14;
    /// <summary>The shell's height over the swim band (m).</summary>
    const float Above = 0.35f;

    sealed class Burst
    {
        public required MeshInstance3D Node;
        public required ShaderMaterial Material;
        public required MeshInstance3D Lumen;
        public float Age;
    }

    readonly List<Burst> _bursts = new();
    readonly RandomNumberGenerator _rng = new();
    static Shader? _shader;

    /// <summary>A creature of this radius (m) defeated at a point, the blow going this way (or zero).</summary>
    public void Break(System.Numerics.Vector2 at, float radius, System.Numerics.Vector2 push)
    {
        if (_bursts.Count >= Most)
        {
            _bursts[0].Node.QueueFree();
            _bursts.RemoveAt(0);
        }
        radius = Mathf.Clamp(radius, 0.3f, 2.5f);
        var material = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://assets/shaders/shatter.gdshader") };
        material.SetShaderParameter(SN.Of("life"), Life);
        material.SetShaderParameter(SN.Of("size"), radius);
        if (push.LengthSquared() > 1e-6f) push = System.Numerics.Vector2.Normalize(push);
        material.SetShaderParameter(SN.Of("push"), new Vector2(push.X, push.Y));
        var node = new MeshInstance3D
        {
            Mesh = Shards(radius), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(at.X, LevelMap.SwimBand + Above, at.Y),
            // (It flies past its own outline: never culled while it does.)
            ExtraCullMargin = radius * 3f,
        };
        AddChild(node);
        var lumen = LightMote.Make();
        node.AddChild(lumen);
        ShowLumen(lumen, 0f);
        _bursts.Add(new Burst { Node = node, Material = material, Lumen = lumen });
    }

    public override void _Process(double delta)
    {
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            var b = _bursts[i];
            b.Age += (float)delta;
            if (b.Age >= Life)
            {
                b.Node.QueueFree();
                _bursts.RemoveAt(i);
                continue;
            }
            b.Material.SetShaderParameter(SN.Of("age"), b.Age);
            ShowLumen(b.Lumen, b.Age);
        }
    }

    /// <summary>The freed lumen's flare at that age, over the speck itself (at a lumen's float): wider and brighter, gone in a beat.</summary>
    static void ShowLumen(MeshInstance3D view, float age)
    {
        float flare = Mathf.Exp(-age * 6f);
        LightMote.Set(view, new Vector3(0f, LightMote.Lift - Above, 0f), 0f, LightMote.LumenHeart * (1f + 1.2f * flare),
            LightMote.Steady * 1.5f * flare, LightMote.LumenClip);
    }

    /// <summary>The shell's shards: its ragged round outline cut into 6-12 Voronoi cells, each a slab with a domed top.</summary>
    ArrayMesh Shards(float radius)
    {
        var outline = new System.Numerics.Vector2[Rim];
        for (int i = 0; i < Rim; i++)
        {
            float a = i * Mathf.Tau / Rim, r = radius * (0.88f + 0.12f * _rng.Randf());
            outline[i] = new System.Numerics.Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        int count = Mathf.Clamp(Mathf.RoundToInt(6f + 4f * radius), 6, 12);
        var seeds = new List<System.Numerics.Vector2>(count);
        while (seeds.Count < count)
        {
            var p = new System.Numerics.Vector2(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f));
            if (p.LengthSquared() <= 0.8f) seeds.Add(p * radius);
        }
        var cells = VoronoiCells.Of(seeds, outline);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var middles = new List<Vector2>();
        var marks = new List<Vector2>();
        float half = 0.04f * radius;
        // The shell's dome over a point, and its normal there.
        float Dome(System.Numerics.Vector2 p) => 0.22f * Mathf.Sqrt(Mathf.Max(radius * radius - p.LengthSquared(), 0f));
        Vector3 Up(System.Numerics.Vector2 p) => new Vector3(p.X, radius * 1.2f, p.Y).Normalized();
        for (int c = 0; c < cells.Count; c++)
        {
            var cell = cells[c];
            if (cell.Length < 3) continue;
            var mid = System.Numerics.Vector2.Zero;
            foreach (var p in cell) mid += p;
            mid /= cell.Length;
            // (A hair apart, so the cracks between them show as they leave.)
            for (int k = 0; k < cell.Length; k++) cell[k] = mid + (cell[k] - mid) * 0.94f;
            float seed = _rng.Randf() * 100f;
            void Add(Vector3 v, Vector3 n, float crack)
            {
                vertices.Add(v);
                normals.Add(n);
                middles.Add(new Vector2(mid.X, mid.Y));
                marks.Add(new Vector2(seed, crack));
            }
            Vector3 Top(System.Numerics.Vector2 p) => new(p.X, half + Dome(p), p.Y);
            Vector3 Bottom(System.Numerics.Vector2 p) => new(p.X, -half, p.Y);
            for (int k = 0; k < cell.Length; k++)
            {
                var a = cell[k];
                var b = cell[(k + 1) % cell.Length];
                // Its top (the shell's face), fanned from its middle (0 there, 1 at its edge: the shader's rim), and its
                // bottom (the shell's inside: ink, no rim).
                Add(Top(mid), Up(mid), 0f); Add(Top(a), Up(a), 1f); Add(Top(b), Up(b), 1f);
                Add(Bottom(mid), Vector3.Down, 0f); Add(Bottom(b), Vector3.Down, 0f); Add(Bottom(a), Vector3.Down, 0f);
                // Its side: the fracture face.
                var side = new Vector3(b.Y - a.Y, 0f, a.X - b.X).Normalized();
                Add(Top(a), side, 2f); Add(Bottom(a), side, 2f); Add(Bottom(b), side, 2f);
                Add(Top(a), side, 2f); Add(Bottom(b), side, 2f); Add(Top(b), side, 2f);
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = middles.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = marks.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
