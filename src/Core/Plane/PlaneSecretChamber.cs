using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    // (0.262.0: a little wider and deeper, for a crack she has pressed into off its axis.)
    const float SecretEntranceWidth = 1.1f, SecretDashAlignment = 0.76f, SecretDashSpeed = 12f, SecretOuterLanding = -1f;
    // (0.263.0: fewer, its crystals holding the rest.)
    public const int SecretShellMin = 4, SecretShellMax = 8;
    /// <summary>Its crystals (0.263.0): this many round its walls, dark till it is opened, and how far they keep from its crack (radians).</summary>
    public const int VaultCrystals = 6;
    const float VaultCrackGap = 0.7f;

    int _secretPoi = -1;
    int _secretDash;
    float _secretDashSpeed;

    void PlaceSecretChamber()
    {
        if (Map.SecretChamber is not { } chamber) return;
        var local = chamber.Centre - Map.SeaOrigin;
        _secretPoi = Map.Pois.FindIndex(p => p.Kind == PoiKind.Secret && p.Position == local);
        if (_secretPoi < 0)
        {
            _secretPoi = Map.Pois.Count;
            Map.Pois.Add(new Poi { Kind = PoiKind.Secret, Position = local, Radius = ReefSecret.Radius });
        }
        PlaceVaultCrystals(chamber, local);
    }

    /// <summary>
    /// Its crystals set in its walls, spread round it away from its crack, each in water just off the rock: dark (no light,
    /// nothing to drink) till the chamber is opened (OpenSecretChamber), then lit for good like any other.
    /// </summary>
    void PlaceVaultCrystals(ReefSecret chamber, Vector2 local)
    {
        var rng = new Rng(Map.Seed ^ ((ulong)Map.Depth << 36) ^ 0x7A517CUL);
        float crack = MathF.Atan2(-chamber.Inward.Y, -chamber.Inward.X), span = MathF.Tau - 2f * VaultCrackGap;
        for (int i = 0; i < VaultCrystals; i++)
        {
            float a = crack + VaultCrackGap + span * (i + 0.5f) / VaultCrystals + rng.Range(-0.12f, 0.12f);
            var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
            // Out from its middle to the last open water before its wall.
            var at = local;
            for (float r = 0.5f; r < ReefSecret.Radius + 1f; r += 0.1f)
            {
                var q = local + way * r;
                if (!Map.IsOpen(q + way * 0.75f)) { at = q; break; }
            }
            if (at == local) continue;
            var crystal = new ChargeStone
            {
                Position = at, Face = at + way * 0.75f, Out = -way, Colour = rng.Int(ChargeStoneTuning.Colours.Length), Seed = rng.NextFloat(), Vault = true,
            };
            if (Map.SecretFound) crystal.KeepFull(Lights);
            ChargeStones.Add(crystal);
        }
    }

    /// <summary>
    /// The chamber opened (0.263.0: by her dash through its seal or a bomb at it): its seal is broken for good, its roof cut
    /// away and charted, its crystals lit and its cache laid.
    /// </summary>
    void OpenSecretChamber()
    {
        if (_secretPoi < 0 || Map.SecretFound) return;
        Map.SecretFound = true;
        Visited[_secretPoi] = Revealed[_secretPoi] = true;
        foreach (var c in ChargeStones) if (c.Vault) c.KeepFull(Lights);
        var loot = new Rng(Map.Seed ^ ((ulong)Map.Depth << 34) ^ 0x5ECA8EUL);
        PlaceCache(Map.Pois[_secretPoi], loot, (SecretShellMin, SecretShellMax));
    }

    /// <summary>A bomb's blast reaching a hidden chamber's seal breaks it open.</summary>
    void BreakSecretSeal(Vector2 at, float reach)
    {
        if (Map.SecretFound || Map.SecretChamber is not { } chamber) return;
        var seal = chamber.Outside + chamber.Inward * 1.6f - Map.SeaOrigin;
        if (Vector2.Distance(at, seal) <= reach + 1f) OpenSecretChamber();
    }

    /// <summary>A dash through the crack follows its narrow axis and ends in clear water on the other side.</summary>
    bool MoveSecretDash(bool dashing)
    {
        if (Map.SecretChamber is not { } chamber) return false;
        var p = Player;
        var absolute = p.Position + Map.SeaOrigin;
        if (_secretDash == 0)
        {
            if (!dashing) return false;
            float along = chamber.Along(absolute), across = chamber.Across(absolute);
            float heading = Vector2.Dot(SafeNormalize(p.Velocity), chamber.Inward);
            // (Out of the pocket she may stand further off its axis: anywhere in its mouth heading for the crack.)
            if (heading >= SecretDashAlignment && across <= SecretEntranceWidth && along is >= -1.5f and <= ReefField.Cell + 0.5f) _secretDash = 1;
            else if (heading <= -SecretDashAlignment && across <= 2f * SecretEntranceWidth && along is >= ReefField.Cell and <= 6.25f) _secretDash = -1;
            else return false;
            _secretDashSpeed = MathF.Max(SecretDashSpeed, p.Velocity.Length());
        }

        var landing = chamber.Outside + chamber.Inward * (_secretDash > 0 ? ReefSecret.InnerLanding : SecretOuterLanding) - Map.SeaOrigin;
        if (!Clear(landing, Radius))
        {
            _secretDash = 0;
            return false;
        }

        var remaining = landing - p.Position;
        p.Velocity = SafeNormalize(remaining) * _secretDashSpeed;
        p.Position = MoveToward(p.Position, landing, _secretDashSpeed * Dt);
        p.Goo = 0f;
        p.GooOut = Vector2.Zero;
        p.DashTimer = MathF.Max(p.DashTimer, Dt);
        if (p.Position == landing) _secretDash = 0;
        return true;
    }

    void StepSecretChamber()
    {
        if (_secretPoi < 0 || Map.SecretFound || Map.SecretChamber is not { } chamber) return;
        var at = Player.Position + Map.SeaOrigin;
        if (!chamber.Contains(at) || chamber.Along(at) < ReefSecret.InnerLanding - 0.65f || !Clear(Player.Position, Radius)) return;
        OpenSecretChamber();
    }

    /// <summary>Light reaching the slit from water on the charted side. Once found, the inside lights it too.</summary>
    public float SecretCrackLight()
    {
        if (Map.SecretChamber is not { } chamber) return 0f;
        var outside = chamber.Outside - Map.SeaOrigin;
        var lip = outside + 0.35f * chamber.Inward;
        float light = LightAt(Map.IsOpen(lip) ? lip : outside);
        if (Map.SecretFound)
            light = MathF.Max(light, LightAt(outside + ReefSecret.InnerLanding * chamber.Inward));
        return 0.20f * MathUtil.Smoothstep((light - 0.055f) / 0.55f);
    }
}
