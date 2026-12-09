using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Saves;

namespace OctoShoots.Core.Run;

/// <summary>Stable inputs needed to reconstruct a run's habitat layout after the catalog changes.</summary>
public sealed class BiomeRunPlan
{
    public const int CurrentVersion = BiomeLayout.Version;
    public static BiomeRunPlan Legacy { get; } = new() { LayoutVersion = 0 };

    public int LayoutVersion { get; init; }
    public string CatalogRevision { get; init; } = "";
    public string[] SelectedIds { get; init; } = Array.Empty<string>();
    public string CatalogSnapshot { get; init; } = "";
    /// <summary>Runs saved before sky openings were introduced keep their original reef geometry.</summary>
    public bool SkyOpenings { get; init; }
    public bool SecretChambers { get; init; }

    BiomeCatalog? _catalog;

    public static BiomeRunPlan Capture(BiomeCatalog catalog, IReadOnlyList<BiomeDefinition> selected, bool skyOpenings = true, bool secretChambers = true)
    {
        string[] ids = selected.Select(definition => definition.Id).ToArray();
        return new BiomeRunPlan
        {
            LayoutVersion = CurrentVersion,
            CatalogRevision = catalog.Revision,
            SelectedIds = ids,
            CatalogSnapshot = catalog.SnapshotFor(ids),
            SkyOpenings = skyOpenings,
            SecretChambers = secretChambers,
        };
    }

    /// <summary>Rebuild from the saved definitions, independent of the installed catalog.</summary>
    public FiniteReef Rebuild(ulong seed)
    {
        if (LayoutVersion == 0) return FiniteReef.For(seed, skyOpenings: SkyOpenings, secretChambers: SecretChambers);
        if (LayoutVersion != CurrentVersion) throw new SaveException($"Unsupported biome layout version {LayoutVersion}.");
        var catalog = LazyInitializer.EnsureInitialized(ref _catalog, () => BiomeCatalog.FromJson(CatalogSnapshot));
        if (SelectedIds is null || SelectedIds.Length != BiomeLayout.BiomesPerRun
            || SelectedIds.Distinct(StringComparer.Ordinal).Count() != BiomeLayout.BiomesPerRun
            || !SelectedIds.Contains(catalog.Default.Id, StringComparer.Ordinal) || SelectedIds.Any(id => !catalog.TryGet(id, out _)))
            throw new SaveException("The saved biome layout does not match its catalog.");
        return FiniteReef.For(seed, catalog, SelectedIds, skyOpenings: SkyOpenings, secretChambers: SecretChambers);
    }
}
