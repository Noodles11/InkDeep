using System.Collections.Generic;
using Godot;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;

namespace InkDeep.Game.TopDown;

/// <summary>
/// Her beams (docs/LIGHT-AND-GRAPH.md §2.2, §5.1; docs/VISUAL-SHOWCASE.md; PlaneWorld.HerBeams), each easing in and
/// out rather than snapping. Each is a flashlight's beam in the water, lit as light is: a grid of rays over its round
/// cone is cast in three dimensions each frame (BeamShadow), each stopped by the seabed, rock, or a creature's round
/// body, and the water glows only where the light gets to (her_beam_volume.gdshader, marched along each pixel's line of
/// sight): every creature casts its own round shadow down the beam, as wide as its body. Lines of her light across her
/// plane (PlaneWorld.LineReach, about one a degree) are cast as well, for how far it reaches. Her own
///  beam also has a spotlight from her bell level along it, lighting the reef it falls on (its
/// shadows keep it off what lies behind the walls and behind the creatures), and its shadow grid goes to the reef's own
/// light (her_beam_shadow; reef_show's rs_beam). A split beam's other rays (docs/proposals/BEAM-PEARLS-PLAN.md) are cones of their
/// own; Rear Fin's and Lighthouse's are fainter. The corrupted show where any of them falls (her_beam_lit: the whole of
/// her beam's fan, every ray of it within it; her_beam2_lit, her_beam3_lit her second and third beams', with their _dir)
/// and sear where her own burns (her_beam_at). Electric Eel Tail's arcs flicker between what her beam burns and what it
/// arcs on to. A coloured beam (her pearls') lays a light of its colour where its axis lands.
/// </summary>
public partial class BeamView : Node3D
{
    public const float OriginLift = 0.3f;
    public bool RevealOnly { get; set; }
    /// <summary>A creature's body as drawn, for its shadow down the beam (BlightView.BodyOf; none: round bodies).</summary>
    public System.Func<object, System.Numerics.Vector2, float, List<MeshInstance3D>?>? Bodies { get; set; }

    /// <summary>
    /// How bright her beam is drawn for her light's damage against a plain one's (PlaneWorld.LightPower): twice the damage
    /// about 1.6× as bright, three times about 2×, between 0.6× and 2.5× (a murkling's core burns as bright: BlightView).
    /// </summary>
    public static float BrightOf(float power) => Mathf.Clamp(Mathf.Pow(Mathf.Max(power, 0.01f), 0.68f), 0.6f, 2.5f);
    /// <summary>How long a beam takes to shoot out of her bell to its full reach as it comes on (s).</summary>
    const float ExtendTime = 0.14f;

    sealed class Fan
    {
        /// <summary>The flashlight's cone: its hull (marched through by its material), and where its light gets to.</summary>
        public MeshInstance3D Volume = null!;
        public MeshInstance3D? Line;
        public ShaderMaterial VolumeMaterial = null!;
        public ImmediateMesh VolumeMesh = null!;
        public BeamShadow Shadow = null!;
        /// <summary>The half-angle its hull was laid out for.</summary>
        public float HullHalf = -1f;
        public float On;
        /// <summary>How far out of her bell it has shot since it came on (0..1, eased out: Extend).</summary>
        public float Out;
        public StringName Lit = null!, Dir = null!;
    }

    /// <summary>How many degrees of a fan each line of it covers, and the fewest and most lines a fan has.</summary>
    const float LineDegrees = 1f;
    const int LeastLines = 6, MostLines = 72;

    readonly List<Fan> _fans = new();
    Shader _volumeShader = null!;
    /// <summary>The hull's segments round its axis.</summary>
    const int Around = 32;
    /// <summary>How much thicker a coloured ray's haze is drawn (docs/LIGHT-AND-GRAPH.md §10).</summary>
    const float ColouredHaze = 1.7f;
    float _time;
    /// <summary>
    /// The rays born where her light lands on rock (PlanePaths.cs) are drawn as soft cones without the shadow grid (a
    /// white one: lit all through, to the rock their axis meets), and each has a glint of its light where it was born.
    /// </summary>
    ImageTexture _unshadowed = null!;
    ImageTexture? _shadowSet;
    const float BornHaze = 2f, BornLeast = 0.55f;

    static readonly StringName BeamAt = "her_beam_at", BeamShadowTex = "her_beam_shadow", BeamFrame = "her_beam_frame", BeamAxis = "her_beam_axis";

    public override void _Ready()
    {
        _volumeShader = GD.Load<Shader>("res://assets/shaders/her_beam_volume.gdshader");
        var white = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        white.Fill(Colors.White);
        _unshadowed = ImageTexture.CreateFromImage(white);
    }

    /// <summary>
    /// A beam's lines across her plane cast.
    /// Returns how far its longest line gets (metres).
    /// </summary>
    float LayFan(PlaneWorld world, LightEmitter beam, float strength)
    {
        float half = beam.HalfAngle, range = Mathf.Max(beam.Range, 0.1f);
        int n = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.RadToDeg(half) / LineDegrees), LeastLines, MostLines);
        float longest = 0f;
        for (int k = 0; k <= n; k++)
        {
            float a = -half + 2f * half * k / n;
            var way = new System.Numerics.Vector2(
                beam.Direction.X * Mathf.Cos(a) - beam.Direction.Y * Mathf.Sin(a),
                beam.Direction.X * Mathf.Sin(a) + beam.Direction.Y * Mathf.Cos(a));
            float len = world.LineReach(beam.Position, way, range, out bool hit);
            longest = Mathf.Max(longest, len);
        }
        return longest;
    }

    /// <summary>
    /// The cone's hull, in the beam's own frame (along +X, one unit its full reach, Y up): its round side from her bell out
    /// to its reach, and a disc closing its far end, a little wider than the cone. Its material marches through it, so
    /// only its shape matters: each vertex carries its outward normal (the march is drawn from its far side).
    /// </summary>
    static void LayHull(ImmediateMesh mesh, float half)
    {
        mesh.ClearSurfaces();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        float tan = Mathf.Tan(half) * 1.04f;
        Vector3 Rim(float phi) => new(1f, tan * Mathf.Sin(phi), tan * Mathf.Cos(phi));
        Vector3 Side(float phi) => new Vector3(-tan, Mathf.Sin(phi), Mathf.Cos(phi)).Normalized();
        for (int m = 0; m < Around; m++)
        {
            float p0 = m * Mathf.Tau / Around, p1 = (m + 1) * Mathf.Tau / Around;
            mesh.SurfaceSetNormal(Side((p0 + p1) * 0.5f));
            mesh.SurfaceAddVertex(Vector3.Zero);
            mesh.SurfaceSetNormal(Side(p0));
            mesh.SurfaceAddVertex(Rim(p0));
            mesh.SurfaceSetNormal(Side(p1));
            mesh.SurfaceAddVertex(Rim(p1));
            mesh.SurfaceSetNormal(Vector3.Right);
            mesh.SurfaceAddVertex(new Vector3(1f, 0f, 0f));
            mesh.SurfaceSetNormal(Vector3.Right);
            mesh.SurfaceAddVertex(Rim(p1));
            mesh.SurfaceSetNormal(Vector3.Right);
            mesh.SurfaceAddVertex(Rim(p0));
        }
        mesh.SurfaceEnd();
    }

    /// <summary>A fan for the next of her beams' rays, made as it is first needed.</summary>
    Fan FanAt(int i)
    {
        while (_fans.Count <= i)
        {
            var volumeMaterial = new ShaderMaterial { Shader = _volumeShader };
            var volumeMesh = new ImmediateMesh();
            var volume = new MeshInstance3D { Mesh = volumeMesh, MaterialOverride = volumeMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, ExtraCullMargin = 40f };
            AddChild(volume);
            var shadow = new BeamShadow();
            volumeMaterial.SetShaderParameter("shadow", shadow.Texture);
            _fans.Add(new Fan { Volume = volume, VolumeMaterial = volumeMaterial, VolumeMesh = volumeMesh, Shadow = shadow });
        }
        return _fans[i];
    }

    static readonly StringName[] SlotLit = { "her_beam_lit", "her_beam2_lit", "her_beam3_lit" }, SlotDir = { "her_beam_dir", "her_beam2_dir", "her_beam3_dir" };

    /// <summary>Follows the sim's beams: from <paramref name="heart"/> (her light's heart, world) for her own's spotlight.</summary>
    public void Sync(PlaneWorld world, Vector3 heart, float dt)
    {
        _time += dt;
        float life = Mathf.Clamp(world.Player.Hp / Mathf.Max(world.Run.MaxHp, 1f), 0f, 1f);
        float dim = world.Options.SwitchableLight && !world.Defeated ? 1f : 0.45f + 0.55f * Mathf.Sqrt(life);
        // (Faint until she has gathered lumens: PlaneWorld.BeamGlow.)
        dim *= world.BeamGlow;
        int i = 0;
        // Her beam's fan as a whole, for what it shows: out to its farthest ray's stop, as wide as its rays reach.
        float reach = 0f;
        bool anyOn = false;
        var water = world.Water;
        var rock = world.Rock;
        var sightExtinction = new Vector3(water.Absorb.R, water.Absorb.G, water.Absorb.B) + Vector3.One * water.Scatter;
        foreach (var (beam, _) in world.HerBeams)
        {
            var fan = FanAt(i);
            bool main = beam == world.Beam;
            var born = world.BornOf(beam);
            int slot = born is null && i < SlotLit.Length ? i : -1;
            bool ofHers = born is null;
            fan.Lit = slot >= 0 ? SlotLit[slot] : null!;
            fan.Dir = slot >= 0 ? SlotDir[slot] : null!;
            i++;
            bool on = beam.Shining;
            fan.On = Mathf.MoveToward(fan.On, on ? 1f : 0f, dt * (on ? 10f : 5f));
            // (Coming on, it shoots out of her bell to its reach; going off, it fades where it is.)
            if (on) fan.Out = Mathf.MoveToward(fan.Out, 1f, dt / ExtendTime);
            else if (fan.On <= 0.001f) fan.Out = 0f;
            if (fan.Line is { } line) line.Visible = false;
            bool coneOn = fan.On > 0.001f && beam.LineRadius <= 0f;
            fan.Volume.Visible = coneOn && !RevealOnly;
            if (beam.LineRadius > 0f && on)
            {
                float length = DrawLance(world, beam, fan);
                if (main)
                {
                    anyOn = true;
                    reach = length;
                    RenderingServer.GlobalShaderParameterSet(BurnTint, BurnTintOf(world.RayHue(beam)));
                    RenderingServer.GlobalShaderParameterSet(BeamAxis, new Vector4(1f, 0f, 0f, 0f));
                    RenderingServer.GlobalShaderParameterSet(BeamAt, world.BeamBurns
                        ? new Vector4(beam.Position.X, LevelMap.SwimBand + 0.35f, beam.Position.Y, length)
                        : new Vector4(0f, -1000f, 0f, 0f));
                }
                continue;
            }
            if (!coneOn)
            {
                if (slot > 0) RenderingServer.GlobalShaderParameterSet(fan.Lit, new Vector4(0f, -1000f, 0f, 0f));
                if (main)
                {
                    RenderingServer.GlobalShaderParameterSet(BeamAt, new Vector4(0f, -1000f, 0f, 0f));
                    RenderingServer.GlobalShaderParameterSet(BeamAxis, new Vector4(1f, 0f, 0f, 0f));
                }
                continue;
            }
            var dir = new Vector3(beam.Direction.X, 0f, beam.Direction.Y);
            float range = beam.Range;
            // Its lines, each to what stops it (a born ray: its axis, to the rock).
            float longest = born is null ? LayFan(world, beam, fan.On * dim * beam.Intensity / LightTuning.BeamIntensity)
                : world.LineReach(beam.Position, beam.Direction, Mathf.Max(range, 0.1f), out _);
            float stop = Mathf.Clamp(longest / Mathf.Max(range, 0.1f), 0.02f, 1f);
            var origin = new Vector3(beam.Position.X, LevelMap.SwimBand + OriginLift, beam.Position.Y);
            // Where its light gets to, in three dimensions; its hull to march through. A born ray ends at the rock.
            if (born is not null) range = Mathf.Min(range, longest + 0.4f);
            range = Mathf.Max(range, 0.1f);
            // Shooting out of her bell as it comes on: drawn out only as far as it has got yet.
            if (fan.Out < 1f)
            {
                float got = 1f - Mathf.Pow(1f - fan.Out, 3f);
                float stopAt = stop * Mathf.Max(beam.Range, 0.1f);
                range = Mathf.Max(range * got, 0.1f);
                stop = Mathf.Clamp(Mathf.Min(stopAt, range) / range, 0.02f, 1f);
            }
            float widest = beam.HalfAngle;
            // (Cast every other frame, each fan on its own turn: a creature's shadow a frame late does not show; and at once
            // as a beam comes on.)
            bool castShadows = !RevealOnly && (born is null || born.Word != PathWord.Ghost);
            if (castShadows && (fan.On < 0.5f || (Engine.GetProcessFrames() + (ulong)i) % 2 == 0))
                fan.Shadow.Cast(world, beam.Position, origin.Y, beam.Direction, widest, range, Bodies);
            fan.VolumeMaterial.SetShaderParameter("shadow", castShadows ? fan.Shadow.Texture : _unshadowed);
            if (!Mathf.IsEqualApprox(fan.HullHalf, widest))
            {
                LayHull(fan.VolumeMesh, widest);
                fan.HullHalf = widest;
            }
            fan.Volume.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-dir.Z, dir.X)).Scaled(new Vector3(range, range, range)), origin);
            var m = fan.VolumeMaterial;
            var rayHue = world.RayHue(beam);
            // (Her light set by hand: its colour from its spectrum, kept a light's, toward warm white.)
            var tint = world.LightSet ? HandTint(world) : InkDeep.Game.Fx.LightColour.Beam(rayHue, TopDownMain.ShowcaseOn);
            if (rayHue == LightHue.None && !world.LightSet) tint = new Color("ffbf6b");
            m.SetShaderParameter("tint", tint);
            // (A coloured ray's haze a little thicker, so its colour shows.)
            // (A born ray drawn by the square root of its worth, so even a faint one shows: BornHaze.)
            // (Her own beam as bright as it burns: her damage stat, BrightOf.)
            float bright = born is null ? beam.Intensity / LightTuning.BeamIntensity * BrightOf(world.LightPower)
                : Mathf.Clamp(Mathf.Sqrt(born.Worth / HerLightTuning.BeamShots) * BornHaze, BornLeast, 1.2f) * world.BeamStrength;
            // (Her light set by hand: brighter with its power, swelling with its pulse.)
            if (world.LightSet) bright *= (world.Options.SwitchableLight ? 1f : Mathf.Sqrt(world.HerLightPhysics.Power)) * world.HerLightPhysics.Pulse;
            // (A ray her light was bent or thrown into keeps her beam's own colour and look: 0.228.0.)
            bool passageLighting = !main && born is null;
            m.SetShaderParameter("passage_lighting", passageLighting);
            m.SetShaderParameter("clear_below", true);
            if (passageLighting)
            {
                var loss = Optics.Extinction(water, world.HerLightPhysics.Coherence);
                m.SetShaderParameter("beam_extinction", new Vector3(loss.R, loss.G, loss.B));
                m.SetShaderParameter("view_extinction", sightExtinction);
                m.SetShaderParameter("surface_albedo", new Vector3(rock.Albedo.R, rock.Albedo.G, rock.Albedo.B));
                m.SetShaderParameter("water_scatter", water.Scatter);
                m.SetShaderParameter("surface_eta", rock.Index / water.Index);
            }
            float visualStrength = fan.On * dim * bright * (rayHue is LightHue.None or LightHue.White ? 1f : ColouredHaze);
            m.SetShaderParameter("strength", visualStrength);
            m.SetShaderParameter("origin", origin);
            m.SetShaderParameter("axis", dir);
            m.SetShaderParameter("half_angle", beam.HalfAngle);
            m.SetShaderParameter("span", widest * BeamShadow.Margin);
            m.SetShaderParameter("reach", range);
            if (main)
            {
                // The reef's own light from her beam (reef_show's rs_beam) is shadowed alike.
                // (Only when it is another texture: setting a global texture, even the same one, has every material
                // that reads global textures rebuilt, ~8 ms a frame over a reef: 0.266.0.)
                if (_shadowSet != fan.Shadow.Texture) RenderingServer.GlobalShaderParameterSet(BeamShadowTex, _shadowSet = fan.Shadow.Texture);
                RenderingServer.GlobalShaderParameterSet(BeamFrame, new Vector4(origin.X, origin.Y, origin.Z, range));
                RenderingServer.GlobalShaderParameterSet(BeamAxis, new Vector4(dir.X, dir.Z, widest * BeamShadow.Margin, 1f));
            }
            if (ofHers && on)
            {
                anyOn = true;
                reach = Mathf.Max(reach, range * stop);
            }
            if (slot > 0)
            {
                RenderingServer.GlobalShaderParameterSet(fan.Dir, new Vector4(dir.X, 0f, dir.Z, beam.HalfAngle));
                // What it shows (her_reveal): the sim's beam while it shines, out to the rock.
                RenderingServer.GlobalShaderParameterSet(fan.Lit, on ? new Vector4(origin.X, origin.Y, origin.Z, range * stop) : new Vector4(0f, -1000f, 0f, 0f));
            }
            if (!main) continue;
            // The sear on the corrupted (her_burn.gdshaderinc): only while it burns something, as her shots', in its colours.
            RenderingServer.GlobalShaderParameterSet(BurnTint, BurnTintOf(rayHue));
            RenderingServer.GlobalShaderParameterSet(BeamAt, world.BeamBurns
                ? new Vector4(origin.X, origin.Y + 0.05f, origin.Z, range * stop) : new Vector4(0f, -1000f, 0f, 0f));
        }
        for (int k = i; k < _fans.Count; k++)
        {
            _fans[k].Volume.Visible = false;
            if (_fans[k].Line is { } line) line.Visible = false;
        }
        // What her beam shows (her_reveal), the whole of its fan: along her aim, as wide as its rays spread.
        var her = new Vector3(world.Beam.Position.X, LevelMap.SwimBand + OriginLift, world.Beam.Position.Y);
        var aim = new Vector3(world.BeamAim.X, 0f, world.BeamAim.Y);
        RenderingServer.GlobalShaderParameterSet(SlotDir[0], new Vector4(aim.X, 0f, aim.Z, Mathf.Max(world.BeamSpread, world.Beam.HalfAngle) * (1f + world.WhirlBlur)));
        RenderingServer.GlobalShaderParameterSet(SlotLit[0], anyOn ? new Vector4(her.X, her.Y, her.Z, reach) : new Vector4(0f, -1000f, 0f, 0f));
        DrawPools(world, dim);
    }

    float DrawLance(PlaneWorld world, LightEmitter beam, Fan fan)
    {
        float length = System.Numerics.Vector2.Distance(beam.Position, world.BeamStop(beam));
        if (length <= 0.05f) return 0f;
        if (fan.Line is null)
        {
            fan.Line = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One, Orientation = PlaneMesh.OrientationEnum.Y },
                MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/lance.gdshader") },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(fan.Line);
        }
        var from = new Vector3(beam.Position.X, LevelMap.SwimBand + OriginLift, beam.Position.Y);
        var direction = new Vector3(beam.Direction.X, 0f, beam.Direction.Y);
        var basis = new Basis(Vector3.Up, Mathf.Atan2(-direction.Z, direction.X));
        float width = beam.LineRadius * 6f;
        var stretch = new Basis(basis.X * length, basis.Y, basis.Z * width);
        fan.Line.GlobalTransform = new Transform3D(stretch, from + direction * (length * 0.5f));
        fan.Line.Visible = !RevealOnly;
        var material = (ShaderMaterial)fan.Line.MaterialOverride;
        material.SetShaderParameter("tint", world.LightSet && beam == world.Beam ? HandTint(world) : LightColour.Beam(world.RayHue(beam), TopDownMain.ShowcaseOn));
        material.SetShaderParameter("strength", fan.On * beam.Intensity / LightTuning.BeamIntensity * world.HerLightPhysics.Pulse);
        material.SetShaderParameter("length_m", length);
        return length;
    }

    static readonly StringName BurnTint = "her_burn_tint";

    /// <summary>Her light's colour as it lights what it burns, and its colours' bits (her_burn.gdshaderinc's hb_tint).</summary>
    static Vector4 BurnTintOf(LightHue hue)
    {
        var c = InkDeep.Game.Fx.LightColour.Beam(hue, TopDownMain.ShowcaseOn);
        return new Vector4(c.R, c.G, c.B, (float)(int)hue);
    }

    /// <summary>
    /// Her pools of light (Afterglow, PlaneOpenPaths.cs): soft discs of her light on the water where her beam ended, fading
    /// as they go.
    /// </summary>
    MultiMeshInstance3D? _pools;
    const float PoolGlow = 0.55f, DoubleGlow = 2.4f;
    /// <summary>How strongly Daybreak's light lies on the water at first. (tune)</summary>
    const float DawnGlow = 0.45f;

    void DrawPools(PlaneWorld world, float dim)
    {
        if (_pools is null)
        {
            var shader = new Shader
            {
                Code = @"shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;
varying vec4 v_col;
void vertex() { v_col = INSTANCE_CUSTOM; }
void fragment() {
	float r = length(UV - 0.5) * 2.0;
	float soft = 1.0 - smoothstep(0.0, 1.0, r);
	soft *= soft;
	float ring = smoothstep(0.55, 0.8, r) * (1.0 - smoothstep(0.8, 1.0, r));
	ALBEDO = v_col.rgb;
	ALPHA = clamp((soft * 0.85 + ring * 0.35) * v_col.a, 0.0, 1.0);
}",
            };
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = new PlaneMesh { Size = Vector2.One * 2f },
            };
            _pools = new MultiMeshInstance3D
            {
                Multimesh = mm, MaterialOverride = new ShaderMaterial { Shader = shader },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 60f,
            };
            AddChild(_pools);
        }
        var pools = world.Pools;
        var multi = _pools.Multimesh;
        int shown = pools.Count + (world.Double is null ? 0 : 1) + (world.Dawn is null ? 0 : 1);
        if (multi.InstanceCount < shown) multi.InstanceCount = Mathf.Max(shown, PoolTuning.Most + 8);
        multi.VisibleInstanceCount = shown;
        for (int i = 0; i < pools.Count; i++)
        {
            var p = pools[i];
            float left = p.Left;
            // Swelling a little as it is laid down, then fading out.
            float grow = Mathf.Min(1f, p.Age / 0.15f);
            float r = p.Reach * (0.6f + 0.4f * grow);
            var basis = Basis.Identity.Scaled(new Vector3(r, 1f, r));
            multi.SetInstanceTransform(i, new Transform3D(basis, new Vector3(p.At.X, LevelMap.SwimBand + 0.05f, p.At.Y)));
            var c = InkDeep.Game.Fx.LightColour.Beam(LightHue.None, TopDownMain.ShowcaseOn);
            multi.SetInstanceCustomData(i, new Color(c.R, c.G, c.B, PoolGlow * dim * left * left));
        }
        // Her double glows in the water round it, breathing: Cast-Off Light.
        if (world.Double is { } it)
        {
            float r = DoubleGlow * (0.94f + 0.06f * Mathf.Sin(it.Age * 5f)) * Mathf.Min(1f, it.Age / 0.15f + 0.4f);
            multi.SetInstanceTransform(pools.Count, new Transform3D(Basis.Identity.Scaled(new Vector3(r, 1f, r)), new Vector3(it.Position.X, LevelMap.SwimBand + 0.05f, it.Position.Y)));
            multi.SetInstanceCustomData(pools.Count, new Color(1f, 0.87f, 0.62f, 0.22f * it.Shown));
        }
        // Daybreak: out to its reach in a moment, then dimming until what it holds moves again.
        if (world.Dawn is { } dawn)
        {
            float out_ = Mathf.Min(1f, dawn.Age / 0.2f), left = 1f - dawn.Age / dawn.Life;
            float r = world.DawnReach * (0.3f + 0.7f * out_);
            multi.SetInstanceTransform(shown - 1, new Transform3D(Basis.Identity.Scaled(new Vector3(r, 1f, r)), new Vector3(dawn.Position.X, LevelMap.SwimBand + 0.05f, dawn.Position.Y)));
            multi.SetInstanceCustomData(shown - 1, new Color(1f, 0.87f, 0.62f, DawnGlow * left));
        }
    }

    /// <summary>Her light set by hand: the colour its spectrum makes, a quarter of the way to warm white (it stays a light's).</summary>
    public static Color HandTint(PlaneWorld world)
    {
        var c = world.HerLightPhysics.Colour;
        return new Color(c.X, c.Y, c.Z).Lerp(new Color(1f, 0.95f, 0.85f), 0.25f);
    }
}
