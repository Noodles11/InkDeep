using Godot;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown.Bosses;

/// <summary>A mantle rising through the seabed, with arms posed on the same curves used for hits.</summary>
public partial class BedrockLeviathanRig : BossRig
{
    readonly MeshInstance3D[,] _arms = new MeshInstance3D[BedrockBoss.Arms, BedrockBoss.Segments];

    protected override ShaderMaterial MakeSkin()
    {
        var skin = base.MakeSkin();
        skin.SetShaderParameter("ink", new Color(0.037f, 0.032f, 0.05f));
        skin.SetShaderParameter("rim_color", new Color(0.43f, 0.5f, 0.78f));
        return skin;
    }

    protected override void BuildBody()
    {
        var mantle = Part(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 18 }, this);
        mantle.Scale = new Vector3(R, R * 0.48f, R * 0.91f);
        mantle.Position = Vector3.Down * 0.35f;
        PearlHeight = 1.04f;

        for (int segment = 0; segment < BedrockBoss.Segments; segment++)
        {
            var link = new CylinderMesh
            {
                BottomRadius = BedrockBoss.Thickness((float)segment / BedrockBoss.Segments),
                TopRadius = BedrockBoss.Thickness((float)(segment + 1) / BedrockBoss.Segments),
                Height = 1f, RadialSegments = 10, Rings = 1,
            };
            for (int arm = 0; arm < BedrockBoss.Arms; arm++) _arms[arm, segment] = Part(link, this);
        }
    }

    public override void Pose(in RigPose pose)
    {
        float seconds = pose.Stage == BossStage.Fight ? pose.Boss.StageTime : 0f;
        for (int arm = 0; arm < BedrockBoss.Arms; arm++)
        {
            var start = ArmPoint(arm, 0f, seconds);
            for (int segment = 0; segment < BedrockBoss.Segments; segment++)
            {
                float along = (float)(segment + 1) / BedrockBoss.Segments;
                var end = ArmPoint(arm, along, seconds);
                var axis = end - start;
                float length = axis.Length();
                var rotation = new Basis(new Quaternion(Vector3.Up, axis / length));
                _arms[arm, segment].Transform = new Transform3D(rotation.ScaledLocal(new Vector3(1f, length + 0.16f, 1f)), (start + end) * 0.5f);
                start = end;
            }
        }
    }

    static Vector3 ArmPoint(int arm, float along, float seconds)
    {
        var at = BedrockBoss.Point(arm, along, seconds);
        float height = Mathf.Lerp(-1.35f, 0.38f, Mathf.Min(1f, along * 5f));
        height += 0.24f * along * Mathf.Sin(seconds * 1.8f - along * 5.2f + arm * 1.7f);
        return new Vector3(at.X, height, at.Y);
    }

    public override Vector3 Surface(float angle, float out_) =>
        new(Mathf.Cos(angle) * out_ * R, Mathf.Sqrt(1f - out_ * out_) * R * 0.48f - 0.35f, Mathf.Sin(angle) * out_ * R * 0.91f);

    protected override Node3D? Mutation(MutationTheme theme, BodySite site) => null;
}
