using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>Bubble vaults (docs/proposals/CROSSOVER.md §5.1): first guesses, tuned in play.</summary>
public static class VaultTuning
{
    /// <summary>
    /// (0.147.0) No count: vaults lie on Poisson disk points (PoissonTile) Spacing apart, each where rock is near, the
    /// spacing shrinking with her luck (÷ 1 + LuckDense a point, never under SpacingMin).
    /// </summary>
    public const float Spacing = 6f, SpacingMin = 3f, LuckDense = 0.15f;
    /// <summary>Her luck's spacing (a quarter metre's steps: one Poisson tile each).</summary>
    public static float SpacingFor(float luck) => MathF.Max(SpacingMin, MathF.Round(Spacing / (1f + LuckDense * MathF.Max(0f, luck)) * 4f) / 4f);
    /// <summary>A vault's bubble on the swim plane (each its own size, RadiusMin–Max, whatever it holds), and the rock it keeps to (it hangs in the lee of a wall).</summary>
    public const float Radius = 0.85f, RadiusMin = 0.45f, RadiusMax = 1.3f, WallSearch = 3.5f + OctoShoots.Core.Gen.TopDown.CaveLayout.Widen, WallGap = 0.12f;
    /// <summary>Kept clear of the start.</summary>
    public const float StartClear = 8f;
    /// <summary>Her light filling it (it brightens and swells, about a second of her beam to the full); out of her light it goes dark at once (a quarter second, 0.149.0). Only a shot pops it.</summary>
    public const float FullLight = 2.5f, Settle = 10f;
    /// <summary>
    /// What one holds, one of: nothing (EmptyChance), a pearl (PearlChance), a healing orb (OrbChance), else 1–5 shells
    /// (rolled as a vault's: ShellWorth.Vault).
    /// </summary>
    public const int ShellsMin = 1, ShellsMax = 5;
    public const float EmptyChance = 0.55f, PearlChance = 0.02f, OrbChance = 0.10f;
}

/// <summary>
/// A bubble vault: an air bubble caught against the rock, most of them empty, some holding shells, a healing orb, now
/// and then a pearl. Her light shows what is inside (the view, within her aura: Seen) and fills it, brightening it; only
/// her shots pop it, and what it held tumbles out.
/// It is attached to the rock: nothing sweeps it away.
/// </summary>
public sealed class PlaneVault
{
    public Vector2 Position;
    public float Radius = VaultTuning.Radius;
    /// <summary>Toward the rock it hangs against.</summary>
    public Vector2 Wall;
    public readonly List<ShellKind> Shells = new();
    public int Orbs;
    /// <summary>The pearl it holds, if any.</summary>
    public string? PearlId;
    /// <summary>Her light on it so far (full at VaultTuning.FullLight).</summary>
    public float Light;
    public bool Burst;
}

public sealed partial class PlaneWorld
{
    public List<PlaneVault> Vaults { get; } = new();
    Rng? _vaultRng;

    /// <summary>
    /// A level's bubble vaults (an open level's, a tile's at a time): on Poisson disk points, the denser the luckier she
    /// is, wherever rock lies near enough to hang against; each snug against its wall. No count: as many as fit.
    /// </summary>
    void PlaceVaults()
    {
        _vaultRng ??= new Rng(Map.Seed ^ 0xB0BBA17UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 30) ^ ((ulong)Map.Attempt << 46));
        var rng = _areaRng ?? _vaultRng;
        // (In the sea's own coordinates on an open level, so a tile's points meet its neighbours' with no seam.)
        var (lo, hi) = _area is { } a ? (a.Lo, a.Hi) : (new Vector2(OctoShoots.Core.Gen.TopDown.LevelMap.RimWidth), new Vector2(Map.Size - OctoShoots.Core.Gen.TopDown.LevelMap.RimWidth));
        var shift = _area is null ? Vector2.Zero : _shifted;
        foreach (var point in OctoShoots.Core.Gen.PoissonTile.In(VaultTuning.SpacingFor(Map.Luck), lo + shift, hi + shift))
        {
            var mark = point - shift;
            if (!Clear(mark, 1f) || Map.InShaft(mark, 2f) || Vector2.Distance(mark, FeatureStart) < VaultTuning.StartClear) continue;
            // The nearest rock, by sixteen ways: the vault hangs against it.
            Vector2 wall = Vector2.Zero;
            float near = float.MaxValue;
            for (int k = 0; k < 16; k++)
            {
                var dir = new Vector2(MathF.Cos(k * MathF.Tau / 16f), MathF.Sin(k * MathF.Tau / 16f));
                for (float d = 0.25f; d <= VaultTuning.WallSearch; d += 0.25f)
                {
                    if (Map.IsOpen(mark + dir * d)) continue;
                    if (d < near)
                    {
                        near = d;
                        wall = dir;
                    }
                    break;
                }
            }
            if (wall == Vector2.Zero) continue;
            // (Against the rock, or a little off it where a corner crowds it; never left hanging in open water.)
            float radius = rng.Range(VaultTuning.RadiusMin, VaultTuning.RadiusMax);
            var at = mark + wall * (near - radius - VaultTuning.WallGap);
            if (!Clear(at, radius * 0.8f)) at -= wall * 0.3f;
            // (Solid rock behind it, never a sliver's tip.)
            if (!Clear(at, radius * 0.8f) || Map.IsOpen(at + wall * (radius + 0.6f)) || Vaults.Exists(v => Vector2.Distance(v.Position, at) < v.Radius + radius + 0.5f)) continue;
            var vault = new PlaneVault { Position = at, Wall = wall, Radius = radius };
            float roll = rng.NextFloat();
            if (roll >= VaultTuning.EmptyChance)
            {
                roll -= VaultTuning.EmptyChance;
                if (roll < VaultTuning.PearlChance)
                {
                    var offer = Run.Offer("secret", Pearls.Select(q => q.ItemId));
                    if (offer.Count > 0) vault.PearlId = Run.Pick(offer, rng);
                }
                else if (roll < VaultTuning.PearlChance + VaultTuning.OrbChance) vault.Orbs = 1;
                // (Shells, or a pearl with none left to offer.)
                if (vault.PearlId is null && vault.Orbs == 0)
                {
                    int shells = VaultTuning.ShellsMin + rng.Int(VaultTuning.ShellsMax - VaultTuning.ShellsMin + 1);
                    for (int i = 0; i < shells; i++) vault.Shells.Add(ShellWorth.Roll(rng, ShellWorth.Vault, Map.Menace));
                }
            }
            Vaults.Add(vault);
        }
    }

    /// <summary>Whether her light shows what a vault holds (within her aura's reach, or in her beam's light; nothing in the way).</summary>
    public bool Seen(PlaneVault vault) =>
        Options.SwitchableLight
            ? HerLights.Any(x => BeamLight(x.Light, vault.Position, 0f, vault.Radius, vault) > 0f)
            : (Aura.Shining && Vector2.Distance(vault.Position, Aura.Position) < Aura.Range && LineOfSight(Aura.Position, vault.Position))
                || (BeamOn && BeamLight(Beam, vault.Position, 0f, vault.Radius, vault) > 0f);

    /// <summary>Her beams fill the vaults they reach with light (they brighten; a vault out of the beam settles back); only her shots pop one.</summary>
    void StepVaults()
    {
        foreach (var vault in Vaults)
        {
            if (vault.Burst) continue;
            float light = 0f;
            if (!Defeated)
                foreach (var (beam, worth) in HerLights)
                    light += worth * BeamLight(beam, vault.Position, 0f, vault.Radius, vault);
            vault.Light = light > 0f ? MathF.Min(vault.Light + light * Dt, VaultTuning.FullLight) : MathF.Max(0f, vault.Light - VaultTuning.Settle * Dt);
            // A shot of hers pops it at once (and goes out on it).
            PlaneShot? shot = null;
            foreach (var s in Shots)
                if (s.FromPlayer && !s.BossPearl && s.Life > 0f && Reaches(s, vault.Position, vault.Radius))
                {
                    shot = s;
                    break;
                }
            if (shot is null) continue;
            Pop(shot, vault.Position - shot.Position);
            BurstVault(vault);
        }
    }

    /// <summary>A vault bursts: what it held tumbles out, away from its wall.</summary>
    void BurstVault(PlaneVault vault)
    {
        vault.Burst = true;
        Events.Add(new PlaneEvent(PlaneEventType.VaultBurst, vault.Position, -vault.Wall, vault.Radius));
        Vector2 Out(float min, float max)
        {
            float a = MathF.Atan2(-vault.Wall.Y, -vault.Wall.X) + _vaultRng!.Range(-1.1f, 1.1f);
            return new Vector2(MathF.Cos(a), MathF.Sin(a)) * _vaultRng!.Range(min, max);
        }
        foreach (var kind in vault.Shells)
            Shells.Add(new PlaneShell { Position = vault.Position, Velocity = Out(2f, 4.5f), Kind = kind, Value = ShellWorth.Of(kind) });
        for (int i = 0; i < vault.Orbs; i++) Hearts.Add(new PlaneHeart { Position = vault.Position, Velocity = Out(1.5f, 2.5f) });
        if (vault.PearlId is { } pearl) Pearls.Add(new PlanePearl { ItemId = pearl, Position = vault.Position - vault.Wall * 0.4f });
    }
}
