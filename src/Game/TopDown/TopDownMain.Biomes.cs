using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;
using OctoShoots.Game.Fx;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class TopDownMain
{
    const int BiomeWidth = (FiniteReef.MaxCellX - FiniteReef.MinCellX) / 2 + 1;
    const int BiomeHeight = (FiniteReef.MaxCellZ - FiniteReef.MinCellZ) / 2 + 1;
    const int BiomeDepth = FiniteReef.MaxSampleDepth - FiniteReef.MinSampleDepth + 1;
    const float BiomeSpacing = 2f * ReefField.Cell;

    // Texels live in sea coordinates. The renderer moves the offset with the streamer's origin and dive sweep.
    static readonly Vector3 BiomeScale = new(1f / (BiomeWidth * BiomeSpacing),
        1f / (BiomeHeight * BiomeSpacing), 1f / (BiomeDepth * ReefField.VerticalCell));

    BiomeLayout? _drawnBiomeLayout;
    Task<BiomeField>? _biomeFieldJob;
    ImageTexture3D? _biomeRock, _biomeWater;
    Vector3? _biomeTextureOffset;
    BiomeDefinition? _namedBiome, _nextBiomeName;
    float _nextBiomeAge;

    sealed record BiomeField(byte[][] Rock, byte[][] Water);
    readonly record struct BiomePaint(Vector4 Rock, Vector4 Water);

    static BiomeField SampleBiomeField(BiomeLayout layout)
    {
        var profiles = new Dictionary<string, BiomePaint>(StringComparer.Ordinal);
        foreach (var biome in layout.Definitions) profiles.Add(biome.Id, PaintOf(biome, biome.Id == layout.Starting.Id));
        var finale = new BiomePaint(Hue(ReefLook.Of(Crossover.FinalReef).Grade, layout.Starting.Look.Haze),
            Hue(ReefLook.Of(Crossover.FinalReef).WaterDeep, layout.Starting.Look.Silt));
        var rock = new byte[BiomeDepth][];
        var water = new byte[BiomeDepth][];
        for (int slice = 0; slice < BiomeDepth; slice++)
        {
            rock[slice] = new byte[BiomeWidth * BiomeHeight * 4];
            water[slice] = new byte[rock[slice].Length];
            float band = (FiniteReef.MinSampleDepth + slice) / (float)ReefField.Steps;
            float bedrock = Mathf.SmoothStep(0f, 1f, band - (Crossover.FinalDepth - 1f));
            for (int z = 0; z < BiomeHeight; z++)
            for (int x = 0; x < BiomeWidth; x++)
            {
                var at = new SVec(FiniteReef.MinCellX + 2 * x, FiniteReef.MinCellZ + 2 * z) * ReefField.Cell;
                var blend = layout.At(at, band);
                var a = profiles[blend.First.Id];
                var b = profiles[blend.Second.Id];
                int pixel = 4 * (z * BiomeWidth + x);
                Store(rock[slice], pixel, a.Rock.Lerp(b.Rock, blend.SecondWeight).Lerp(finale.Rock, bedrock));
                Store(water[slice], pixel, a.Water.Lerp(b.Water, blend.SecondWeight).Lerp(finale.Water, bedrock));
            }
        }
        return new BiomeField(rock, water);

        static BiomePaint PaintOf(BiomeDefinition biome, bool starting)
        {
            var profile = biome.Look;
            var rock = new Color(profile.Rock).Lerp(new Color(profile.Accent), 0.26f);
            var water = new Color(profile.Water);
            if (starting && biome.LegacyProfile == Biome.SunlitReef)
                rock = water = ReefLook.ForBiome(biome.LegacyProfile, 1).Grade;
            return new BiomePaint(Hue(rock, profile.Haze), Hue(water, profile.Silt));
        }

        static Vector4 Hue(Color color, float a)
        {
            float bright = Math.Max(0.001f, Math.Max(color.R, Math.Max(color.G, color.B)));
            return new Vector4(color.R / bright, color.G / bright, color.B / bright, a * 0.5f);
        }

        static void Store(byte[] image, int pixel, Vector4 value)
        {
            for (int i = 0; i < 4; i++) image[pixel + i] = (byte)Math.Clamp(MathF.Round(value[i] * 255f), 0f, 255f);
        }
    }

    void EnterBiomeVisuals(BiomeLayout? layout)
    {
        if (ReferenceEquals(_drawnBiomeLayout, layout)) return;
        ReleaseBiomeVisuals();
        _drawnBiomeLayout = layout;
        if (layout is not null && DisplayServer.GetName() != "headless")
            _biomeFieldJob = Task.Run(() => SampleBiomeField(layout));
    }

    void SyncBiomeVisuals(float descent)
    {
        if (_drawnBiomeLayout is null || Sea is not { } sea) return;
        if (_biomeFieldJob is { IsCompleted: true } job)
        {
            _biomeFieldJob = null;
            if (!job.IsCompletedSuccessfully)
            {
                if (job.Exception is { } problem) GD.PushError(problem.ToString());
                return;
            }
            _biomeRock = UploadBiomeTexture(job.Result.Rock);
            _biomeWater = UploadBiomeTexture(job.Result.Water);
            if (_biomeRock is null || _biomeWater is null) return;
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_rock"), _biomeRock);
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_water"), _biomeWater);
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_scale"), BiomeScale);
            var baseline = _drawnBiomeLayout.Starting.Look;
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_baseline"), new Vector2(baseline.Haze, baseline.Silt));
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_on"), 1f);
        }
        if (_biomeRock is null || _biomeWater is null) return;
        float plane = _level.Position.Y + LevelMap.SwimBand;
        var offset = new Vector3(
            _seaW.X - FiniteReef.MinCellX * ReefField.Cell + BiomeSpacing / 2f,
            _seaW.Y - FiniteReef.MinCellZ * ReefField.Cell + BiomeSpacing / 2f,
            sea.Slice * ReefField.Band + descent + plane - FiniteReef.MinSampleDepth * ReefField.VerticalCell + ReefField.VerticalCell / 2f);
        if (_biomeTextureOffset == offset) return;
        _biomeTextureOffset = offset;
        RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_offset"), offset * BiomeScale);
    }

    static ImageTexture3D? UploadBiomeTexture(byte[][] planes)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (var pixels in planes)
            images.Add(Image.CreateFromData(BiomeWidth, BiomeHeight, false, Image.Format.Rgba8, pixels));
        var texture = new ImageTexture3D();
        var result = texture.Create(Image.Format.Rgba8, BiomeWidth, BiomeHeight, BiomeDepth, false, images);
        foreach (var image in images) image.Dispose();
        if (result == Error.Ok) return texture;
        GD.PushError($"Could not upload the biome volume texture ({result}).");
        texture.Dispose();
        return null;
    }

    void ReleaseBiomeVisuals()
    {
        if (_biomeRock is not null && _biomeWater is not null)
        {
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_on"), 0f);
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_rock"), default(Variant));
            RenderingServer.GlobalShaderParameterSet(SN.Of("reef_biome_water"), default(Variant));
        }
        _biomeRock?.Dispose();
        _biomeWater?.Dispose();
        _biomeRock = _biomeWater = null;
        _biomeTextureOffset = null;
        _biomeFieldJob = null;
        _drawnBiomeLayout = null;
        _namedBiome = _nextBiomeName = null;
        _nextBiomeAge = 0f;
    }

    string CurrentBiomeName(SVec player, float dt)
    {
        if (_map.FinalArena || Sea is not { Finite: { } reef } sea) return DiveForecast.Destination(_id);
        if (reef.BiomeBlendAt(player, sea.Slice) is not { } blend) return Biomes.Name(sea.BiomeAt(player));
        var dominant = blend.Dominant;
        _namedBiome ??= dominant;
        float share = Math.Max(blend.SecondWeight, 1f - blend.SecondWeight);
        if (dominant.Id == _namedBiome.Id || share < 0.60f)
        {
            _nextBiomeName = null;
            _nextBiomeAge = 0f;
        }
        else
        {
            if (dominant.Id != _nextBiomeName?.Id)
            {
                _nextBiomeName = dominant;
                _nextBiomeAge = 0f;
            }
            _nextBiomeAge += Math.Min(dt, 0.1f);
            if (_nextBiomeAge >= 0.35f) _namedBiome = dominant;
        }
        return _namedBiome.Name;
    }
}
