using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

/// <summary>Bubble vaults (docs/proposals/CROSSOVER.md §5.1): first guesses, tuned in play.</summary>
public static class VaultTuning
{
    /// <summary>
    /// (0.147.0) No count: vaults lie on Poisson disk points (PoissonTile) Spacing apart in open water (0.161.0), the
    /// spacing shrinking with her luck (÷ 1 + LuckDense a point, never under SpacingMin).
    /// </summary>
    public const float Spacing = 4f, SpacingMin = 2.5f, LuckDense = 0.15f;
    /// <summary>Her luck's spacing (a quarter metre's steps: one Poisson tile each).</summary>
    public static float SpacingFor(float luck) => MathF.Max(SpacingMin, MathF.Round(Spacing / (1f + LuckDense * MathF.Max(0f, luck)) * 4f) / 4f);
    /// <summary>The visible area grows with the square of her size. A stable subset of sites rises at each size.</summary>
    public static float ShareForSize(float size) => MathF.Min(1f, 0.60f / (size * size));
    /// <summary>A vault's radius on the swim plane, with a little variation independent of its contents.</summary>
    public const float Radius = 0.65f, RadiusMin = 0.61f, RadiusMax = 0.69f;
    /// <summary>Kept clear of the start; the open water kept round one (beyond its radius); how far a bubble starting anew lands from where it was.</summary>
    public const float StartClear = 8f, Clearance = 0.4f, MoveMin = 6f, MoveMax = 18f;
    /// <summary>
    /// Bubble-free water (0.161.0): where the level's 2-octave noise, FreeScale metres to a unit, is under FreeBelow (about
    /// a third of the water, in patches), no bubble lies or starts.
    /// </summary>
    public const float FreeScale = 16f, FreeBelow = -0.12f;
    /// <summary>About a second of her beam fills it with light. Out of the beam it dims within a quarter second.</summary>
    public const float FullLight = 2.5f, Settle = 10f;
    /// <summary>
    /// What one holds: nothing (EmptyChance), an orb's worth of lumens (LumenChance), or 1–5 shells
    /// (rolled as a vault's: ShellWorth.Vault).
    /// </summary>
    public const int ShellsMin = 1, ShellsMax = 5;
    public const float EmptyChance = 0.55f, LumenChance = 0.10f;
    /// <summary>
    /// (0.160.0) Every vault rises through the water at Slow m/s: it comes up from Start metres under her plane, within
    /// Band of it she can open it and her light reaches it (2 × Band: about 10 s). (0.169.0) Past the band above, it is
    /// gone (the view dissolves it in hot air), and at Gone a new bubble starts again from below.
    /// </summary>
    public const float Start = -7f, Band = 1.2f, Slow = 2f * Band / 10f, Gone = Band + 0.25f;
}

/// <summary>
/// A bubble vault: an air bubble rising through open water, most of them empty, some holding shells or lumens.
/// It comes up from under her plane, passes through it slowly (about 10 s within her reach) and is
/// gone just past it (VaultTuning.Start to Gone). Within her reach her light shows what is inside (the view, within her
/// aura: Seen) and fills it, full or empty, brightening it. Her shots or dash can pop it while it is within reach,
/// spilling what it held. Nothing sweeps it sideways.
/// </summary>
public sealed class PlaneVault
{
    public Vector2 Position;
    public float Radius = VaultTuning.Radius;
    /// <summary>The way back from where what it holds spills (any way: since 0.161.0 it lies in open water).</summary>
    public Vector2 Wall;
    public readonly List<ShellKind> Shells = new();
    /// <summary>(0.167.0) The lumens it holds (in place of the healing orb it once could), spilled as specks.</summary>
    public float Lumens;
    /// <summary>Her light on it so far (full at VaultTuning.FullLight).</summary>
    public float Light;
    public bool Burst;
    /// <summary>Stable selection priority in (0, 1]. Zero reserves a scripted vault.</summary>
    public float SpawnRank;
    public bool Suppressed;
    /// <summary>How far over her plane it is (negative under it: VaultTuning.Start to Gone), and how many times it has been made anew.</summary>
    public float Height;
    public int Generation;
    /// <summary>Near enough to her plane to be popped by a shot or dash.</summary>
    public bool Reachable => !Suppressed && MathF.Abs(Height) <= VaultTuning.Band;
    /// <summary>It holds something.</summary>
    public bool Holds => Shells.Count > 0 || Lumens > 0f;
}

public sealed partial class PlaneWorld
{
    public List<PlaneVault> Vaults { get; } = new();
    Rng? _vaultRng;
    Rng VaultRng => _vaultRng ??= new Rng(Map.Seed ^ 0xB0BBA17UL ^ ((ulong)Map.Level << 20) ^ ((ulong)Map.Depth << 30) ^ ((ulong)Map.Attempt << 46));

    /// <summary>
    /// A level's bubble vaults (an open level's, a tile's at a time): on Poisson disk points through its open water, the
    /// denser the luckier she is, wherever there is room for one and the water is not bubble-free (BubbleFree). No
    /// count: as many as fit.
    /// </summary>
    void PlaceVaults()
    {
        if (!Options.Vaults) return;
        var rng = _areaRng ?? VaultRng;
        // (In the sea's own coordinates on an open level, so a tile's points meet its neighbours' with no seam.)
        var (lo, hi) = _area is { } a ? (a.Lo, a.Hi) : (new Vector2(OctoShoots.Core.Gen.TopDown.LevelMap.RimWidth), new Vector2(Map.Size - OctoShoots.Core.Gen.TopDown.LevelMap.RimWidth));
        var shift = _area is null ? Vector2.Zero : _shifted;
        foreach (var point in OctoShoots.Core.Gen.PoissonTile.In(VaultTuning.SpacingFor(Map.Luck), lo + shift, hi + shift))
        {
            var at = point - shift;
            float radius = rng.Range(VaultTuning.RadiusMin, VaultTuning.RadiusMax);
            if (!BubbleRoom(at, radius, null) || Vector2.Distance(at, FeatureStart) < VaultTuning.StartClear) continue;
            // (Each somewhere on its way up, so they come by one after another; what it holds spills out any way.)
            float turn = rng.Range(0f, MathF.Tau);
            var vault = new PlaneVault { Position = at, Wall = new Vector2(MathF.Cos(turn), MathF.Sin(turn)), Radius = radius, Height = rng.Range(VaultTuning.Start, VaultTuning.Band) };
            vault.SpawnRank = VaultRank(point);
            vault.Suppressed = Options.LumenGrowth && vault.SpawnRank > VaultTuning.ShareForSize(BodyScale);
            Fill(vault, rng);
            Vaults.Add(vault);
        }
    }

    float VaultRank(Vector2 position)
    {
        ulong point = ((ulong)(uint)BitConverter.SingleToInt32Bits(position.X) << 32)
            | (uint)BitConverter.SingleToInt32Bits(position.Y);
        var rng = new Rng(point ^ Map.Seed ^ ((ulong)Map.Depth << 48) ^ 0xD311517UL);
        return 1f - rng.NextFloat();
    }

    /// <summary>Water kept free of bubbles: where the level's noise (in the sea's own coordinates) is low.</summary>
    public bool BubbleFree(Vector2 at)
    {
        var sea = at + _shifted;
        uint seed = (uint)(Map.Seed ^ (Map.Seed >> 32)) ^ 0xB0B1Eu;
        return OctoShoots.Core.Gen.TopDown.TerrainNoise.Fbm(sea.X / VaultTuning.FreeScale, sea.Y / VaultTuning.FreeScale, seed, 2) < VaultTuning.FreeBelow;
    }

    /// <summary>Room for a bubble of this size here: open water clear round it, not bubble-free, off the shaft and the quiet water, apart from the others.</summary>
    bool BubbleRoom(Vector2 at, float radius, PlaneVault? self) =>
        !Map.ReservesSecret(at) && Clear(at, radius) && Clear(at, radius + VaultTuning.Clearance) && !Map.InShaft(at, 2f) && !InQuietWater(at) && !BubbleFree(at)
        && !Vaults.Exists(v => v != self && Vector2.Distance(v.Position, at) < v.Radius + radius + 0.5f);

    /// <summary>A bubble starting anew: somewhere else in open water, MoveMin–MoveMax from where it was (false: no room found this time).</summary>
    bool Respot(PlaneVault vault, Rng rng)
    {
        float lo = OctoShoots.Core.Gen.TopDown.LevelMap.RimWidth, hi = Map.Size - lo;
        for (int k = 0; k < 24; k++)
        {
            float a = rng.Range(0f, MathF.Tau), d = rng.Range(VaultTuning.MoveMin, VaultTuning.MoveMax);
            var at = vault.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d;
            if (at.X < lo || at.Y < lo || at.X > hi || at.Y > hi || !BubbleRoom(at, vault.Radius, vault)) continue;
            vault.Position = at;
            vault.Wall = new Vector2(MathF.Cos(a), MathF.Sin(a));
            return true;
        }
        return false;
    }

    /// <summary>What a vault holds, rolled: nothing, lumens or shells.</summary>
    void Fill(PlaneVault vault, Rng rng)
    {
        vault.Shells.Clear();
        vault.Lumens = 0f;
        float roll = rng.NextFloat();
        if (roll < VaultTuning.EmptyChance) return;
        if (roll < VaultTuning.EmptyChance + VaultTuning.LumenChance)
        {
            vault.Lumens = SpeckTuning.OrbWorth;
            return;
        }
        int shells = VaultTuning.ShellsMin + rng.Int(VaultTuning.ShellsMax - VaultTuning.ShellsMin + 1);
        for (int i = 0; i < shells; i++) vault.Shells.Add(ShellWorth.Roll(rng, ShellWorth.Vault, Map.Menace));
    }

    /// <summary>Whether her light shows what a vault holds (within her aura's reach, or in her beam's light; nothing in the way).</summary>
    public bool Seen(PlaneVault vault) =>
        !vault.Burst && vault.Reachable && (Options.SwitchableLight
            ? HerLights.Any(x => BeamLight(x.Light, vault.Position, 0f, vault.Radius, vault) > 0f)
            : (Aura.Shining && Vector2.Distance(vault.Position, Aura.Position) < Aura.Range && LineOfSight(Aura.Position, vault.Position))
                || (BeamOn && BeamLight(Beam, vault.Position, 0f, vault.Radius, vault) > 0f));

    /// <summary>
    /// The vaults rise (one gone above starts anew from below, holding something new); her beams fill those within reach
    /// of her plane with light. A shot or contact along her dash pops a vault in that band.
    /// </summary>
    void StepVaults(bool dashing)
    {
        float share = Options.LumenGrowth ? VaultTuning.ShareForSize(BodyScale) : 1f;
        foreach (var vault in Vaults)
            vault.Suppressed = vault.SpawnRank > share;
        foreach (var vault in Vaults)
        {
            if (vault.Suppressed)
            {
                vault.Light = MathF.Max(0f, vault.Light - VaultTuning.Settle * Dt);
                continue;
            }
            vault.Height += VaultTuning.Slow * Dt;
            if (vault.Height >= VaultTuning.Gone)
            {
                // (Never in the same spot again; with no room found it waits, out of sight, and tries again.)
                vault.Height = VaultTuning.Gone;
                if (!Respot(vault, VaultRng))
                {
                    vault.Burst = true;
                    continue;
                }
                vault.Height = VaultTuning.Start;
                vault.Burst = false;
                vault.Light = 0f;
                vault.Generation++;
                Fill(vault, VaultRng);
            }
            if (vault.Burst) continue;
            float light = 0f;
            if (!Defeated && vault.Reachable)
                foreach (var (beam, worth) in HerLights)
                    light += worth * BeamLight(beam, vault.Position, 0f, vault.Radius, vault);
            vault.Light = light > 0f ? MathF.Min(vault.Light + light * Dt, VaultTuning.FullLight) : MathF.Max(0f, vault.Light - VaultTuning.Settle * Dt);
            if (!vault.Reachable) continue;
            if (dashing && Geo.SegmentDistance(vault.Position, Player.PrevPosition, Player.Position) <= Radius + vault.Radius)
            {
                BurstVault(vault);
                continue;
            }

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
            float a = MathF.Atan2(-vault.Wall.Y, -vault.Wall.X) + VaultRng.Range(-1.1f, 1.1f);
            return new Vector2(MathF.Cos(a), MathF.Sin(a)) * VaultRng.Range(min, max);
        }
        foreach (var kind in vault.Shells)
            Shells.Add(new PlaneShell { Position = vault.Position, Velocity = Out(2f, 4.5f), Kind = kind, Value = ShellWorth.Of(kind) });
        DropSpecks(vault.Position, vault.Lumens);
    }
}
