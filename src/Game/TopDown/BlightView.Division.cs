using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

public partial class BlightView
{
    const float SeparateAt = 0.87f;
    readonly List<(MeshInstance3D Shell, MeshInstance3D Core)?> _divisionViews = new();

    void HideMurklingDivision(int slot)
    {
        if (slot < _divisionViews.Count && _divisionViews[slot] is { } view)
            view.Shell.Visible = view.Core.Visible = false;
    }

    void DrawMurklingDivision(Murkling m, MeshInstance3D shell, MeshInstance3D core, int slot,
        RubyLook look, Vector3 coreAt, float heart, float brightness, float dt, bool flat)
    {
        while (_divisionViews.Count <= slot) _divisionViews.Add(null);
        if (_divisionViews[slot] is null)
        {
            var otherShell = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var otherCore = LightMote.Make();
            AddChild(otherShell);
            PaperActorCanvas.Track(otherShell);
            AddChild(otherCore);
            _divisionViews[slot] = (otherShell, otherCore);
        }
        var (secondShell, secondCore) = _divisionViews[slot]!.Value;
        var axis = new Vector3(m.DivisionAxis.X, 0f, m.DivisionAxis.Y);
        float heading = MurklingShell.DivisionHeading(axis);
        look.Heading = Mathf.LerpAngle(look.Heading ?? heading, heading, 1f - Mathf.Exp(-14f * dt));
        look.CoreFill = Mathf.MoveToward(look.CoreFill, m.CoreFill, dt * 5f);
        var rotation = new Basis(Vector3.Up, look.Heading.Value);
        var at = coreAt - Vector3.Up * LightMote.Lift;
        var anchor = MurklingShell.CommaCore;
        var tip = MurklingShell.DivisionTip;
        float progress = m.DivisionProgress;
        float copy = Mathf.SmoothStep(0.20f, 0.58f, progress);
        float coreClip = m.Full * MurkSizeTuning.BodyShare * 0.44f;
        Vector3 firstSpot, secondSpot;

        if (progress < SeparateAt)
        {
            float pinch = Mathf.SmoothStep(0f, SeparateAt, progress);
            var halfCore = (anchor - tip) * 0.5f;
            var first = anchor.Lerp(halfCore, pinch);
            var second = anchor.Lerp(new Vector3(-halfCore.X, halfCore.Y, -halfCore.Z), pinch);
            var basis = rotation.Scaled(Vector3.One * m.ShellRadius);
            if (shell.Visible)
            {
                var mesh = flat ? MurklingShell.PaperDivision : MurklingShell.Division;
                DrawDivisionShell(shell, mesh, m, look, at, basis, first, second, flat, dividing: true);
                shell.SetBlendShapeValue(0, pinch);
                if (flat) shell.SetInstanceShaderParameter("pull", pinch);
            }
            secondShell.Visible = false;
            firstSpot = coreAt + basis * first;
            secondSpot = coreAt + basis * second;
        }
        else
        {
            float daughterRadius = m.Full * MurkSizeTuning.BodyShare * MurkSizeTuning.ShellScale;
            float spacing = Mathf.Lerp(tip.Length() * daughterRadius, m.DivisionHalfSpacing,
                Mathf.SmoothStep(SeparateAt, 1f, progress));
            var offset = rotation * tip.Normalized() * spacing;
            var firstBasis = rotation.Scaled(Vector3.One * daughterRadius);
            var secondBasis = new Basis(Vector3.Up, look.Heading.Value + Mathf.Pi).Scaled(Vector3.One * daughterRadius);
            secondShell.Visible = shell.Visible;
            if (shell.Visible)
            {
                var mesh = flat ? MurklingShell.PaperComma : MurklingShell.Comma;
                DrawDivisionShell(shell, mesh, m, look, at - offset, firstBasis, anchor, Vector3.Zero, flat, dividing: false);
                DrawDivisionShell(secondShell, mesh, m, look, at + offset, secondBasis, anchor, Vector3.Zero, flat, dividing: false);
            }
            firstSpot = coreAt - offset + firstBasis * anchor;
            secondSpot = coreAt + offset + secondBasis * anchor;
        }

        LightMote.Set(core, firstSpot, look.Red, heart, brightness, coreClip);
        secondCore.Visible = copy > 0.01f;
        if (secondCore.Visible) LightMote.Set(secondCore, secondSpot, look.Red, heart, brightness * copy, coreClip);
    }

    void DrawDivisionShell(MeshInstance3D shell, Mesh mesh, Murkling m, RubyLook look, Vector3 at, Basis basis,
        Vector3 first, Vector3 second, bool flat, bool dividing)
    {
        if (shell.Mesh != mesh) shell.Mesh = mesh;
        shell.MaterialOverride = flat ? PaperMurklingMaterial() : RubyMaterial();
        shell.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        shell.Position = at;
        shell.Basis = basis;
        Shape(shell, m, look, Vector3.Back, RubyShell.Comma);
        shell.SetInstanceShaderParameter("fade", 1f);
        shell.SetInstanceShaderParameter("hit", look.Hit);
        shell.SetInstanceShaderParameter("dash_cue", Vector4.Zero);
        float coreScale = (dividing ? 0.5f : 1f) / MurkSizeTuning.ShellScale;
        shell.SetInstanceShaderParameter("core_look", new Vector3(look.CoreFill, dividing ? 2f : 0f, coreScale));
        shell.SetInstanceShaderParameter("core_spots", new Vector4(first.X, first.Z, second.X, second.Z));
    }
}
