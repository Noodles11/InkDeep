using System;
using System.Linq;
using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Run;
using SVec = System.Numerics.Vector2;

namespace OctoShoots.Game.TopDown;

public partial class TopDownMain
{
    static readonly Lazy<BiomeCatalog> ReefBiomeCatalog = new(LoadReefBiomeCatalog);
    BiomeRunPlan? _requestedBiomePlan;
    BiomeRunPlan? _recordedBiomePlan;
    BiomeLayout? _recordedLayout;
    BiomeLandmarkView _biomeLandmarks = null!;
    bool _dbgBiomeSite;

    static BiomeCatalog LoadReefBiomeCatalog()
    {
        const string path = "res://data/biomes.json";
        if (FileAccess.FileExists(path))
        {
            try
            {
                var authored = BiomeCatalog.FromJson(FileAccess.GetFileAsString(path));
                return authored.Revision == BiomeCatalog.BuiltIn.Revision ? BiomeCatalog.BuiltIn : authored;
            }
            catch (System.IO.InvalidDataException error)
            {
                GD.PushWarning($"The biome catalog could not be loaded. {error.Message} Using the built-in catalog.");
            }
        }
        return BiomeCatalog.BuiltIn;
    }

    static FiniteReef NewBiomeReef(ulong seed)
    {
        var catalog = ReefBiomeCatalog.Value;
        try { return FiniteReef.For(seed, catalog); }
        catch (InvalidOperationException error) when (!ReferenceEquals(catalog, BiomeCatalog.BuiltIn))
        {
            GD.PushWarning($"{error.Message} Using the built-in catalog for this dive.");
            return FiniteReef.For(seed, BiomeCatalog.BuiltIn);
        }
    }

    BiomeRunPlan? RecordBiomePlan()
    {
        if (Sea?.Finite is not { Layout: { } layout, Catalog: { } catalog } reef) return null;
        if (_requestedBiomePlan is { LayoutVersion: BiomeRunPlan.CurrentVersion } saved) return saved;
        if (!ReferenceEquals(layout, _recordedLayout))
        {
            _recordedBiomePlan = BiomeRunPlan.Capture(catalog, layout.Definitions, reef.HasPlannedSky, reef.HasSecretChambers);
            _recordedLayout = layout;
        }
        return _recordedBiomePlan;
    }

    void ResetBiomePlan()
    {
        _finiteReef = true;
        _requestedBiomePlan = null;
        _recordedBiomePlan = null;
        _recordedLayout = null;
    }

    SVec? BiomeSiteArrival(string? kind = null)
    {
        if (Sea is not { Finite: { } reef } sea || reef.BiomeLandmarks(sea.Slice).Where(site => kind is null
                || site.Definition.Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase)).ToList() is not { Count: > 0 } sites)
            return null;
        var target = sites.MinBy(site => SVec.DistanceSquared(site.At, _world.Player.Position + _seaW)).At;
        var corner = WindowFor(target);
        if (corner != _seaW) ShiftSea(corner - _seaW);
        var local = target - _seaW;
        for (int i = 0; i < 8; i++)
        {
            float angle = MathF.PI * 0.5f + i * MathF.Tau / 8f;
            var player = local + new SVec(MathF.Cos(angle), MathF.Sin(angle)) * 2.5f;
            if (_world.Clear(player, _world.Radius) && _world.LineOfSight(player, local)) return player;
        }
        return local;
    }
}
