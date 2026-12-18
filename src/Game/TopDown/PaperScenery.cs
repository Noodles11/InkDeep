using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>Planar reef props retain their posed height in the existing lighting and depth passes.</summary>
static class PaperScenery
{
    static readonly Dictionary<string, Shader> Shaders = new();
    public static readonly StringName Height = "paper_scenery";
    static readonly StringName Tint = "paint";
    static readonly StringName Energy = "glow_energy";

    public const bool Active = true;

    public static Mesh Sheet(Mesh source) => Active ? PlanarEffects.Sheet(source) : source;

    public static ArrayMesh Commit(SurfaceTool surface)
    {
        if (!Active) return surface.Commit();
        using var arrays = surface.CommitToArrays();
        return PlanarEffects.Sheet(arrays);
    }

    public static MeshInstance3D Surface(MeshInstance3D part)
    {
        if (!Active) return part;
        part.Mesh = PlanarEffects.Sheet(part.Mesh);
        bool projectedShader = part.MaterialOverride is ShaderMaterial || part.MaterialOverlay is ShaderMaterial;
        if (part.MaterialOverride is StandardMaterial3D standard)
        {
            part.MaterialOverride = Paint(standard);
            if (standard.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded &&
                standard.Transparency == BaseMaterial3D.TransparencyEnum.Alpha)
                PaperActorCanvas.Track(part);
        }
        if (projectedShader) part.SetInstanceShaderParameter(Height, true);
        PaperOpaqueCanvas.Track(part);
        return part;
    }

    public static Material Paint(StandardMaterial3D source)
    {
        if (!Active) return source;
        bool unshaded = source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded;
        string variant = source.Transparency == BaseMaterial3D.TransparencyEnum.Alpha
            ? (source.BlendMode == BaseMaterial3D.BlendModeEnum.Add ? "add" : unshaded ? "unshaded_alpha" : "alpha")
            : (unshaded ? "unshaded" : source.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? "two_sided" : "lit");
        if (!Shaders.TryGetValue(variant, out var shader))
            Shaders[variant] = shader = GD.Load<Shader>($"res://assets/shaders/paper_scenery_{variant}.gdshader");
        var material = new ShaderMaterial { Shader = shader, RenderPriority = source.RenderPriority };
        material.SetShaderParameter(Tint, source.AlbedoColor);
        material.SetShaderParameter(SN.Of("vertex_colour"), source.VertexColorUseAsAlbedo);
        material.SetShaderParameter(SN.Of("rough"), source.Roughness);
        material.SetShaderParameter(SN.Of("metal"), source.Metallic);
        material.SetShaderParameter(SN.Of("specular"), source.MetallicSpecular);
        material.SetShaderParameter(SN.Of("rim"), source.RimEnabled ? source.Rim : 0f);
        material.SetShaderParameter(SN.Of("rim_tint"), source.RimTint);
        material.SetShaderParameter(SN.Of("glow"), source.Emission);
        material.SetShaderParameter(Energy, source.EmissionEnabled ? source.EmissionEnergyMultiplier : 0f);
        return material;
    }

    public static void Colour(Material material, Color value)
    {
        if (material is ShaderMaterial paper) paper.SetShaderParameter(Tint, value);
        else ((StandardMaterial3D)material).AlbedoColor = value;
    }

    public static void Emission(Material material, float value)
    {
        if (material is ShaderMaterial paper) paper.SetShaderParameter(Energy, value);
        else ((StandardMaterial3D)material).EmissionEnergyMultiplier = value;
    }
}
