using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

public partial class BlightView
{
    readonly List<Murkling?> _rubyOwners = new();
    readonly List<(MeshInstance3D Shell, Basis Basis, float Age)> _murklingBursts = new();
    static readonly string[] BurstPose = { "aim", "pull", "swim", "tear", "seed", "red", "contoured", "tetrahedral", "backwake", "core_look" };

    internal void BurstMurkling(MurklingDefeat defeat, CombatView combat)
    {
        var m = defeat.Mob;
        int slot = _rubyOwners.IndexOf(m);
        var before = slot >= 0 ? _murks[slot] : null;
        var primary = slot >= 0 ? _rubyCores[slot] : null;
        var division = slot >= 0 && slot < _divisionViews.Count ? _divisionViews[slot] : null;
        var pole = division?.Core is { Visible: true } copy ? copy
            : slot >= 0 && slot < _indigoCores.Count ? _indigoCores[slot] : null;
        if (defeat.Core is { Settled: true } core) CoreView.Preserve(core, primary, pole);

        var at = before?.Position ?? new Vector3(m.Position.X, LevelMap.SwimBand, m.Position.Y);
        var basis = before?.Basis ?? Basis.FromScale(Vector3.One * m.ShellRadius);
        combat.CoreSplatter(primary?.Position ?? at + Vector3.Up * LightMote.Lift,
            pole is { Visible: true } ? pole.Position : null, m.ShellRadius, m.Activated);
        if (defeat.Ripple != 0 && before is not null)
            Swells?.Motion?.FitRipple(defeat.Ripple, new System.Numerics.Vector2(at.X, at.Z), BurstOutline(before, m.ShellRadius));
        if (!defeat.Visible)
            return;

        AddBurstShell(before, MeshFor(ShellFor(m)), at, basis, m.Activated);
        if (division?.Shell is { Visible: true } daughter)
            AddBurstShell(daughter, daughter.Mesh, daughter.Position, daughter.Basis, m.Activated);
    }

    void AddBurstShell(MeshInstance3D? before, Mesh mesh, Vector3 at, Basis basis, bool triggered)
    {
        var node = new MeshInstance3D
        {
            Mesh = before?.Mesh ?? mesh,
            MaterialOverride = RubyMaterial(),
            Position = at,
            Basis = basis,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (before is not null)
        {
            foreach (string key in BurstPose)
            {
                var value = before.GetInstanceShaderParameter(key);
                if (value.VariantType != Variant.Type.Nil) node.SetInstanceShaderParameter(key, value);
            }
            for (int i = 0; i < node.GetBlendShapeCount(); i++) node.SetBlendShapeValue(i, before.GetBlendShapeValue(i));
        }
        else node.SetInstanceShaderParameter("red", triggered ? 1f : 0f);
        var coreLook = node.GetInstanceShaderParameter("core_look").AsVector3();
        node.SetInstanceShaderParameter("core_look", new Vector3(0f, Mathf.Max(0f, coreLook.Y), 1f));
        AddChild(node);
        _murklingBursts.Add((node, basis, 0f));

    }

    void StepMurklingBursts(float dt)
    {
        for (int i = _murklingBursts.Count - 1; i >= 0; i--)
        {
            var (shell, basis, age) = _murklingBursts[i];
            age += dt;
            float t = Mathf.Clamp(age / CoreTuning.ShellBurstSeconds, 0f, 1f);
            if (t >= 1f)
            {
                shell.QueueFree();
                _murklingBursts.RemoveAt(i);
                continue;
            }
            float expansion = 1f + 0.75f * (1f - (1f - t) * (1f - t));
            shell.Basis = basis * Basis.FromScale(Vector3.One * expansion);
            shell.SetInstanceShaderParameter("fade", 1f - Mathf.SmoothStep(0.07f, 0.91f, t));
            _murklingBursts[i] = (shell, basis, age);
        }
    }

    void ClearMurklingBursts()
    {
        foreach (var (shell, _, _) in _murklingBursts) shell.QueueFree();
        _murklingBursts.Clear();
        for (int i = 0; i < _rubyOwners.Count; i++) _rubyOwners[i] = null;
    }

    /// <summary>Sample the outer radial edge of the posed shell in the swim plane.</summary>
    static float[] BurstOutline(MeshInstance3D shell, float radius)
    {
        var (vertices, indices) = PosedSurface(shell);
        var tear = shell.GetInstanceShaderParameter("tear").AsSingle();
        if (tear > 0f && shell.GetInstanceShaderParameter("backwake").AsSingle() > 0f)
        {
            var axis = shell.GetInstanceShaderParameter("swim").AsVector3().Normalized();
            float blend = Mathf.SmoothStep(0f, 1f, tear);
            for (int i = 0; i < vertices.Length; i++)
            {
                var vertex = vertices[i];
                float along = vertex.Normalized().Dot(axis);
                float back = Mathf.SmoothStep(0f, 1f, -along);
                var side = vertex - axis * vertex.Dot(axis);
                var drop = axis * along * (0.85f + 1.65f * back) + side * (0.74f - 0.6f * back);
                drop.Y *= 0.78f;
                vertices[i] = vertex.Lerp(drop, blend);
            }
        }
        var projected = new Vector2[vertices.Length];
        for (int i = 0; i < projected.Length; i++)
        {
            var at = shell.Basis * vertices[i];
            projected[i] = new Vector2(at.X, at.Z);
        }
        var radii = new float[WaterRipple.OutlineSamples];
        int count = indices.Length > 0 ? indices.Length : projected.Length;
        for (int i = 0; i < radii.Length; i++)
        {
            float angle = Mathf.Tau * i / radii.Length;
            var outwards = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float end = 0f;
            for (int triangle = 0; triangle < count; triangle += 3)
            for (int edge = 0; edge < 3; edge++)
            {
                int aIndex = triangle + edge, bIndex = triangle + (edge + 1) % 3;
                var a = projected[indices.Length > 0 ? indices[aIndex] : aIndex];
                var b = projected[indices.Length > 0 ? indices[bIndex] : bIndex];
                var side = b - a;
                float across = outwards.Cross(side);
                if (Mathf.Abs(across) < 1e-5f) continue;
                float s = a.Cross(outwards) / across;
                if (s is >= 0f and <= 1f) end = MathF.Max(end, a.Cross(side) / across);
            }
            radii[i] = end > 0.05f ? end : radius * 0.4f;
        }
        return radii;
    }

    static (Vector3[] Vertices, int[] Indices) PosedSurface(MeshInstance3D shell)
    {
        if (shell.Mesh is not ArrayMesh mesh || shell.GetBlendShapeCount() == 0)
            return (shell.Mesh.GetFaces(), Array.Empty<int>());
        const int Position = (int)Mesh.ArrayType.Vertex;
        using var surface = mesh.SurfaceGetArrays(0);
        var original = surface[Position].AsVector3Array();
        var pose = (Vector3[])original.Clone();
        var blends = mesh.SurfaceGetBlendShapeArrays(0);
        for (int blend = 0; blend < blends.Count; blend++)
        {
            float weight = shell.GetBlendShapeValue(blend);
            if (weight == 0f) continue;
            using var shape = blends[blend];
            var vertices = shape[Position].AsVector3Array();
            for (int i = 0; i < pose.Length; i++) pose[i] += (vertices[i] - original[i]) * weight;
        }
        if (shell.GetInstanceShaderParameter("core_look").AsVector3().Y == 1f)
        {
            var uv = surface[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var fins = shell.GetInstanceShaderParameter("swim").AsVector3();
            for (int i = 0; i < pose.Length; i++) pose[i].Z += Mathf.Abs(uv[i].X) * (uv[i].X < 0f ? fins.X : fins.Y);
        }
        return (pose, surface[(int)Mesh.ArrayType.Index].AsInt32Array());
    }
}
