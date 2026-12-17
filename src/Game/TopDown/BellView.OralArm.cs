using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class BellView
{
    const float ArmGhostLife = 0.19f, ArmGhostSpacing = 0.028f;
    readonly List<(MeshInstance3D Mesh, float Life)> _armGhosts = new();
    Vector3[] _snapPoints = System.Array.Empty<Vector3>();
    ShaderMaterial? _armGhostMaterial, _paperArmGhostMaterial;
    PlaneBody? _snapBody;
    int _snappingArm = -1;
    float _armGhostWait, _lastArmGhostReach;

    public Vector3? SnappingArmTip => _snappingArm >= 0 ? _snapPoints[^1] : null;

    public int ClosestOralArm(SVec direction)
    {
        var aim = new Vector3(direction.X, 0f, direction.Y);
        var body = _body.GlobalTransform;
        int nearest = 0;
        float score = float.NegativeInfinity;
        for (int i = 0; i < OralArmSnapTuning.ArmCount; i++)
        {
            var offset = AnchorOf(_strands[i], body) - body.Origin;
            float alignment = new Vector3(offset.X, 0f, offset.Z).Normalized().Dot(aim);
            if (alignment <= score) continue;
            score = alignment;
            nearest = i;
        }
        return nearest;
    }

    void SyncOralArm(PlaneWorld world, float alpha, float dt, Camera3D? camera)
    {
        if (!ReferenceEquals(world.Player, _snapBody))
        {
            _snapBody = world.Player;
            foreach (var ghost in _armGhosts) ghost.Mesh.QueueFree();
            _armGhosts.Clear();
            _armGhostWait = 0f;
            _lastArmGhostReach = 0f;
        }
        for (int i = _armGhosts.Count - 1; i >= 0; i--)
        {
            var (mesh, life) = _armGhosts[i];
            life -= dt;
            if (life <= 0f)
            {
                mesh.QueueFree();
                _armGhosts.RemoveAt(i);
                continue;
            }
            float opacity = life / ArmGhostLife;
            mesh.SetInstanceShaderParameter(SN.Of("fade"), opacity * opacity);
            _armGhosts[i] = (mesh, life);
        }

        var before = world.PreviousSnapPose;
        var now = world.SnapPose;
        _snappingArm = -1;
        if (world.Defeated) return;
        if (!now.Throwing) _lastArmGhostReach = 0f;
        if (now.Weight <= 0f && before.Weight <= 0f)
        {
            _armGhostWait = 0f;
            return;
        }
        if (now.Weight <= 0f) now = before with { Weight = 0f, Throwing = false };
        if (before.Weight <= 0f || before.Arm != now.Arm) before = now with { Weight = 0f };

        _snappingArm = now.Arm;
        var arm = _strands[_snappingArm];
        if (_snapPoints.Length != arm.Pos.Length) _snapPoints = new Vector3[arm.Pos.Length];
        float heading = Mathf.LerpAngle(Mathf.Atan2(before.Direction.Y, before.Direction.X), Mathf.Atan2(now.Direction.Y, now.Direction.X), alpha);
        var forward = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
        float reach = Mathf.Lerp(before.Reach, now.Reach, alpha);
        float weight = Mathf.Lerp(before.Weight, now.Weight, alpha);
        var root = arm.Pos[0];
        var centre = GlobalPosition;
        var tip = centre + forward * reach;
        if (!world.Prism)
        {
            var gooOffset = world.Player.GooOut * world.Player.Goo;
            tip += new Vector3(gooOffset.X, 0f, gooOffset.Y);
        }
        tip.Y = Mathf.Lerp(root.Y - 0.32f, OctoShoots.Core.Gen.TopDown.LevelMap.SwimBand + 0.13f,
            Mathf.SmoothStep(0f, 1f, reach / Mathf.Max(0.8f * arm.Length, 0.01f)));
        _snapPoints[0] = root;
        _snapPoints[^1] = arm.Pos[^1].Lerp(tip, weight);
        var restingChord = arm.Pos[^1] - root;
        var reachingChord = _snapPoints[^1] - root;
        var turn = restingChord.LengthSquared() > 1e-6f && reachingChord.LengthSquared() > 1e-6f
            ? new Quaternion(restingChord.Normalized(), reachingChord.Normalized()) : Quaternion.Identity;
        for (int i = 1; i < _snapPoints.Length - 1; i++)
        {
            float f = i / (float)(_snapPoints.Length - 1);
            // Carry the swimming arm's live bends with its endpoints as the tip reaches and returns.
            var bend = arm.Pos[i] - (root + restingChord * f);
            _snapPoints[i] = root + reachingChord * f + turn * bend;
        }

        _armGhostWait -= dt;
        if (now.Throwing && reach - _lastArmGhostReach > 0.20f && weight > 0.6f && camera is not null && _armGhostWait <= 0f)
        {
            _armGhostWait = ArmGhostSpacing;
            _lastArmGhostReach = reach;
            LeaveArmGhost(camera.GlobalPosition, arm);
        }
    }

    void LeaveArmGhost(Vector3 eye, Strand arm)
    {
        _armGhostMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/oral_arm_ghost.gdshader") };
        bool planar = PaperActorCanvas.Requested && PlanarEffects.Active(GetViewport().GetCamera3D(), projected: true);
        var origin = _snapPoints[0];
        var points = new Vector3[_snapPoints.Length * 2];
        var uvs = new Vector2[points.Length];
        for (int i = 0; i < _snapPoints.Length; i++)
        {
            float f = i / (float)(_snapPoints.Length - 1);
            var point = _snapPoints[i];
            var along = _snapPoints[Mathf.Min(i + 1, _snapPoints.Length - 1)] - _snapPoints[Mathf.Max(i - 1, 0)];
            var edge = along.Cross(eye - point).Normalized() * RibbonWidth(arm, f, out _) * 0.48f;
            points[i * 2] = point - origin - edge;
            points[i * 2 + 1] = point - origin + edge;
            uvs[i * 2] = new Vector2(0f, f);
            uvs[i * 2 + 1] = new Vector2(1f, f);
        }
        if (planar && _paperArmGhostMaterial is null)
        {
            _paperArmGhostMaterial = (ShaderMaterial)_armGhostMaterial.Duplicate();
            _paperArmGhostMaterial.SetShaderParameter("paper_arm_ghost", true);
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        var mesh = planar ? PlanarEffects.Sheet(arrays, Mesh.PrimitiveType.TriangleStrip) : new ArrayMesh();
        if (!planar) mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.TriangleStrip, arrays);
        var ghost = new MeshInstance3D { Mesh = mesh, MaterialOverride = planar ? _paperArmGhostMaterial : _armGhostMaterial,
            TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(ghost);
        if (planar) PaperActorCanvas.Track(ghost);
        ghost.GlobalPosition = origin;
        _armGhosts.Add((ghost, ArmGhostLife));
    }

    void ShiftOralArm(Vector3 by)
    {
        for (int i = 0; i < _snapPoints.Length; i++) _snapPoints[i] += by;
        foreach (var ghost in _armGhosts) ghost.Mesh.GlobalPosition += by;
    }
}
