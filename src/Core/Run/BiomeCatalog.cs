using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using OctoShoots.Core.Plane;

namespace OctoShoots.Core.Run;

public enum BiomeDecoration { CoralFans, KelpCanopy, ShipTimbers, RuinPillars, AbyssChimneys, ShellBanks, SporeCaps, Coins }
public enum BiomeLandmarkKind { CanopyNursery, SalvageHold, DrownedOrrery, BeaconWell, SunkenTreasury, SporeNursery }

public sealed record BiomeWeighted<T>(T Kind, float Weight) where T : struct, Enum;
public sealed record BiomeVisual(string Water, string Rock, string Accent, float Haze, float Silt);
public sealed record BiomeRules(float AmbientFishScale, float CannonChance);
public sealed record BiomeLandmarkDefinition(BiomeLandmarkKind Kind, string Name, LightHue Band, float Sensitivity,
    float HoldSeconds, float Radius, int Shells);

/// <summary>Stable data for a habitat. The legacy profile supplies compatible assets and physics defaults.</summary>
public sealed record BiomeDefinition(string Id, string Name, Biome LegacyProfile, float Weight, float MinShare,
    float MaxShare, float PreferredDepth, IReadOnlyList<string> Neighbors, BiomeVisual Look, BiomeRules Rules,
    IReadOnlyList<BiomeWeighted<MurkKind>> Mobs, IReadOnlyList<BiomeWeighted<FaunaKind>> Fauna,
    IReadOnlyList<BiomeWeighted<FloraKind>> Plants, IReadOnlyList<BiomeWeighted<BiomeDecoration>> Decoration,
    IReadOnlyList<BiomeLandmarkDefinition> Landmarks);

public sealed class BiomeCatalog
{
    const int Format = 1;
    const int RunSize = 5;
    sealed record Document(int Version, string DefaultBiome, IReadOnlyList<BiomeDefinition> Definitions);

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    static readonly Lazy<BiomeCatalog> Embedded = new(() =>
    {
        using var resource = typeof(BiomeCatalog).Assembly.GetManifestResourceStream("OctoShoots.Core.biomes.json")
            ?? throw new InvalidOperationException("The built-in biome catalog is missing.");
        using var reader = new StreamReader(resource);
        return FromJson(reader.ReadToEnd());
    });

    readonly Dictionary<string, BiomeDefinition> _byId;

    BiomeCatalog(Document source)
    {
        Definitions = Array.AsReadOnly(source.Definitions.Select(Freeze).OrderBy(d => d.Id, StringComparer.Ordinal).ToArray());
        _byId = Definitions.ToDictionary(d => d.Id, StringComparer.Ordinal);
        Default = Get(source.DefaultBiome);
        Revision = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new Document(Format, Default.Id, Definitions), Json))).ToLowerInvariant();
    }

    public static BiomeCatalog BuiltIn => Embedded.Value;
    public string Revision { get; }
    public BiomeDefinition Default { get; }
    public IReadOnlyList<BiomeDefinition> Definitions { get; }

    public BiomeDefinition Get(string id) => _byId[id];
    public bool TryGet(string id, out BiomeDefinition biome) => _byId.TryGetValue(id, out biome!);
    public bool CanTouch(string a, string b) => a == b || _byId.TryGetValue(a, out var first) && first.Neighbors.Contains(b);

    internal static T Pick<T>(IReadOnlyList<BiomeWeighted<T>> pool, float roll) where T : struct, Enum
    {
        float total = 0f;
        foreach (var item in pool) total += item.Weight;
        float left = Math.Clamp(roll, 0f, 1f) * total;
        foreach (var item in pool)
        {
            left -= item.Weight;
            if (left < 0f) return item.Kind;
        }
        return pool[^1].Kind;
    }

    public static BiomeCatalog FromJson(string json)
    {
        try
        {
            var source = JsonSerializer.Deserialize<Document>(json, Json) ?? throw Invalid("The biome catalog is empty.");
            Validate(source);
            return new BiomeCatalog(source);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid biome catalog at {error.Path}: {error.Message}", error);
        }
    }

    /// <summary>The selected definitions, with out-of-run neighbors discarded, for pinning to a saved run.</summary>
    public string SnapshotFor(IEnumerable<string> selected)
    {
        var ids = selected.ToHashSet(StringComparer.Ordinal);
        if (ids.Count != RunSize || !ids.Contains(Default.Id))
            throw new ArgumentException("A saved biome selection must contain the starting biome and four others.", nameof(selected));
        var definitions = ids.Order(StringComparer.Ordinal).Select(Get)
            .Select(d => d with { Neighbors = d.Neighbors.Where(ids.Contains).ToArray() }).ToArray();
        return JsonSerializer.Serialize(new Document(Format, Default.Id, definitions), Json);
    }

    static BiomeDefinition Freeze(BiomeDefinition d) => d with
    {
        Neighbors = Array.AsReadOnly(d.Neighbors.Order(StringComparer.Ordinal).ToArray()),
        Mobs = Array.AsReadOnly(d.Mobs.ToArray()),
        Fauna = Array.AsReadOnly(d.Fauna.ToArray()),
        Plants = Array.AsReadOnly(d.Plants.ToArray()),
        Decoration = Array.AsReadOnly(d.Decoration.ToArray()),
        Landmarks = Array.AsReadOnly(d.Landmarks.ToArray()),
    };

    static void Validate(Document source)
    {
        if (source.Version != Format) throw Invalid($"Unsupported biome catalog format {source.Version}.");
        if (source.Definitions is null || source.Definitions.Count < RunSize)
            throw Invalid("A biome catalog needs at least five definitions.");
        var byId = new Dictionary<string, BiomeDefinition>(StringComparer.Ordinal);
        foreach (var biome in source.Definitions)
        {
            if (biome is null || !ValidId(biome.Id) || string.IsNullOrWhiteSpace(biome.Name))
                throw Invalid("Each biome needs a lower-case stable ID and a display name.");
            if (!byId.TryAdd(biome.Id, biome)) throw Invalid($"Duplicate biome ID '{biome.Id}'.");
            if (!InRange(biome.MinShare, 0.02f, 0.8f) || !InRange(biome.MaxShare, biome.MinShare, 1f)
                || !InRange(biome.Weight, 0.001f, 100f) || !InRange(biome.PreferredDepth, 1f, 10f))
                throw Invalid($"Biome '{biome.Id}' has invalid area, selection weight, or depth.");
            if (biome.Look is not { } look || !ValidColor(look.Water) || !ValidColor(look.Rock) || !ValidColor(look.Accent)
                || !InRange(look.Haze, 0f, 2f) || !InRange(look.Silt, 0f, 2f))
                throw Invalid($"Biome '{biome.Id}' has invalid visual parameters.");
            if (biome.Rules is not { } rules || !InRange(rules.AmbientFishScale, 0f, 2f)
                || !InRange(rules.CannonChance, 0f, 1f))
                throw Invalid($"Biome '{biome.Id}' has invalid rules.");
            if (!ValidPool(biome.Mobs) || !ValidPool(biome.Fauna) || !ValidPool(biome.Plants) || !ValidPool(biome.Decoration))
                throw Invalid($"Biome '{biome.Id}' has an invalid weighted pool.");
            if (biome.Landmarks is null || biome.Landmarks.Count > 8 || biome.Landmarks.Any(m => m is null
                || string.IsNullOrWhiteSpace(m.Name) || m.Band is not (LightHue.Red or LightHue.Green or LightHue.Blue)
                || !InRange(m.Sensitivity, 0.05f, 1f) || !InRange(m.HoldSeconds, 0.5f, 8f)
                || !InRange(m.Radius, 1f, 5f) || m.Shells is < 0 or > 40))
                throw Invalid($"Biome '{biome.Id}' has an invalid landmark.");
        }
        if (source.DefaultBiome is null || !byId.ContainsKey(source.DefaultBiome))
            throw Invalid("The default biome is missing.");
        foreach (var biome in byId.Values)
        {
            if (biome.Neighbors is null || biome.Neighbors.Distinct(StringComparer.Ordinal).Count() != biome.Neighbors.Count)
                throw Invalid($"Biome '{biome.Id}' has missing or repeated neighbors.");
            foreach (string neighbor in biome.Neighbors)
                if (neighbor is null || neighbor == biome.Id || !byId.TryGetValue(neighbor, out var other)
                    || other.Neighbors is null || !other.Neighbors.Contains(biome.Id))
                    throw Invalid($"Biome '{biome.Id}' has an unknown or one-way neighbor '{neighbor}'.");
        }

        var reached = new HashSet<string>(StringComparer.Ordinal) { source.DefaultBiome };
        var frontier = new Queue<string>(reached);
        while (frontier.Count != 0 && reached.Count < RunSize)
            foreach (string neighbor in byId[frontier.Dequeue()].Neighbors)
                if (reached.Add(neighbor)) frontier.Enqueue(neighbor);
        if (reached.Count < RunSize)
            throw Invalid($"Biome '{source.DefaultBiome}' cannot reach four other compatible biomes.");
    }

    static bool ValidId(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 64
        && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
    static bool ValidColor(string? color) => color is { Length: 7 } && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit);
    static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
    static bool ValidPool<T>(IReadOnlyList<BiomeWeighted<T>> pool) where T : struct, Enum =>
        pool is not null && pool.Count <= 32 && pool.All(w => w is not null && InRange(w.Weight, 0.001f, 100f))
        && pool.Select(w => w.Kind).Distinct().Count() == pool.Count;
    static InvalidDataException Invalid(string message) => new(message);
}
