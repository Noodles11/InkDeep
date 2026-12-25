using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using InkDeep.Core.Gen.TopDown;
using InkDeep.Core.Items;
using InkDeep.Core.Run;

namespace InkDeep.Core.Plane;

/// <summary>Placeholder numbers for shells (the currency) and the shop. Provisional, like the rest of plane combat.</summary>
public static class PlaneEconomyTuning
{
    /// <summary>Shells are picked up within this distance of her edge, and drift toward her from a little farther.</summary>
    public const float ShellReach = 0.6f, ShellMagnet = 2.5f, ShellMagnetSpeed = 9f;
    /// <summary>Pirate's Doubloon: shell caches hold this many times as many shells.</summary>
    public const float RichCaches = 1.5f;
    /// <summary>Remora Sucker: shells drift to her from this far instead.</summary>
    public const float RemoraMagnet = 7.5f;
    /// <summary>Shell caches at places: the item cache and secret rooms (inclusive ranges).</summary>
    public const int CacheMin = 6, CacheMax = 9, SecretMin = 8, SecretMax = 12;
    /// <summary>How often a secret room holds a pearl instead of its shells.</summary>
    public const float SecretPearl = 0.1f;
    /// <summary>The shop: at most one pearl (offered this often). It sells no healing (0.256.0).</summary>
    public const int PearlPrice = 100;
    public const float PearlOffered = 0.5f;
    /// <summary>A template level's shop prices a pearl by its quality (0–4): 50 to 150 shells.</summary>
    public static int PriceOf(int quality) => 50 + 25 * Math.Clamp(quality, 0, 4);
    /// <summary>A Rare pearl costs 1.4 times a Common one, a Legendary twice (140 and 200 shells on the reef).</summary>
    public static int PriceIn(PearlClass cls, int common) => cls switch { PearlClass.Legendary => common * 2, PearlClass.Rare => common * 7 / 5, _ => common };
    /// <summary>The shop's stand slots, left to right: the pearl and her light bombs (0.247.0; the heart gone, 0.256.0).</summary>
    public const int PearlSlot = 0, BombSlot = 1, Slots = 2;
    /// <summary>How far a reef shop's crystals stand from its middle (m), by the wall of its chamber (5–6 m round).</summary>
    public const float ShopCrystalOut = 4.2f;
    /// <summary>A reef shop's crystals' colours (linear RGB): four of these, never twice.</summary>
    public static readonly Vector3[] ShopCrystalColours =
    [
        new(1f, 0.18f, 0.32f), new(1f, 0.55f, 0.08f), new(0.2f, 1f, 0.35f), new(0.1f, 0.85f, 1f),
        new(0.25f, 0.4f, 1f), new(0.62f, 0.25f, 1f), new(1f, 0.25f, 0.85f), new(0.75f, 1f, 0.15f),
    ];
    /// <summary>A stand sells when she touches it.</summary>
    public const float StandReach = 0.7f;
}

/// <summary>A shell lying on the seabed (or just dropped by a mob, still drifting).</summary>
public sealed class PlaneShell
{
    public Vector2 Position;
    public Vector2 Velocity;
    /// <summary>Which shell, and what it is worth (ShellWorth): a cowrie, 1, unless rolled.</summary>
    public ShellKind Kind;
    public int Value = 1;
    public bool Taken;
}

/// <summary>A stand's kind: a pearl or a top-up for shells, a Crab Deal's pearl, a light shrine's pearl for her light, a pack of light bombs.</summary>
public enum StandKind { Pearl, Deal, Shrine, LightBombs }

/// <summary>Something for sale in the shop: touch it with enough shells to buy it.</summary>
public sealed class ShopStand
{
    public StandKind Kind;
    public string ItemId = "";
    public int Price;
    public Vector2 Position;
    public bool Sold;
    /// <summary>A deal's: how long she has stayed at it.</summary>
    public float Hold;
}

/// <summary>What happened in the room, for the splash screen after the rift.</summary>
public sealed class PlaneStats
{
    public int MobsDefeated;
    public int ShellsCollected;
    public int ShellsSpent;
    public int PearlsFound;
    public float DamageTaken;
    public int BossesFreed;
    public int LeaksSealed;
    /// <summary>Freed light (murklings' cores) she has taken.</summary>
    public int CoresTaken;
}

public sealed partial class PlaneWorld
{
    public List<PlaneShell> Shells { get; } = new();
    public List<ShopStand> Stands { get; } = new();
    public PlaneStats Stats { get; } = new();

    readonly Rng _drops;
    /// <summary>The stand she was turned away from (too few shells), so she is told once per approach.</summary>
    int _denied = -1;

    /// <summary>Whether a level's secret room (by its place's index) holds a pearl instead of shells: its own roll.</summary>
    public static bool SecretHoldsPearl(ulong seed, int depth, int level, int attempt, int poi) =>
        new Rng(SecretSeed(seed, depth, level, attempt, poi)).NextFloat() < PlaneEconomyTuning.SecretPearl;

    static ulong SecretSeed(ulong seed, int depth, int level, int attempt, int poi) =>
        seed ^ 0x5EC2E7UL ^ ((ulong)level << 20) ^ ((ulong)depth << 28) ^ ((ulong)attempt << 40) ^ ((ulong)poi << 52);

    /// <summary>
    /// Shell caches at the item cache and secret rooms, scattered round each place's middle. A secret room now and then
    /// (SecretPearl) holds a pearl in its middle instead: one she lacks, or another copy of a non-unique one.
    /// </summary>
    void PlaceShells()
    {
        for (int pi = 0; pi < Map.Pois.Count; pi++)
        {
            var poi = Map.Pois[pi];
            // Legacy secrets pay out in their labyrinth. Seeded reef chambers pay out on entry.
            if (poi.Kind == PoiKind.Secret && !Map.Labyrinth) continue;
            if (poi.Kind == PoiKind.Secret && SecretHoldsPearl(Map.Seed, Map.Depth, Map.Level, Map.Attempt, pi))
            {
                var pick = new Rng(SecretSeed(Map.Seed, Map.Depth, Map.Level, Map.Attempt, pi) ^ 0x9E37UL);
                if (Run.Draw(pick, c => Run.Offer("secret", Pearls.Select(q => q.ItemId), c)) is { } found)
                {
                    Pearls.Add(new PlanePearl { ItemId = found, Position = poi.Position });
                    continue;
                }
            }
            PlaceCache(poi);
        }
    }

    /// <summary>A cache's (or a secret room's) shells, scattered round its middle.</summary>
    void PlaceCache(Poi poi, Rng? roll = null, (int Min, int Max)? bounds = null)
    {
        var rng = roll ?? _drops;
        (int min, int max) = bounds ?? (poi.Kind switch
        {
            PoiKind.ShellCache => (PlaneEconomyTuning.CacheMin, PlaneEconomyTuning.CacheMax),
            PoiKind.Secret => (PlaneEconomyTuning.SecretMin, PlaneEconomyTuning.SecretMax),
            _ => (0, 0),
        });
        int count = min + (max > min ? rng.Int(max - min + 1) : 0);
        if (poi.Kind == PoiKind.ShellCache && Map.BiomeAt(poi.Position) == Biome.SunkenRuins) count = (int)MathF.Round(count * HabitatTuning.ShoalCache);
        // Pirate's Doubloon: shell caches hold half as many again.
        if (poi.Kind == PoiKind.ShellCache && Run.Loadout.Flags.Contains("richCaches")) count = (int)MathF.Round(count * PlaneEconomyTuning.RichCaches);
        for (int i = 0; i < count; i++)
        {
            float a = rng.Range(0f, MathF.Tau), r = rng.Range(0.8f, MathF.Min(3f, poi.Radius - 1f));
            var at = poi.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            Shells.Add(FoundShell(Clear(at, 0.2f) ? at : poi.Position, ShellWorth.Cache, Vector2.Zero, rng));
        }
    }

    /// <summary>
    /// The shop's stands in fixed slots across its chamber: a pearl she does not have yet (some visits none), a heart,
    /// and an empty third slot for wares to come.
    /// </summary>
    void PlaceShop()
    {
        var shop = Map.Pois.FirstOrDefault(p => p.Kind == PoiKind.Shop);
        if (shop is null) return;
        Vector2 facing = shop.Cave >= 0 ? Map.Caves[shop.Cave].Facing : Vector2.UnitY;
        ShopAt(shop, facing, new Rng(Map.Seed ^ 0x5409UL ^ ((ulong)Map.Level << 28) ^ ((ulong)Map.Depth << 36) ^ ((ulong)Map.Attempt << 50)));
    }

    /// <summary>A shop's stands in its slots across its place, facing its way in.</summary>
    void ShopAt(Poi shop, Vector2 facing, Rng rng)
    {
        Vector2 side = new(-facing.Y, facing.X);
        // (A template level's shop offers from the shop pool, priced by quality: CROSSOVER.md §7.)
        List<string> Offer(PearlClass c) => Run.Offer("shop", Pearls.Select(q => q.ItemId), c);
        Vector2 Slot(int i) => shop.Position + side * ((i - (PlaneEconomyTuning.Slots - 1) * 0.5f) * 2.4f) - facing * 0.8f;
        if (Offer(PearlClass.Common).Count > 0 && rng.NextFloat() < PlaneEconomyTuning.PearlOffered && Run.Draw(rng, Offer) is { } id)
        {
            int price = Map.Templated ? PlaneEconomyTuning.PriceOf(Run.QualityOf(id)) : PlaneEconomyTuning.PearlPrice;
            price = PlaneEconomyTuning.PriceIn(Run.ClassOf(id), price);
            Stands.Add(new ShopStand { Kind = StandKind.Pearl, ItemId = id, Price = price, Position = Slot(PlaneEconomyTuning.PearlSlot) });
        }
        Stands.Add(new ShopStand { Kind = StandKind.LightBombs, Price = LightBombTuning.Price, Position = Slot(PlaneEconomyTuning.BombSlot) });
        if (Map.FiniteReef) shop.Crystals = ShopCrystals(facing, rng);
    }

    /// <summary>
    /// (0.292.0) A reef shop's four crystals, lighting its round chamber: by its wall a quarter round apart, each off
    /// the tunnel's mouth (at its diagonals, give or take 15°), each a different colour of ShopCrystalColours.
    /// </summary>
    static (Vector2 Offset, Vector3 Colour)[] ShopCrystals(Vector2 facing, Rng rng)
    {
        var colours = PlaneEconomyTuning.ShopCrystalColours.ToList();
        float toward = MathF.Atan2(facing.Y, facing.X);
        var crystals = new (Vector2, Vector3)[4];
        for (int i = 0; i < 4; i++)
        {
            float a = toward + MathF.PI * (0.25f + 0.5f * i) + rng.Range(-0.26f, 0.26f);
            int pick = rng.Int(colours.Count);
            crystals[i] = (new Vector2(MathF.Cos(a), MathF.Sin(a)) * PlaneEconomyTuning.ShopCrystalOut, colours[pick]);
            colours.RemoveAt(pick);
        }
        return crystals;
    }

    /// <summary>
    /// A shell of a find (ShellWorth.Roll) at a point, flung a little way: on a template level its worth rolled by the
    /// find's richness and the depth; elsewhere a cowrie worth one.
    /// </summary>
    PlaneShell FoundShell(Vector2 at, int richness, Vector2 velocity, Rng? roll = null)
    {
        var kind = Map.Templated ? ShellWorth.Roll(roll ?? _drops, richness, Map.Menace) : ShellKind.Cowrie;
        return new PlaneShell { Position = at, Velocity = velocity, Kind = kind, Value = ShellWorth.Of(kind) };
    }

    /// <summary>A drop flung a little way in a random direction.</summary>
    Vector2 Fling(float min, float max)
    {
        float a = _drops.Range(0f, MathF.Tau);
        return new Vector2(MathF.Cos(a), MathF.Sin(a)) * _drops.Range(min, max);
    }

    void StepEconomy()
    {
        var p = Player;
        // Remora Sucker: each extra copy reaches half as far again.
        int remoras = Run.Loadout.Count("remora_sucker");
        float magnet = Run.Loadout.Flags.Contains("magnet") ? PlaneEconomyTuning.RemoraMagnet * (1f + 0.5f * MathF.Max(remoras - 1, 0)) : PlaneEconomyTuning.ShellMagnet;
        foreach (var shell in Shells)
        {
            if (shell.Taken) continue;
            Vector2 to = p.Position - shell.Position;
            float d = to.Length();
            // (Pirate: a shell her gilded light reaches flies to her.)
            if ((d < Radius + magnet || Gilded(shell.Position)) && d > 1e-4f) shell.Velocity = to / d * PlaneEconomyTuning.ShellMagnetSpeed;
            else shell.Velocity *= MathF.Exp(-4f * Dt);
            Vector2 next = shell.Position + shell.Velocity * Dt;
            if (Map.IsOpen(next)) shell.Position = next;
            else shell.Velocity = Vector2.Zero;
            if (Vector2.Distance(shell.Position, p.Position) > Radius + PlaneEconomyTuning.ShellReach) continue;
            shell.Taken = true;
            // Her luck: now and then a shell counts twice (a second one flies to her counter).
            float lucky = InkDeep.Core.Items.LuckTuning.ShellChance(Run.Loadout.Stats.Luck);
            int value = shell.Value + (lucky > 0f && _drops.NextFloat() < lucky ? 1 : 0);
            Run.Shells += value;
            Stats.ShellsCollected += value;
            // (One event a shell, its worth as its size: the game flies the shell itself to the counter.)
            Events.Add(new PlaneEvent(PlaneEventType.ShellCollected, shell.Position, Vector2.Zero, value));
        }
        Shells.RemoveAll(s => s.Taken);

        // Freed murklings' cores: only the magnet draws them; else she takes one by touching it.
        StepCores(Run.Loadout.Flags.Contains("magnet") ? magnet : 0f);

        int near = -1;
        for (int i = 0; i < Stands.Count; i++)
        {
            var stand = Stands[i];
            if (stand.Kind is StandKind.Deal or StandKind.Shrine || stand.Sold || Vector2.Distance(stand.Position, p.Position) > Radius + PlaneEconomyTuning.StandReach) continue;
            near = i;
            if (Run.Shells < stand.Price)
            {
                if (_denied != i) Events.Add(new PlaneEvent(PlaneEventType.CannotAfford, stand.Position, Vector2.Zero));
                _denied = i;
                continue;
            }
            Run.Shells -= stand.Price;
            Stats.ShellsSpent += stand.Price;
            stand.Sold = true;
            if (stand.Kind == StandKind.LightBombs)
            {
                Run.LightBombs += LightBombTuning.Pack;
                Events.Add(new PlaneEvent(PlaneEventType.LightBombsTaken, stand.Position, Vector2.Zero, LightBombTuning.Pack));
            }
            // A bought pearl begins its ritual by her, like a found one.
            else
            {
                var bought = new PlanePearl { ItemId = stand.ItemId, Position = p.Position };
                Pearls.Add(bought);
                BeginRitual(bought);
            }
            Events.Add(new PlaneEvent(PlaneEventType.Purchased, stand.Position, Vector2.Zero));
        }
        if (near < 0) _denied = -1;
        StepDeals();
        StepNests();
    }
}
