using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;

namespace OctoShoots.Game.TopDown;

public partial class BiomePropView
{
    const float ArchHeight = 6.1f;

    static void PassageRuins(DecorGround ground, List<Part> parts)
    {
        const float spacing = 12.5f;
        uint salt = ground.Salt ^ 0xA2C6D3u;
        var pad = new System.Numerics.Vector2(3f);
        foreach (var site in PoissonTile.In(spacing, ground.Lo + pad, ground.Hi - pad))
        {
            if (ground.Habitats is not null &&
                ground.DecorationAt(site, LevelView.DecorHash(salt, site.X, site.Y, 44), LevelView.DecorHash(salt, site.X, site.Y, 45))
                    is not (BiomeDecoration.CoralFans or BiomeDecoration.RuinPillars)) continue;
            if (ground.Blocked(site, 2.2f) || ground.NearPlace(site, 1f)) continue;
            float height = ground.Height(site);
            bool rock = height > LevelMap.BlockHeight + 0.38f;
            float room = LevelMap.SwimBand - 0.85f - height;
            if ((!rock && room < 3.5f) || ground.Gradient(site).Length() > 1.2f) continue;
            float pick = LevelView.DecorHash(salt, site.X, site.Y, 6);
            if (pick < 0.19f) continue;
            float yaw = Mathf.Pi * 0.25f + (LevelView.DecorHash(salt, site.X, site.Y, 7) - 0.5f) * 1.4f;
            float scale = 0.66f + 0.44f * LevelView.DecorHash(salt, site.X, site.Y, 8);
            var across = new System.Numerics.Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)) * 1.9f * scale;
            float left = ground.Height(site - across), right = ground.Height(site + across);
            if (Mathf.Abs(left - right) > 1.4f || (rock && Mathf.Min(left, right) < LevelMap.BlockHeight)) continue;
            float y = Mathf.Min(Mathf.Min(left, right), height) - 0.28f;
            float up = rock ? scale : Mathf.Min(scale, room / ArchHeight);
            var basis = new Basis(Vector3.Up, yaw).ScaledLocal(new Vector3(scale, up, scale));
            parts.Add(new Part(pick > 0.63f ? "pointed-arch" : "broken-arch", new Transform3D(basis, new Vector3(site.X, y, site.Y))));
        }
    }

    static void PassageArenaRuins(LevelMap map, List<Part> parts)
    {
        var center = map.Exit.Position;
        var ground = DecorGround.Of(map);
        // Stand on the arena's impassable rim, away from the entrance and fissure.
        for (int i = 0; i < 8; i++)
        {
            float angle = (i + 0.28f) * Mathf.Tau / 8f;
            var radial = new System.Numerics.Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var across = new System.Numerics.Vector2(-radial.Y, radial.X);
            float scale = i % 3 == 1 ? 0.82f : 1.06f;
            for (float distance = map.Exit.Radius - 1f; distance <= map.Exit.Radius + 4f; distance += 0.5f)
            {
                var site = center + radial * distance;
                float left = map.HeightAt(site - across * 2.45f * scale);
                float right = map.HeightAt(site + across * 2.45f * scale);
                float height = map.HeightAt(site);
                float foot = Mathf.Min(Mathf.Min(left, right), height);
                if (foot < 0.45f || height - foot > 1.6f || ground.Blocked(site, 2.6f) || ground.NearPlace(site, 1f)) continue;
                float yaw = -Mathf.Atan2(across.Y, across.X);
                var turn = new Basis(Vector3.Up, yaw).ScaledLocal(new Vector3(scale, scale * 1.22f, scale));
                string key = i % 3 == 1 ? "broken-arch" : "pointed-arch";
                parts.Add(new Part(key, new Transform3D(turn, new Vector3(site.X, foot - 0.33f, site.Y))));
                break;
            }
        }
    }

    static ArrayMesh PassageArch(bool broken)
    {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
            mesh.AddVertex(a); mesh.AddVertex(c); mesh.AddVertex(d);
        }
        void Prism(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float front, float back)
        {
            Vector3 At(Vector2 q, float z) => new(q.X, q.Y, z);
            var af = At(a, front); var bf = At(b, front); var cf = At(c, front); var df = At(d, front);
            var ab = At(a, back); var bb = At(b, back); var cb = At(c, back); var db = At(d, back);
            Face(af, bf, cf, df); Face(db, cb, bb, ab);
            Face(ab, bb, bf, af); Face(bb, cb, cf, bf);
            Face(cb, db, df, cf); Face(db, ab, af, df);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 2.03f;
            int courses = broken && side > 0 ? 3 : 6;
            for (int i = 0; i < courses; i++)
            {
                float y = i * 0.53f;
                float skew = 0.072f * Mathf.Sin(i * 3.01f + side);
                float width = i == 0 || i == 5 ? 0.52f : 0.39f + 0.035f * Mathf.Sin(i * 19f);
                Prism(new Vector2(x - width, y), new Vector2(x + width, y + 0.02f),
                    new Vector2(x + width + skew, y + 0.50f), new Vector2(x - width + skew, y + 0.52f),
                    0.44f + skew, -0.43f + skew);
            }
        }

        const int Stones = 15;
        Vector2 Ring(float angle, bool outer, int stone)
        {
            float x = Mathf.Cos(angle) * (outer ? 2.47f : 1.63f);
            float peak = 2.85f + Mathf.Pow(1f - Mathf.Abs(Mathf.Cos(angle)), 0.64f) * (outer ? 2.50f : 1.76f);
            float wear = 0.065f * Mathf.Sin(stone * 12.71f);
            return new Vector2(x + wear, peak + wear);
        }
        int first = broken ? 7 : 0;
        for (int i = first; i < Stones; i++)
        {
            float a = i * Mathf.Pi / Stones + 0.008f, b = (i + 1) * Mathf.Pi / Stones - 0.008f;
            float front = 0.46f + 0.077f * Mathf.Sin(i * 20f);
            Prism(Ring(a, false, i), Ring(a, true, i), Ring(b, true, i), Ring(b, false, i), front, -front * 0.97f);
        }
        for (int i = 0; i < 7; i++)
        {
            if (broken && i < 4) continue;
            float angle = (i + 4f) * Mathf.Pi / Stones;
            var root = Ring(angle, true, i) - new Vector2(0f, 0.10f);
            float tip = 0.17f + 0.49f * Mathf.Abs(Mathf.Sin(i * 8.31f));
            var jag = new Vector2(root.X + 0.12f * Mathf.Sin(i * 9f), root.Y + tip);
            Prism(root + new Vector2(-0.17f, 0f), root + new Vector2(0.17f, 0f),
                jag + new Vector2(0.038f, -0.11f), jag, 0.28f, -0.36f);
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }
}
