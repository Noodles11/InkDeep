using System;
using System.Collections.Generic;
using System.Numerics;

namespace InkDeep.Core.Plane;

/// <summary>
/// The paths her light takes on rock (docs/LIGHT-AND-GRAPH.md §11). Where a beam of hers lands on rock, an optics pearl
/// gives it a new ray born there: real light of hers that shows, wakes and strikes seals. Light is conserved: each passes
/// on less than arrived there.
/// <list type="bullet">
/// <item>Bounce (BeamSheet.Mirrors): it reflects off the rock, MirrorShare of its light and reach.</item>
/// <item>Ghost (BeamSheet.GhostThick): it passes through a wall that thin, GhostShare of its light beyond. It changes
///   what counts as rock: a wall it passes through is not landed on.</item>
/// </list>
/// Mirror plates and lightglass panes divide it too (PlaneOpticWalls.cs). At most MostBorn rays at once.
/// </summary>
public static class PathTuning
{
    public const int MostBorn = 24;
    /// <summary>How far off the rock a born ray starts (so it starts in the open).</summary>
    public const float Off = 0.15f;
    /// <summary>The least reach worth a born ray.</summary>
    public const float Shortest = 0.8f;
}

/// <summary>The path words (one bit each, for what a ray's line has taken).</summary>
[Flags]
public enum PathWord { None = 0, Bounce = 1, Ghost = 2, Mirror = 4, Refract = 8 }

/// <summary>A ray of hers born where her light landed on rock: by which word, where (on the rock), worth and colour.</summary>
public sealed class BornRay
{
    public required LightEmitter Emitter { get; init; }
    public PathWord Word;
    public Vector2 At;
    public float Worth;
    public LightHue Hue;
    /// <summary>The words its line has taken (it takes none of them again), and its bounces so far.</summary>
    public PathWord Taken;
    public int Bounces;
    /// <summary>Ghost: where it went into the rock (it came out at its emitter's position).</summary>
    public Vector2 Into;
}

public sealed partial class PlaneWorld
{
    readonly List<BornRay> _born = new();
    int _bornCount;

    /// <summary>Her rays born on rock this step in order.</summary>
    public IReadOnlyList<BornRay> Born => _born.GetRange(0, _bornCount);

    /// <summary>Whether a beam of hers is one born on rock (and which).</summary>
    public BornRay? BornOf(LightEmitter beam)
    {
        for (int i = 0; i < _bornCount; i++)
            if (_born[i].Emitter == beam) return _born[i];
        return null;
    }

    /// <summary>How far a line goes from a point before rock (a sealed wall, a pot) stops it, found to a few centimetres.</summary>
    float RockReach(Vector2 from, Vector2 dir, float range, out bool hit)
    {
        hit = false;
        const float step = 0.3f;
        float open = 0f;
        for (float t = step; t < range; t += step)
        {
            if (!Stops(from + dir * t))
            {
                open = t;
                continue;
            }
            float lo = open, hi = t;
            for (int k = 0; k < 5; k++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Stops(from + dir * mid)) hi = mid;
                else lo = mid;
            }
            hit = true;
            return lo;
        }
        return range;
    }

    /// <summary>
    /// Her rays born on rock (SyncLights, once her beams are placed): each ray of hers that lands on rock takes her path
    /// words there, and the rays born take the others where they land, in turn, up to MostBorn.
    /// </summary>
    void SyncPaths()
    {
        _bornCount = 0;
        var sheet = Beams;
        int bounces = sheet.Mirrors;
        var words = (bounces > 0 ? PathWord.Bounce : 0) | (sheet.GhostThick > 0f ? PathWord.Ghost : 0);
        // (With optics, every ray of hers is divided where it meets a wall: PlaneOpticWalls.cs.)
        bool optics = Options.Optics;
        if (!Defeated && (words != PathWord.None || optics))
        {
            // Her own rays first (as HerBeams gives them), then each born ray in the order it was born.
            var parents = new List<(LightEmitter Beam, float Worth, LightHue Hue, PathWord Taken, int Bounces)>();
            // (Her beam run together as she whirls lands everywhere at once: no rays born of it.)
            if ((words != PathWord.None || optics) && WhirlBlur <= 0f)
                foreach (var (beam, shots) in HerBeams)
                    if (beam.Shining && BornOf(beam) is null) parents.Add((beam, shots, LightHue.None, PathWord.None, 0));
            if (Options.SwitchableLight && Aura.Shining && (words != PathWord.None || optics))
                AddGlowPaths(parents);
            for (int p = 0; p < parents.Count && _bornCount < PathTuning.MostBorn; p++)
            {
                var (beam, worth, hue, taken, bounced) = parents[p];
                float len = RockReach(beam.Position, beam.Direction, beam.Range, out bool hit);
                if (!hit) continue;
                var at = beam.Position + beam.Direction * len;
                // Its light where it lands, against what it had at her bell (light is conserved).
                float falloff = beam.Shape == LightShape.Point ? GlowFalloff(beam, len) : BeamFalloff(beam, len);
                float left = worth * falloff / LightTuning.NearLight;
                var landed = hue;
                // Her light divided where it meets a wall: a mirror, a pane, the biome's rock (PlaneOpticWalls.cs).
                if (optics)
                {
                    int before = _bornCount;
                    bool handled = OpticLanding(beam, at, len, left, landed, taken, bounced, parents);
                    for (int i = before; i < _bornCount; i++) (_born[i].Emitter.LineRadius, _born[i].Emitter.Wakes) = (beam.LineRadius, beam.Wakes);
                    if (handled) continue;
                }
                // Ghost: through a wall thin enough (the reef's rock, not a seal's nor a pot), and on beyond.
                if ((words & PathWord.Ghost) != 0 && (taken & PathWord.Ghost) == 0 && !_rocks.Exists(r => r.Contains(at + beam.Direction * 0.1f))
                    && VaseAt(at + beam.Direction * 0.1f, 0.05f) is null)
                {
                    float through = -1f;
                    for (float t = 0.1f; t <= sheet.GhostThick; t += 0.1f)
                        if (!Stops(at + beam.Direction * t))
                        {
                            through = t;
                            break;
                        }
                    if (through > 0f)
                    {
                        var exit = at + beam.Direction * (through + PathTuning.Off);
                        float reach = beam.Range - len - through;
                        if (reach >= PathTuning.Shortest)
                        {
                            var g = Bear(PathWord.Ghost, at, exit, beam.Direction, reach, beam.HalfAngle, left * sheet.GhostShare, landed, taken | PathWord.Ghost, bounced);
                            g.Into = at;
                            // (As bright as its card says, against the beam it came of; the way to the rock does not count twice.)
                            (g.Emitter.Wakes, g.Emitter.Intensity) = (beam.Wakes * sheet.GhostShare, beam.Intensity * sheet.GhostShare);
                            parents.Add((g.Emitter, g.Worth, g.Hue, g.Taken, g.Bounces));
                        }
                        continue;
                    }
                }
                var back = at - beam.Direction * PathTuning.Off;
                // The way off the rock, as a mirror would send it (straight back off a seal or a pot).
                var n = Map.Gradient(at + beam.Direction * 0.2f);
                n = n.LengthSquared() > 1e-6f ? Vector2.Normalize(n) : beam.Direction;
                var off = SafeNormalize(beam.Direction - 2f * Vector2.Dot(beam.Direction, n) * n);
                if (off == Vector2.Zero) off = -beam.Direction;
                if ((words & PathWord.Bounce) != 0 && bounced < bounces && _bornCount < PathTuning.MostBorn)
                {
                    // (Its reach is that share of hers, however often it has been thrown back.)
                    float reach = bounced == 0 ? beam.Range * sheet.MirrorShare : beam.Range;
                    var b = Bear(PathWord.Bounce, at, back, off, reach, beam.HalfAngle, left * sheet.MirrorShare, landed, taken | PathWord.Bounce, bounced + 1);
                    (b.Emitter.Wakes, b.Emitter.Intensity) = (beam.Wakes * sheet.MirrorShare, beam.Intensity * sheet.MirrorShare);
                    // (Another bounce off it while she has mirrors left: Bounce is the one word a line takes again.)
                    if (b.Bounces < bounces) b.Taken &= ~PathWord.Bounce;
                    parents.Add((b.Emitter, b.Worth, b.Hue, b.Taken, b.Bounces));
                }
            }
        }
        for (int i = _bornCount; i < _born.Count; i++) _born[i].Emitter.Active = false;
    }

    // Sample the radial lamp's incidence on surrounding surfaces. These samples only launch
    // secondary paths. The direct light remains a single point source with the energy split here.
    void AddGlowPaths(List<(LightEmitter Beam, float Worth, LightHue Hue, PathWord Taken, int Bounces)> parents)
    {
        const int Sectors = 12;
        float step = MathF.Tau / Sectors;
        var glow = Aura;
        float worth = HerLightTuning.BeamShots * HerLightPhysics.Punch * LightTuning.GlowShare * LampReserveBoost / Sectors;
        for (int i = 0; i < Sectors; i++)
        {
            float angle = i * step;
            var ray = new LightEmitter
            {
                Owner = Her, Position = glow.Position, Range = glow.Range,
                Direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle)), HalfAngle = step * 0.5f,
            };
            parents.Add((ray, worth, LightHue.None, PathWord.None, 0));
        }
    }

    /// <summary>The next born ray, set out (its emitter made, registered as hers and dark to light-seekers, when first needed).</summary>
    BornRay Bear(PathWord word, Vector2 at, Vector2 from, Vector2 dir, float reach, float half, float worth, LightHue hue, PathWord taken, int bounces)
    {
        if (_bornCount == _born.Count)
            _born.Add(new BornRay
            {
                Emitter = Lights.Add(new LightEmitter
                {
                    Owner = Her, Shape = LightShape.Cone, Intensity = LightTuning.BeamIntensity, Active = false, Drinkable = false,
                }),
            });
        var r = _born[_bornCount++];
        r.Word = word;
        r.At = at;
        r.Worth = worth;
        r.Hue = hue;
        r.Taken = taken;
        r.Bounces = bounces;
        r.Into = default;
        var e = r.Emitter;
        e.Position = from;
        e.Direction = dir;
        e.Range = MathF.Max(reach, 0.1f);
        e.HalfAngle = half;
        e.LineRadius = 0f;
        e.Intensity = LightTuning.BeamIntensity * Math.Clamp(worth / HerLightTuning.BeamShots, 0.15f, 1f);
        e.Active = true;
        return r;
    }
}
