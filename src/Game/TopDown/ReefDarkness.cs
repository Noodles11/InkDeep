using System;
using System.Collections.Generic;
using Godot;
using OctoShoots.Core;
using OctoShoots.Core.Bosses;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

/// <summary>Sky coverage and light reaching the swimming plane under the rock.</summary>
sealed class ReefDarkness
{
    const float Cell = 0.5f;
    const float MoteReach = 1.55f, MoteStrength = 0.42f;
    const int PointRays = 40;
    static readonly StringName ActiveName = "reef_darkness_on", SkyName = "reef_sky_mask", SkyRectName = "reef_sky_rect",
        LightName = "reef_reveal_mask", LightRectName = "reef_reveal_rect", OutlineScaleName = "reef_outline_scale";

    readonly float[] _stops = new float[PointRays + 1];
    readonly ReefBeamField _beams = new();
    FiniteReef? _reef;
    Image? _lightImage;
    ImageTexture? _sky, _light;
    byte[] _pixels = Array.Empty<byte>();
    Vector4 _skyRect;
    SVec _origin;
    long _lastTick = long.MinValue, _lastBeamTick = long.MinValue;
    int _size, _band;

    public bool Active { get; private set; }

    public void Begin(LevelMap map, FiniteReef? reef, int band)
    {
        Release();
        Active = map.RoofLighting;
        _lastTick = _lastBeamTick = long.MinValue;
        if (!Active) return;

        _reef = reef;
        _band = band;
        int width = reef is not null ? FiniteReef.SkyWidth : 1;
        int height = reef is not null ? FiniteReef.SkyHeight : 1;
        byte[] sky = reef?.SkySamples(band).ToArray() ?? [0];
        var corner = reef is not null ? FiniteReef.SkyOrigin : SVec.Zero;
        _skyRect = new Vector4(corner.X, corner.Y, width * ReefField.Cell, height * ReefField.Cell);
        using var coverage = Image.CreateFromData(width, height, false, Image.Format.R8, sky);
        _sky = ImageTexture.CreateFromImage(coverage);
        RenderingServer.GlobalShaderParameterSet(SkyName, _sky);
        PlaceSky(map);

        int size = (int)MathF.Ceiling(map.Size / Cell) + 1;
        // R lifts darkness for all point lights. G carries the warm spill from loose light and dormant cores.
        _pixels = new byte[size * size * 2];
        _size = size;
        _lightImage = Image.CreateFromData(size, size, false, Image.Format.Rg8, _pixels);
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
        _beams.Release();
        _lightImage?.Dispose();
        _light?.Dispose();
        _sky?.Dispose();
        _lightImage = null;
        _light = _sky = null;
        _pixels = Array.Empty<byte>();
        _reef = null;
    }

    public void HideBeams() => _beams.Hide();

    void PlaceSky(LevelMap map)
    {
        _origin = map.SeaOrigin;
        var rect = _skyRect;
        if (_reef is not null)
        {
            rect.X -= _origin.X;
            rect.Y -= _origin.Y;
        }
        RenderingServer.GlobalShaderParameterSet(SkyRectName, rect);
    }

    public void Sync(PlaneWorld world, Vector4[] combatGlows, int combatCount, IReadOnlyList<Vector4> pearlGlows, HoleView holes)
    {
        if (!Active || _light is null || _lightImage is null) return;
        RenderingServer.GlobalShaderParameterSet(OutlineScaleName, world.BodyScale);
        bool shifted = world.Map.SeaOrigin != _origin;
        if (shifted) PlaceSky(world.Map);
        // The beam follows every simulation tick. The isolated glows change slowly enough to reuse a frame.
        if (shifted || _lastBeamTick != world.Tick)
        {
            _beams.Sync(world, _reef, _band);
            _lastBeamTick = world.Tick;
        }
        if (!shifted && _lastTick != long.MinValue && world.Tick - _lastTick < 2) return;
        _lastTick = world.Tick;
        Array.Clear(_pixels);
        foreach (var light in world.Lights.All)
        {
            if (light.Shape == LightShape.Cone || !light.Shining) continue;
            if (light.Owner is LightSpeck speck)
            {
                float worth = MathF.Sqrt(Math.Clamp(speck.Value / SpeckTuning.Typical, 0.45f, 1.25f));
                Stamp(world, light.Position, MoteReach * worth, MoteStrength * worth, mote: true);
            }
            else
            {
                float intensity = MathF.Sqrt(Math.Clamp(light.Intensity * 2f, 0f, 1f));
                Stamp(world, light.Position, light.Range * MathUtil.Lerp(0.45f, 1f, intensity), intensity);
            }
        }
        foreach (var murk in world.Murklings)
            if (murk.Present && !murk.Budding)
                Stamp(world, murk.Position, MoteReach, MoteStrength, mote: !murk.Activated);
        foreach (var core in world.Cores)
            if (!core.Taken) Stamp(world, core.Position, 2.4f, 0.7f * (1f - core.Fade));
        foreach (var spring in world.Springs)
            if (spring.Pool > 0f) Stamp(world, spring.Position, 4.5f, 0.8f * MathF.Sqrt(spring.Pool / MathF.Max(1f, spring.PoolMax)));
        if (world.Boss is { HollowMoon: not null, Stage: BossStage.Drop or BossStage.Fight } boss)
        {
            float brightness = boss.Stage == BossStage.Drop ? Math.Clamp(boss.StageTime / HollowMoonBoss.WakeSeconds, 0f, 1f) : 1f;
            Stamp(world, boss.Position, 1.45f, 0.35f * brightness);
        }
        for (int i = 0; i < combatCount; i++) StampGlow(combatGlows[i]);
        foreach (var glow in pearlGlows) StampGlow(glow);
        for (int i = 0; i < holes.CurrentCount; i++)
        {
            var glow = holes.Currents[i];
            Stamp(world, new SVec(glow.X, glow.Y), glow.Z, 0.65f * glow.W);
        }
        _lightImage.SetData(_size, _size, false, Image.Format.Rg8, _pixels);
        _light.Update(_lightImage);

        void StampGlow(Vector4 glow) => Stamp(world, new SVec(glow.X, glow.Y), glow.Z, MathF.Sqrt(Math.Clamp(glow.W * 2f, 0f, 1f)));
    }

    void Stamp(PlaneWorld world, SVec at, float radius, float intensity, bool mote = false)
    {
        if (radius <= 0f || intensity < 0.01f || at.X < -radius || at.Y < -radius
            || at.X > world.Map.Size + radius || at.Y > world.Map.Size + radius) return;

        int rays = radius <= 2f ? 12 : PointRays;
        var lo = at;
        var hi = at;
        for (int i = 0; i <= rays; i++)
        {
            float angle = -MathF.PI + (MathF.Tau / rays) * i;
            var direction = new SVec(MathF.Cos(angle), MathF.Sin(angle));
            _stops[i] = world.LineReach(at, direction, radius, out _);
            var edge = at + direction * (_stops[i] + Cell * 1.25f);
            lo = SVec.Min(lo, edge);
            hi = SVec.Max(hi, edge);
        }
        int left = Math.Clamp((int)MathF.Floor(lo.X / Cell), 0, _size - 1);
        int right = Math.Clamp((int)MathF.Ceiling(hi.X / Cell), 0, _size - 1);
        int top = Math.Clamp((int)MathF.Floor(lo.Y / Cell), 0, _size - 1);
        int bottom = Math.Clamp((int)MathF.Ceiling(hi.Y / Cell), 0, _size - 1);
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
            float stop = MathUtil.Lerp(_stops[sector], _stops[sector + 1], blend);
            float edge = 1f - Smooth(stop - 0.17f, stop + Cell, distance);
            float fade = 1f - Smooth(radius * 0.22f, radius, distance);
            int i = (z * _size + x) * 2;
            byte light = ToByte(fade * edge * intensity);
            if (light > _pixels[i]) _pixels[i] = light;
            if (mote && light > _pixels[i + 1]) _pixels[i + 1] = light;
        }
    }

    static byte ToByte(float value) => (byte)Math.Clamp((int)(value * 255f + 0.5f), 0, 255);
    static float Smooth(float from, float to, float at) => MathUtil.Smoothstep((at - from) / (to - from));
}
