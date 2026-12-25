using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using InkDeep.Core;
using InkDeep.Core.Bosses;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Plane;
using InkDeep.Game.Fx;
using PointRay = InkDeep.Game.TopDown.PaperLightField.Ray;
using SVec = System.Numerics.Vector2;

namespace InkDeep.Game.TopDown;

/// <summary>Sky coverage and light reaching the swimming plane under the rock.</summary>
sealed class ReefDarkness
{
    const float Cell = 0.5f;
    const float MoteReach = 1.55f, MoteStrength = 0.42f;
    const int PointRays = 40, CrystalRays = 80;
    const float CrystalRockSpill = 1.35f;
    // (0.381.0: 1.6, was a third: a crystal lifts the dark round it nearly as her glow does, so shattering it darkens
    // its corner; its colour paled by CrystalPale toward white, so it lights more than it tints.)
    const float CrystalLight = 1.6f, CrystalPale = 0.45f;
    static readonly Color LumenTint = new(1f, 0.74f, 0.42f), CoreRed = new(1f, 0.10f, 0.08f);
    static readonly StringName ActiveName = "reef_darkness_on", SkyName = "reef_sky_mask", SkyRectName = "reef_sky_rect",
        LightName = "reef_reveal_mask", LightRectName = "reef_reveal_rect", OutlineScaleName = "reef_outline_scale";
    static readonly bool CanvasLighting = PaperWaterCanvas.Requested;
    static readonly SVec[] ShortDirections = PointDirections(12), LongDirections = PointDirections(PointRays);

    /// <summary>
    /// One crystal's light, kept and added back each time (0.266.0: stamping every crystal afresh cost ~12 ms a frame on
    /// a deep reef). Its rays over the rock and each lit cell's place among them are worked out once, when the crystal
    /// comes or moves, the secret chamber opens, or its turn comes round (one crystal every 16th time, so a change
    /// nothing here watches heals within a few seconds). A creature's body near it only shortens some rays: those cells
    /// alone are lit again.
    /// </summary>
    sealed class CrystalPatch
    {
        public SVec At, Centre;
        public Color Colour;
        public bool Shadowed, Found, Built;
        public Func<SVec, bool>? Terrain;
        public int Left, Top, Width, Height, TexelCount;
        public float[] Light = Array.Empty<float>();
        public readonly PointRay[] Rock = new PointRay[CrystalRays], Rays = new PointRay[CrystalRays + 1];
        public Texel[] Texels = Array.Empty<Texel>();
    }

    readonly record struct Texel(int Index, int Sector, float Blend, float Distance, float Fade);

    readonly Dictionary<ChargeStone, CrystalPatch> _crystals = new();
    int _crystalTurn;
    const int CrystalTurns = 16;
    readonly bool[] _changed = new bool[CrystalRays], _dirty = new bool[CrystalRays];
    readonly PointRay[] _rays = new PointRay[CrystalRays + 1];
    readonly ReefBeamField _beams = new();
    ReefLightContour? _contour;
    Func<SVec, bool>? _terrain;
    readonly DrawnBodies _drawnBodies = new();
    /// <summary>A creature's body as drawn (BlightView.BodyOf), so her beam's light runs up to its shell (DrawnBodies).</summary>
    public Func<object, SVec, float, List<MeshInstance3D>?>? Bodies { get; set; }
    /// <summary>How much banked light falls through the spring's hole (SpringView.Falling).</summary>
    public float SpringLight { get; set; }
    /// <summary>Where the streak of light runs on the spring's rim (SpringView.Runner).</summary>
    public SVec? SpringRunner { get; set; }
    Image? _lightImage;
    ImageTexture? _sky, _light;
    PaperLightField? _gpuLight;
    bool _stampCpu;
    byte[] _pixels = Array.Empty<byte>();
    // RGB sums the coloured light in linear space. A carries the total intensity.
    float[] _irradiance = Array.Empty<float>();
    // Each row's stamped cells (first..last x; none when first > last), this time and last time: everything outside them
    // is 0 and stays so, so only these are cleared and packed (0.235.0: the whole grid each time cost ~2 ms; one span a
    // row, so many overlapping lights never cost more than the whole grid).
    int[] _litFirst = Array.Empty<int>(), _litLast = Array.Empty<int>(), _wasFirst = Array.Empty<int>(), _wasLast = Array.Empty<int>();
    Vector4 _skyRect;
    SVec _origin;
    long _lastTick = long.MinValue, _lastBeamTick = long.MinValue;
    int _size;

    public bool Active { get; private set; }

    public void Begin(LevelMap map, FiniteReef? reef, int band)
    {
        Release();
        Active = map.RoofLighting;
        _lastTick = _lastBeamTick = long.MinValue;
        if (!Active) return;

        if (reef is not null)
        {
            _contour = new ReefLightContour(map, reef, band);
            _terrain = _contour.Blocks;
        }
        int width = reef is not null ? FiniteReef.SkyWidth : 1;
        int height = reef is not null ? FiniteReef.SkyHeight : 1;
        byte[] sky = reef is not null ? FeatherSky(reef.SkySamples(band).Span, width, height) : [0];
        var corner = reef is not null ? FiniteReef.SkyOrigin : SVec.Zero;
        _skyRect = new Vector4(corner.X, corner.Y, width * ReefField.Cell, height * ReefField.Cell);
        using var coverage = Image.CreateFromData(width, height, false, Image.Format.R8, sky);
        _sky = ImageTexture.CreateFromImage(coverage);
        RenderingServer.GlobalShaderParameterSet(SkyName, _sky);
        PlaceSky(map);

        int size = (int)MathF.Ceiling(map.Size / Cell) + 1;
        _size = size;
        if (CanvasLighting)
            _gpuLight = new PaperLightField(size);
        _stampCpu = true;
        _irradiance = new float[size * size * 4];
        _pixels = new byte[_irradiance.Length * sizeof(ushort)];
        _litFirst = new int[size];
        _litLast = new int[size];
        _wasFirst = new int[size];
        _wasLast = new int[size];
        Array.Fill(_litFirst, int.MaxValue);
        Array.Fill(_litLast, -1);
        Array.Fill(_wasFirst, int.MaxValue);
        Array.Fill(_wasLast, -1);
        _lightImage = Image.CreateFromData(size, size, false, Image.Format.Rgbah, _pixels);
        _light = ImageTexture.CreateFromImage(_lightImage);
        RenderingServer.GlobalShaderParameterSet(LightName, _light);
        RenderingServer.GlobalShaderParameterSet(LightRectName, new Vector4(-Cell * 0.5f, -Cell * 0.5f, size * Cell, size * Cell));
        RenderingServer.GlobalShaderParameterSet(ActiveName, true);
    }

    public void Release()
    {
        if (!Active) return;
        Active = false;
        RenderingServer.GlobalShaderParameterSet(ActiveName, false);
        RenderingServer.GlobalShaderParameterSet(LightName, default(Variant));
        _beams.Release();
        _gpuLight?.Release();
        _gpuLight = null;
        _lightImage?.Dispose();
        _light?.Dispose();
        _sky?.Dispose();
        _lightImage = null;
        _light = _sky = null;
        _pixels = Array.Empty<byte>();
        _irradiance = Array.Empty<float>();
        _contour = null;
        _terrain = null;
        _crystals.Clear();
    }

    public void HideBeams() => _beams.Hide();

    void PlaceSky(LevelMap map)
    {
        _origin = map.SeaOrigin;
        var rect = _skyRect;
        if (_contour is not null)
        {
            rect.X -= _origin.X;
            rect.Y -= _origin.Y;
        }
        RenderingServer.GlobalShaderParameterSet(SkyRectName, rect);
    }

    public void Sync(PlaneWorld world, CombatView combat, IReadOnlyList<Vector4> pearlGlows, IReadOnlyList<Color> pearlColours, HoleView holes)
    {
        if (!Active || _light is null || _lightImage is null) return;
        RenderingServer.GlobalShaderParameterSet(OutlineScaleName, world.BodyScale);
        bool shifted = world.Map.SeaOrigin != _origin;
        if (shifted) PlaceSky(world.Map);
        // The beam follows every simulation tick. The isolated glows change slowly enough to reuse a frame.
        // (The dive won, the sim stands still while the Moon's ink runs off: its shadow and its glow must go all the same.)
        if (shifted || world.RunWon || _lastBeamTick != world.Tick)
        {
            if (Bodies is { } bodyOf) _drawnBodies.Update(world, bodyOf, _terrain);
            _beams.Sync(world, _contour, _terrain, Bodies is null ? null : _drawnBodies.Trace);
            _lastBeamTick = world.Tick;
        }
        if (!shifted && !world.RunWon && _lastTick != long.MinValue && world.Tick - _lastTick < 2) return;
        _lastTick = world.Tick;
        bool cpu = _gpuLight is not { Ready: true };
        bool returnedToCpu = cpu && !_stampCpu;
        if (_stampCpu != cpu)
        {
            _stampCpu = cpu;
            RenderingServer.GlobalShaderParameterSet(LightName, cpu ? _light : _gpuLight!.Texture);
            if (!cpu && Array.IndexOf(OS.GetCmdlineUserArgs(), "--dbg-perf") >= 0)
                GD.Print($"Paper light field: GPU accumulation on a {_size} × {_size} grid");
        }
        if (_gpuLight is { Failed: true })
        {
            _gpuLight.Release();
            _gpuLight = null;
        }
        _gpuLight?.Begin();
        if (cpu) ClearCpuLight();
        foreach (var light in world.Lights.All)
        {
            if (light.Shape == LightShape.Cone || !light.Shining || light.Owner is ChargeStone) continue;
            if (light.Owner is LightSpeck)
            {
                // (Every lumen shines alike, loose or dropped: 0.237.0.)
                Stamp(world, light.Position, MoteReach, MoteStrength, LumenTint);
            }
            else
            {
                float intensity = GlowStrength(light.Intensity);
                var colour = new Color(light.Colour.X, light.Colour.Y, light.Colour.Z);
                if (PlaneWorld.EmittingShot(light) is { } shot) colour = combat.ShotTint(shot, out _).SrgbToLinear();
                Stamp(world, light.Position, light.Range * MathUtil.Lerp(0.45f, 1f, MathF.Min(1f, intensity)), intensity, colour);
            }
        }
        // A crystal shines at full whatever its charge, as its shards and lamp do (ChargeStoneView), in its own colour
        // (or the hue her light lent it).
        _crystalTurn = world.ChargeStones.Count == 0 ? 0 : (_crystalTurn + 1) % (world.ChargeStones.Count * CrystalTurns);
        for (int s = 0; s < world.ChargeStones.Count; s++)
        {
            var stone = world.ChargeStones[s];
            if (!_crystals.TryGetValue(stone, out var patch)) _crystals[stone] = patch = new CrystalPatch();
            var colour = ChargeStoneView.GlowColour(stone);
            if (stone.Lent != LightHue.None) colour = colour.SrgbToLinear();
            colour = colour.Lerp(Colors.White, CrystalPale);
            bool shadowed = BodyNear(world, stone.Position, ChargeStoneTuning.Reach + 1f);
            bool rebuilt = returnedToCpu || !patch.Built || s * CrystalTurns == _crystalTurn
                || patch.At != stone.Position || patch.Found != world.Map.SecretFound;
            if (rebuilt) BuildCrystal(world, stone, patch);
            if (rebuilt || shadowed || patch.Shadowed || patch.Colour != colour)
                ShadeCrystal(world, patch, colour, all: rebuilt || patch.Colour != colour, shadowed);
            (patch.Colour, patch.Shadowed) = (colour, shadowed);
            if (patch.Width > 0) AddPatch(patch);
        }
        foreach (var murk in world.Murklings)
            if (murk.Present && !murk.Budding)
                Stamp(world, murk.Position, MoteReach, MoteStrength * murk.TeleportAppearance(world.Tick), murk.Activated ? CoreRed : LumenTint);
        foreach (var core in world.Cores)
            if (!core.Taken)
            {
                if (core.Settled) Stamp(world, core.Position, MoteReach, MoteStrength, LumenTint);
                else Stamp(world, core.Position, 2.4f, 0.7f * (1f - core.Fade), LumenTint);
            }
        // (0.292.0) A reef shop's crystals light its chamber, each its own colour (ShopCrystalView).
        foreach (var poi in world.Map.Pois)
            if (poi.Crystals is { } crystals)
                foreach (var (offset, rgb) in crystals)
                    Stamp(world, poi.Position + offset, 4.8f, 0.55f, new Color(rgb.X, rgb.Y, rgb.Z));
        // (0.420.0) The light down the spring's hole spills round it under the overhang: the day's, and what she has banked.
        foreach (var spring in world.Springs)
            Stamp(world, spring.Position, 6.5f, 0.2f + 0.5f * SpringLight, new Color(0.68f, 0.89f, 1f).Lerp(new Color(1f, 0.86f, 0.6f), SpringLight));
        // Burning Glass gathers her light to a point on what she holds it on, then burns there.
        if (world.BurnGathered is > 0f and var gathered && PlaneWorld.PlaceOf(world.BurnOn) is { } burning)
            Stamp(world, burning, 2.2f - 1.3f * gathered, gathered * gathered * (gathered < 1f ? 0.7f : 1.2f), new Color(1f, 0.93f, 0.75f));
        if (SpringRunner is { } runner) Stamp(world, runner, 1.9f, 0.7f, LumenTint);
        if (world.Boss is { HollowMoon: not null, Stage: BossStage.Drop or BossStage.Fight } boss)
        {
            float brightness = boss.Stage == BossStage.Drop ? Math.Clamp(boss.StageTime / HollowMoonBoss.WakeSeconds, 0f, 1f) : 1f;
            Stamp(world, boss.Position, 1.45f, 0.35f * brightness, CoreRed);
        }
        // The combat list's untinted entries already have a source in the registry above.
        foreach (var (at, strength, radius, colour) in combat.SurfaceLights)
            if (colour is { } tint)
                Stamp(world, at, radius, GlowStrength(strength), tint.SrgbToLinear());
        for (int i = 0; i < pearlGlows.Count; i++)
        {
            var glow = pearlGlows[i];
            Stamp(world, new SVec(glow.X, glow.Y), glow.Z, GlowStrength(glow.W), pearlColours[i].SrgbToLinear());
        }
        _gpuLight?.Submit(Cell, CrystalRays);
        if (cpu) UploadCpuLight();
    }

    void ClearCpuLight()
    {
        (_wasFirst, _litFirst) = (_litFirst, _wasFirst);
        (_wasLast, _litLast) = (_litLast, _wasLast);
        Array.Fill(_litFirst, int.MaxValue);
        Array.Fill(_litLast, -1);
        for (int z = 0; z < _size; z++)
            if (_wasFirst[z] <= _wasLast[z])
                Array.Clear(_irradiance, (z * _size + _wasFirst[z]) * 4, (_wasLast[z] - _wasFirst[z] + 1) * 4);
    }

    void UploadCpuLight()
    {
        var packed = MemoryMarshal.Cast<byte, Half>(_pixels);
        // (Packed where there is light now or was last time: that last to its 0s.)
        for (int z = 0; z < _size; z++)
        {
            int first = Math.Min(_litFirst[z], _wasFirst[z]), last = Math.Max(_litLast[z], _wasLast[z]);
            if (first > last) continue;
            for (int i = (z * _size + first) * 4, end = (z * _size + last) * 4 + 4; i < end; i++)
                packed[i] = (Half)_irradiance[i];
        }
        _lightImage!.SetData(_size, _size, false, Image.Format.Rgbah, _pixels);
        _light!.Update(_lightImage);
    }

    static float GlowStrength(float strength) => MathF.Sqrt(MathF.Max(0f, strength * 2f));

    // Feather the display mask once per level, keeping the simulation's coverage and spawn rules at the original samples.
    static byte[] FeatherSky(ReadOnlySpan<byte> original, int width, int height)
    {
        ReadOnlySpan<int> weights = [1, 4, 6, 4, 1];
        var horizontal = new int[original.Length];
        var result = new byte[original.Length];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            for (int k = -2; k <= 2; k++)
                horizontal[z * width + x] += original[z * width + Math.Clamp(x + k, 0, width - 1)] * weights[k + 2];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            int total = 0;
            for (int k = -2; k <= 2; k++)
                total += horizontal[Math.Clamp(z + k, 0, height - 1) * width + x] * weights[k + 2];
            result[z * width + x] = (byte)((total + 128) / 256);
        }
        return result;
    }

    static bool BodyNear(PlaneWorld world, SVec at, float reach)
    {
        // (Index loops: a foreach over the read-only list would make garbage each time.)
        var bodies = world.LightBodies;
        for (int i = 0; i < bodies.Count; i++)
            if (SVec.DistanceSquared(bodies[i].At, at) < (reach + bodies[i].R) * (reach + bodies[i].R)) return true;
        foreach (var wall in world.OpticWalls)
            if (SVec.DistanceSquared(wall.Centre, at) < (reach + 2f) * (reach + 2f)) return true;
        return false;
    }

    void AddPatch(CrystalPatch patch)
    {
        _gpuLight?.Add(patch.Centre, ChargeStoneTuning.Reach, CrystalLight, patch.Colour,
            new PaperLightField.Bounds(patch.Left, patch.Top, patch.Left + patch.Width - 1, patch.Top + patch.Height - 1), patch.Rays);
        if (!_stampCpu) return;
        for (int dz = 0; dz < patch.Height; dz++)
        {
            int z = patch.Top + dz;
            _litFirst[z] = Math.Min(_litFirst[z], patch.Left);
            _litLast[z] = Math.Max(_litLast[z], patch.Left + patch.Width - 1);
            var from = patch.Light.AsSpan(dz * patch.Width * 4, patch.Width * 4);
            var to = _irradiance.AsSpan((z * _size + patch.Left) * 4, patch.Width * 4);
            for (int i = 0; i < from.Length; i++) to[i] += from[i];
        }
    }

    void BuildCrystal(PlaneWorld world, ChargeStone stone, CrystalPatch patch)
    {
        (patch.At, patch.Found, patch.Built) = (stone.Position, world.Map.SecretFound, true);
        patch.Width = patch.Height = patch.TexelCount = 0;
        var at = stone.Position;
        var terrain = _terrain;
        // The rounded contour can sit slightly farther out than the collision face that placed the stone.
        if (terrain?.Invoke(at) == true)
        {
            for (float outward = 0.25f; outward <= 1f; outward += 0.25f)
            {
                var ahead = stone.Position + stone.Out * outward;
                if (terrain(ahead)) continue;
                at = ahead;
                break;
            }
            if (at == stone.Position) terrain = null;
        }
        (patch.Centre, patch.Terrain) = (at, terrain);
        const float Radius = ChargeStoneTuning.Reach;
        if (at.X < -Radius || at.Y < -Radius || at.X > world.Map.Size + Radius || at.Y > world.Map.Size + Radius) return;

        var lo = at;
        var hi = at;
        for (int i = 0; i < CrystalRays; i++)
        {
            var direction = RayDirection(i);
            float stop = world.LineReach(at, direction, Radius, out bool hit, terrain, bodies: false);
            patch.Rock[i] = new PointRay(stop, Feather(world, patch, hit, at + direction * (stop + 0.08f)));
            var edge = at + direction * MathF.Min(Radius, stop + patch.Rock[i].Feather + Cell * 0.25f);
            lo = SVec.Min(lo, edge);
            hi = SVec.Max(hi, edge);
        }
        int left = Math.Clamp((int)MathF.Floor(lo.X / Cell), 0, _size - 1);
        int right = Math.Clamp((int)MathF.Ceiling(hi.X / Cell), 0, _size - 1);
        int top = Math.Clamp((int)MathF.Floor(lo.Y / Cell), 0, _size - 1);
        int bottom = Math.Clamp((int)MathF.Ceiling(hi.Y / Cell), 0, _size - 1);
        (patch.Left, patch.Top, patch.Width, patch.Height) = (left, top, right - left + 1, bottom - top + 1);
        if (!_stampCpu) return;
        int cells = patch.Width * patch.Height;
        if (patch.Light.Length < cells * 4) patch.Light = new float[cells * 4];
        else Array.Clear(patch.Light, 0, cells * 4);
        if (patch.Texels.Length < cells) patch.Texels = new Texel[cells];
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var delta = new SVec(x * Cell, z * Cell) - at;
            float d2 = delta.LengthSquared();
            if (d2 >= Radius * Radius) continue;
            float distance = MathF.Sqrt(d2);
            float ray = (MathF.Atan2(delta.Y, delta.X) + MathF.PI) * CrystalRays / MathF.Tau;
            int sector = Math.Clamp((int)ray, 0, CrystalRays - 1);
            patch.Texels[patch.TexelCount++] = new Texel(((z - top) * patch.Width + x - left) * 4, sector, ray - sector, distance,
                1f - Smooth(Radius * 0.22f, Radius, distance));
        }
    }

    /// <summary>The crystal's rays as the creatures' bodies cut them now (as <see cref="PlaneWorld.LineReach"/> does), and
    /// its cells lit again where they changed (or all of them).</summary>
    void ShadeCrystal(PlaneWorld world, CrystalPatch patch, Color colour, bool all, bool shadowed)
    {
        if (patch.Width == 0) return;
        for (int i = 0; i < CrystalRays; i++)
        {
            var rock = patch.Rock[i];
            if (shadowed)
            {
                var direction = RayDirection(i);
                float len = rock.Stop;
                bool body = false;
                var bodies = world.LightBodies;
                for (int b = 0; b < bodies.Count; b++)
                {
                    float rr = bodies[b].R * 0.85f;
                    var to = bodies[b].At - patch.Centre;
                    float along = SVec.Dot(to, direction);
                    if (along <= 0f) continue;
                    float across2 = to.LengthSquared() - along * along;
                    if (across2 >= rr * rr) continue;
                    float meet = along - MathF.Sqrt(rr * rr - across2);
                    if (meet > 0.3f && meet < len) (len, body) = (meet, true);
                }
                if (body) rock = new PointRay(len, Feather(world, patch, true, patch.Centre + direction * (len + 0.08f)));
            }
            _rays[i] = rock;
            _changed[i] = all || rock != patch.Rays[i];
        }
        _rays[CrystalRays] = _rays[0];
        if (!_stampCpu)
        {
            Array.Copy(_rays, patch.Rays, CrystalRays + 1);
            return;
        }
        // A cell between rays s and s + 1 is shaded by rays s − 1 to s + 2 (CrystalVisibility).
        for (int s = 0; s < CrystalRays; s++)
            _dirty[s] = _changed[(s + CrystalRays - 1) % CrystalRays] || _changed[s] || _changed[(s + 1) % CrystalRays]
                || _changed[(s + 2) % CrystalRays];
        var light = patch.Light;
        for (int t = 0; t < patch.TexelCount; t++)
        {
            var texel = patch.Texels[t];
            if (!_dirty[texel.Sector]) continue;
            float strength = texel.Fade * CrystalVisibility(texel.Sector, texel.Blend, texel.Distance) * CrystalLight;
            light[texel.Index] = colour.R * strength;
            light[texel.Index + 1] = colour.G * strength;
            light[texel.Index + 2] = colour.B * strength;
            light[texel.Index + 3] = strength;
        }
        Array.Copy(_rays, patch.Rays, CrystalRays + 1);
    }

    static SVec RayDirection(int i)
    {
        float angle = -MathF.PI + (MathF.Tau / CrystalRays) * i;
        return new SVec(MathF.Cos(angle), MathF.Sin(angle));
    }

    static SVec[] PointDirections(int count)
    {
        var result = new SVec[count];
        for (int i = 0; i < count; i++)
        {
            float angle = -MathF.PI + MathF.Tau / count * i;
            result[i] = new SVec(MathF.Cos(angle), MathF.Sin(angle));
        }
        return result;
    }

    // Light stopped by the reef's rock spills a little onto its face; stopped by a body, it does not.
    static float Feather(PlaneWorld world, CrystalPatch patch, bool hit, SVec ahead) =>
        hit && (patch.Terrain?.Invoke(ahead) ?? !world.Map.IsOpen(ahead)) ? CrystalRockSpill : Cell;

    void Stamp(PlaneWorld world, SVec at, float radius, float intensity, Color colour)
    {
        if (radius <= 0f || intensity < 0.01f || at.X < -radius || at.Y < -radius
            || at.X > world.Map.Size + radius || at.Y > world.Map.Size + radius) return;

        var directions = radius <= 2f ? ShortDirections : LongDirections;
        int rays = directions.Length;
        var lo = at;
        var hi = at;
        for (int i = 0; i < rays; i++)
        {
            var direction = directions[i];
            float stop = world.LineReach(at, direction, radius, out _);
            const float feather = Cell;
            _rays[i] = new PointRay(stop, feather);
            var edge = at + direction * MathF.Min(radius, stop + feather + Cell * 0.25f);
            lo = SVec.Min(lo, edge);
            hi = SVec.Max(hi, edge);
        }
        _rays[rays] = _rays[0];
        int left = Math.Clamp((int)MathF.Floor(lo.X / Cell), 0, _size - 1);
        int right = Math.Clamp((int)MathF.Ceiling(hi.X / Cell), 0, _size - 1);
        int top = Math.Clamp((int)MathF.Floor(lo.Y / Cell), 0, _size - 1);
        int bottom = Math.Clamp((int)MathF.Ceiling(hi.Y / Cell), 0, _size - 1);
        _gpuLight?.Add(at, radius, intensity, colour, new PaperLightField.Bounds(left, top, right, bottom), _rays.AsSpan(0, rays + 1));
        if (!_stampCpu) return;
        for (int z = top; z <= bottom; z++)
        {
            _litFirst[z] = Math.Min(_litFirst[z], left);
            _litLast[z] = Math.Max(_litLast[z], right);
        }
        for (int z = top; z <= bottom; z++)
        for (int x = left; x <= right; x++)
        {
            var delta = new SVec(x * Cell, z * Cell) - at;
            float d2 = delta.LengthSquared();
            if (d2 >= radius * radius) continue;
            float angle = MathF.Atan2(delta.Y, delta.X);
            float distance = MathF.Sqrt(d2);
            float ray = (angle + MathF.PI) * rays / MathF.Tau;
            int sector = Math.Clamp((int)ray, 0, rays - 1);
            float blend = ray - sector;
            float stop = MathUtil.Lerp(_rays[sector].Stop, _rays[sector + 1].Stop, blend);
            float edge = 1f - Smooth(stop - 0.17f, stop + Cell, distance);
            float fade = 1f - Smooth(radius * 0.22f, radius, distance);
            float strength = fade * edge * intensity;
            int i = (z * _size + x) * 4;
            _irradiance[i] += colour.R * strength;
            _irradiance[i + 1] += colour.G * strength;
            _irradiance[i + 2] += colour.B * strength;
            _irradiance[i + 3] += strength;
        }
    }

    // Blend brightness across neighbouring rays so two different wall hits do not form a ramp between their stops.
    float CrystalVisibility(int sector, float blend, float distance)
    {
        float u = 1f - blend, t2 = blend * blend, t3 = t2 * blend;
        float a = Transmission(_rays[(sector + CrystalRays - 1) % CrystalRays]);
        float b = Transmission(_rays[sector]);
        float c = Transmission(_rays[sector + 1]);
        float d = Transmission(_rays[(sector + 2) % CrystalRays]);
        return (a * u * u * u + b * (4f - 6f * t2 + 3f * t3)
            + c * (1f + 3f * (blend + t2 - t3)) + d * t3) / 6f;

        float Transmission(PointRay ray) => 1f - Smooth(ray.Stop - 0.34f, ray.Stop + ray.Feather, distance);
    }

    static float Smooth(float from, float to, float at) => MathUtil.Smoothstep((at - from) / (to - from));
}
