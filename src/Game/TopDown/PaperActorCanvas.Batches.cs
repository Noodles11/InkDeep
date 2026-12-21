using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

public partial class PaperActorCanvas
{
    internal enum BatchKind { Tracer, Dash, Particle, AdditiveParticle, LumenGlyph, MagicGlyph, BossWarning }
    ulong? _glyphFrame;
    Rect2? _glyphBounds;
    ulong? _projectedBatchFrame, _billboardFrame;
    PaperBillboardProjection _billboardView;

    internal static bool ActiveFor(Node3D owner) =>
        Requested && _current is { } canvas && owner.GetViewport() == canvas.GetViewport() &&
        (!canvas._projected || canvas._sceneDepth is { Ready: true });

    PaperBillboardProjection BillboardView()
    {
        ulong frame = Engine.GetProcessFrames();
        if (_billboardFrame != frame)
        {
            _billboardFrame = frame;
            _billboardView = PaperBillboardProjection.From(Camera);
        }
        return _billboardView;
    }

    /// <summary>(0.401.0) The canvas's own node (sea metres, overhead) for a view that draws there itself, or null when
    /// the canvas is not drawing for it (the camera tilted, or no canvas).</summary>
    internal static Node2D? Root(Node3D owner) =>
        ActiveFor(owner) && _current is { _projected: false } canvas ? canvas._actors : null;

    internal static bool ProjectsFor(Node3D owner) =>
        Requested && _current is { _projected: true } canvas && owner.GetViewport() == canvas.GetViewport();

    internal static Rect2? GlyphBounds(Node3D owner)
    {
        if (!Requested || _current is not { _projected: false } canvas || owner.GetViewport() != canvas.GetViewport()) return null;
        var frame = Engine.GetProcessFrames();
        if (canvas._glyphFrame == frame) return canvas._glyphBounds;
        canvas._glyphFrame = frame;
        return canvas._glyphBounds = MeasureGlyphBounds(canvas.GetViewport().GetCamera3D());
    }

    static Rect2? MeasureGlyphBounds(Camera3D? camera)
    {
        if (camera is null || !PaperCameraFrame.Supports(camera)) return null;
        var view = PaperCameraFrame.From(camera, LevelMap.SwimBand);
        var world = view.ScreenFromWorld.AffineInverse();
        var bounds = new Rect2(world.Origin, Vector2.Zero);
        bounds = bounds.Expand(world * new Vector2(view.ViewSize.X, 0f))
            .Expand(world * new Vector2(0f, view.ViewSize.Y))
            .Expand(world * view.ViewSize);
        // Keep a margin for the frame effect and the last part of the camera's update.
        return bounds.Grow(2f);
    }

    internal static bool DrawBatch(Node3D owner, BatchKind kind, List<PlanarEffectBatch.Mark> marks, Texture2D? brush = null)
    {
        if (!ActiveFor(owner) || _current is not { } canvas) return false;
        PaperBillboardProjection? projection = null;
        if (canvas._projected)
        {
            if (kind is not (BatchKind.Particle or BatchKind.AdditiveParticle or BatchKind.LumenGlyph or BatchKind.MagicGlyph))
                return false;
            projection = canvas.BillboardView();
            if (marks.Count > 0) canvas._projectedBatchFrame = Engine.GetProcessFrames();
        }
        var key = (owner, kind);
        if (!canvas._batches.TryGetValue(key, out var batch))
        {
            if (marks.Count == 0) return true;
            string shader = kind switch
            {
                BatchKind.Tracer => "canvas_passage_tracer",
                BatchKind.Dash => "canvas_bell_ghost",
                BatchKind.Particle => "canvas_combat_particle",
                BatchKind.AdditiveParticle => "canvas_combat_particle_add",
                BatchKind.LumenGlyph => "canvas_lumen_particle",
                BatchKind.BossWarning => "canvas_boss_warning",
                _ => "canvas_magic_particle",
            };
            var geometry = kind == BatchKind.Dash ? DashGeometry : PlanarEffects.Quad;
            batch = new CanvasBatch(kind, geometry, GD.Load<Shader>($"res://assets/shaders/{shader}.gdshader"), brush);
            if (Profile) GD.Print($"Canvas batch ({(canvas._projected ? "camera projection" : "overhead")}): {shader}");
            canvas._actors.AddChild(batch.Item);
            canvas._batches.Add(key, batch);
        }
        batch.Draw(marks, projection);
        return true;
    }

    static ArrayMesh? _dashGeometry;
    static ArrayMesh DashGeometry
    {
        get
        {
            if (_dashGeometry is not null) return _dashGeometry;
            using var guide = BellView.BakeBell(10, 48);
            return _dashGeometry = PaperBellView.Flatten(guide);
        }
    }

    sealed class CanvasBatch
    {
        const int Stride = 16;
        readonly BatchKind _kind;
        readonly MultiMesh _mesh;
        readonly ShaderMaterial _ink;
        bool _projected;
        float[] _buffer = Array.Empty<float>();
        int _visible;
        internal MultiMeshInstance2D Item { get; }

        internal CanvasBatch(BatchKind kind, Mesh geometry, Shader shader, Texture2D? brush)
        {
            _kind = kind;
            _mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
                UseColors = true, UseCustomData = true, Mesh = geometry };
            _ink = new ShaderMaterial { Shader = shader };
            if (brush is not null) _ink.SetShaderParameter(SN.Of("brush"), brush);
            Item = new MultiMeshInstance2D { Multimesh = _mesh, Material = _ink,
                ZIndex = kind switch { BatchKind.LumenGlyph => 6, BatchKind.Dash => 2, BatchKind.BossWarning => 1, _ => 5 } };
        }

        internal void Hide()
        {
            if (_visible > 0) _mesh.VisibleInstanceCount = _visible = 0;
        }

        internal void Draw(List<PlanarEffectBatch.Mark> marks, PaperBillboardProjection? projection)
        {
            if (marks.Count == 0)
            {
                Hide();
                return;
            }
            if (marks.Count > _mesh.InstanceCount)
            {
                _mesh.InstanceCount = Math.Max(marks.Count, Math.Max(16, 2 * _mesh.InstanceCount));
                _buffer = new float[_mesh.InstanceCount * Stride];
                _visible = -1;
            }
            if (_projected != projection.HasValue)
                _ink.SetShaderParameter(SN.Of("projected_view"), _projected = projection.HasValue);

            int drawn = 0;
            foreach (var (pose, markData, tint) in marks)
            {
                var data = markData;
                var origin = Xz(pose.Origin);
                var x = Xz(pose.Basis.X);
                var y = Xz(pose.Basis.Z);
                if (_kind == BatchKind.Tracer)
                {
                    var along = new Vector2(data.X, data.Y);
                    x = along * data.Z;
                    y = new Vector2(along.Y, -along.X) * data.W;
                    data = new Vector4(pose.Origin.Y, 0f, 0f, 0f);
                }
                else if (_kind == BatchKind.Dash)
                    data = new Vector4(pose.Origin.Y, pose.Basis.Y.Length(), data.X, 0f);
                else
                {
                    y = Xz(pose.Basis.Y);
                    data = new Vector4(pose.Origin.Y, data.X, 0f, 0f);
                }

                if (projection is { } view)
                {
                    if (!view.TryProject(pose.Origin, pose.Basis.X, pose.Basis.Y, out var screen, out float depth) ||
                        !view.OnScreen(screen)) continue;
                    origin = screen.Origin;
                    x = screen.X;
                    y = screen.Y;
                    data.X = depth;
                }

                var row = _buffer.AsSpan(drawn++ * Stride, Stride);
                row[0] = x.X; row[1] = y.X; row[3] = origin.X;
                row[4] = x.Y; row[5] = y.Y; row[7] = origin.Y;
                row[8] = tint.R; row[9] = tint.G; row[10] = tint.B; row[11] = tint.A;
                row[12] = data.X; row[13] = data.Y; row[14] = data.Z; row[15] = data.W;
            }
            if (drawn > 0) _mesh.Buffer = _buffer;
            if (_visible != drawn) _mesh.VisibleInstanceCount = _visible = drawn;
        }
    }
}
