using System.Collections.Generic;
using System.Numerics;
using OctoShoots.Core.Gen.TopDown;

namespace OctoShoots.Core.Plane;

/// <summary>A clam's numbers (tune).</summary>
public static class ClamTuning
{
    /// <summary>The light on it (any light) that opens it.</summary>
    public const float Touch = 0.12f;
}

/// <summary>
/// A clam (the treasure place, PoiKind.TreasureCave): a giant clam lying shut on the path. Any light touching it opens
/// it, once and for good, and shows what it has been keeping: a pearl (Pearl), or a murkling, which comes
/// out of it at her.
/// </summary>
public sealed class PlaneClam
{
    public Vector2 Position;
    public int Poi;
    public PlanePearl? Pearl;
    public bool Murk, Open;
    public bool Guarded;
    public Murkling? Guard;
    /// <summary>Seconds since it opened (the view's lid).</summary>
    public float Opened;
}

public sealed partial class PlaneWorld
{
    public List<PlaneClam> Clams { get; } = new();

    /// <summary>A pearl still shut in its clam: it cannot be taken yet.</summary>
    public bool Shut(PlanePearl pearl) => Clams.Exists(c => c.Pearl == pearl && !c.Open);

    void StepClams()
    {
        foreach (var c in Clams)
        {
            if (c.Open)
            {
                c.Opened += Dt;
                continue;
            }
            bool lit = LightAt(c.Position) >= ClamTuning.Touch;
            if (c.Guarded && c.Guard is not { Alive: false })
            {
                if ((Map.RoofLighting && lit || Vector2.DistanceSquared(c.Position, Player.Position) <= 17f * 17f)
                    && (c.Guard is null || !Murklings.Contains(c.Guard)))
                {
                    c.Guard = ClamMurkling(c.Position, guard: true);
                    if (c.Guard is { } guard) { guard.Home = c.Position; guard.HomeRadius = 9f; }
                }
                if (c.Guard is not null || !Map.RoofLighting) continue;
            }
            if (!lit) continue;
            c.Open = true;
            Events.Add(new PlaneEvent(PlaneEventType.ClamOpened, c.Position, Vector2.Zero));
            if (c.Murk) ClamMurkling(c.Position);
        }
    }

    Murkling? ClamMurkling(Vector2 at, bool guard = false)
    {
        var toward = SafeNormalize(Player.Position - at);
        if (!Map.RoofLighting)
        {
            var ahead = at + toward * 2.5f;
            return Bud(guard && Clear(ahead, 0.6f) ? ahead : at, -1, drink: false, born: true);
        }

        if (toward == Vector2.Zero) toward = Vector2.UnitX;
        for (int ring = 0; ring < 3; ring++)
        for (int i = 0; i < 10; i++)
        {
            var spot = at + Rotate(toward, i * System.MathF.Tau / 10f) * (2.5f + ring * 1.65f);
            if (!DarkSpawnAt(spot) || !Clear(spot, 0.6f) || !LineOfSight(at, spot)) continue;
            if (Bud(spot, -1, drink: false, born: true, fit: true) is { } m) return m;
        }
        return null;
    }

    /// <summary>A clam's place is done once it has opened and nothing is left in it.</summary>
    bool ClamDone(int poi) => Clams.Find(c => c.Poi == poi) is not { } c || c.Open && (c.Pearl is null || c.Pearl.Taken);
}
