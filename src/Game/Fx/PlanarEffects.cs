using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Game.TopDown;

namespace OctoShoots.Game.Fx;

/// <summary>Planar effect geometry with height available to the world depth pass.</summary>
static class PlanarEffects
{
    static ArrayMesh? _quad, _mote, _disc, _bubbleCap;
    public const Mesh.ArrayFormat HeightChannelFormat = Mesh.ArrayFormat.FlagUse2DVertices |
        (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
    const Mesh.ArrayFormat FilmNormalsFormat = Mesh.ArrayFormat.FlagUse2DVertices |
        (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);

    public static bool Active(Camera3D? camera, bool projected = false) =>
        camera is not null && (projected || PaperCameraFrame.Supports(camera));

    public static bool PickupsActive(Camera3D? camera) => Active(camera);

    public static bool LandmarksActive(Camera3D? camera) => Active(camera);

    // Reef life recovers the full animated pose, including when the camera tilts during a dive.
    public const bool ReefLifeActive = true;

    public static ArrayMesh Quad => _quad ??= MakeQuad(1f);
    public static ArrayMesh Mote => _mote ??= MakeQuad(1.2f);
    public static ArrayMesh Disc => _disc ??= MakeDisc();
    public static ArrayMesh BubbleCap => _bubbleCap ??= MakeBubbleCap();

    // The film is seen from above in the paper view. Use concentric rings in its 2D silhouette and recover the
    // height in the shader. More rings near the rim keep the glint and tear continuous there.
    static ArrayMesh MakeBubbleCap()
    {
        const int steps = 32, rings = 8;
        var points = new Vector2[1 + rings * steps];
        var normals = new Vector3[points.Length];
        var indices = new List<int>(steps * (6 * rings - 3));
        normals[0] = Vector3.Up;
        for (int ring = 0; ring < rings; ring++)
        {
            float arc = (ring + 1f) * Mathf.Pi / (2f * rings);
            float width = Mathf.Sin(arc);
            int row = 1 + ring * steps;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * Mathf.Tau / steps;
                int at = row + i, next = row + (i + 1) % steps;
                points[at] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * width;
                normals[at] = new Vector3(points[at].X, Mathf.Cos(arc), points[at].Y);
                indices.Add(ring == 0 ? 0 : at - steps);
                indices.Add(at);
                indices.Add(next);
                if (ring == 0) continue;
                indices.Add(at - steps);
                indices.Add(next);
                indices.Add(next - steps);
            }
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        if (PaperActorCanvas.Requested)
        {
            var film = new float[normals.Length * 3];
            for (int i = 0; i < normals.Length; i++)
            {
                film[i * 3] = normals[i].X;
                film[i * 3 + 1] = normals[i].Y;
                film[i * 3 + 2] = normals[i].Z;
            }
            arrays[(int)Mesh.ArrayType.Custom0] = film;
        }
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh { CustomAabb = new Aabb(new Vector3(-1.3f, -0.3f, -1.3f), new Vector3(2.6f, 1.6f, 2.6f)) };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays,
            flags: PaperActorCanvas.Requested ? FilmNormalsFormat : Mesh.ArrayFormat.FlagUse2DVertices);
        return mesh;
    }

    static ArrayMesh MakeQuad(float size)
    {
        using var quad = new QuadMesh { Size = Vector2.One * size };
        using var arrays = quad.SurfaceGetArrays(0);
        var source = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var vertices = new Vector2[source.Length];
        for (int i = 0; i < vertices.Length; i++) vertices[i] = new Vector2(source[i].X, source[i].Y);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUse2DVertices);
        return mesh;
    }

    static ArrayMesh MakeDisc()
    {
        const int steps = 24;
        var vertices = new Vector2[steps + 1];
        var indices = new int[steps * 3];
        for (int i = 0; i < steps; i++)
        {
            float angle = Mathf.Tau * i / steps;
            vertices[i + 1] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            indices[i * 3 + 1] = (i + 1) % steps + 1;
            indices[i * 3 + 2] = i + 1;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUse2DVertices);
        return mesh;
    }

    public static ArrayMesh Sheet(Mesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        return Sheet(arrays);
    }

    /// <summary>Animated fish already use the custom channels. Their spare second UV carries height.</summary>
    public static ArrayMesh FishSheet(ArrayMesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        ulong customFlags = (ulong)Mesh.ArrayFormat.FormatCustomMask;
        ulong customFields = (customFlags << (int)Mesh.ArrayFormat.FormatCustom0Shift)
            | (customFlags << (int)Mesh.ArrayFormat.FormatCustom1Shift)
            | (customFlags << (int)Mesh.ArrayFormat.FormatCustom2Shift)
            | (customFlags << (int)Mesh.ArrayFormat.FormatCustom3Shift);
        var format = Mesh.ArrayFormat.FlagUse2DVertices | (Mesh.ArrayFormat)((ulong)source.SurfaceGetFormat(0) & customFields);
        return Sheet(arrays, source.SurfaceGetPrimitiveType(0), format, uvHeight: true);
    }

    /// <summary>(0.401.0) A fish body (ReefFishMeshes) for the paper canvas (canvas_reef_fish): its plan (x, z) in 2D, its
    /// attachment and fin data in CUSTOM0 and CUSTOM1 as before, and in UV what each part needs of the rest: the body its
    /// flank's height (CUSTOM2.z), the eye its own UV (CUSTOM2.xy), the dorsal and anal fins their height (to ripple).</summary>
    public static ArrayMesh FishCanvas(ArrayMesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var c0 = arrays[(int)Mesh.ArrayType.Custom0].AsFloat32Array();
        var c2 = arrays[(int)Mesh.ArrayType.Custom2].AsFloat32Array();
        var vertices = new Vector2[points.Length];
        var uv = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float part = c0[i * 4 + 3];
            vertices[i] = new Vector2(p.X, p.Z);
            uv[i] = part < 0.5f ? new Vector2(c2[i * 4 + 2], 0f) : part < 1.5f ? new Vector2(c2[i * 4], c2[i * 4 + 1]) : new Vector2(p.Y, 0f);
        }
        return Flat(source, arrays, vertices, uv, keepCustom: true);
    }

    /// <summary>(0.401.0) An anemone (ReefMeshes.Anemone) for the paper canvas (canvas_anemone): its plan in 2D, its vertex
    /// colours kept, each point's height in UV.x (to sway).</summary>
    public static ArrayMesh AnemoneCanvas(ArrayMesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var vertices = new Vector2[points.Length];
        var uv = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = new Vector2(points[i].X, points[i].Z);
            uv[i] = new Vector2(points[i].Y, 0f);
        }
        return Flat(source, arrays, vertices, uv, keepCustom: false);
    }

    static ArrayMesh Flat(ArrayMesh source, Godot.Collections.Array arrays, Vector2[] vertices, Vector2[] uv, bool keepCustom)
    {
        var flat = new Godot.Collections.Array();
        flat.Resize((int)Mesh.ArrayType.Max);
        flat[(int)Mesh.ArrayType.Vertex] = vertices;
        flat[(int)Mesh.ArrayType.TexUV] = uv;
        flat[(int)Mesh.ArrayType.Color] = arrays[(int)Mesh.ArrayType.Color];
        flat[(int)Mesh.ArrayType.Index] = arrays[(int)Mesh.ArrayType.Index];
        var flags = Mesh.ArrayFormat.FlagUse2DVertices;
        if (keepCustom)
        {
            flat[(int)Mesh.ArrayType.Custom0] = arrays[(int)Mesh.ArrayType.Custom0];
            flat[(int)Mesh.ArrayType.Custom1] = arrays[(int)Mesh.ArrayType.Custom1];
            ulong rgba = (ulong)Mesh.ArrayCustomFormat.RgbaFloat;
            flags |= (Mesh.ArrayFormat)((rgba << (int)Mesh.ArrayFormat.FormatCustom0Shift) | (rgba << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        }
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(0), flat, flags: flags);
        return mesh;
    }

    public static ShaderMaterial ReefSurfaceMaterial(StandardMaterial3D source, bool planar = true, bool foliage = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/reef_life_paper.gdshader") };
        material.SetShaderParameter(SN.Of("planar"), planar);
        material.SetShaderParameter(SN.Of("foliage"), foliage);
        material.SetShaderParameter(SN.Of("paint"), source.AlbedoColor);
        if (source.AlbedoTexture is { } texture) material.SetShaderParameter(SN.Of("paint_texture"), texture);
        material.SetShaderParameter(SN.Of("rough"), source.Roughness);
        material.SetShaderParameter(SN.Of("unlit"), source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded);
        if (source.EmissionEnabled)
        {
            material.SetShaderParameter(SN.Of("glow"), source.Emission);
            material.SetShaderParameter(SN.Of("glow_energy"), source.EmissionEnergyMultiplier);
        }
        return material;
    }

    /// <summary>The shaders recover height from CUSTOM0 before animation and depth testing.</summary>
    public static ArrayMesh Sheet(Godot.Collections.Array arrays, Mesh.PrimitiveType primitive = Mesh.PrimitiveType.Triangles) =>
        Sheet(arrays, primitive, HeightChannelFormat, uvHeight: false);

    static ArrayMesh Sheet(Godot.Collections.Array arrays, Mesh.PrimitiveType primitive, Mesh.ArrayFormat format, bool uvHeight)
    {
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var vertices = new Vector2[points.Length];
        var heights = uvHeight ? null : new float[points.Length];
        var uv = uvHeight ? new Vector2[points.Length] : null;
        var min = points[0];
        var max = min;
        for (int i = 0; i < points.Length; i++)
        {
            var point = points[i];
            vertices[i] = new Vector2(point.X, point.Z);
            if (uv is not null) uv[i] = new Vector2(point.Y, 0f);
            else heights![i] = point.Y;
            min = min.Min(point);
            max = max.Max(point);
        }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        if (uv is not null) arrays[(int)Mesh.ArrayType.TexUV2] = uv;
        else arrays[(int)Mesh.ArrayType.Custom0] = heights!;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(min, max - min).Grow(0.01f) };
        mesh.AddSurfaceFromArrays(primitive, arrays, flags: format);
        return mesh;
    }
}

/// <summary>Shares the same film between the overhead cap and the sphere used while the camera tilts.</summary>
sealed class BubbleFilm(SphereMesh sphere, ShaderMaterial material)
{
    ShaderMaterial? _paper;

    public void Show(MeshInstance3D view, bool planar)
    {
        var mesh = planar ? (Mesh)PlanarEffects.BubbleCap : sphere;
        if (view.Mesh == mesh) return;
        if (planar && _paper is null)
        {
            _paper = (ShaderMaterial)material.Duplicate();
            _paper.SetShaderParameter("paper_cap", true);
        }
        view.Mesh = mesh;
        view.MaterialOverride = planar ? _paper : material;
        if (planar) PaperActorCanvas.Track(view);
    }
}

/// <summary>One upload and one draw for a set of planar effects which share a material.</summary>
sealed class PlanarEffectBatch
{
    public readonly record struct Mark(Transform3D Pose, Vector4 Data, Color Tint);
    const int Stride = 20;
    readonly MultiMesh _mesh;
    float[] _buffer = Array.Empty<float>();
    int _visible;

    public PlanarEffectBatch(Node3D owner, Mesh mesh, Material material, bool worldSpace = false)
    {
        _mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, UseCustomData = true, Mesh = mesh };
        owner.AddChild(new MultiMeshInstance3D
        {
            Multimesh = _mesh, MaterialOverride = material, TopLevel = worldSpace,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 4f,
        });
    }

    public void Hide()
    {
        if (_visible != 0) _mesh.VisibleInstanceCount = _visible = 0;
    }

    public void Draw(List<Mark> marks)
    {
        bool resized = marks.Count > _mesh.InstanceCount;
        if (resized)
        {
            _mesh.InstanceCount = Math.Max(marks.Count, Math.Max(16, 2 * _mesh.InstanceCount));
            _buffer = new float[_mesh.InstanceCount * Stride];
        }
        if (_mesh.InstanceCount == 0) return;
        for (int i = 0; i < marks.Count; i++)
        {
            var mark = marks[i];
            var slot = _buffer.AsSpan(i * Stride, Stride);
            FxParticles.WriteInstance(slot, mark.Pose, mark.Tint);
            slot[16] = mark.Data.X;
            slot[17] = mark.Data.Y;
            slot[18] = mark.Data.Z;
            slot[19] = mark.Data.W;
        }
        // Old transforms in spare slots are outside the visible instance count.
        if (marks.Count > 0) _mesh.Buffer = _buffer;
        if (resized || _visible != marks.Count)
            _mesh.VisibleInstanceCount = _visible = marks.Count;
    }
}
