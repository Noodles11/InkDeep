using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Core.Run;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>What a reef of the dive's graph looks like on a hole's rim and the chart (docs/LIGHT-AND-GRAPH.md §6.3).</summary>
public static class ReefKinds
{
    public static Color Colour(ReefKind kind) => kind switch
    {
        ReefKind.Haven => new Color(0.55f, 1f, 0.72f),       // Lantern Bay's calm green
        ReefKind.Boss => new Color(0.78f, 0.42f, 1f),        // the Leak's violet: a neighbour held by it
        ReefKind.Treasure => LevelView.PoiColor(PoiKind.TreasureCave),
        ReefKind.Den => LevelView.PoiColor(PoiKind.CurseDen),
        _ => new Color(0.72f, 0.88f, 1f),                    // a plain reef: pale water
    };

    /// <summary>
    /// A crossover biome's colour on the vortex that leads to it (docs/proposals/CROSSOVER.md §4, §8): the kelp's green,
    /// the wreck's rust, the ruins' marble, the reef's turquoise.
    /// </summary>
    public static Color Colour(Biome biome) => biome switch
    {
        Biome.KelpForest => new Color(0.5f, 0.9f, 0.38f),
        Biome.Shipwreck => new Color(1f, 0.58f, 0.26f),
        Biome.SunkenRuins => new Color(0.92f, 0.88f, 0.78f),
        Biome.AlienWreckage => new Color(0.35f, 0.9f, 1f),
        Biome.DrownedTemple => new Color(0.4f, 0.85f, 0.6f),
        Biome.Atlantis => new Color(1f, 0.82f, 0.35f),
        _ => new Color(0.45f, 0.92f, 0.9f),
    };

    /// <summary>Whether a hole is one of a branch's two vortices (CROSSOVER.md §8): it shows the biome it leads to.</summary>
    public static bool Branching(LevelMap map, int hole) => map.Templated && map.HasBoss && map.Holes.Count > 1 && hole >= 0 && hole < map.Holes.Count;

    /// <summary>What lies down a hole, as the dive prompt says it.</summary>
    public static string Below(ReefKind kind) => kind switch
    {
        ReefKind.Haven => "Lantern Bay below",
        ReefKind.Boss => "the depth's boss below",
        ReefKind.Treasure => "a clam room below",
        ReefKind.Den => "a curse den below",
        _ => "a reef below",
    };

    /// <summary>The chart's name for a kind.</summary>
    public static string Name(ReefKind kind) => kind switch
    {
        ReefKind.Haven => "Haven",
        ReefKind.Boss => "Boss",
        ReefKind.Treasure => "Clam",
        ReefKind.Den => "Curse den",
        _ => "Reef",
    };
}

/// <summary>
/// Marks open dive shafts with a downward water funnel: its rim in the destination colour, sinking dark toward its
/// throat (0.253.0: no light in the throat any more).
/// </summary>
public partial class HoleView : Node3D
{
    const float Lift = 0.35f, OpenEnergy = 1.1f;
    /// <summary>Branches have a wider glow in the colour of the biome below.</summary>
    const float BranchEnergy = 3.2f, BranchRange = 9f;
    /// <summary>The emblem's lift above the floor, width relative to the shaft, minimum width and maximum opacity.</summary>
    const float EmblemLift = 0.05f, EmblemSize = 1.3f, EmblemLeast = 1.1f, EmblemAlpha = 0.42f;
    readonly List<(MeshInstance3D Quad, StandardMaterial3D Material)> _emblems = new();

    const float FunnelRadiusScale = 3f, FunnelLipHeight = 0.18f;
    public Vector4[] Currents { get; } = new Vector4[4];
    public int CurrentCount { get; private set; }

    readonly List<OmniLight3D> _glows = new();
    readonly List<MeshInstance3D> _funnels = new();
    /// <summary>Over each exit funnel of a reef level: how many of its loose lumens are still trapped (0.256.0).</summary>
    readonly List<Label3D> _trapped = new();
    ArrayMesh? _funnelMesh, _funnelSheet;
    ShaderMaterial? _funnelMaterial;
    LevelMap? _map;
    float _time;
    /// <summary>How open each hole is shown (0 shut → 1 open), eased.</summary>
    readonly List<float> _open = new();

    void Build(LevelMap map)
    {
        foreach (var glow in _glows) glow.QueueFree();
        _glows.Clear();
        foreach (var (quad, _) in _emblems) quad.QueueFree();
        _emblems.Clear();
        _open.Clear();
        _map = map;
        // Legacy dive-anywhere levels do not use floor glows or emblems.
        if (map.DiveAnywhere) return;
        foreach (var hole in map.Holes)
        {
            var sh = hole.Shaft;
            // Sample the floor around the shaft to place the glow and emblem above it.
            float floor = float.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.Tau / 8f;
                floor = Mathf.Min(floor, map.HeightAt(sh.Center + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (sh.HalfWidth + 0.4f)));
            }
            var glow = new OmniLight3D
            {
                Position = new Vector3(sh.Center.X, floor + 1.6f, sh.Center.Y), OmniRange = 7f, OmniAttenuation = 1.3f,
                ShadowEnabled = false, LightColor = ReefKinds.Colour(hole.Kind), LightSpecular = 0.2f,
            };
            // (The Crack's fissure: its own light.)
            bool crack = sh.HalfLength > sh.HalfWidth + 0.5f;
            glow.Visible = !crack;
            AddChild(glow);
            _glows.Add(glow);
            // Its emblem, flat over the hole just above her plane, its top to the north.
            var sign = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = HoleEmblems.Of(hole.Kind),
                AlbedoColor = new Color(ReefKinds.Colour(hole.Kind), 0f), CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
            };
            float wide = Mathf.Max(sh.HalfWidth * EmblemSize, EmblemLeast);
            var quad = new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(wide, wide) }, MaterialOverride = sign,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(sh.Center.X, floor + Lift + EmblemLift, sh.Center.Y), Visible = false,
            };
            AddChild(quad);
            _emblems.Add((quad, sign));
            _open.Add(-1f);
        }
    }

    public void Sync(PlaneWorld world, float dt, OpenSea? sea, System.Numerics.Vector2 seaOrigin)
    {
        if (!ReferenceEquals(world.Map, _map)) Build(world.Map);
        bool planar = PlanarEffects.LandmarksActive(GetViewport().GetCamera3D());
        CurrentCount = 0;
        if (!world.Map.FinalArena && sea is { Finite: { } reef })
        {
            foreach (var shaft in sea.DiveSites)
            {
                // (The whole funnel is the way down: drawn as wide as she can dive through it, 0.246.0.)
                AddFunnel(shaft - seaOrigin, OpenSea.ShaftUseRadius, ReefKinds.Colour(reef.BiomeAt(shaft, sea.Slice + 1)), 1f, planar);
                Trapped(CurrentCount - 1, shaft - seaOrigin, world);
            }
        }
        _time += dt;
        float breathe = 0.85f + 0.15f * Mathf.Sin(_time * 2.2f);
        for (int i = 0; i < _glows.Count; i++)
        {
            var glow = _glows[i];
            float want = world.HoleOpen(i) ? 1f : 0f;
            // (As it was, on arriving; then eased.)
            _open[i] = _open[i] < 0f ? want : Mathf.MoveToward(_open[i], want, dt * 0.8f);
            bool branch = ReefKinds.Branching(world.Map, i);
            var colour = branch ? ReefKinds.Colour(Biomes.Of(world.Map.Holes[i].To)) : ReefKinds.Colour(world.Map.Holes[i].Kind);
            glow.LightEnergy = OpenEnergy * breathe * _open[i] * (branch ? BranchEnergy : 1f);
            if (branch) glow.OmniRange = BranchRange;
            glow.LightColor = colour;
            bool crack = world.IsCrack(i);
            if (!crack && _open[i] > 0.01f)
            {
                var shaft = world.Map.Holes[i].Shaft;
                AddFunnel(shaft.Center, shaft.HalfWidth * FunnelRadiusScale, colour, _open[i], planar);
            }
            // (A branch's two vortices each glow in the colour of the biome below; the Crack's own light is the rest.)
            glow.Visible = (!crack || branch) && _open[i] > 0.01f;
            // Its emblem pulses as the shaft opens.
            var (quad, sign) = _emblems[i];
            float pulse = 0.88f + 0.12f * Mathf.Sin(_time * 1.6f + i * 1.3f);
            sign.AlbedoColor = new Color(colour, EmblemAlpha * pulse * _open[i]);
            quad.Visible = _open[i] > 0.01f;
        }
        for (int i = CurrentCount; i < _funnels.Count; i++)
            _funnels[i].Visible = false;
        for (int i = _shownTrapped; i < _trapped.Count; i++)
            _trapped[i].Visible = false;
        _shownTrapped = 0;
    }

    int _shownTrapped;

    /// <summary>A line of text over a place in the reef (the funnel's trapped count, the well's bank): screen-sized, outlined.</summary>
    public static Label3D WorldTag() => new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0016f, FontSize = 32,
        OutlineSize = 12, OutlineModulate = new Color(0.02f, 0.02f, 0.03f, 0.9f), NoDepthTest = true, Shaded = false,
        RenderPriority = 4, OutlineRenderPriority = 3, Font = OctoShoots.Game.Title.TitleStyle.Slim,
    };

    /// <summary>
    /// "12 lumens still trapped" just above the funnel's far lip (the top of the screen), or "All lumens freed": only while
    /// she is on the funnel (within its mouth, where she may dive; 0.289.0).
    /// </summary>
    void Trapped(int slot, System.Numerics.Vector2 at, PlaneWorld world)
    {
        if (slot < 0 || world.PlannedLumens == 0
            || System.Numerics.Vector2.Distance(world.Player.Position, at) > OpenSea.ShaftUseRadius) return;
        while (_trapped.Count <= _shownTrapped)
        {
            var label = WorldTag();
            AddChild(label);
            _trapped.Add(label);
        }
        int left = world.TrappedLumens;
        var tag = _trapped[_shownTrapped++];
        tag.Text = left == 0 ? "All lumens freed" : $"{left} {(left == 1 ? "lumen" : "lumens")} still trapped";
        tag.Modulate = left == 0 ? new Color(1f, 0.88f, 0.55f) : Colors.White;
        tag.Position = new Vector3(at.X, FunnelLipHeight + 0.6f, at.Y - OpenSea.ShaftUseRadius * 0.85f);
        tag.Visible = true;
    }

    void AddFunnel(System.Numerics.Vector2 at, float radius, Color colour, float strength, bool planar)
    {
        if (CurrentCount >= Currents.Length) return;
        int slot = CurrentCount++;
        Currents[slot] = new Vector4(at.X, at.Y, radius, strength);
        if (slot == _funnels.Count) _funnels.Add(MakeFunnel());

        var mesh = _funnels[slot];
        var surface = planar ? _funnelSheet ??= FunnelSheet() : _funnelMesh ??= FunnelMesh(24);
        if (mesh.Mesh != surface)
        {
            mesh.Mesh = surface;
            mesh.SetInstanceShaderParameter(SN.Of("paper_sheet"), planar);
        }
        mesh.Position = new Vector3(at.X, FunnelLipHeight, at.Y);
        mesh.Scale = Vector3.One * radius;
        mesh.SetInstanceShaderParameter(SN.Of("tint"), new Color(colour, strength));
        mesh.Visible = true;
    }

    static ArrayMesh FunnelSheet()
    {
        // Keep the profile's transition into the throat at the same sample as the spatial mesh.
        using var source = FunnelMesh(16);
        return PlanarEffects.Sheet(source);
    }

    static ArrayMesh FunnelMesh(int rings) => BossMeshes.Lathe(t =>
        {
            float wall = Mathf.Min(t / 0.875f, 1f);
            float throat = Mathf.SmoothStep(0.875f, 1f, t);
            float radius = Mathf.Lerp(1f, 0.14f, wall) * (1f - throat);
            return new Vector2(radius, -0.07f * wall - 0.70f * wall * wall - 0.12f * throat);
        }, rings, segments: 64, wobble: (t, angle) => (1f - t) * 0.035f * Mathf.Cos(5f * angle + 4f * t));

    MeshInstance3D MakeFunnel()
    {
        _funnelMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/dive_funnel.gdshader") };
        var mesh = new MeshInstance3D
        {
            MaterialOverride = _funnelMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mesh);
        return mesh;
    }
}
