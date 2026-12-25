using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InkDeep.Core.Items;

/// <summary>All pearls and synergies, loaded from data/items.json.</summary>
public sealed class ItemCatalog
{
    public static readonly string[] KnownPools = { "treasure", "shop", "boss", "crab", "start" };

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    sealed class FileModel
    {
        public int Version { get; set; }
        public List<ItemDef> Items { get; set; } = new();
        public List<SynergyDef> Synergies { get; set; } = new();
    }

    readonly Dictionary<string, ItemDef> _byId;

    ItemCatalog(FileModel model)
    {
        Version = model.Version;
        Items = model.Items;
        Synergies = model.Synergies;
        foreach (var item in Items) item.Pearl = PearlKey.Look(item);
        _byId = Items.ToDictionary(i => i.Id);
        // (Each pearl with each of its modifiers too, by its key: "hammerhead:double_load".)
        foreach (var item in Items)
            foreach (var modifier in item.Modifiers)
            {
                modifier.Of = item;
                _byId.Add(ItemDef.KeyOf(item.Id, modifier), item.With(modifier));
            }
    }

    public int Version { get; }
    public IReadOnlyList<ItemDef> Items { get; }
    public IReadOnlyList<SynergyDef> Synergies { get; }

    public ItemDef this[string id] => _byId.TryGetValue(id, out var item) ? item : throw new KeyNotFoundException($"Unknown item '{id}'");

    public bool Contains(string id) => _byId.ContainsKey(id);

    public bool TryGet(string id, out ItemDef item) => _byId.TryGetValue(id, out item!);

    /// <summary>Parses and validates; throws <see cref="InvalidOperationException"/> listing every problem.</summary>
    public static ItemCatalog FromJson(string json)
    {
        var model = JsonSerializer.Deserialize<FileModel>(json, Json) ?? throw new InvalidOperationException("items.json is empty");
        var problems = Validate(model);
        if (problems.Count > 0) throw new InvalidOperationException("items.json is invalid:\n  " + string.Join("\n  ", problems));
        return new ItemCatalog(model);
    }

    static List<string> Validate(FileModel m)
    {
        var problems = new List<string>();
        var ids = new HashSet<string>();
        foreach (var item in m.Items)
        {
            string who = $"item '{item.Id}'";
            if (string.IsNullOrWhiteSpace(item.Id)) problems.Add("an item has no id");
            else if (!ids.Add(item.Id)) problems.Add($"{who} is defined twice");
            if (string.IsNullOrWhiteSpace(item.Name)) problems.Add($"{who} has no name");
            if (item.Quality is < 0 or > 4) problems.Add($"{who} quality {item.Quality} is outside 0–4");
            if (item.Weight <= 0f) problems.Add($"{who} weight must be positive");
            if (item.Pools.Count == 0) problems.Add($"{who} is in no pool");
            foreach (var pool in item.Pools)
                if (!KnownPools.Contains(pool)) problems.Add($"{who} uses unknown pool '{pool}'");
            if (item.Kind == ItemKind.Active && item.Active is null) problems.Add($"{who} is active but does nothing");
            if (item.Active is { Cost: <= 0f }) problems.Add($"{who} is active but costs nothing");
            if (item.Kind == ItemKind.Passive && item.Active is not null)
                problems.Add($"{who} is passive but defines an active effect");
            if (item.Id.Contains(':')) problems.Add($"{who} has a ':' in its id");
            if (item.Modifiers.Select(q => q.Id).Distinct().Count() < item.Modifiers.Count) problems.Add($"{who} has two modifiers of one id");
            foreach (var modifier in item.Modifiers)
                if (modifier.Id == "" || modifier.Name == "" || modifier.Class == PearlClass.Common || modifier.Boosts.Count == 0)
                    problems.Add($"{who} modifier '{modifier.Id}' needs an id, a name, a class above common and a boost");
            if (!PearlKey.Knows(item.Id)) problems.Add($"{who} has no look (PearlKey)");
        }
        foreach (var s in m.Synergies)
        {
            if (s.Requires.Count < 2) problems.Add($"synergy '{s.Id}' needs at least two items");
            foreach (var r in s.Requires)
                if (!ids.Contains(r)) problems.Add($"synergy '{s.Id}' requires unknown item '{r}'");
        }
        return problems;
    }
}
