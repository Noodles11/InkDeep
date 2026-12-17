using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Plane;

namespace OctoShoots.Game.TopDown;

static partial class MurklingShell
{
    const float RimDepth = 0.16f;
    static ArrayMesh? _paperCircle, _paperTriangle, _paperMagnet, _paperComma, _paperDivision, _paperBackwake;

    public static readonly Vector3[] PaperTriangleTips =
    {
        new(0f, 0f, 1.05f), new(0.90933f, 0f, -0.525f), new(-0.90933f, 0f, -0.525f),
    };

    public static ArrayMesh PaperCircle => _paperCircle ??= PaperRound(false);
    public static ArrayMesh PaperTriangle => _paperTriangle ??= PaperRound(true);
    public static ArrayMesh PaperMagnet => _paperMagnet ??= BuildPaperMagnet();
    public static ArrayMesh PaperComma => _paperComma ??= BuildPaperComma(false);
    public static ArrayMesh PaperDivision => _paperDivision ??= BuildPaperComma(true);
    public static ArrayMesh PaperBackwake => _paperBackwake ??= BuildPaperBackwake();
    public static bool IsPaperShell(Mesh mesh) => mesh == _paperCircle || mesh == _paperTriangle || mesh == _paperMagnet ||
        mesh == _paperComma || mesh == _paperDivision || mesh == _paperBackwake;

    public static Vector3 PaperMagnetCore(float side, float curl, float fin)
    {
        float s = side * Pole;
        return (Vector3.Right * (HalfLength * s)).Lerp(MagnetBend(s).Centre, curl)
            + Vector3.Back * (fin * Mathf.Abs(FinFlex(s).X));
    }

    static ArrayMesh PaperRound(bool triangle)
    {
        var outline = new List<Vector3>();
        if (triangle)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                var tip = PaperTriangleTips[corner];
                var before = tip.Lerp(PaperTriangleTips[(corner + 2) % 3], 0.21f);
                var after = tip.Lerp(PaperTriangleTips[(corner + 1) % 3], 0.21f);
                for (int cut = 0; cut <= 6; cut++)
                {
                    float t = cut / 6f;
                    outline.Add(before.Lerp(tip, t).Lerp(tip.Lerp(after, t), t));
                }
            }
        }
        else
            for (int i = 0; i < 40; i++)
            {
                float angle = Mathf.Tau * i / 40f;
                outline.Add(new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
            }

        int count = outline.Count;
        var vertices = new Vector3[count * 2 + 1];
        var normals = new Vector3[vertices.Length];
        var rim = new Vector2[vertices.Length];
        var indices = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            var edge = outline[i];
            var tangent = (outline[next] - outline[(i + count - 1) % count]).Normalized();
            var outwards = new Vector3(-tangent.Z, 0f, tangent.X);
            vertices[i] = edge;
            vertices[count + i] = edge - outwards * RimDepth;
            normals[i] = normals[count + i] = outwards;
            rim[count + i] = new Vector2(RimDepth, 0f);
        }
        normals[^1] = Vector3.Up;
        rim[^1] = new Vector2(0.55f, 0f);
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            PaperFace(indices, vertices, i, next, count + i);
            PaperFace(indices, vertices, next, count + next, count + i);
            PaperFace(indices, vertices, count + i, count + next, vertices.Length - 1);
        }
        using var arrays = PaperArrays(vertices, normals, rim, indices.ToArray());
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    static ArrayMesh BuildPaperMagnet()
    {
        const int rows = 32, lanes = 4;
        var rest = new Vector3[(rows + 1) * lanes];
        var bent = new Vector3[rest.Length];
        var restNormal = new Vector3[rest.Length];
        var bentNormal = new Vector3[rest.Length];
        var rim = new Vector2[rest.Length];
        var paddles = new Vector2[rest.Length];
        for (int row = 0; row <= rows; row++)
        {
            float s = 2f * row / rows - 1f;
            float corner = Mathf.Clamp((Mathf.Abs(s) - 0.84f) / 0.16f, 0f, 1f);
            float round = 1f - Mathf.Sqrt(1f - corner * corner);
            var (centre, tangent) = MagnetBend(s);
            var across = new Vector3(-tangent.Z, 0f, tangent.X);
            float restWidth = 0.38f - 0.12f * round;
            float bentWidth = 0.30f - 0.09f * round;
            float fromEnd = (1f - Mathf.Abs(s)) * HalfLength;

            for (int lane = 0; lane < lanes; lane++)
            {
                int i = row * lanes + lane;
                float side = lane < 2 ? -1f : 1f;
                bool edge = lane is 0 or 3;
                float inward = edge ? 0f : RimDepth;
                rest[i] = new Vector3(s * HalfLength, 0f, side * (restWidth - inward));
                bent[i] = centre + across * (side * (bentWidth - inward));
                bool end = fromEnd < inward || row == 0 || row == rows;
                restNormal[i] = end ? Vector3.Right * Mathf.Sign(s) : Vector3.Back * side;
                bentNormal[i] = end ? tangent * Mathf.Sign(s) : across * side;
                rim[i] = new Vector2(Mathf.Min(inward, fromEnd), 0f);
                paddles[i] = FinFlex(s);
            }
        }

        var faces = new List<int>();
        for (int row = 0; row < rows; row++)
        for (int lane = 0; lane < lanes - 1; lane++)
        {
            int a = row * lanes + lane, b = a + lanes;
            PaperFace(faces, rest, a, b, a + 1);
            PaperFace(faces, rest, a + 1, b, b + 1);
        }
        using var arrays = PaperArrays(rest, restNormal, rim, faces.ToArray());
        arrays[(int)Mesh.ArrayType.TexUV] = paddles;
        var mesh = new ArrayMesh { BlendShapeMode = Mesh.BlendShapeMode.Normalized };
        var shapes = new Godot.Collections.Array<Godot.Collections.Array>();
        foreach (var (name, curl) in new[] { ("Curl", 1f), ("Overcurl", 1f + MagnetMotion.ExtraCurl), ("Overstraighten", -MagnetMotion.ExtraCurl) })
        {
            mesh.AddBlendShape(name);
            var points = new Vector3[rest.Length];
            var normals = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; i++)
            {
                points[i] = rest[i].Lerp(bent[i], curl);
                normals[i] = restNormal[i].Lerp(bentNormal[i], curl).Normalized();
            }
            var shape = new Godot.Collections.Array();
            shape.Resize((int)Mesh.ArrayType.Max);
            shape[(int)Mesh.ArrayType.Vertex] = points;
            shape[(int)Mesh.ArrayType.Normal] = normals;
            shapes.Add(shape);
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, shapes);
        return mesh;
    }

    static ArrayMesh BuildPaperComma(bool dividing)
    {
        const int rows = 40, lanes = 4;
        // Sample the two rails of the comma in the overhead plane. They share the original hook and core anchors.
        var (rest, restNormals, rim) = CommaStrip(CommaPoint, rows, lanes);
        var faces = new List<int>(rows * (lanes - 1) * 6);
        for (int row = 0; row < rows; row++)
        for (int lane = 0; lane < lanes - 1; lane++)
        {
            int a = row * lanes + lane, b = a + lanes;
            PaperFace(faces, rest, a, b, a + 1);
            PaperFace(faces, rest, a + 1, b, b + 1);
        }
        var mesh = new ArrayMesh();
        if (dividing)
        {
            var (pinched, pinchNormals, pinchRim) = CommaStrip(PinchedCommaPoint, rows, lanes);
            for (int i = 0; i < rim.Length; i++) rim[i].Y = pinchRim[i].X;
            using var arrays = PaperArrays(rest, restNormals, rim, faces.ToArray());
            AddPaperMorph(mesh, "Pinch", arrays, pinched, pinchNormals);
        }
        else
        {
            using var arrays = PaperArrays(rest, restNormals, rim, faces.ToArray());
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        }
        return mesh;
    }

    static (Vector3[] Points, Vector3[] Normals, Vector2[] Rim) CommaStrip(Func<float, float, Vector3> point, int rows, int lanes)
    {
        var points = new Vector3[(rows + 1) * lanes];
        var normals = new Vector3[points.Length];
        var rim = new Vector2[points.Length];
        // Denser samples at both caps and the division seam keep their curves smooth.
        float At(int row)
        {
            float t = 2f * row / rows;
            return t <= 1f ? (1f - Mathf.Cos(Mathf.Pi * t)) * 0.25f : (3f - Mathf.Cos(Mathf.Pi * (t - 1f))) * 0.25f;
        }
        for (int row = 0; row <= rows; row++)
        {
            float t = At(row), before = At(Mathf.Max(0, row - 1)), after = At(Mathf.Min(rows, row + 1));
            var left = point(t, 0f);
            var right = point(t, Mathf.Pi);
            left.Y = right.Y = 0f;
            float width = left.DistanceTo(right);
            float depth = Mathf.Min(width * 0.33f, RimDepth);
            for (int lane = 0; lane < lanes; lane++)
            {
                bool far = lane >= lanes / 2;
                float angle = far ? Mathf.Pi : 0f;
                var tangent = point(after, angle) - point(before, angle);
                var outward = new Vector3(-tangent.Z, 0f, tangent.X).Normalized();
                int i = row * lanes + lane;
                bool edge = lane == 0 || lane == lanes - 1;
                float inset = edge || width < 1e-5f ? 0f : depth / width;
                points[i] = left.Lerp(right, far ? 1f - inset : inset);
                normals[i] = far ? -outward : outward;
                rim[i].X = edge ? 0f : depth;
            }
        }
        return (points, normals, rim);
    }

    static ArrayMesh BuildPaperBackwake()
    {
        const int count = 40;
        var rest = new Vector3[count * 2 + 1];
        var drop = new Vector3[rest.Length];
        var restNormals = new Vector3[rest.Length];
        var dropNormals = new Vector3[rest.Length];
        var rim = new Vector2[rest.Length];
        var tail = new Vector2[rest.Length];
        var faces = new List<int>(count * 9);
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.Tau / count;
            float along = Mathf.Cos(angle), flank = Mathf.Sin(angle);
            float behind = Mathf.SmoothStep(0f, 1f, -along);
            rest[i] = new Vector3(flank, 0f, along);
            drop[i] = new Vector3(flank * (0.74f - 0.6f * behind), 0f, along * (0.85f + 1.65f * behind));
            tail[i].X = behind * 0.88f;
        }
        for (int i = 0; i < count; i++)
        {
            int prev = (i + count - 1) % count, next = (i + 1) % count, inner = count + i;
            var tangent = drop[next] - drop[prev];
            var normal = new Vector3(-tangent.Z, 0f, tangent.X).Normalized();
            float radius = drop[i].Dot(normal);
            float dropInset = Mathf.Min(0.3f, RimDepth / radius);
            restNormals[i] = restNormals[inner] = rest[i];
            dropNormals[i] = dropNormals[inner] = normal;
            rest[inner] = rest[i] * (1f - RimDepth);
            drop[inner] = drop[i] * (1f - dropInset);
            tail[inner].X = tail[i].X * 0.85f;
            rim[inner] = new Vector2(RimDepth, radius * dropInset);
            PaperFace(faces, rest, i, next, inner);
            PaperFace(faces, rest, next, count + next, inner);
            PaperFace(faces, rest, inner, count + next, rest.Length - 1);
        }
        restNormals[^1] = dropNormals[^1] = Vector3.Up;
        rim[^1] = new Vector2(0.55f, 0.45f);
        using var arrays = PaperArrays(rest, restNormals, rim, faces.ToArray());
        arrays[(int)Mesh.ArrayType.TexUV] = tail;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(new Vector3(-1.05f, -0.02f, -2.55f), new Vector3(2.1f, 0.04f, 3.6f)) };
        AddPaperMorph(mesh, "Tear", arrays, drop, dropNormals);
        return mesh;
    }

    static void AddPaperMorph(ArrayMesh mesh, string name, Godot.Collections.Array rest, Vector3[] points, Vector3[] normals)
    {
        mesh.BlendShapeMode = Mesh.BlendShapeMode.Normalized;
        mesh.AddBlendShape(name);
        using var shape = new Godot.Collections.Array();
        shape.Resize((int)Mesh.ArrayType.Max);
        shape[(int)Mesh.ArrayType.Vertex] = points;
        shape[(int)Mesh.ArrayType.Normal] = normals;
        var shapes = new Godot.Collections.Array<Godot.Collections.Array> { shape };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, rest, shapes);
    }

    static Godot.Collections.Array PaperArrays(Vector3[] vertices, Vector3[] normals, Vector2[] rim, int[] indices)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV2] = rim;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        return arrays;
    }

    static void PaperFace(List<int> indices, Vector3[] vertices, int a, int b, int c)
    {
        if ((vertices[b] - vertices[a]).Cross(vertices[c] - vertices[a]).Y > 0f) (b, c) = (c, b);
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }
}
