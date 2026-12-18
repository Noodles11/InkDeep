using Godot;

namespace OctoShoots.Game.TopDown;

/// <summary>Maps the flat swim plane to pixels for both the paper layers and native canvas passes.</summary>
readonly record struct PaperCameraFrame(Transform2D ScreenFromWorld, Vector2 ViewSize, Vector3 Eye)
{
    public static bool Supports(Camera3D camera) => camera.Projection == Camera3D.ProjectionType.Orthogonal &&
        camera.GlobalBasis.Z.Y > 0.99999f;

    public static PaperCameraFrame From(Camera3D camera, float height)
    {
        var plane = Vector3.Up * height;
        var zero = camera.UnprojectPosition(plane);
        var x = camera.UnprojectPosition(plane + Vector3.Right) - zero;
        var z = camera.UnprojectPosition(plane + Vector3.Back) - zero;
        return new PaperCameraFrame(new Transform2D(x, z, zero), camera.GetViewport().GetVisibleRect().Size, camera.GlobalPosition);
    }

    public Transform2D ToViewport(Vector2 pixels, Vector2 worldOrigin)
    {
        var scale = pixels / ViewSize.Max(Vector2.One);
        return new Transform2D(ScreenFromWorld.X * scale, ScreenFromWorld.Y * scale, (ScreenFromWorld * worldOrigin) * scale);
    }

    // The camera API supplies a projection for projecting points. The sampled GPU depth uses reverse Z,
    // with near = 1 and far = 0. Keep X and Y as the camera supplied them.
    public static Projection WithSceneDepth(Camera3D camera)
    {
        var projection = camera.GetCameraProjection();
        var near = projection * new Vector4(0f, 0f, -camera.Near, 1f);
        var far = projection * new Vector4(0f, 0f, -camera.Far, 1f);
        float farDepth = far.Z / far.W;
        float scale = 1f / (near.Z / near.W - farDepth);
        float offset = -farDepth * scale;
        Vector4 Adjust(Vector4 v) => new(v.X, v.Y, v.Z * scale + v.W * offset, v.W);
        return new Projection(Adjust(projection.X), Adjust(projection.Y), Adjust(projection.Z), Adjust(projection.W));
    }
}

/// <summary>Projection of a camera-facing quad. All four corners have the same camera depth.</summary>
readonly record struct PaperBillboardProjection(Transform3D CameraFromWorld, Projection ClipFromCamera, Vector2 HalfView, float Near)
{
    public static PaperBillboardProjection From(Camera3D camera) => new(camera.GetCameraTransform().AffineInverse(),
        PaperCameraFrame.WithSceneDepth(camera), camera.GetViewport().GetVisibleRect().Size * 0.5f, camera.Near);

    public bool TryProject(Vector3 origin, Vector3 x, Vector3 y, out Transform2D screen, out float depth)
    {
        var position = CameraFromWorld * origin;
        var clip = ClipFromCamera * new Vector4(position.X, position.Y, position.Z, 1f);
        screen = default;
        depth = 0f;
        if (position.Z >= -Near || clip.W <= 0.001f) return false;
        var middle = HalfView * (Vector2.One + new Vector2(clip.X, -clip.Y) / clip.W);
        var pixels = HalfView * new Vector2(ClipFromCamera.X.X, -ClipFromCamera.Y.Y) / clip.W;
        var across = CameraFromWorld.Basis * x;
        var up = CameraFromWorld.Basis * y;
        screen = new Transform2D(pixels * new Vector2(across.X, across.Y), pixels * new Vector2(up.X, up.Y), middle);
        depth = clip.Z / clip.W;
        return true;
    }

    public bool OnScreen(Transform2D screen)
    {
        var padding = (screen.X.Abs() + screen.Y.Abs()) * 0.5f + Vector2.One * 8f;
        return screen.Origin.X >= -padding.X && screen.Origin.Y >= -padding.Y
            && screen.Origin.X <= 2f * HalfView.X + padding.X && screen.Origin.Y <= 2f * HalfView.Y + padding.Y;
    }
}
