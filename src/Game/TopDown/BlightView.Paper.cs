using System;
using Godot;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

public partial class BlightView
{
    static readonly bool SpatialShells = Array.Exists(OS.GetCmdlineUserArgs(), arg => arg is "--spatial-actors" or "--spatial-shells");
    ShaderMaterial? _paperMurkling, _paperRipple;

    bool FlatMurklingView(Camera3D? camera) => !SpatialShells && ArtLook.IsMinimal &&
        camera is { Projection: Camera3D.ProjectionType.Orthogonal } && camera.GlobalBasis.Z.Y > 0.99999f;

    ShaderMaterial PaperMurklingMaterial() => _paperMurkling ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://assets/shaders/paper_murkling.gdshader"),
        RenderPriority = RubyMaterial().RenderPriority,
    };

    ShaderMaterial PaperRippleMaterial() => _paperRipple ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://assets/shaders/paper_murkling_ripple.gdshader"),
        RenderPriority = 1,
    };

    static Basis PaperRamRotation(Murkling m, RubyLook look, Vector3 aim, float dt)
    {
        const float CornerAngle = Mathf.Tau / 3f;
        float heading = look.PaperRamHeading ?? m.Seed * 0.061f;
        float travel = m.HopTravel - look.HopTravel;
        look.HopTravel = m.HopTravel;
        bool striking = (m.Windup > 0f || m.Dash > 0f) && aim.LengthSquared() > 0.001f;
        if (striking)
        {
            float toward = Mathf.Atan2(aim.X, aim.Z);
            if (look.RamCorner < 0)
                look.RamCorner = Mathf.PosMod(Mathf.RoundToInt(Mathf.AngleDifference(heading, toward) / CornerAngle), 3);
            float target = toward - look.RamCorner * CornerAngle;
            heading = m.Dash > 0f ? target : Mathf.LerpAngle(heading, target, 1f - Mathf.Exp(-25f * dt));
        }
        else
        {
            look.RamCorner = -1;
            // Each slingshot hop tumbles the triangle in its own plane. A dash holds its aimed corner.
            if (travel > 0f)
                heading += travel * Mathf.Tau / (3.3f * MurkStrikeTuning.TetrahedronEdge(m.Full));
        }
        look.PaperRamHeading = Mathf.Wrap(heading, -Mathf.Pi, Mathf.Pi);
        return new Basis(Vector3.Up, look.PaperRamHeading.Value);
    }
}
