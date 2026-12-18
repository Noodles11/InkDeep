using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

public partial class PaperActorCanvas
{
    readonly ConditionalWeakTable<Mesh, ArrayMesh> _effectSheets = new();
    (Projection Clip, Transform3D Eye, Vector2 Pixels, bool Perspective) _effectView;

    void EnableDepth(bool needed)
    {
        if (_sceneDepth is not null && _depthRequested != needed)
            _sceneDepth.Enabled = _depthRequested = needed;
    }

    bool ShareEffectDepth()
    {
        if (_sceneDepth is not { Ready: true }) return false;

        PublishDepth();
        if (!_projected) UpdateSceneRange();
        return true;
    }

    void UpdateEffectView()
    {
        var eye = Camera.GetCameraTransform();
        _effectView = (PaperCameraFrame.WithSceneDepth(Camera) * new Projection(eye.AffineInverse()), eye,
            Pixels: GetViewport().GetVisibleRect().Size, Perspective: Camera.Projection == Camera3D.ProjectionType.Perspective);
    }

    void PublishDepth()
    {
        if (_depthPublished || _sceneDepth is not { Ready: true }) return;
        _sceneDepth.Present();
        _depthPublished = true;
    }

    void UpdateSceneRange()
    {
        var range = new Vector2(Camera.GetCameraTransform().Origin.Y - Camera.Far, Camera.Far - Camera.Near);
        if (_sceneRange != range)
            RenderingServer.GlobalShaderParameterSet(SN.Of("paper_actor_scene_range"), _sceneRange = range);
    }

    void PlaceEffect(Draw draw, Transform3D pose)
    {
        var item = draw.Item;
        var basis = pose.Basis;
        var origin = pose.Origin;
        if (draw.EffectPose != pose)
        {
            draw.EffectPose = pose;
            item.Transform = new Transform2D(0f, Xz(origin));
            item.SetInstanceShaderParameter(SN.Of("surface_axes"), new Vector4(basis.X.X, basis.X.Z, basis.Z.X, basis.Z.Z));
            item.SetInstanceShaderParameter(SN.Of("surface_up"), Xz(basis.Y));
            item.SetInstanceShaderParameter(SN.Of("surface_height"), new Vector4(origin.Y, basis.X.Y, basis.Y.Y, basis.Z.Y));
        }
        var framePixels = GetViewport().GetVisibleRect().Size;
        // The shader applies the pose. Include the tilted and stretched silhouette in canvas culling.
        float radius = 2f * draw.EffectExtent * basis.Scale.Abs().Length();
        var bounds = _projected ? new Rect2(-Xz(origin), framePixels) : new Rect2(-Vector2.One * radius, Vector2.One * 2f * radius);
        if (draw.EffectBounds != bounds)
        {
            RenderingServer.CanvasItemSetCustomRect(item.GetCanvasItem(), true, bounds);
            draw.EffectBounds = bounds;
        }
        if (!_projected) return;
        var ink = draw.Ink!;
        ink.SetShaderParameter(SN.Of("actor_view_projection"), _effectView.Clip);
        ink.SetShaderParameter(SN.Of("actor_view_pixels"), _effectView.Pixels);
        ink.SetShaderParameter(SN.Of("effect_eye"), _effectView.Eye.Origin);
        ink.SetShaderParameter(SN.Of("effect_sight"), _effectView.Eye.Basis.Z);
        ink.SetShaderParameter(SN.Of("effect_perspective"), _effectView.Perspective);
    }

    ArrayMesh ProjectedEffect(Mesh source) => _effectSheets.GetValue(source, BuildProjectedEffect);

    static ArrayMesh BuildProjectedEffect(Mesh source)
    {
        using var arrays = source.SurfaceGetArrays(0);
        var (vertices, heights) = SurfaceCoordinates(arrays[(int)Mesh.ArrayType.Vertex], arrays[(int)Mesh.ArrayType.Custom0]);
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var channels = new float[vertices.Length * 4];
        for (int i = 0; i < vertices.Length; i++)
        {
            int at = i * 4;
            var normal = normals.Length > i ? normals[i] : Vector3.Up;
            channels[at] = heights.Length > i ? heights[i] : 0f;
            channels[at + 1] = normal.X;
            channels[at + 2] = normal.Y;
            channels[at + 3] = normal.Z;
        }
        using var flat = new Godot.Collections.Array();
        flat.Resize((int)Mesh.ArrayType.Max);
        flat[(int)Mesh.ArrayType.Vertex] = vertices;
        flat[(int)Mesh.ArrayType.TexUV] = arrays[(int)Mesh.ArrayType.TexUV];
        flat[(int)Mesh.ArrayType.Color] = arrays[(int)Mesh.ArrayType.Color];
        flat[(int)Mesh.ArrayType.Index] = arrays[(int)Mesh.ArrayType.Index];
        flat[(int)Mesh.ArrayType.Custom0] = channels;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, flat, flags: Mesh.ArrayFormat.FlagUse2DVertices |
            (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }

    internal static (Vector2[] Vertices, float[] Heights) SurfaceCoordinates(Variant positions, Variant packedHeight)
    {
        if (positions.VariantType == Variant.Type.PackedVector2Array)
        {
            var packed = packedHeight.VariantType == Variant.Type.PackedByteArray
                ? MemoryMarshal.Cast<byte, float>(packedHeight.AsByteArray()).ToArray() : packedHeight.AsFloat32Array();
            return (positions.AsVector2Array(), packed);
        }
        var points = positions.AsVector3Array();
        var vertices = new Vector2[points.Length];
        var heights = new float[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = Xz(points[i]);
            heights[i] = points[i].Y;
        }
        return (vertices, heights);
    }
}
