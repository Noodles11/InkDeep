using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InkDeep.Core.Items;

namespace InkDeep.Core.Plane;

/// <summary>One number a pearl would change: what it is now and with the pearl, whether that is better, and how much it changes (to sort by).</summary>
public readonly record struct CardLine(string Name, string Before, string After, bool Better, float Change);

/// <summary>
/// What a pearl would do to what she has now, told before she takes it (docs/PEARLS.md, "Before she takes it"): the
/// numbers that change, the most changed first, the pearl's price in words, and the synergies it leads to. Read from her
/// real loadout with and without it (against the copy or the active pearl it would replace).
/// </summary>
public sealed record PearlCard(IReadOnlyList<CardLine> Lines, string Price, IReadOnlyList<string> Builds)
{
    /// <summary>At most this many lines, and this many synergies.</summary>
    public const int Most = 5, MostBuilds = 2;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static PearlCard Of(PlaneRun run, ItemDef pearl)
    {
        var after = run.Taking(pearl.Key);
        var now = run.Loadout;
        var then = run.LoadoutOf(after);
        var all = Gun(GunSheet.Of(now, run.Tuning), GunSheet.Of(then, run.Tuning))
            .Concat(Lamp(BeamSheet.Of(now), BeamSheet.Of(then), run))
            .Concat(Body(now, then, run.Tuning))
            .Concat(Used(ActiveSheet.Of(now), ActiveSheet.Of(then)))
            .OfType<CardLine>().OrderByDescending(l => l.Change).ToList();
        var lines = all.Take(Most).ToList();
        // (Both what it gives and what it costs are always told.)
        foreach (bool better in new[] { true, false })
            if (lines.Count == Most && lines.All(l => l.Better != better) && all.Find(l => l.Better == better) is { Name: not null } missing) lines[^1] = missing;
        var held = after.Select(ItemDef.PearlOf).ToHashSet();
        var builds = (run.Catalog?.Synergies ?? Enumerable.Empty<SynergyDef>()).Where(s => s.Requires.Contains(pearl.Id))
            .Select(s => (Synergy: s, Missing: s.Requires.Where(id => !held.Contains(id)).ToList()))
            .OrderBy(s => s.Missing.Count).Take(MostBuilds)
            .Select(s => s.Missing.Count == 0 ? $"{s.Synergy.Name}: complete. {s.Synergy.Description}."
                : $"{s.Synergy.Name}: {s.Synergy.Requires.Count - s.Missing.Count} of {s.Synergy.Requires.Count} (needs {string.Join(", ", s.Missing.Select(id => run.Catalog![id].Name))})");
        // (An active pearl takes the place of the one she carries: said with its price.)
        string price = ItemCaption.Price(pearl);
        if (pearl.Kind == ItemKind.Active && now.Active is { } old && old.Id != pearl.Id) price = $"Takes the place of {old.Name}. {price}";
        return new PearlCard(lines, price, builds.ToList());
    }

    static IEnumerable<CardLine?> Gun(GunSheet a, GunSheet b)
    {
        yield return Number("Damage a volley", a.Damage, b.Damage, "0");
        yield return Number("Lumens per 100 volleys", a.Lumens * 100f, b.Lumens * 100f, "0.00", lower: true);
        yield return Number("Range", a.Range, b.Range, "0", " m");
        yield return Number("Shot speed", a.Speed, b.Speed, "0", " m/s");
        yield return Number("Wait between volleys", a.Wait, b.Wait, "0.00", " s", lower: true);
        if (a.ChargeTime > 0f || b.ChargeTime > 0f)
        {
            yield return Number("Time to a full charge", a.ChargeTime, b.ChargeTime, "0.0", " s", lower: true);
            yield return Number("Damage, fully charged", a.FullDamage, b.FullDamage, "0");
            yield return Number("Range, fully charged", a.FullRange, b.FullRange, "0", " m");
        }
        if (a.SpinTime > 0f || b.SpinTime > 0f)
        {
            yield return Number("Time to full speed", a.SpinTime, b.SpinTime, "0.0", " s", lower: true);
            yield return Number("Volleys a second, at most", a.TopRate, b.TopRate, "0");
            yield return Number("Lumens a minute of fire", a.TopLumens, b.TopLumens, "0.00", lower: true);
            yield return Number("Shots stray by", a.Stray, b.Stray, "0", "°", lower: true);
        }
        yield return Number("Bounces off rock", a.Bounces, b.Bounces, "0");
        yield return Number("Force left by a bounce", a.BounceKeep * 100f, b.BounceKeep * 100f, "0", "%");
        yield return Word("Passes through creatures", a.Pierces ? 2 : a.PiercesCharged ? 1 : 0, b.Pierces ? 2 : b.PiercesCharged ? 1 : 0, "no", "fully charged", "yes");
        yield return Word("Pushes creatures away", a.Pushes ? 1 : 0, b.Pushes ? 1 : 0, "no", "yes");
        yield return Number("Splits on impact into", a.Pieces, b.Pieces, "0");
        yield return Number("Each piece's damage", a.PieceShare * 100f, b.PieceShare * 100f, "0", "%");
        yield return Number("Damage up close", a.Near * 100f, b.Near * 100f, "0", "%");
        yield return Number("Damage far off", a.Far * 100f, b.Far * 100f, "0", "%");
        yield return Number("Burst where a shot ends", a.Bang, b.Bang, "0.0", " m");
        yield return Number("Its bang wakes sleepers within", a.Wakes, b.Wakes, "0", " m", lower: true);
        yield return Number("Blast", a.Blast, b.Blast, "0.0", " m");
        yield return Number("Fuse", a.Blast > 0f ? GrenadeTuning.Fuse : 0f, b.Blast > 0f ? GrenadeTuning.Fuse : 0f, "0.0", " s", lower: true);
        yield return Number("Shove wave", a.Shove, b.Shove, "0.0", " m");
    }

    static IEnumerable<CardLine?> Lamp(BeamSheet a, BeamSheet b, PlaneRun run)
    {
        // (Her beam as it is on this dive: her light's tier makes it longer and wider.)
        int tier = LightTierTuning.TierOf(run.Gathered);
        float length = LightTuning.BeamReach * run.BeamReach * (1f + LightTierTuning.BeamStep * tier);
        float width = 2f * MathF.Min(LightTuning.BeamHalfAngleDeg + LightTierTuning.AngleStepDeg * tier, LightTuning.MaxHalfAngleDeg);
        var (p, q) = (a.Rays[0], b.Rays[0]);
        yield return Number("Beam length", length * p.Reach, length * q.Reach, "0", " m");
        yield return Number("Beam width", width * p.Width, width * q.Width, "0", "°");
        yield return Number("Beams", a.Rays.Count, b.Rays.Count, "0");
        yield return Number("Brightness of each beam", p.Bright * 100f, q.Bright * 100f, "0", "%");
        yield return Word("A beam behind her", Astern(a), Astern(b), "no", "yes");
        yield return Number("Reflections off rock", a.Mirrors, b.Mirrors, "0");
        yield return Number("Light kept by a reflection", a.MirrorShare * 100f, b.MirrorShare * 100f, "0", "%");
        yield return Number("Shines through rock", a.GhostThick, b.GhostThick, "0", " m");
        yield return Number("Light beyond the rock", a.GhostShare * 100f, b.GhostShare * 100f, "0", "%");
        yield return Number("Light stays where it ended", a.PoolLife, b.PoolLife, "0.0", " s");
        yield return Number("Burns a creature's corruption by", a.BurnMost * 100f, b.BurnMost * 100f, "0", "%");
        // (Only against the wait she has now: before her first Burning Glass there is none.)
        if (a.BurnFocus > 0f) yield return Number("Held on it before it burns", a.BurnFocus, b.BurnFocus, "0.0", " s", lower: true);
        yield return Word("Wakes the creature it burns", a.BurnFocus > 0f ? 1 : 0, b.BurnFocus > 0f ? 1 : 0, "no", "yes") is { } burns ? burns with { Better = !burns.Better } : null;
        yield return Word("Her beam wakes sleepers", a.Ember ? 0 : 1, b.Ember ? 0 : 1, "no", "yes") is { } wakes ? wakes with { Better = !wakes.Better } : null;
        yield return Number("Holds hunters back", a.Hold * 100f, b.Hold * 100f, "0", "%");
        yield return Number("Her lamp uses her light", a.Fade * 100f, b.Fade * 100f, "0", "%", lower: true);
    }

    static IEnumerable<CardLine?> Body(Loadout now, Loadout then, Tuning t)
    {
        var (a, b) = (BodySheet.Of(now), BodySheet.Of(then));
        float Speed(Loadout l) => t.PlaneCruiseSpeed * l.Stats.Speed;
        float Dash(Loadout l, BodySheet s) => Speed(l) * t.DashMultiplier * t.DashCoast * s.DashLength;
        float Wait(Loadout l, BodySheet s) => t.DashCooldown * l.Stats[Stat.DashCooldown] * s.DashWait;
        yield return Number("Swim speed", Speed(now) * a.Swim, Speed(then) * b.Swim, "0.0", " m/s");
        yield return Number("Dash length", Dash(now, a), Dash(then, b), "0.0", " m");
        yield return Number("Dash ready again after", Wait(now, a), Wait(then, b), "0.00", " s", lower: true);
        yield return Number("Dashes in a row", a.Strokes, b.Strokes, "0");
        yield return Word("Dashes through creatures", a.Through ? 1 : 0, b.Through ? 1 : 0, "no", "yes");
        yield return Number("Lumens a dash", a.DashCost, b.DashCost, "0.###", lower: true);
        yield return Number("A hit takes", a.Hits * 100f, b.Hits * 100f, "0", "%", lower: true);
        yield return Number("Of it left to gather back", a.Regrow * 100f, b.Regrow * 100f, "0", "%");
        if (a.Regrow > 0f) yield return Number("It floats for", a.RegrowTime, b.RegrowTime, "0", " s");
        yield return Number("Lumens come to her from", now.Stats[Stat.LumenMagnet] + a.Magnet, then.Stats[Stat.LumenMagnet] + b.Magnet, "0.#", " m");
        yield return Number("Speed they come at", a.Pull * 100f, b.Pull * 100f, "0", "%");
        yield return Number("Lumens she can carry", now.Stats[Stat.LumenCarry] + a.Carry, then.Stats[Stat.LumenCarry] + b.Carry, "0.##");
        yield return Number("Her last spark shines at", a.Spark * 100f, b.Spark * 100f, "0", "%");
        yield return Number("A dash leaves a double for", a.Double, b.Double, "0.0", " s");
        if (a.DoubleDraw > 0f) yield return Number("It draws hunters from", a.DoubleDraw, b.DoubleDraw, "0", " m");
        yield return Number("Her lamp out after a dash", a.DoubleDark, b.DoubleDark, "0.0", " s", lower: true);
    }

    static IEnumerable<CardLine?> Used(ActiveSheet? a, ActiveSheet? b)
    {
        if (b is null) yield break;
        yield return Number("Lumens a use", a?.Cost ?? 0f, b.Cost, "0.00", lower: true);
        // (Another pearl does another thing: only two of a kind compare.)
        if (a is null || a.Id != b.Id) yield break;
        yield return Number("It lasts", a.Time, b.Time, "0.#", " s");
        yield return b.Reach >= ActivePearls.PingWhole ? new CardLine("It reaches", a.Reach.ToString("0.#", Inv) + " m", "the whole depth", true, 1f) : Number("It reaches", a.Reach, b.Reach, "0.#", " m");
        yield return Word("She can shoot inside", a.Shoots ? 1 : 0, b.Shoots ? 1 : 0, "no", "yes");
        yield return Word("Throws off what touches it", a.Throws ? 1 : 0, b.Throws ? 1 : 0, "no", "yes");
        yield return Word("Wakes or calls nobody", a.Quiet ? 1 : 0, b.Quiet ? 1 : 0, "no", "yes");
        yield return Number("Each one's damage", a.Share * 100f, b.Share * 100f, "0", "%");
        yield return Number("Creatures stay on the map", a.Marks, b.Marks, "0", " s");
    }

    static int Astern(BeamSheet sheet) => sheet.Rays.Any(r => MathF.Abs(r.Offset) > 3f) ? 1 : 0;

    /// <summary>A number's line, or none where it reads the same before and after. (One that comes from nothing counts as a change of ×e.)</summary>
    static CardLine? Number(string name, float before, float after, string format, string unit = "", bool lower = false)
    {
        string a = before.ToString(format, Inv) + unit, b = after.ToString(format, Inv) + unit;
        return a == b ? null : new CardLine(name, a, b, after > before != lower, before <= 0f || after <= 0f ? 1f : MathF.Abs(MathF.Log(after / before)));
    }

    static CardLine? Word(string name, int before, int after, params string[] words) =>
        before == after ? null : new CardLine(name, words[before], words[after], after > before, 1f);
}
