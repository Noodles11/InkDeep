using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using OctoShoots.Game.TopDown.Bosses;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class BossView
{
    HollowMoonView? _hollowMoon;
}

public partial class HollowMoonView : Node3D
{
    public float ScaleOfBell { get; init; }
    BellView _bell = null!;
    ImmediateMesh _warning = null!;
    PlanarEffectBatch? _paperWarning;
    readonly List<PlanarEffectBatch.Mark> _marks = new();

    public override void _Ready()
    {
        _bell = new BellView { HollowMoon = true, HollowMoonScale = ScaleOfBell };
        AddChild(_bell);
        _warning = new ImmediateMesh();
        AddChild(new MeshInstance3D
        {
            Mesh = _warning,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        });
    }

    public void Sync(PlaneBoss boss, HollowMoonState moon, float dt, Camera3D? camera, bool planar)
    {
        bool paperBody = planar || (PaperActorCanvas.Requested && BossSurfaces.Active(camera, projected: true));
        _bell.SyncHollowMoon(boss, moon, dt, camera, paperBody);
        _warning.ClearSurfaces();
        _marks.Clear();
        bool warning = !boss.Freed && boss.Act == BossAct.Telegraph;
        bool recall = warning && moon.Attack == HollowMoonAttack.Recall && moon.Paths.Exists(p => p.Count > 1);
        bool mirror = warning && moon.Attack is (HollowMoonAttack.MirrorSnap or HollowMoonAttack.MirrorVolley);
        bool wave = !boss.Freed && moon.WaveRadius > 0.01f;
        if (!recall && !mirror && !wave)
        {
            DrawWarnings(planar);
            return;
        }

        float amount = Mathf.SmoothStep(0f, boss.TelegraphLength, boss.ActTime);
        var tint = new Color(0.82f, 0.15f, 0.20f, 0.095f + 0.48f * amount);
        if (!planar) _warning.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        if (recall)
        {
            foreach (var path in moon.Paths)
                for (int i = 0; i + 1 < path.Count; i += 4)
                    Mark(path[i], path[Mathf.Min(i + 2, path.Count - 1)], 0.07f);
        }
        else if (mirror)
        {
            bool snap = moon.Attack == HollowMoonAttack.MirrorSnap;
            float reach = snap ? HollowMoonBoss.SnapReach : 12f;
            for (float distance = boss.Radius; distance < reach; distance += 0.75f)
                Mark(boss.Position + moon.Aim * distance, boss.Position + moon.Aim * Mathf.Min(reach, distance + 0.49f), snap ? 0.15f : 0.075f);
        }
        if (wave)
        {
            float fade = 1f - moon.WaveRadius / HollowMoonBoss.WaveReach;
            tint = new Color(0.7f, 0.22f, 0.28f, fade * 0.32f);
            const int segments = 48;
            for (int i = 0; i < segments; i++)
                Mark(OnWave(i), OnWave(i + 1), 0.045f + 0.05f * fade);

            SVec OnWave(int i)
            {
                float a = i * Mathf.Tau / segments;
                return moon.WaveOrigin + new SVec(Mathf.Cos(a), Mathf.Sin(a)) * moon.WaveRadius;
            }
        }
        if (!planar) _warning.SurfaceEnd();
        DrawWarnings(planar);

        void Mark(SVec from, SVec to, float width)
        {
            var delta = to - from;
            if (delta.LengthSquared() < 1e-6f) return;
            var side = SVec.Normalize(new SVec(-delta.Y, delta.X)) * width;
            if (planar)
            {
                var middle = (from + to) * 0.5f;
                var basis = new Basis(new Vector3(delta.X, 0f, delta.Y), new Vector3(2f * side.X, 0f, 2f * side.Y), Vector3.Up);
                var at = new Vector3(middle.X, LevelMap.SwimBand - 0.14f, middle.Y);
                _marks.Add(new PlanarEffectBatch.Mark(new Transform3D(basis, at), Vector4.Zero, tint));
                return;
            }
            Point(from - side);
            Point(from + side);
            Point(to + side);
            Point(from - side);
            Point(to + side);
            Point(to - side);
        }

        void Point(SVec point)
        {
            _warning.SurfaceSetColor(tint);
            _warning.SurfaceAddVertex(new Vector3(point.X, LevelMap.SwimBand - 0.14f, point.Y));
        }
    }

    void DrawWarnings(bool planar)
    {
        if (PaperActorCanvas.DrawBatch(this, PaperActorCanvas.BatchKind.BossWarning, _marks))
        {
            _paperWarning?.Hide();
            return;
        }
        if (planar && _marks.Count > 0)
            _paperWarning ??= new PlanarEffectBatch(this, PlanarEffects.Quad,
                new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/boss_paper_warning.gdshader") });
        _paperWarning?.Draw(_marks);
    }
}
