using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

public partial class BlightView
{
    readonly List<Murkling?> _rubyOwners = new();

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

        // Its shell breaks into pieces of itself, as posed when it fell (0.273.0: a magnet's horseshoe or straight tube),
        // a dividing one's daughter with it.
        var body = new List<MeshInstance3D>();
        if (before is not null) body.Add(before);
        if (division?.Shell is { Visible: true } daughter) body.Add(daughter);
        Shatter?.Break(new System.Numerics.Vector2(at.X, at.Z), m.ShellRadius, System.Numerics.Vector2.Zero, body.Count > 0 ? body : null);
    }

    /// <summary>The shatter that breaks a freed creature into pieces of itself (ShatterView).</summary>
    public ShatterView? Shatter { get; set; }

    /// <summary>
    /// The visible meshes of the creature whose body is nearest a point (within this reach, m, seen from above), as posed
    /// now: what ShatterView breaks when it is freed. Lights, motes and flat marks left out.
    /// </summary>
    public List<MeshInstance3D>? BodyAt(System.Numerics.Vector2 at, float reach)
    {
        Node3D? nearest = null;
        float best = reach;
        foreach (var child in GetChildren())
        {
            if (child is not Node3D { Visible: true } node) continue;
            float d = new Vector2(node.GlobalPosition.X - at.X, node.GlobalPosition.Z - at.Y).Length();
            if (d < best && HasBody(node)) (best, nearest) = (d, node);
        }
        if (nearest is null) return null;
        var parts = new List<MeshInstance3D>();
        void Gather(Node node)
        {
            if (node is MeshInstance3D { Visible: true } mesh && IsBody(mesh)) parts.Add(mesh);
            foreach (var child in node.GetChildren())
                if (child is not Node3D { Visible: false }) Gather(child);
        }
        Gather(nearest);
        return parts.Count > 0 ? parts : null;
    }

    static bool IsBody(MeshInstance3D mesh) => mesh.Mesh is not (null or QuadMesh or PlaneMesh)
        && (mesh.MaterialOverride as ShaderMaterial)?.Shader?.ResourcePath.Contains("light_mote") != true;

    static bool HasBody(Node node) => node is MeshInstance3D mesh && IsBody(mesh)
        || node.GetChildren().Any(c => c is not Node3D { Visible: false } && HasBody(c));

    void ClearMurklingBursts()
    {
        for (int i = 0; i < _rubyOwners.Count; i++) _rubyOwners[i] = null;
    }

    /// <summary>Sample the outer radial edge of the posed shell in the swim plane.</summary>
    static float[] BurstOutline(MeshInstance3D shell, float radius)
    {
        var (vertices, indices) = PosedSurface(shell);
        var tear = shell.GetInstanceShaderParameter("tear").AsSingle();
        if (tear > 0f && !MurklingShell.IsPaperShell(shell.Mesh) && shell.GetInstanceShaderParameter("backwake").AsSingle() > 0f)
        {
            vertices = (Vector3[])vertices.Clone();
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

    /// <summary>A shell mesh's surface at rest, its blend shapes' offsets from it, its indices and UVs (read once a mesh: the shells share a few).</summary>
    static readonly Dictionary<Mesh, (Vector3[] Pose, Vector3[][] Shapes, int[] Indices, Vector2[] Uv)> _surfaces = new();

    /// <summary>
    /// A mesh's vertices as posed now (its blend shapes, a magnet's fins) and its indices (none: a triangle soup). Read
    /// only: an unposed shell's are its cached rest.
    /// </summary>
    internal static (Vector3[] Vertices, int[] Indices) PosedSurface(MeshInstance3D shell)
    {
        if (shell.Mesh is not ArrayMesh mesh || (shell.GetBlendShapeCount() == 0 && !MurklingShell.IsPaperShell(mesh)))
            return (shell.Mesh.GetFaces(), Array.Empty<int>());
        const int Position = (int)Mesh.ArrayType.Vertex;
        if (!_surfaces.TryGetValue(mesh, out var s))
        {
            using var surface = mesh.SurfaceGetArrays(0);
            var rest = surface[Position].AsVector3Array();
            var blends = mesh.SurfaceGetBlendShapeArrays(0);
            var shapes = new Vector3[blends.Count][];
            for (int blend = 0; blend < blends.Count; blend++)
            {
                using var shape = blends[blend];
                var vertices = shape[Position].AsVector3Array();
                for (int i = 0; i < vertices.Length; i++) vertices[i] -= rest[i];
                shapes[blend] = vertices;
            }
            var uvs = surface[(int)Mesh.ArrayType.TexUV];
            _surfaces[mesh] = s = (rest, shapes, surface[(int)Mesh.ArrayType.Index].AsInt32Array(),
                uvs.VariantType == Variant.Type.Nil ? Array.Empty<Vector2>() : uvs.AsVector2Array());
        }
        Vector3[]? pose = null;
        for (int blend = 0; blend < s.Shapes.Length; blend++)
        {
            float weight = shell.GetBlendShapeValue(blend);
            if (weight == 0f) continue;
            pose ??= (Vector3[])s.Pose.Clone();
            var offset = s.Shapes[blend];
            for (int i = 0; i < pose.Length; i++) pose[i] += offset[i] * weight;
        }
        if (s.Shapes.Length > 0 && shell.GetInstanceShaderParameter("core_look").AsVector3().Y == 1f && s.Uv.Length == s.Pose.Length)
        {
            pose ??= (Vector3[])s.Pose.Clone();
            var fins = shell.GetInstanceShaderParameter("swim").AsVector3();
            for (int i = 0; i < pose.Length; i++) pose[i].Z += Mathf.Abs(s.Uv[i].X) * (s.Uv[i].X < 0f ? fins.X : fins.Y);
        }
        return (pose ?? s.Pose, s.Indices);
    }

    /// <summary>
    /// A creature's body as drawn, for her beam's shadows (BeamShadow): a murkling's shell, or another creature's meshes
    /// nearest where it is; null if none is shown (its round body stands in).
    /// </summary>
    public List<MeshInstance3D>? BodyOf(object kin, System.Numerics.Vector2 at, float r)
    {
        if (kin is not Murkling m) return BodyAt(at, 0.6f * r);
        int slot = _rubyOwners.IndexOf(m);
        if (slot < 0 || slot >= _murks.Count || _murks[slot] is not { Visible: true } shell || !IsBody(shell)) return null;
        var parts = new List<MeshInstance3D> { shell };
        if (slot < _divisionViews.Count && _divisionViews[slot]?.Shell is { Visible: true } daughter) parts.Add(daughter);
        return parts;
    }
}
