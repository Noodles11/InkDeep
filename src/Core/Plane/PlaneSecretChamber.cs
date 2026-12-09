using System;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

public sealed partial class PlaneWorld
{
    const float SecretEntranceWidth = 0.9f, SecretDashAlignment = 0.76f, SecretDashSpeed = 12f, SecretOuterLanding = -1f;
    public const int SecretShellMin = 14, SecretShellMax = 20;

    int _secretPoi = -1;
    int _secretDash;
    float _secretDashSpeed;

    void PlaceSecretChamber()
    {
        if (Map.SecretChamber is not { } chamber) return;
        var local = chamber.Centre - Map.SeaOrigin;
        _secretPoi = Map.Pois.FindIndex(p => p.Kind == PoiKind.Secret && p.Position == local);
        if (_secretPoi >= 0) return;
        _secretPoi = Map.Pois.Count;
        Map.Pois.Add(new Poi { Kind = PoiKind.Secret, Position = local, Radius = ReefSecret.Radius });
    }

    /// <summary>A dash through the crack follows its narrow axis and ends in clear water on the other side.</summary>
    bool MoveSecretDash(bool dashing)
    {
        if (Map.SecretChamber is not { } chamber) return false;
        var p = Player;
        var absolute = p.Position + Map.SeaOrigin;
        if (_secretDash == 0)
        {
            if (!dashing || chamber.Across(absolute) > SecretEntranceWidth) return false;
            float along = chamber.Along(absolute);
            float heading = Vector2.Dot(SafeNormalize(p.Velocity), chamber.Inward);
            if (heading >= SecretDashAlignment && along is >= -1.5f and <= ReefField.Cell) _secretDash = 1;
            else if (heading <= -SecretDashAlignment && along is >= ReefField.Cell and <= 6.25f) _secretDash = -1;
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
        Map.SecretFound = true;
        Visited[_secretPoi] = Revealed[_secretPoi] = true;
        var loot = new Rng(Map.Seed ^ ((ulong)Map.Depth << 34) ^ 0x5ECA8EUL);
        PlaceCache(Map.Pois[_secretPoi], loot, (SecretShellMin, SecretShellMax));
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
