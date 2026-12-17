using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Kelp fields on the floor of abyss reefs.</summary>
public partial class AbyssView : Node3D
{
    /// <summary>Fields' spacing, how many at most, their radius, and how clear of the way down they keep.</summary>
    const float FieldSpacing = 15f, FieldMin = 3.5f, FieldMax = 7f, ShaftClear = 16f;
    const int MaxFields = 14;
    /// <summary>The highest the floor under a field may lie (the walls' feet fall to the dropped floor, AbyssReef.DepthOf: only the deepest depths have kelp).</summary>
    const float FieldFloor = -19f;
    /// <summary>Strands per square metre of a field; their length (the tallest in its middle) and the highest a tip reaches.</summary>
    const float StrandDensity = 0.85f, StrandMin = 11f, StrandMax = 17f, TipTop = -8.5f;
    const int Segments = 12;
    MeshInstance3D _kelp = null!;
    ShaderMaterial _kelpMaterial = null!;
    readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        _kelpMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/abyss_kelp.gdshader") };
        _kelp = new MeshInstance3D { MaterialOverride = _kelpMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 4f };
        AddChild(_kelp);
    }

    public void Build(LevelMap map, ReefLook look)
    {
        Visible = map.Abyss;
        _rng.Seed = (ulong)map.Seed ^ 0xA6155EEDul ^ ((ulong)map.Id.Depth << 20) ^ ((ulong)map.Id.Level << 28);
        _kelpMaterial.SetShaderParameter(SN.Of("paper_kelp"), PlanarEffects.ReefLifeActive);
        _kelp.Mesh = Visible ? GrowKelp(map) : null;
        _kelpMaterial.SetShaderParameter(SN.Of("base_col"), look.Grass.Darkened(0.72f).Lerp(look.Rock, 0.35f));
        _kelpMaterial.SetShaderParameter(SN.Of("tip_col"), look.Grass.Lerp(look.Butter, 0.15f).Darkened(0.42f));
    }

    public void Clear()
    {
        _kelp.Mesh = null;
        Visible = false;
    }

    /// <summary>Whether the abyss floor lies fully dropped at a point (nothing above it but water).</summary>
    bool Deep(LevelMap map, System.Numerics.Vector2 p, float below) =>
        p.X > 2f && p.Y > 2f && p.X < map.Size - 2f && p.Y < map.Size - 2f && map.HeightAt(p) < below;

    ArrayMesh? GrowKelp(LevelMap map)
    {
        // Where fields can grow: the deep floor, clear of the way down, apart from each other; some of it left bare.
        var spots = new List<System.Numerics.Vector2>();
        for (float y = 4f; y < map.Size - 4f; y += 4f)
        for (float x = 4f; x < map.Size - 4f; x += 4f)
        {
            var p = new System.Numerics.Vector2(x + _rng.RandfRange(-1.5f, 1.5f), y + _rng.RandfRange(-1.5f, 1.5f));
            if (Deep(map, p, FieldFloor) && System.Numerics.Vector2.Distance(p, map.Shaft.Center) > ShaftClear) spots.Add(p);
        }
        for (int i = spots.Count - 1; i > 0; i--)
        {
            int j = _rng.RandiRange(0, i);
            (spots[i], spots[j]) = (spots[j], spots[i]);
        }
        var fields = new List<System.Numerics.Vector2>();
        foreach (var p in spots)
        {
            if (fields.Count >= MaxFields) break;
            if (_rng.Randf() < 0.3f) continue;
            bool apart = true;
            foreach (var f in fields) apart &= System.Numerics.Vector2.Distance(f, p) >= FieldSpacing;
            if (apart) fields.Add(p);
        }
        if (fields.Count == 0) return null;

        var verts = new List<Vector3>();
        var colors = new List<Color>();
        var uvs = new List<Vector2>();
        var uv2s = new List<Vector2>();
        var indices = new List<int>();
        foreach (var centre in fields)
        {
            float radius = _rng.RandfRange(FieldMin, FieldMax);
            int strands = (int)(Mathf.Pi * radius * radius * StrandDensity * 0.35f) + 6;
            for (int k = 0; k < strands; k++)
            {
                float a = _rng.RandfRange(0f, Mathf.Tau), d = radius * Mathf.Sqrt(_rng.Randf());
                var root = centre + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (!Deep(map, root, FieldFloor + 2f)) continue;
                float floor = map.HeightAt(root);
                // Tallest in the field's middle; never up near her plane.
                float length = Mathf.Min(_rng.RandfRange(StrandMin, StrandMax) * (1f - 0.35f * d / radius), TipTop - floor);
                float width = _rng.RandfRange(0.8f, 1.4f);
                float seed = _rng.Randf(), shade = _rng.Randf();
                // Turned mostly to the camera (it looks north), a little either way; leaning a little.
                float turn = _rng.RandfRange(-0.5f, 0.5f);
                var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                var lean = new Vector3(_rng.RandfRange(-0.12f, 0.12f), 1f, _rng.RandfRange(-0.12f, 0.12f)).Normalized();
                int first = verts.Count;
                for (int i = 0; i <= Segments; i++)
                {
                    float t = i / (float)Segments;
                    // A gentle curve as it rises, the blade narrowing to its tip.
                    var c = new Vector3(root.X, floor, root.Y) + lean * length * t + side * (Mathf.Sin(t * 2.2f + seed * 9f) * 0.4f * t);
                    float w = width * Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 0.25f, t)) * (1f - 0.55f * Mathf.SmoothStep(0.75f, 1f, t));
                    foreach (float s in new[] { -0.5f, 0.5f })
                    {
                        verts.Add(c + side * (s * w));
                        colors.Add(new Color(seed, shade, 0f, t));
                        uvs.Add(new Vector2(s + 0.5f, length * t));
                        uv2s.Add(new Vector2(length, 0f));
                    }
                    if (i > 0)
                    {
                        int v = first + (i - 1) * 2;
                        indices.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                    }
                }
            }
        }
        if (indices.Count == 0) return null;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2s.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        if (PlanarEffects.ReefLifeActive) return PlanarEffects.Sheet(arrays);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
