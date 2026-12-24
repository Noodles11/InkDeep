using System;
using System.Collections.Generic;
using Godot;
using InkDeep.Core.Plane;

namespace InkDeep.Game.TopDown;

/// <summary>Unit-sized ruby shells. The open end of a horseshoe points along local +Z.</summary>
static partial class MurklingShell
{
    const int Along = 40, Round = 60;
    const float Pole = 0.79f, HalfLength = 1.21f;
    const float TurnRadius = 0.72f, ArmLength = 0.97f, PoleFace = 0.90f;
    static ArrayMesh? _comma, _division, _tetrahedron, _magnet;

    public static readonly Vector3[] TetrahedronTips =
    {
        new(0f, 0f, 1f),
        new(0f, 0.942809f, -1f / 3f),
        new(0.816497f, -0.471405f, -1f / 3f),
        new(-0.816497f, -0.471405f, -1f / 3f),
    };

    public static ArrayMesh Comma => _comma ??= Build(CommaPoint);
    public static ArrayMesh Division => _division ??= Build(CommaPoint, ("Pinch", PinchedCommaPoint));
    public static ArrayMesh Tetrahedron => _tetrahedron ??= BuildTetrahedron();
    public static ArrayMesh Magnet => _magnet ??= Build(
        (t, angle) => MagnetPoint(t, angle, false),
        ("Curl", (t, angle) => MagnetPose(t, angle, 1f)),
        ("Overcurl", (t, angle) => MagnetPose(t, angle, 1f + MagnetMotion.ExtraCurl)),
        ("Overstraighten", (t, angle) => MagnetPose(t, angle, -MagnetMotion.ExtraCurl)));

    public static Vector3 CommaCore => CommaCentre(0.25f);
    public static Vector3 CommaHook => CommaCentre(0.90f);
    public static Vector3 DivisionTip => CommaCentre(1f);
    public static float DivisionHeading(Vector3 axis) =>
        Mathf.Atan2(axis.X, axis.Z) - Mathf.Atan2(DivisionTip.X, DivisionTip.Z);
    /// <summary>Its one core, in one of its ends (0.415.0), on paper too: it moves with the curl and with that end's fin.</summary>
    public static Vector3 MagnetCore(float curl, float fin) =>
        (Vector3.Left * (Pole * HalfLength)).Lerp(MagnetBend(-Pole).Centre, curl) + Vector3.Back * (fin * Mathf.Abs(FinFlex(Pole).X));

    public static void SetMagnetCurl(MeshInstance3D shell, float curl)
    {
        float overcurl = Mathf.Clamp((curl - 1f) / MagnetMotion.ExtraCurl, 0f, 1f);
        shell.SetBlendShapeValue(0, Mathf.Clamp(curl, 0f, 1f) - overcurl);
        shell.SetBlendShapeValue(1, overcurl);
        shell.SetBlendShapeValue(2, Mathf.Clamp(-curl / MagnetMotion.ExtraCurl, 0f, 1f));
    }

    static Vector3 MagnetPose(float t, float angle, float curl) =>
        MagnetPoint(t, angle, false).Lerp(MagnetPoint(t, angle, true), curl);

    static Vector2 FinFlex(float signed)
    {
        const float flexStart = 0.35f;
        float t = Mathf.Clamp((Mathf.Abs(signed) - flexStart) / (1f - flexStart), 0f, 1f);
        float side = Mathf.Sign(signed);
        return new Vector2(side * t * t * (3f - 2f * t),
            side * 6f * t * (1f - t) / ((1f - flexStart) * HalfLength));
    }

    static Vector3 CommaCentre(float t)
    {
        float arc = -1.15f + 2.8f * t;
        return new Vector3(0.68f * Mathf.Cos(arc) - 0.36f, 0f, 0.82f * Mathf.Sin(arc) + 0.06f);
    }

    static Vector3 CommaPoint(float t, float angle)
    {
        float arc = -1.15f + 2.8f * t;
        var tangent = new Vector3(-0.68f * Mathf.Sin(arc), 0f, 0.82f * Mathf.Cos(arc)).Normalized();
        return CommaCentre(t) + CrossSection(tangent, angle) * Mathf.Lerp(0.58f, 0.29f, t) * Cap(t, 0.19f);
    }

    // At full pinch these are the two daughter shells with their caps meeting at the middle ring.
    static Vector3 PinchedCommaPoint(float t, float angle)
    {
        bool first = t <= 0.5f;
        // Reverse the rings on the far half while keeping their tops aligned through the morph.
        var point = (CommaPoint(first ? 2f * t : 2f * (1f - t), first ? angle : Mathf.Pi - angle) - DivisionTip) * 0.5f;
        return first ? point : new Vector3(-point.X, point.Y, -point.Z);
    }

    static ArrayMesh BuildTetrahedron()
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var bevels = new List<Color>();
        Vector3 Normal(int face) => -TetrahedronTips[face];
        // A face is indexed by the tip opposite it. Offset the inset faces to leave room for the bevel.
        Vector3 Point(int face, int tip) => TetrahedronTips[tip] * 0.94f + Normal(face) * 0.056f;

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, bool beveled = false)
        {
            if ((b - a).Cross(c - a).Dot(na + nb + nc) > 0f) (b, c, nb, nc) = (c, b, nc, nb);
            var color = beveled ? Colors.White : Colors.Black;
            points.Add(a); points.Add(b); points.Add(c);
            normals.Add(na); normals.Add(nb); normals.Add(nc);
            bevels.Add(color); bevels.Add(color); bevels.Add(color);
        }

        for (int face = 0; face < 4; face++)
        {
            int a = (face + 1) % 4, b = (face + 2) % 4, c = (face + 3) % 4;
            var n = Normal(face);
            Face(Point(face, a), Point(face, b), Point(face, c), n, n, n);
            Face(Point(a, face), Point(b, face), Point(c, face), Normal(a), Normal(b), Normal(c), beveled: true);
        }
        for (int face = 0; face < 4; face++)
        for (int next = face + 1; next < 4; next++)
        {
            int a = 0;
            while (a == face || a == next) a++;
            int b = 6 - face - next - a;
            var n = Normal(face);
            var m = Normal(next);
            Face(Point(face, a), Point(face, b), Point(next, a), n, n, m, beveled: true);
            Face(Point(face, b), Point(next, b), Point(next, a), n, m, m, beveled: true);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = bevels.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // A semicircular back flows into two straight arms, both facing local +Z.
    static (Vector3 Centre, Vector3 Tangent) MagnetBend(float s)
    {
        const float arcLength = TurnRadius * Mathf.Pi * 0.5f;
        float distance = s * (arcLength + ArmLength);
        float angle = Mathf.Clamp(distance / TurnRadius, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f);
        float arm = Mathf.Max(Mathf.Abs(distance) - arcLength, 0f);
        var tangent = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        var centre = new Vector3(tangent.Z * TurnRadius, 0f, arm - tangent.X * TurnRadius - 0.06f);
        return (centre, tangent);
    }

    static Vector3 MagnetPoint(float t, float angle, bool bent)
    {
        float s = 2f * t - 1f;
        if (!bent)
            return Vector3.Right * (HalfLength * s) + CrossSection(Vector3.Right, angle) * 0.38f * Cap(t, 0.15f);

        var (centre, tangent) = MagnetBend(Mathf.Clamp(s / PoleFace, -1f, 1f));
        // The last rings lie in the same plane, forming a flat pole with a soft rim.
        float end = Mathf.Abs(s);
        float face = Mathf.Min(1f, (1f - end) / (1f - PoleFace));
        float bevel = 1f - 0.18f * Mathf.SmoothStep(0.83f, PoleFace, end);
        return centre + CrossSection(tangent, angle) * (0.28f * face * bevel);
    }

    static Vector3 CrossSection(Vector3 tangent, float angle) =>
        new Vector3(-tangent.Z, 0f, tangent.X) * Mathf.Cos(angle) + Vector3.Up * (0.83f * Mathf.Sin(angle));

    static float Cap(float t, float length)
    {
        float cap = Mathf.Max(0f, 1f - Mathf.Min(t, 1f - t) / length);
        return Mathf.Sqrt(1f - cap * cap);
    }

    static ArrayMesh Build(Func<float, float, Vector3> point, params (string Name, Func<float, float, Vector3> Pose)[] shapes)
    {
        var surface = Sample(point);
        var indices = new int[Along * Round * 6];
        int i = 0;
        for (int row = 0; row < Along; row++)
        for (int side = 0; side < Round; side++)
        {
            int a = row * Round + side, b = row * Round + (side + 1) % Round;
            indices[i++] = a;
            indices[i++] = b;
            indices[i++] = a + Round;
            indices[i++] = b;
            indices[i++] = b + Round;
            indices[i++] = a + Round;
        }
        surface[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        if (shapes.Length == 0)
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, surface);
        else
        {
            mesh.BlendShapeMode = Mesh.BlendShapeMode.Normalized;
            var weights = new Vector2[(Along + 1) * Round];
            for (int row = 0; row <= Along; row++)
                Array.Fill(weights, FinFlex(2f * row / Along - 1f), row * Round, Round);
            surface[(int)Mesh.ArrayType.TexUV] = weights;
            var poses = new Godot.Collections.Array<Godot.Collections.Array>();
            foreach (var (name, pose) in shapes)
            {
                mesh.AddBlendShape(name);
                poses.Add(Sample(pose));
            }
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, surface, poses);
        }
        return mesh;
    }

    static Godot.Collections.Array Sample(Func<float, float, Vector3> point)
    {
        var vertices = new Vector3[(Along + 1) * Round];
        var normals = new Vector3[vertices.Length];
        const float delta = 0.0005f;
        for (int row = 0; row <= Along; row++)
        for (int side = 0; side < Round; side++)
        {
            float t = (float)row / Along, angle = side * Mathf.Tau / Round;
            int i = row * Round + side;
            vertices[i] = point(t, angle);
            float near = Mathf.Clamp(t, delta, 1f - delta);
            var along = point(near + delta, angle) - point(near - delta, angle);
            var round = point(near, angle + delta) - point(near, angle - delta);
            normals[i] = along.Cross(round).Normalized();
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        return arrays;
    }
}
