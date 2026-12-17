using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown.Bosses;

/// <summary>Planar geometry on the original animated nodes, with depth available to the lights and reef.</summary>
sealed class BossSurfaces
{
    static readonly bool Spatial = Array.Exists(OS.GetCmdlineUserArgs(), arg => arg is "--spatial-bosses" or "--spatial-actors");
    const string Murkling = "res://assets/shaders/murkling.gdshader";
    static readonly StringName PaperBoss = "paper_boss";

    public static bool Active(Camera3D? camera) => !Spatial && PlanarEffects.Active(camera);

    sealed class Surface(Mesh mesh, Material material, MultiMesh? instances)
    {
        public readonly Mesh Spatial = mesh;
        public Material Material = material;
        public readonly MultiMesh? Instances = instances;
        public readonly Aabb Bounds = instances?.GetAabb() ?? default;
        public readonly Aabb CustomBounds = instances?.CustomAabb ?? default;
    }

    readonly Dictionary<GeometryInstance3D, Surface> _parts = new();
    readonly Dictionary<Mesh, ArrayMesh> _sheets = new();
    readonly Dictionary<StandardMaterial3D, ShaderMaterial> _paint = new();
    bool _planar;

    public void AddTree(Node root)
    {
        if (root is GeometryInstance3D part) Add(part);
        foreach (Node child in root.GetChildren()) AddTree(child);
    }

    public void Add(GeometryInstance3D part)
    {
        var instances = (part as MultiMeshInstance3D)?.Multimesh;
        var mesh = (part as MeshInstance3D)?.Mesh ?? instances?.Mesh;
        if (mesh is null || part.MaterialOverride is not { } material) return;
        var surface = new Surface(mesh, material, instances);
        _parts.Add(part, surface);
        if (!Spatial && part is MeshInstance3D single &&
            (material is StandardMaterial3D { ShadingMode: BaseMaterial3D.ShadingModeEnum.Unshaded }
                || material is ShaderMaterial { Shader.ResourcePath: "res://assets/shaders/corruption_orb.gdshader" }))
            PaperActorCanvas.Track(single);
        if (_planar) Apply(part, surface);
    }

    public void Remove(GeometryInstance3D part) => _parts.Remove(part);

    public void SetPlanar(bool planar)
    {
        if (_planar == planar) return;
        _planar = planar;
        foreach (var (part, surface) in _parts) Apply(part, surface);
    }

    public void SetMaterial(MeshInstance3D part, Material material)
    {
        _parts[part].Material = material;
        Apply(part, _parts[part]);
    }

    public void Colour(StandardMaterial3D material, Color value)
    {
        material.AlbedoColor = value;
        if (_paint.TryGetValue(material, out var paper)) paper.SetShaderParameter(SN.Of("paint"), value);
    }

    public void Emission(StandardMaterial3D material, float energy, Color? colour = null)
    {
        material.EmissionEnergyMultiplier = energy;
        if (colour is { } tint) material.Emission = tint;
        if (!_paint.TryGetValue(material, out var paper)) return;
        paper.SetShaderParameter(SN.Of("glow_energy"), energy);
        if (colour is { } glow) paper.SetShaderParameter(SN.Of("glow"), glow);
    }

    void Apply(GeometryInstance3D part, Surface surface)
    {
        var mesh = _planar ? Sheet(surface.Spatial) : surface.Spatial;
        if (surface.Instances is { } instances)
        {
            instances.Mesh = mesh;
            // The multimesh also needs the height when calculating visibility and shadow bounds.
            instances.CustomAabb = _planar ? surface.Bounds.Grow(0.01f) : surface.CustomBounds;
        }
        else ((MeshInstance3D)part).Mesh = mesh;

        part.MaterialOverride = _planar && surface.Material is StandardMaterial3D standard ? Paint(standard) : surface.Material;
        if (surface.Material is ShaderMaterial shader)
        {
            // The Murkling shader already uses all its per-instance parameters. Each boss has its own skin material.
            if (shader.Shader.ResourcePath == Murkling) shader.SetShaderParameter(PaperBoss, _planar);
            else part.SetInstanceShaderParameter(PaperBoss, _planar);
        }
    }

    ArrayMesh Sheet(Mesh source)
    {
        if (_sheets.TryGetValue(source, out var sheet)) return sheet;
        // The large, smooth ink body keeps a dense silhouette while spending fewer triangles overhead.
        if (source is SphereMesh { RadialSegments: >= 64, Rings: >= 32 } sphere)
        {
            using var guide = new SphereMesh { Radius = sphere.Radius, Height = sphere.Height,
                IsHemisphere = sphere.IsHemisphere, RadialSegments = 48, Rings = 24 };
            using var surface = guide.SurfaceGetArrays(0);
            return _sheets[source] = PlanarEffects.Sheet(surface);
        }
        using var arrays = source.SurfaceGetArrays(0);
        return _sheets[source] = PlanarEffects.Sheet(arrays);
    }

    ShaderMaterial Paint(StandardMaterial3D source)
    {
        if (_paint.TryGetValue(source, out var paint)) return paint;
        string shader = source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded
            ? (source.BlendMode == BaseMaterial3D.BlendModeEnum.Add ? "add" : "alpha")
            : (source.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? "lit_two_sided" : "lit");
        paint = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/boss_paper_{shader}.gdshader"), RenderPriority = source.RenderPriority };
        paint.SetShaderParameter(SN.Of("paint"), source.AlbedoColor);
        paint.SetShaderParameter(SN.Of("rough"), source.Roughness);
        paint.SetShaderParameter(SN.Of("metal"), source.Metallic);
        paint.SetShaderParameter(SN.Of("specular"), source.MetallicSpecular);
        paint.SetShaderParameter(SN.Of("rim"), source.RimEnabled ? source.Rim : 0f);
        paint.SetShaderParameter(SN.Of("rim_tint"), source.RimTint);
        paint.SetShaderParameter(SN.Of("glow"), source.Emission);
        paint.SetShaderParameter(SN.Of("glow_energy"), source.EmissionEnabled ? source.EmissionEnergyMultiplier : 0f);
        return _paint[source] = paint;
    }
}
