using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The habitats' signature things (data/biomes.json's "decoration"), drawn so each habitat reads from afar by one of
/// them (0.205.0): the Kelp Forest's kelp almost everywhere, the Treasure Shoals' coins heaped along the reef's edges,
/// the Shipwreck's broken hulls, Atlantis's columns, the Abyss's chimneys, the Grottos' spore caps, the Sunlit Reef's
/// coral fans. What stands below her plane is kept under it, so nothing drawn rises through the water she swims.
/// </summary>
public partial class BiomePropView : Node3D
{
    public readonly record struct Part(BiomeDecoration Kind, Transform3D At);

    readonly Dictionary<BiomeDecoration, (Mesh Mesh, Material Material)> _art = new();
    static bool IsReefFrond(BiomeDecoration kind) => kind is BiomeDecoration.KelpCanopy or BiomeDecoration.CoralFans;

    public void Clear()
    {
        foreach (Node child in GetChildren()) child.QueueFree();
    }

    public void Show(LevelMap map)
    {
        Clear();
        // (0.321.0) None in the minimal reef: GrowSeaDecor.
        if (ArtLook.IsMinimal) return;
        AddChild(Build(Scatter(DecorGround.Of(map))));
    }

    public Node3D Build(List<Part> parts)
    {
        var node = new Node3D();
        foreach (var group in parts.GroupBy(part => part.Kind))
        {
            if (!_art.TryGetValue(group.Key, out var art))
            {
                var source = MeshOf(group.Key);
                var paint = MaterialOf(group.Key);
                art = (source, paint);
                if (ArtLook.IsMinimal && IsReefFrond(group.Key) && paint is StandardMaterial3D standard)
                {
                    if (PlanarEffects.ReefLifeActive) source = PlanarEffects.Sheet(source);
                    paint = PlanarEffects.ReefSurfaceMaterial(standard, planar: PlanarEffects.ReefLifeActive, foliage: true);
                    art = (source, paint);
                }
                _art[group.Key] = art;
            }
            var items = group.ToList();
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = art.Mesh, InstanceCount = items.Count };
            for (int i = 0; i < items.Count; i++) mesh.SetInstanceTransform(i, items[i].At);
            if (art.Mesh is ArrayMesh sheet && sheet.SurfaceGetFormat(0).HasFlag(Mesh.ArrayFormat.FlagUse2DVertices))
            {
                // MultiMesh bounds use the stored planar vertices. Expand them to the drawn plant's real height.
                var bounds = items[0].At * sheet.CustomAabb;
                for (int i = 1; i < items.Count; i++) bounds = bounds.Merge(items[i].At * sheet.CustomAabb);
                mesh.CustomAabb = bounds;
            }
            node.AddChild(new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = art.Material,
                ExtraCullMargin = ArtLook.IsMinimal && IsReefFrond(group.Key) ? 16f : 0f });
        }
        return node;
    }

    /// <summary>A kind's height as built (metres, before its size).</summary>
    static float Tall(BiomeDecoration kind) => kind switch
    {
        BiomeDecoration.KelpCanopy => 3.9f,
        BiomeDecoration.CoralFans => 1.8f,
        BiomeDecoration.AbyssChimneys => 2.4f,
        BiomeDecoration.RuinPillars => 2.2f,
        BiomeDecoration.ShipTimbers => 1.4f,
        BiomeDecoration.SporeCaps => 0.6f,
        _ => 0.25f,
    };

    /// <summary>Her plane is y 0; nothing drawn under it rises past this (she swims over the kelp's canopy, past the columns' tops).</summary>
    const float Under = -0.35f;

    /// <summary>How deep a small thing still shows on the floor (metres; deeper the water's haze hides it).</summary>
    const float Seen = 8f;

    /// <summary>
    /// The habitats' things on a ground whose height is the surface the camera sees (metres from her plane: under it the
    /// floor, a band down at most; over it a wall's top). Kelp, columns and chimneys rise from any floor, however deep, up
    /// toward her plane; small things lie where the floor still shows; coins heap where a shelf or a wall's top drops away.
    /// </summary>
    internal static List<Part> Scatter(DecorGround ground, bool frondsOnly = false)
    {
        const float spacing = 2f, cap = 7.5f;
        var parts = new List<Part>();
        uint seed = ground.Salt ^ 0x7B1D9Fu;
        float Hash(float x, float y, int k) => LevelView.DecorHash(seed, x, y, k);
        float density = 1f / (2.3f * 2.3f) / PoissonTile.Density(spacing);
        foreach (var p in PoissonTile.In(spacing, ground.Lo, ground.Hi))
        {
            float x = p.X, z = p.Y;
            if (ground.DecorationAt(p, Hash(x, z, 44), Hash(x, z, 45)) is not { } kind) continue;
            if ((frondsOnly && !IsReefFrond(kind)) || ground.Blocked(p, 3f) || ground.NearPlace(p, 2.5f)) continue;
            float h = ground.Height(p);
            bool wall = h > 0f && h < cap, under = h < -0.5f, shows = wall || under && h > -Seen;
            if (!wall && !under) continue;
            // (Ground that drops away or rises into a wall within a couple of metres: the reef's edge.)
            bool edge = kind == BiomeDecoration.Coins && Enumerable.Range(0, 8).Any(i => MathF.Abs(ground.Height(p + 1.6f
                * new System.Numerics.Vector2(MathF.Cos(i * MathF.Tau / 8f), MathF.Sin(i * MathF.Tau / 8f))) - h) > 1.5f);
            float share = kind switch
            {
                BiomeDecoration.KelpCanopy => wall ? 0.5f : 0.92f,
                BiomeDecoration.Coins => !shows ? 0f : edge ? 0.95f : 0.06f,
                BiomeDecoration.AbyssChimneys => wall ? 0f : 0.35f,
                BiomeDecoration.RuinPillars => wall ? 0.1f : 0.3f,
                BiomeDecoration.ShipTimbers => 0.1f,
                BiomeDecoration.SporeCaps => shows ? 0.75f : 0.4f,
                BiomeDecoration.ShellBanks => shows ? 0.45f : 0f,
                _ => wall || h > -12f ? 0.8f : 0f,
            };
            if (Hash(x, z, 3) > share * density) continue;

            float pick = Hash(x, z, 4), size = 0.8f + 0.5f * Hash(x, z, 6), spin = Hash(x, z, 5) * Mathf.Tau;
            var at = new Vector3(x, h, z);
            var turn = new Basis(Vector3.Up, spin);
            // (How far a thing rising from the floor is stretched to reach its top under her plane, at least its own height.)
            float Reach(float top) => MathF.Max(1f, (top - h) / (Tall(kind) * size));
            switch (kind)
            {
                case BiomeDecoration.KelpCanopy when under:
                {
                    // Stipes from the floor, and a canopy of blades spread just under her plane.
                    float top = Under - 0.3f - 1.6f * pick, stretch = Reach(top - 0.9f);
                    Add(new Vector3(-0.15f, 0f, 0f), new Vector3(0.9f, stretch, 1f), -0.06f);
                    Add(new Vector3(0.14f, 0f, 0.15f), new Vector3(0.8f, stretch * 0.97f, 1f), 0.07f);
                    for (int k = 0; k < 3; k++)
                    {
                        var leaf = new Basis(Vector3.Up, spin + k * Mathf.Tau / 3f + pick);
                        var basis = (leaf * new Basis(Vector3.Forward, 1.28f)).ScaledLocal(new Vector3(1.4f, 0.8f, 1f) * size);
                        parts.Add(new Part(kind, new Transform3D(basis, new Vector3(x, MathF.Min(top, h + 3f) - 1.1f * size, z))));
                    }
                    break;
                }
                case BiomeDecoration.KelpCanopy:
                    Add(new Vector3(-0.15f, 0f, 0f), new Vector3(0.9f, 1.1f, 1f), -0.28f);
                    Add(new Vector3(0.14f, 0f, 0.15f), new Vector3(0.8f, 0.78f + 0.35f * pick, 1f), 0.33f);
                    break;
                case BiomeDecoration.CoralFans:
                    Add(Vector3.Zero, new Vector3(1.5f, 1.3f + 0.4f * pick, 1.5f));
                    break;
                case BiomeDecoration.RuinPillars when pick < 0.33f && shows:
                    // (Fallen: one lies on the floor.)
                    Add(new Vector3(0f, 0.3f, 0f), Vector3.One * 1.4f, Mathf.Pi * 0.5f);
                    break;
                case BiomeDecoration.RuinPillars or BiomeDecoration.AbyssChimneys:
                {
                    // Columns and chimneys standing up out of the deep, their tops a little under her plane.
                    float stretch = Reach(Under - 0.4f - (kind == BiomeDecoration.AbyssChimneys ? 3f : 2.2f) * pick);
                    float girth = Math.Clamp(MathF.Sqrt(stretch), 1f, 2.2f);
                    Add(Vector3.Zero, new Vector3(girth, stretch, girth));
                    break;
                }
                case BiomeDecoration.ShipTimbers:
                    // A wreck's whole hull on the floor, as big as the water over it lets it be (a little one on a wall's top).
                    Add(Vector3.Zero, Vector3.One * (wall ? 1.6f : Math.Clamp((Under - 1f - h) / (Tall(kind) * size), 2f, 6f)));
                    break;
                case BiomeDecoration.SporeCaps when !shows:
                {
                    // In the deep: tall spore stalks, their caps spread under her plane.
                    float stretch = Reach(Under - 0.5f - 1.5f * pick);
                    Add(Vector3.Zero, new Vector3(2.6f, stretch, 2.6f));
                    break;
                }
                case BiomeDecoration.Coins:
                    Add(Vector3.Zero, Vector3.One * (0.9f + 0.7f * pick));
                    break;
                default:
                    Add(Vector3.Zero, new Vector3(1.4f, 1.2f + 0.5f * pick, 1.4f));
                    break;
            }

            void Add(Vector3 offset, Vector3 scale, float lean = 0f)
            {
                var basis = (turn * new Basis(Vector3.Forward, lean)).ScaledLocal(scale * size);
                var part = new Part(kind, new Transform3D(basis, at + turn * offset * size));
                // (On the floor: kept under her plane, cut down to fit or left out.)
                float rise = Tall(kind) * basis.Y.Length() * MathF.Abs(basis.Y.Normalized().Y);
                if (under && h + rise > Under)
                {
                    float fit = (Under - h) / rise;
                    if (fit < 0.3f) return;
                    part = part with { At = part.At with { Basis = basis * Basis.FromScale(new Vector3(1f, fit, 1f)) } };
                }
                parts.Add(part);
            }
        }
        return parts;
    }

    static Material MaterialOf(BiomeDecoration kind)
    {
        if (kind == BiomeDecoration.Coins) return new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/coins.gdshader") };
        var (albedo, rough) = kind switch
        {
            BiomeDecoration.CoralFans => ("bb745e", 0.96f),
            BiomeDecoration.KelpCanopy => ("3c6c39", 0.96f),
            BiomeDecoration.ShipTimbers => ("4b3628", 0.92f),
            BiomeDecoration.RuinPillars => ("b7b09b", 0.88f),
            BiomeDecoration.AbyssChimneys => ("2b2a31", 0.95f),
            BiomeDecoration.SporeCaps => ("c7a2d4", 0.8f),
            _ => ("e2d5bd", 0.7f),
        };
        return new StandardMaterial3D { AlbedoColor = new Color(albedo), Roughness = rough, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }

    static Mesh MeshOf(BiomeDecoration kind)
    {
        if (kind is BiomeDecoration.KelpCanopy or BiomeDecoration.CoralFans) return Frond(kind == BiomeDecoration.CoralFans);
        var st = new SurfaceTool();
        var rng = new RandomNumberGenerator { Seed = (ulong)kind + 17 };
        void Put(PrimitiveMesh mesh, Transform3D at) => st.AppendFrom(mesh, 0, at);
        Transform3D At(Vector3 origin, Vector3 tilt = default, Vector3? scale = null) =>
            new(Basis.FromEuler(tilt).Scaled(scale ?? Vector3.One), origin);
        switch (kind)
        {
            case BiomeDecoration.ShipTimbers:
                // A broken hull's ribs along its keel, curving up and out, some snapped short.
                Put(new BoxMesh { Size = new Vector3(0.22f, 0.18f, 3.2f) }, At(new Vector3(0f, 0.08f, 0f)));
                for (int r = 0; r < 6; r++)
                {
                    float z = -1.4f + r * 0.56f, keep = r is 1 or 4 ? 0.5f : 1f;
                    foreach (float side in new[] { -1f, 1f })
                        for (int s = 0; s < 5 * keep; s++)
                        {
                            float a0 = s / 5f * 1.35f, a1 = (s + 1) / 5f * 1.35f;
                            var p0 = new Vector3(side * (0.15f + 0.9f * (1f - MathF.Cos(a0))), 1.3f * MathF.Sin(a0) * 0.95f, z);
                            var p1 = new Vector3(side * (0.15f + 0.9f * (1f - MathF.Cos(a1))), 1.3f * MathF.Sin(a1) * 0.95f, z);
                            var mid = (p0 + p1) * 0.5f;
                            var d = p1 - p0;
                            Put(new BoxMesh { Size = new Vector3(0.09f, d.Length() + 0.03f, 0.12f) },
                                At(mid, new Vector3(0f, 0f, -MathF.Atan2(d.X, d.Y))));
                        }
                }
                break;
            case BiomeDecoration.RuinPillars:
                Put(new BoxMesh { Size = new Vector3(0.8f, 0.18f, 0.8f) }, At(new Vector3(0f, 0.09f, 0f)));
                Put(new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.3f, Height = 2f, RadialSegments = 10, Rings = 1 }, At(new Vector3(0f, 1.18f, 0f)));
                break;
            case BiomeDecoration.AbyssChimneys:
                Put(new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.42f, Height = 2.4f, RadialSegments = 8, Rings = 3 }, At(new Vector3(0f, 1.2f, 0f)));
                Put(new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.28f, Height = 1.4f, RadialSegments = 8, Rings = 2 }, At(new Vector3(0.5f, 0.7f, 0.2f), new Vector3(0.1f, 0f, -0.12f)));
                Put(new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.22f, Height = 0.9f, RadialSegments = 8, Rings = 1 }, At(new Vector3(-0.35f, 0.45f, 0.4f), new Vector3(-0.15f, 0f, 0.1f)));
                break;
            case BiomeDecoration.SporeCaps:
                for (int i = 0; i < 6; i++)
                {
                    var p = new Vector3(rng.RandfRange(-0.6f, 0.6f), 0f, rng.RandfRange(-0.6f, 0.6f));
                    float h = rng.RandfRange(0.2f, 0.5f), r = rng.RandfRange(0.12f, 0.26f);
                    Put(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.06f, Height = h, RadialSegments = 6, Rings = 1 }, At(p + new Vector3(0f, h * 0.5f, 0f)));
                    Put(new SphereMesh { Radius = r, Height = r, IsHemisphere = true, RadialSegments = 10, Rings = 4 }, At(p + new Vector3(0f, h, 0f)));
                }
                break;
            case BiomeDecoration.ShellBanks:
                for (int i = 0; i < 9; i++)
                {
                    var p = new Vector3(rng.RandfRange(-0.7f, 0.7f), 0f, rng.RandfRange(-0.7f, 0.7f));
                    float r = rng.RandfRange(0.09f, 0.18f);
                    Put(new SphereMesh { Radius = r, Height = r * 0.9f, IsHemisphere = true, RadialSegments = 8, Rings = 3 },
                        At(p, new Vector3(rng.RandfRange(-0.3f, 0.3f), rng.Randf() * Mathf.Tau, 0f), new Vector3(1f, 1f, 1.3f)));
                }
                break;
            default:
                // Coins: a spill of them, a few heaped, a few on edge.
                for (int i = 0; i < 30; i++)
                {
                    float a = rng.Randf() * Mathf.Tau, d = 1.2f * MathF.Sqrt(rng.Randf());
                    var p = new Vector3(MathF.Cos(a) * d, 0.015f + (d < 0.4f ? (i % 6) * 0.03f : 0f), MathF.Sin(a) * d);
                    var tilt = new Vector3(rng.RandfRange(-0.35f, 0.35f) + (i % 5 == 0 ? 1.2f : 0f), rng.Randf() * Mathf.Tau, rng.RandfRange(-0.35f, 0.35f));
                    Put(new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.17f, Height = 0.035f, RadialSegments = 12, Rings = 1 }, At(p, tilt));
                }
                break;
        }
        return st.Commit();
    }

    static ArrayMesh Frond(bool fan)
    {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        int count = fan ? 7 : 1;
        for (int branch = 0; branch < count; branch++)
        {
            float spread = branch - (count - 1) * 0.5f;
            float tall = fan ? 1.8f - 0.12f * Mathf.Abs(spread) : 3.9f;
            (Vector3 Left, Vector3 Right) Row(int step)
            {
                float t = step / 8f;
                var axis = new Vector3(spread * 0.31f * t * t + Mathf.Sin(t * 4f) * t * 0.18f,
                    t * tall, Mathf.Sin(t * 6f + spread) * t * (fan ? 0.10f : 0.23f));
                float width = (0.008f + Mathf.Sin(t * Mathf.Pi) * 0.93f) * (fan ? 0.07f : 0.22f);
                return (axis - Vector3.Right * width, axis + Vector3.Right * width);
            }
            for (int i = 0; i < 8; i++)
            {
                var a = Row(i);
                var b = Row(i + 1);
                mesh.AddVertex(a.Left);
                mesh.AddVertex(b.Left);
                mesh.AddVertex(a.Right);
                mesh.AddVertex(a.Right);
                mesh.AddVertex(b.Left);
                mesh.AddVertex(b.Right);
            }
        }
        mesh.GenerateNormals();
        mesh.Index();
        return mesh.Commit();
    }

}
