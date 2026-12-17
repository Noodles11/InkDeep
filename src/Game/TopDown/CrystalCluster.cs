using System.Collections.Generic;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>One draw for the shards that share a crystal's colour, with one full set of facets for casting shadows.</summary>
sealed class CrystalCluster
{
    static ArrayMesh? _shard, _sheet;
    static Shader? _shader;

    readonly MultiMeshInstance3D _view;
    readonly Color _base;
    readonly float _energy;
    ShaderMaterial? _paper;
    StandardMaterial3D? _spatial;
    Color _glow;

    public CrystalCluster(Node3D owner, Vector3 anchor, IReadOnlyList<Transform3D> shards, Color colour, Color glow, float energy, bool planar)
    {
        _base = colour.Darkened(0.55f);
        _glow = glow;
        _energy = energy;
        var cluster = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
        _view = new MultiMeshInstance3D { Multimesh = cluster, Position = anchor };
        SetSheet(planar);
        cluster.InstanceCount = shards.Count;
        // Use the reconstructed volume for culling in the camera and in the light's shadow pass.
        var shardBounds = _shard!.GetAabb();
        var bounds = shards[0] * shardBounds;
        for (int i = 0; i < shards.Count; i++)
        {
            cluster.SetInstanceTransform(i, shards[i]);
            bounds = bounds.Merge(shards[i] * shardBounds);
        }
        cluster.CustomAabb = bounds.Grow(0.01f);
        owner.AddChild(_view);
    }

    public void SetSheet(bool planar)
    {
        _shard ??= MakeShard();
        var mesh = planar ? _sheet ??= PlanarEffects.Sheet(_shard) : _shard;
        if (_view.Multimesh.Mesh == mesh) return;
        _view.Multimesh.Mesh = mesh;
        if (planar)
        {
            if (_paper is null)
            {
                _paper = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://assets/shaders/paper_crystal.gdshader") };
                _paper.SetShaderParameter(SN.Of("stone_colour"), _base);
                _paper.SetShaderParameter(SN.Of("glow_colour"), _glow);
                _paper.SetShaderParameter(SN.Of("glow_energy"), _energy);
            }
            _view.MaterialOverride = _paper;
        }
        else
        {
            _view.MaterialOverride = _spatial ??= new StandardMaterial3D
            {
                AlbedoColor = _base, Roughness = 0.12f, Metallic = 0.25f, EmissionEnabled = true, Emission = _glow,
                EmissionEnergyMultiplier = _energy, RimEnabled = true, Rim = 0.7f, RimTint = 0.6f,
            };
        }
    }

    public void SetGlow(Color colour)
    {
        _glow = colour;
        if (_spatial is not null) _spatial.Emission = colour;
        _paper?.SetShaderParameter(SN.Of("glow_colour"), colour);
    }

    /// <summary>A six-sided prism with a pointed tip, along +Y and with its foot at the origin.</summary>
    static ArrayMesh MakeShard()
    {
        using var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int Sides = 6;
        const float R = 0.11f, Body = 0.5f, Tip = 0.72f;
        Vector3 Ring(int i, float y) => new(Mathf.Cos(i * Mathf.Tau / Sides) * R, y, Mathf.Sin(i * Mathf.Tau / Sides) * R);
        for (int i = 0; i < Sides; i++)
        {
            Vector3 a0 = Ring(i, 0f), a1 = Ring(i + 1, 0f), b0 = Ring(i, Body), b1 = Ring(i + 1, Body), tip = new(0f, Tip, 0f);
            var n = (a0 + a1).Normalized();
            Triangle(a0, b1, a1, n);
            Triangle(a0, b0, b1, n);
            var f = (b1 - b0).Cross(tip - b0).Normalized();
            Triangle(b0, tip, b1, f.Dot(n) < 0f ? -f : f);
        }
        return st.Commit();

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            st.SetNormal(normal);
            st.AddVertex(a);
            st.AddVertex(b);
            st.AddVertex(c);
        }
    }
}
