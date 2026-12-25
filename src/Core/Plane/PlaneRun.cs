using System.Collections.Generic;
using System.Linq;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>
/// What Clementine carries from room to room through the rift: her HP and the pearls she has collected (and the
/// loadout they add up to). A new run starts empty; going through the gateway keeps it.
/// </summary>
public sealed class PlaneRun
{
    /// <summary>The pearls offered anywhere (a place's pool, a boss's, the crab's), by family.</summary>
    public static readonly string[] InPlay =
    [
        "triple_tentacle", "hammerhead", "double_helix", "sardine_run", "pearl_diver", "mirror_scale", "swordfish_bill",
        "cannonball", "longshot_lens", "mitosis", "pistol_shrimp", "grenade_launcher",
        "deep_lens", "split_beam", "mirror_light", "stern_light", "ghost_light", "afterglow", "burning_glass", "ember_glass",
        "lumen_magnet", "slipstream", "regrowth", "slow_pulse", "thick_mesoglea", "cast_off_light",
        "maelstrom", "bubble_shield", "daybreak", "prism_pearl", "sounding",
    ];

    /// <summary>The active pearl every run starts with (Tide Pulse); never offered.</summary>
    public const string StartingPearl = "tide_pulse";

    /// <summary>Her health counts in light pips (LightPips, docs/proposals/CROSSOVER.md §6): the crossover's runs.</summary>
    public bool Pips { get; set; }

    /// <summary>
    /// The pearls a place offers (CROSSOVER.md §7, pools by place): of those she may be offered and none of
    /// <paramref name="lying"/>, the ones of the place's pool ("treasure" a clam's, "shop", "secret" the plainer
    /// treasures); every one she may be offered if the pool has none left.
    /// </summary>
    public List<string> Offer(string place, IEnumerable<string> lying, PearlClass cls = PearlClass.Common)
    {
        var held = lying.Select(ItemDef.PearlOf).ToHashSet();
        var all = InPlay.Where(id => CanOffer(id, cls) && !held.Contains(id)).ToList();
        if (Catalog is null) return all;
        bool In(string id, System.Func<ItemDef, bool> rule) => Catalog.TryGet(id, out var item) && rule(item);
        var pool = place switch
        {
            // (The Pearl Altar's: any pearl of quality 1 to 3.)
            "altar" => all.Where(id => In(id, i => i.Quality is >= 1 and <= 3)).ToList(),
            "secret" => all.Where(id => In(id, i => i.Pools.Contains("secret") || i.Quality <= 2)).ToList(),
            _ => all.Where(id => In(id, i => i.Pools.Contains(place))).ToList(),
        };
        return pool.Count > 0 ? pool : all;
    }

    /// <summary>A pearl's quality (0–4; 2 if unknown).</summary>
    public int QualityOf(string id) => Catalog is not null && Catalog.TryGet(id, out var item) ? item.Quality : 2;

    public PlaneRun(ItemCatalog? catalog, Tuning tuning)
    {
        Catalog = catalog;
        Tuning = tuning;
        Rebuild();
        Hp = MaxHp;
    }

    public ItemCatalog? Catalog { get; }
    public Tuning Tuning { get; }
    public List<string> Items { get; } = new();
    public Loadout Loadout { get; private set; } = null!;
    public float Hp { get; set; }
    /// <summary>Small shells, the currency: picked up in places and from every mob, spent in shops.</summary>
    public int Shells { get; set; }
    /// <summary>Her light bombs (PlaneLightBombs.cs): three to start each dive, more from shops.</summary>
    public int LightBombs { get; set; } = LightBombTuning.Start;
    public LevelId Level { get; set; } = LevelId.FirstRun;

    public float MaxHp => (Loadout.Stats.MaxHp + ExtraHp) * System.MathF.Pow(1f - CrabTuning.Cut, ArmCuts);

    /// <summary>What her biology pearls make of her body (kept until her loadout changes).</summary>
    public BodySheet Body
    {
        get
        {
            if (_body is null || !ReferenceEquals(_bodyOf, Loadout)) (_body, _bodyOf) = (BodySheet.Of(Loadout), Loadout);
            return _body;
        }
    }

    [System.NonSerialized] BodySheet? _body;
    [System.NonSerialized] Loadout? _bodyOf;

    /// <summary>The lumens she can carry (Stat.LumenCarry: 2, and half a lumen more a level at the well; Lumen Magnet's price off it).</summary>
    public float Carry => Loadout.Stats[Stat.LumenCarry] + Body.Carry;

    /// <summary>(0.348.0) How far past her body lumens' particles drift to her (Stat.LumenMagnet, raised at the well; and her Lumen Magnet's).</summary>
    public float Magnet => Loadout.Stats[Stat.LumenMagnet] + Body.Magnet;

    /// <summary>
    /// Her light's energy (PlaneSpecks.cs): the light specks she has gathered and not yet spent, a float (a speck may be
    /// worth more or less than one).
    /// </summary>
    public float Energy { get; set; }

    /// <summary>The lumens she has gathered this dive, never spent: her light's tier (PlaneLightTiers.cs).</summary>
    public float Gathered { get; set; }

    /// <summary>The lumens she has banked at the springs this dive (PlaneLumenBank.cs): saved to her jelly as she dives on or dies.</summary>
    public float Banked { get; set; }

    /// <summary>(0.427.0) Where her light came from and went, this dive (PlaneLightLedger.cs).</summary>
    public LightLedger Light { get; set; } = new();

    /// <summary>Her jelly's stat levels bought at the well (WellTuning.Stats ids): set before a dive, for good.</summary>
    public Dictionary<string, int> Levels { get; } = new();

    /// <summary>What she has grown with it, by characteristic (PlaneGrowth.cs): the energy laid on each, for good.</summary>
    public Dictionary<GrowthStat, float> Growth { get; } = new();

    /// <summary>The energy laid on one characteristic (0 none).</summary>
    public float Grown(GrowthStat stat) => Growth.GetValueOrDefault(stat);

    /// <summary>
    /// Lays energy on her characteristics for good (the upgrade drawer's Mutate): each amount added to what is laid on it,
    /// their sum taken from her energy. False (nothing changes): more than she has, or a negative amount.
    /// </summary>
    public bool Grow(IReadOnlyDictionary<GrowthStat, float> amounts)
    {
        float total = 0f;
        foreach (var (_, a) in amounts)
        {
            if (a < 0f) return false;
            total += a;
        }
        if (total <= 0f || total > Energy + 1e-4f) return false;
        foreach (var (stat, a) in amounts)
            if (a > 0f) Growth[stat] = Grown(stat) + a;
        Energy = System.MathF.Max(0f, Energy - total);
        float before = MaxHp;
        Rebuild();
        // (More health grown: the new room comes filled.)
        if (MaxHp > before) Hp += MaxHp - before;
        Hp = System.MathF.Min(Hp, MaxHp);
        return true;
    }

    /// <summary>Health beyond her loadout's for the run (the Spare Bell's pip).</summary>
    public float ExtraHp { get; set; }

    /// <summary>Her beam's reach for the run, × (the Oil Lamp's, Treasures.LampReach; 1 without it).</summary>
    public float BeamReach { get; set; } = 1f;

    /// <summary>The treasures (data/treasures.json), and those she has found (the jelly's, and any found this run).</summary>
    public InkDeep.Core.Items.TreasureCatalog? TreasureCatalog { get; set; }
    public HashSet<string> Treasures { get; } = new();

    /// <summary>The run's first template level is still to be made: its start holds the treasures she has (PlaneWorld.PlaceStartCave).</summary>
    public bool StartCave { get; set; }

    /// <summary>
    /// A new run starts with her treasures (CROSSOVER.md §5.2): these found, the start cave waiting, the Spare Bell's
    /// pip of extra capacity hers. She starts with half a lumen.
    /// </summary>
    public void BeginWithTreasures(IEnumerable<string> found, bool startCave = true)
    {
        Treasures.UnionWith(found);
        StartCave = startCave;
        ExtraHp = Treasures.Contains(InkDeep.Core.Items.Treasures.SpareBell) ? InkDeep.Core.Items.Treasures.BellHalves * LightPips.Half : 0f;
        BeamReach = Treasures.Contains(InkDeep.Core.Items.Treasures.OilLamp) ? InkDeep.Core.Items.Treasures.LampReach : 1f;
        Hp = System.MathF.Min(MaxHp, LumenTuning.Start * LumenTuning.Hp);
    }

    /// <summary>The deals she has struck: each cut a share of her max HP off for the rest of the run.</summary>
    public int ArmCuts { get; set; }

    /// <summary>Whether a deal would leave her enough.</summary>
    public bool CanBeCut => MaxHp * (1f - CrabTuning.Cut) >= CrabTuning.LeastMaxHp;

    /// <summary>A deal's price, taken.</summary>
    public void TakeCut() => ArmCuts++;

    /// <summary>The active pearl she carries (the last one taken; one at a time), used with F.</summary>
    public ItemDef? Active => Loadout.Active;

    public void Add(string itemId)
    {
        var after = Taking(itemId);
        Items.Clear();
        Items.AddRange(after);
        Rebuild();
    }

    /// <summary>
    /// The pearls she would hold with this one taken: another copy takes the place of hers, unless hers is the better one,
    /// and a new active pearl the old one's (she carries one at a time).
    /// </summary>
    public List<string> Taking(string itemId)
    {
        var held = Items.ToList();
        ItemDef? item = null;
        Catalog?.TryGet(itemId, out item);
        if (item is not null)
        {
            if (held.Exists(id => ItemDef.PearlOf(id) == item.Id && ClassOf(id) > item.Class)) return held;
            held.RemoveAll(id => ItemDef.PearlOf(id) == item.Id);
            if (item.Kind == ItemKind.Active)
                held.RemoveAll(id => Catalog!.TryGet(id, out var other) && other.Kind == ItemKind.Active);
        }
        held.Add(itemId);
        return held;
    }

    /// <summary>A pearl's class (Common if unknown).</summary>
    public PearlClass ClassOf(string itemId) => Catalog is not null && Catalog.TryGet(itemId, out var item) ? item.Class : PearlClass.Common;

    /// <summary>Debug: takes a pearl away again (every copy; named without a modifier, whatever theirs). Her HP stays within the new maximum.</summary>
    public bool Remove(string itemId)
    {
        if (Items.RemoveAll(id => id == itemId || ItemDef.PearlOf(id) == itemId) == 0) return false;
        Rebuild();
        Hp = System.MathF.Min(Hp, MaxHp);
        return true;
    }

    /// <summary>Rebuilds the loadout after what she grew was set from outside (a resumed save).</summary>
    public void Refresh() => Rebuild();

    void Rebuild() => Loadout = LoadoutOf(Items);

    /// <summary>The loadout these pearls would make, with what she has grown.</summary>
    public Loadout LoadoutOf(IReadOnlyList<string> pearls) => Loadout.Build(Catalog, pearls, Tuning,
        // (What she has grown with her light's energy: her health, her swim and her dash, PlaneGrowth.cs.)
        GrowthTuning.Mods(this).Concat(WellTuning.Mods(Levels)));

    /// <summary>
    /// The achievements earned (the profile's, shared: one earned mid-run unlocks its pearl from then on). Locked pearls
    /// are never offered.
    /// </summary>
    public ISet<string> Unlocked { get; set; } = new HashSet<string>();

    /// <summary>
    /// A pearl a room may hold: one the catalog knows, unlocked, and not held yet in this class or a higher one
    /// (docs/PEARLS.md).
    /// </summary>
    public bool CanOffer(string itemId, PearlClass cls = PearlClass.Common) => OfferWeight(itemId, cls) > 0f;

    /// <summary>
    /// A pearl found (docs/PEARLS.md, "Classes"): its class by her luck, then which pearl of those a place offers in that
    /// class, then its modifier. The class and the modifier roll apart from <paramref name="rng"/>, so the level's own
    /// rolls stay as they were. Null: the place has none to offer.
    /// </summary>
    public string? Draw(Rng rng, System.Func<PearlClass, List<string>> offer, float extraLuck = 0f, PearlClass least = PearlClass.Common)
    {
        var fate = rng.Fork("pearl class");
        var cls = LuckTuning.ClassOf(fate.NextFloat(), Loadout.Stats.Luck + extraLuck);
        if (cls < least) cls = least;
        var pool = offer(cls);
        if (pool.Count == 0) return null;
        string id = Pick(pool, rng, cls);
        var modifiers = Catalog is not null && Catalog.TryGet(id, out var item) ? item.Modifiers.Where(m => m.Class == cls).ToList() : new();
        return modifiers.Count > 0 ? ItemDef.KeyOf(id, modifiers[fate.Int(modifiers.Count)]) : id;
    }

    /// <summary>
    /// Picks one pearl to offer from a list, by offer weight: a better one of a pearl she holds is less likely. (With every
    /// weight equal it is a plain uniform pick, as before.)
    /// </summary>
    public string Pick(IReadOnlyList<string> offer, Rng rng, PearlClass cls = PearlClass.Common)
    {
        var weights = offer.Select(id => OfferWeight(id, cls)).ToList();
        if (weights.All(w => w == weights[0])) return offer[rng.Int(offer.Count)];
        float roll = rng.NextFloat() * weights.Sum();
        for (int i = 0; i < offer.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0f) return offer[i];
        }
        return offer[^1];
    }

    /// <summary>
    /// How likely a pearl is to be offered in a class: its weight, lower if she holds one of a lower class, doubled if it
    /// goes on a build of three she has begun, 0 if it may not be.
    /// </summary>
    public float OfferWeight(string itemId, PearlClass cls = PearlClass.Common) =>
        itemId != StartingPearl && Catalog is not null && Catalog.TryGet(itemId, out var item) && ItemPools.IsUnlocked(item, Unlocked)
            ? ItemPools.WeightFor(item, Holds(itemId), Items.All(id => ItemDef.PearlOf(id) != itemId || ClassOf(id) < cls)) * (GoesOn(itemId) ? ItemPools.BuildWeight : 1f) : 0f;

    bool Holds(string pearl) => Items.Exists(id => ItemDef.PearlOf(id) == pearl);

    /// <summary>
    /// She has not this pearl, but has another of a build of three it belongs to, and may still make it (the starting pearl
    /// is never offered: given up, its build is out of reach).
    /// </summary>
    bool GoesOn(string pearl) => !Holds(pearl) && Catalog!.Synergies.Any(s => s.Requires.Count == 3 && s.Requires.Contains(pearl)
        && s.Requires.Any(Holds) && (!s.Requires.Contains(StartingPearl) || Holds(StartingPearl)));

}
