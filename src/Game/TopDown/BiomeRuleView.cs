using System.Collections.Generic;
using System.Linq;
using Godot;
using InkDeep.Core.Plane;
using InkDeep.Core.Run;
using InkDeep.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>
/// (0.433.0) What she sees of each biome's own rule (HabitatTuning): the Spore Grottos' caps and their clouds, and in the
/// Abyss the water stirring where something moves beyond her light.
/// </summary>
public partial class BiomeRuleView : Node3D
{
    /// <summary>A cap's half side (m); a cloud's burst out and its thinning away (s).</summary>
    const float CapSize = 0.95f, Burst = 0.5f, Thin = 1.2f;
    /// <summary>How often what moves far off stirs the water (s) and how long such a swell runs; it runs at least this far (m),
    /// or until it is this near her; and how many at once (the nearest).</summary>
    const float StirEvery = 2.4f, StirLife = 2.2f, StirReach = 3.5f, StirNear = 5f;
    const int StirMost = 3;

    MultiMeshInstance2D? _caps, _clouds, _swells;
    readonly List<(SVec At, float Reach)> _stirs = new();
    List<SporePuff>? _of;
    float _stir;
    SVec _origin;

    /// <summary>A frame (<paramref name="origin"/>: the window's corner, sea metres).</summary>
    public void Sync(PlaneWorld world, SVec origin, float dt)
    {
        var root = PaperActorCanvas.Root(this);
        Stir(world, origin, root, dt);
        if (world.Spores.Count == 0 || root is null)
        {
            if (IsInstanceValid(_caps)) _caps!.Visible = _clouds!.Visible = false;
            return;
        }
        if (!ReferenceEquals(_of, world.Spores) || !IsInstanceValid(_caps) || _caps!.GetParent() != root)
        {
            if (IsInstanceValid(_caps)) _caps!.QueueFree();
            if (IsInstanceValid(_clouds)) _clouds!.QueueFree();
            _of = world.Spores;
            _caps = Make(root, "canvas_spore_cap", PaperLayers.Order(1), _of.Count);
            _clouds = Make(root, "canvas_spore_cloud", PaperLayers.Order(-1), _of.Count);
        }
        _caps.Visible = _clouds!.Visible = true;
        for (int i = 0; i < _of!.Count; i++)
        {
            var puff = _of[i];
            var at = new Vector2(puff.Position.X, puff.Position.Y);
            float look = (i * 0.61803f) % 1f, age = HabitatTuning.CloudTime - puff.CloudLeft;
            _caps.Multimesh.SetInstanceTransform2D(i, new Transform2D(look * Mathf.Tau, at).ScaledLocal(Vector2.One * 2f * CapSize));
            _caps.Multimesh.SetInstanceCustomData(i, new Color(puff.Charge, puff.Open ? 1f : 0f, puff.Rest / HabitatTuning.CloudRest, look));
            float reach = puff.Open ? 1f - Mathf.Pow(1f - Mathf.Clamp(age / Burst, 0f, 1f), 3f) : 0f;
            _clouds.Multimesh.SetInstanceTransform2D(i, new Transform2D(0f, at).ScaledLocal(Vector2.One * 2.24f * HabitatTuning.Cloud));
            _clouds.Multimesh.SetInstanceCustomData(i, new Color(reach, puff.Open ? Mathf.Min(1f, puff.CloudLeft / Thin) : 0f, 0f, look));
        }
    }

    void Stir(PlaneWorld world, SVec origin, Node? root, float dt)
    {
        _stir += dt;
        for (int i = 0; i < _stirs.Count; i++) _stirs[i] = (_stirs[i].At + _origin - origin, _stirs[i].Reach);
        _origin = origin;
        if (_stir >= StirEvery)
        {
            _stir = 0f;
            _stirs.Clear();
            if (!world.Map.FinalArena)
                _stirs.AddRange(world.FarThreats().Select(m => m.Position)
                    .Select(at => (At: at, Reach: Mathf.Max(StirReach, SVec.Distance(at, world.Player.Position) - StirNear))).OrderBy(s => s.Reach).Take(StirMost));
        }
        if (root is null || _stirs.Count == 0)
        {
            if (IsInstanceValid(_swells)) _swells!.Visible = false;
            return;
        }
        if (!IsInstanceValid(_swells) || _swells!.GetParent() != root)
        {
            if (IsInstanceValid(_swells)) _swells!.QueueFree();
            _swells = Make(root, "canvas_far_stir", PaperLayers.Order(-1), StirMost);
        }
        _swells.Visible = true;
        _swells.Multimesh.VisibleInstanceCount = _stirs.Count;
        for (int i = 0; i < _stirs.Count; i++)
        {
            _swells.Multimesh.SetInstanceTransform2D(i, new Transform2D(0f, new Vector2(_stirs[i].At.X, _stirs[i].At.Y)).ScaledLocal(Vector2.One * 2f * _stirs[i].Reach));
            _swells.Multimesh.SetInstanceCustomData(i, new Color(_stir / StirLife, _stirs[i].Reach / 100f, 0f, i * 0.37f % 1f));
        }
    }

    MultiMeshInstance2D Make(Node root, string shader, int order, int count)
    {
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseCustomData = true, Mesh = PlanarEffects.Quad, InstanceCount = count };
        var made = new MultiMeshInstance2D { Multimesh = mesh, ZIndex = order,
            Material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://assets/shaders/{shader}.gdshader") } };
        root.AddChild(made);
        return made;
    }

    /// <summary>What a biome asks of her, in a line as she first comes into it (none in the Sunlit Reef).</summary>
    public static string? Hint(Biome biome) => biome switch
    {
        Biome.KelpForest => "Dark among the kelp, nothing finds you",
        Biome.Shipwreck => "A wreck's iron throws your shots back once",
        Biome.Atlantis => "Mirrors turn your beam · what one side has, the other hides",
        Biome.AlienWreckage => "Lit spores open, and their cloud slows whatever swims in it",
        Biome.SunkenRuins => "The farthest branches hold the best finds, and their guards",
        Biome.DrownedTemple => "Far off the water stirs before you see why",
        _ => null,
    };
}
