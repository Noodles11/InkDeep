using Godot;
using OctoShoots.Core.Gen.TopDown;
using OctoShoots.Core.Plane;
using OctoShoots.Game.Fx;

namespace OctoShoots.Game.TopDown;

/// <summary>
/// The nearest uncollected pearl (or a shop's pearl or deal) calls Clementine once every CallEvery seconds: since 0.194.0
/// a warm light swells at the screen's edge on its side (PearlCallGlow, in place of the water's ripple), the brighter
/// the nearer it is. A pearl already on the screen does not call.
/// </summary>
public partial class PearlCallView : Node
{
    const float CallEvery = 2f, ScanSpacing = 0.24f;
    /// <summary>The glow's strength by the pearl's distance (metres): full this near, faintest this far and beyond.</summary>
    const float Near = 6f, Far = 60f, Faintest = 0.12f;

    float _time, _nextScan, _nextCall;

    /// <summary>The edge light the calls show in.</summary>
    public PearlCallGlow? Glow { get; set; }

    public void Clear()
    {
        HideCalls();
        _time = _nextScan = _nextCall = 0f;
    }

    public void HideCalls() => Glow?.Stop();

    public void Step(PlaneWorld world, Vector3 levelOrigin, Vector3 bell, Camera3D camera, float dt)
    {
        _time += dt;
        Glow?.Step(dt);
        if (Glow is null || _time < _nextScan) return;
        _nextScan = _time + ScanSpacing;
        if (_time < _nextCall) return;

        // Only the nearest calls (a clam's pearl is already in Pearls, even before its shell opens).
        var her = new Vector2(bell.X, bell.Z);
        object? next = null;
        Vector2 from = default;
        float best = float.MaxValue;
        void Hear(object source, System.Numerics.Vector2 at)
        {
            if (!Waiting(source)) return;
            var worldAt = new Vector2(at.X + levelOrigin.X, at.Y + levelOrigin.Z);
            float d = her.DistanceSquaredTo(worldAt);
            if (d < 1f || d >= best) return;
            next = source;
            from = worldAt;
            best = d;
        }
        foreach (var pearl in world.Pearls) Hear(pearl, pearl.Position);
        foreach (var stand in world.Stands) Hear(stand, stand.Position);
        if (next is null) return;

        float height = levelOrigin.Y + LevelMap.SwimBand;
        var view = camera.GetViewport().GetVisibleRect();
        var herOn = Fisheye.Shown(camera.UnprojectPosition(new Vector3(her.X, height, her.Y)), view.Size);
        var pearlAt = new Vector3(from.X, height, from.Y);
        var pearlOn = camera.UnprojectPosition(pearlAt);
        // On the screen she can see it: no call.
        if (!camera.IsPositionBehind(pearlAt) && view.HasPoint(Fisheye.Shown(pearlOn, view.Size))) return;
        _nextCall = _time + CallEvery;
        float distance = Mathf.Sqrt(best);
        float strength = Mathf.Lerp(1f, Faintest, Mathf.SmoothStep(Near, Far, distance));
        Glow.Glow(herOn, pearlOn - camera.UnprojectPosition(new Vector3(her.X, height, her.Y)), strength);
    }

    static bool Waiting(object source) => source switch
    {
        PlanePearl pearl => !pearl.Taken && !pearl.Absorbing,
        ShopStand stand => !stand.Sold && stand.Kind is StandKind.Pearl or StandKind.Deal,
        _ => false,
    };
}
