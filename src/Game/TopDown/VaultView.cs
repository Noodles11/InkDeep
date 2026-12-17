using System.Collections.Generic;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// Bubble vaults on screen (docs/proposals/CROSSOVER.md §5.1): an air bubble rising through open water (PlaneVault.Height:
/// small and faint far under her plane, nearly the same size within reach), silvery and wobbling. Her light shows
/// the contents, and a shot or dash pops the vault and spills what it held.
/// </summary>
public partial class VaultView : Node3D
{
    sealed class Vault
    {
        public PlaneVault Sim = null!;
        public Node3D Root = null!;
        public MeshInstance3D Bubble = null!;
        public Node3D Inside = null!;
        public float Seen, Phase;
        public float Presence = 1f;
        /// <summary>The sim's Generation its contents were made for (a bubble starting anew holds something new).</summary>
        public int Gen;
        /// <summary>How lit it is shown (0 in the dark), eased; its own faint light.</summary>
        public float Lit;
        public OmniLight3D Glow = null!;
        /// <summary>(0.169.0) How long since it rose out of her reach above (dissolving in hot air; -1 while not).</summary>
        public float Gone = -1f;
    }

    sealed class Pop
    {
        public MeshInstance3D Mesh = null!;
        public float Age, Radius;
    }

    readonly List<Vault> _vaults = new();
    readonly List<Pop> _pops = new();
    readonly SphereMesh _sphere = new() { Radius = 1f, Height = 2f, RadialSegments = 32, Rings = 16 };
    BubbleFilm _film = null!;
    StandardMaterial3D _orb = null!;
    float _time;
    /// <summary>A vault's faint light (pale, cold) while her light is on it (0.149.0: none in the dark).</summary>
    const float OwnGlow = 0.35f, OwnGlowRange = 2.6f;
    /// <summary>How far past her reach (m off her plane) a vault goes from sharp to wholly out of focus.</summary>
    const float BlurOver = 1.5f;
    /// <summary>How brightly her light fills a vault at most (plane_bubble's lantern; 0.150.0: a soft glow through the film, never a
    /// milky white orb out-shining her).</summary>
    const float LanternMost = 0.4f, FilmAlpha = 0.7f;
    const float DeepScale = 0.48f, DeepAlpha = 0.18f;
    /// <summary>(0.169.0) Risen out of her reach above, a vault dithers away in this long, in hot air this much wider than it.</summary>
    const float Dissolve = 0.45f, HeatWidth = 1.8f;
    /// <summary>The height of the post pass's water plane (topdown_post's swim_level + 0.4) its hot air is drawn on.</summary>
    const float PostPlane = 0.4f;

    /// <summary>The vaults dissolving this frame (x, z on the post pass's plane, reach, how hot): its hot air (CameraRig.SetHeats).</summary>
    public Vector4[] Heats { get; } = new Vector4[4];
    public int HeatCount { get; private set; }

    public override void _Ready()
    {
        _film = new BubbleFilm(_sphere, new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/vault_bubble.gdshader") });
        var her = HerColor.Light;
        _orb = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = her, EmissionEnabled = true, Emission = her, EmissionEnergyMultiplier = 2.5f };
    }

    /// <summary>A new level's vaults.</summary>
    public void Show(PlaneWorld world)
    {
        // A vault still in the sim is kept, only moved to where it lies now (an open level's window moves, its chunks come
        // and go); those gone are freed, the new made.
        var kept = new Dictionary<PlaneVault, Vault>();
        foreach (var v in _vaults) kept[v.Sim] = v;
        foreach (var p in _pops) p.Mesh.QueueFree();
        _vaults.Clear();
        _pops.Clear();
        bool planar = PlanarEffects.PickupsActive(GetViewport().GetCamera3D());
        foreach (var sim in world.Vaults)
        {
            if (kept.Remove(sim, out var had))
            {
                had.Root.Position = new Vector3(sim.Position.X, LevelMap.SwimBand + sim.Height, sim.Position.Y);
                _vaults.Add(had);
                continue;
            }
            var root = new Node3D { Position = new Vector3(sim.Position.X, LevelMap.SwimBand + sim.Height, sim.Position.Y), Visible = !sim.Suppressed };
            float depth = DepthBelow(sim.Height);
            var bubble = new MeshInstance3D { Scale = new Vector3(1f, 0.85f, 1f) * sim.Radius * Mathf.Lerp(1f, DeepScale, depth), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _film.Show(bubble, planar);
            float seed = (float)GD.RandRange(0.0, 10.0);
            bubble.SetInstanceShaderParameter(SN.Of("rainbow"), 0.55f);
            bubble.SetInstanceShaderParameter(SN.Of("wobble"), 0.5f);
            bubble.SetInstanceShaderParameter(SN.Of("seed"), seed);
            bubble.SetInstanceShaderParameter(SN.Of("hole"), new Vector4(0f, 1f, 0f, 0f));
            // (A soap film's swirling colours over it, 0.149.0.)
            bubble.SetInstanceShaderParameter(SN.Of("soap"), 1f);
            // (0.150.0) Thinner than her own bubbles, so it sits in the water rather than on it.
            bubble.SetInstanceShaderParameter(SN.Of("fade"), FilmAlpha * Mathf.Lerp(1f, DeepAlpha, depth));
            root.AddChild(bubble);
            var inside = Contents(sim);
            root.AddChild(inside);
            var glow = new OmniLight3D { LightColor = new Color(0.7f, 0.86f, 0.95f), LightEnergy = 0f, OmniRange = OwnGlowRange, OmniAttenuation = 1.4f, ShadowEnabled = false, LightSpecular = 0f };
            root.AddChild(glow);
            AddChild(root);
            _vaults.Add(new Vault { Sim = sim, Root = root, Bubble = bubble, Inside = inside, Phase = seed, Glow = glow,
                Gen = sim.Generation, Presence = sim.Suppressed ? 0f : 1f });
        }
        foreach (var v in kept.Values) v.Root.QueueFree();
    }

    /// <summary>What a vault holds: a little heap of shells or specks of light.</summary>
    Node3D Contents(PlaneVault sim)
    {
        var node = new Node3D { Visible = false };
        int lumens = sim.Lumens > 0f ? Mathf.Clamp(Mathf.RoundToInt(sim.Lumens / SpeckTuning.Typical), 1, SpeckTuning.MaxBatchSpecks) : 0;
        int n = sim.Shells.Count + lumens;
        int i = 0;
        Vector3 Spot() => n <= 1 ? Vector3.Zero : new Vector3(Mathf.Cos(i * Mathf.Tau / n), 0f, Mathf.Sin(i * Mathf.Tau / n)) * sim.Radius * 0.42f + Vector3.Down * 0.1f;
        foreach (var kind in sim.Shells)
        {
            float size = CombatView.ShellSize * CombatView.ShellScale(kind) * 0.85f;
            var shell = new MeshInstance3D { Mesh = NautilusShell.Mesh, MaterialOverride = NautilusShell.Material, Position = Spot(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            shell.Basis = Basis.FromEuler(new Vector3((float)GD.RandRange(0, Mathf.Tau), (float)GD.RandRange(0, Mathf.Tau), 0f)).Scaled(Vector3.One * size);
            node.AddChild(shell);
            i++;
        }
        for (int k = 0; k < lumens; k++, i++)
            node.AddChild(new MeshInstance3D { Mesh = _sphere, MaterialOverride = _orb, Position = Spot(), Scale = Vector3.One * 0.1f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return node;
    }

    /// <summary>A vault bursts: it swells and flashes with her light, and is gone.</summary>
    public void Burst(Vector2 at, float radius)
    {
        var mesh = new MeshInstance3D { Position = new Vector3(at.X, LevelMap.SwimBand, at.Y), Scale = Vector3.One * radius, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _film.Show(mesh, PlanarEffects.PickupsActive(GetViewport().GetCamera3D()));
        mesh.SetInstanceShaderParameter(SN.Of("lantern"), 1f);
        mesh.SetInstanceShaderParameter(SN.Of("warmth"), 1f);
        mesh.SetInstanceShaderParameter(SN.Of("hole"), new Vector4(0f, 1f, 0f, 0f));
        AddChild(mesh);
        _pops.Add(new Pop { Mesh = mesh, Radius = radius });
    }

    static float DepthBelow(float height) => Mathf.Clamp((-height - VaultTuning.Band) / (-VaultTuning.Start - VaultTuning.Band), 0f, 1f);

    /// <summary>
    /// Each frame. A vault rising through her plane: one within her reach glows only while her light is on it (PlaneWorld.Seen, her
    /// beam filling it; 0.169.0: full or empty), dithers away in hot air once it rises past her reach, and goes dark as soon as the light leaves (0.149.0: no afterglow, no light of its own), its
    /// film's outline and soap colours still faintly seen.
    /// </summary>
    public void Sync(PlaneWorld world, float dt)
    {
        _time += dt;
        HeatCount = 0;
        var camera = GetViewport().GetCamera3D();
        bool planar = PlanarEffects.PickupsActive(camera);
        foreach (var v in _vaults)
        {
            v.Presence = Mathf.MoveToward(v.Presence, v.Sim.Suppressed ? 0f : 1f, dt * 3f);
            v.Root.Visible = !v.Sim.Burst && v.Presence > 0f;
            if (!v.Root.Visible) continue;
            // Started anew from below: what it holds now.
            if (v.Gen != v.Sim.Generation)
            {
                v.Gen = v.Sim.Generation;
                v.Inside.QueueFree();
                v.Inside = Contents(v.Sim);
                v.Root.AddChild(v.Inside);
                v.Seen = v.Lit = 0f;
            }
            // (0.169.0) Risen past her reach above, it is not shown: it dithers away quickly in a breath of hot air.
            if (v.Sim.Height <= VaultTuning.Band) v.Gone = -1f;
            else if (v.Gone < 0f) v.Gone = 0f;
            float gone = 0f;
            if (v.Gone >= 0f)
            {
                v.Gone += dt;
                gone = v.Gone / Dissolve;
                if (gone >= 1f)
                {
                    v.Root.Visible = false;
                    continue;
                }
                if (!v.Sim.Suppressed && camera is not null && HeatCount < Heats.Length)
                {
                    // (Where the eye sees it on the post pass's plane.)
                    var eye = camera.GlobalPosition;
                    var at = v.Root.GlobalPosition;
                    var on = eye + (at - eye) * ((PostPlane - eye.Y) / Mathf.Min(at.Y - eye.Y, -1e-3f));
                    float heat = gone < 0.25f ? gone / 0.25f : (1f - gone) / 0.75f;
                    Heats[HeatCount++] = new Vector4(on.X, on.Z, v.Sim.Radius * HeatWidth, heat);
                }
            }
            _film.Show(v.Bubble, planar);
            v.Bubble.SetInstanceShaderParameter(SN.Of("dissolve"), gone);
            // It rises (the camera makes it small far under her plane, big as it comes up past her toward the eye),
            // breathing and swaying a little.
            float sway = Mathf.Sin(_time * 1.3f + v.Phase);
            var wall = new Vector3(v.Sim.Wall.X, 0f, v.Sim.Wall.Y);
            v.Root.Position = new Vector3(v.Sim.Position.X, LevelMap.SwimBand + v.Sim.Height + 0.05f * sway, v.Sim.Position.Y) - wall * 0.04f * sway;
            float fill = Mathf.Clamp(v.Sim.Light / VaultTuning.FullLight, 0f, 1f);
            // Out of her reach it is out of focus (0.162.0): soft and spread a little, sharpening as it comes within it.
            float blur = Mathf.Clamp((-v.Sim.Height - VaultTuning.Band) / BlurOver, 0f, 1f);
            v.Bubble.SetInstanceShaderParameter(SN.Of("blur"), blur);
            float depth = DepthBelow(v.Sim.Height);
            float size = v.Sim.Radius * Mathf.Lerp(1f, DeepScale, depth) * (1f + 0.04f * fill + 0.15f * gone);
            v.Bubble.Scale = new Vector3(1f + 0.03f * sway, 0.85f, 1f - 0.03f * sway) * size;
            v.Bubble.SetInstanceShaderParameter(SN.Of("fade"), v.Presence * FilmAlpha * Mathf.Lerp(1f, DeepAlpha, depth));
            // Her light filling it warms it from within.
            v.Bubble.SetInstanceShaderParameter(SN.Of("lantern"), LanternMost * fill);
            v.Bubble.SetInstanceShaderParameter(SN.Of("warmth"), fill);
            v.Bubble.SetInstanceShaderParameter(SN.Of("wobble"), 0.5f + 1.2f * fill + 2f * gone);
            // (0.169.0) Any within her reach glows in her light, full or empty; none out of it.
            float lit = world.Seen(v.Sim) ? 1f : 0f;
            v.Lit = Mathf.MoveToward(v.Lit, Mathf.Max(lit, fill), dt * 8f);
            v.Bubble.SetInstanceShaderParameter(SN.Of("dark"), 1f - v.Lit);
            v.Glow.LightEnergy = OwnGlow * v.Lit * v.Presence;
            // What it holds shows in her light, fading in and out.
            v.Seen = Mathf.MoveToward(v.Seen, lit, dt * 3f);
            v.Inside.Visible = v.Seen > 0.05f && gone <= 0f && (v.Sim.Shells.Count == 0 || lit > 0f);
            v.Inside.Scale = Vector3.One * Mathf.Lerp(0.6f, 1f, v.Seen);
            v.Inside.RotateY(dt * 0.4f);
        }
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var p = _pops[i];
            p.Age += dt;
            float k = p.Age / 0.3f;
            if (k >= 1f)
            {
                p.Mesh.QueueFree();
                _pops.RemoveAt(i);
                continue;
            }
            _film.Show(p.Mesh, planar);
            p.Mesh.Scale = Vector3.One * p.Radius * (1f + 0.6f * k);
            p.Mesh.SetInstanceShaderParameter(SN.Of("fade"), 1f - k);
        }
    }
}
