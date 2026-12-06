using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

public partial class BlightView
{
    readonly List<MeshInstance3D?> _backwakeTrails = new();
    ShaderMaterial? _backwakeInk;

    void DrawBackwakeTrail(int slot, BackwakeMotion? motion)
    {
        var trail = slot < _backwakeTrails.Count ? _backwakeTrails[slot] : null;
        if (motion is not { HasTrail: true, Progress: > 0.001f })
        {
            if (trail is not null) trail.Visible = false;
            return;
        }
        if (trail is null)
        {
            while (_backwakeTrails.Count <= slot) _backwakeTrails.Add(null);
            _backwakeInk ??= new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://assets/shaders/backwake_trail.gdshader"), RenderPriority = -1,
            };
            trail = new MeshInstance3D
            {
                Mesh = new ImmediateMesh(), MaterialOverride = _backwakeInk, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _backwakeTrails[slot] = trail;
            AddChild(trail);
        }

        float tension = motion.Phase == BackwakePhase.Return ? 1f : motion.Tightening;
        var mesh = (ImmediateMesh)trail.Mesh;
        mesh.ClearSurfaces();
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        float lengthScale = motion.CourseLength / 4.4f;
        int steps = Mathf.Max(4, Mathf.CeilToInt(motion.CourseLength * motion.Progress * 5f));
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps;
            float along = u * motion.Progress;
            var at = motion.PointAt(along);
            var way = System.Numerics.Vector2.Normalize(motion.TangentAt(along));
            var side = new Vector3(-way.Y, 0f, way.X);
            var center = new Vector3(at.X, LevelMap.SwimBand + 0.09f, at.Y);
            float drawn = Mathf.SmoothStep(0f, 0.16f, tension - (1f - along) + 0.12f);
            float half = Mathf.Lerp(0.23f, 0.11f, drawn);
            center += side * (0.055f * Mathf.Sin(along * 32f * lengthScale - _time * 9f) * (1f - drawn));
            mesh.SurfaceSetUV(new Vector2(along, 0f));
            mesh.SurfaceAddVertex(center - side * half);
            mesh.SurfaceSetUV(new Vector2(along, 1f));
            mesh.SurfaceAddVertex(center + side * half);
        }
        mesh.SurfaceEnd();
        trail.SetInstanceShaderParameter("tension", tension);
        trail.SetInstanceShaderParameter("length_scale", lengthScale);
        trail.Visible = true;
    }
}
