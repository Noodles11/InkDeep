# Light reach tiers: design

Status: built in 0.227.0 (approved 2026-12-10, with no caption on reaching a tier and no stat-sheet line).

## Intent

Clementine no longer grows with her lumens (her body size is dormant since 0.225.0). Collecting lumens needs a reward
that reads as progress, fits the game's core idea (her light reveals the reef), and never wobbles during a fight. Her
**light** grows instead: as she gathers lumens during a dive, her light steps up through tiers. Her glow reaches
further, her beam reaches further and opens wider, and her shots' neon tails lengthen. A burst of her light marks each
new tier.

## Goals

- Each lumen picked up during a dive moves her toward the next tier. Every dive starts at tier 0 and brightens as she
  explores.
- A tier is a clear, felt step, not a smooth creep.
- Spending lumens (her health, her beam, her shots) never lowers a tier: the tier follows lumens **gathered**, not
  lumens **held**.
- The tier shows on the HUD, and reaching one is a visible moment.

## Non-goals

- No progress that carries over between dives (the user chose "one run"). The jelly's lifetime energy (`Run.Energy`)
  and what it already does stay as they are.
- No body growth and no camera zoom (dormant, `PlaneOptions.LumenSize`).
- No spending menu: the dormant growth drawer (`GrowthMenu`, `PlaneRun.Grow`) stays dormant.

## Anti-goals

- A tier must never drop in a fight. If it can go down, the design has failed even if the numbers work.
- The burst must not out-glow her for more than its moment, and must not read as a corruption effect (ink look).
- Tiers must not make pearls feel weaker. The tier's step is the same size whatever pearls she holds.

## Approaches considered

1. **Its own multiplier (chosen).** A tier number from the dive's gathered lumens. Each tier raises glow reach, beam
   reach and beam width by a fixed step, applied where those are set, as the Oil Lamp's beam reach is now
   (`Run.BeamReach`). The view reads the same tier for the tails, HUD and burst. Simple, testable, independent of pearl
   balance.
2. **A hidden stat bonus.** Each tier adds an invisible pearl-like bonus to the Glow and Range stats. The stat sheet and
   stacking come for free, but those stats go through a square root and mix with pearls, so a tier would feel smaller the
   more pearls she holds, and pearl captions and balance would tangle with it. Rejected.
3. **Looks only** (brighter, no gameplay). Not progression. Dropped.

## How it works

### The count

- `PlaneRun.Gathered` (new, float): lumens gathered this dive. Added to wherever `Run.Energy` is added to now (a
  speck gathered, `PlaneSpecks.cs`; a flora gift, `PlaneFlora.cs`), never taken from.
- It is saved with the dive (the suspended run, beside `Energy`), so quitting and resuming mid-dive keeps the tier.
- It is **not** saved on the jelly: a new dive starts at 0.

### The tiers (`LightTierTuning`, new, in `src/Core/Plane`)

- Thresholds in gathered lumens: **1, 2.5, 4.5, 7, 10, 14** (six tiers; tier 0 below 1). Gaps widen, as later depths
  hold more lumens (a depth's scatter is about 1.2 lumens at Depth 1 and about 3.6 at Depth 11; a full dive is about 26
  if she takes everything). Expect tier 1 on the first depth and tier 6 late in a thorough dive.
- `LightTierTuning.TierOf(float gathered) -> int` and `Progress(float gathered) -> float` (0..1 toward the next tier;
  1 at the top tier).
- `PlaneWorld.LightTier` (int) reads it from `Run.Gathered`.

### What a tier does (per tier, multiplied in)

| Effect | Per tier | At tier 6 | Where |
|---|---|---|---|
| Glow reach | +8% | ×1.48 (5.5 m → 8.1 m) | aura `Range`, `PlaneLight.cs` (~765) |
| Beam reach | +6% | ×1.36 (16 m → 21.8 m) | beam `Range`, `PlaneLight.cs` (~799) |
| Beam half-angle | +1.5° | +9° (22° → 31°) | `halfDeg`, `PlaneLight.cs` (~807), still capped at `MaxHalfAngleDeg` 35° |
| Neon tail life | +15% | ×1.9 | `LightTrails` neon life (`NeonLeast`/`NeonMost`) |

Beam reach and width are gameplay: what her beam reaches it burns and reveals. Glow reach shows creatures sooner.

### Reaching a tier

- The sim adds an event, `LightTierReached` (Size: the new tier), the step her count crosses a threshold.
- The view answers with a burst of her own light: a ring of her colour expanding from her to the new glow reach and
  fading within about 0.6 s, a soft chime and a light haptic tap. No caption or other text. It deals no damage (a damaging pulse would be a separate design).

### The HUD

- The main bar keeps showing her lumens as now (it is her health).
- New: a thin gold line under the main bar, as wide as it, filling toward the next tier, with six small pips at its
  right end, one lit per tier reached. At the top tier the line stays full.

```
 ════════════════[ white lumens ]════════════════      <- main bar, unchanged
 ━━━━━━━━━━━━━━━━━━──────────────────────  ●●●○○○       <- tier progress + pips
```

- No text anywhere names the tier (no stat-sheet line, no caption): the line and its pips are the whole readout.

### Debug

- `--light-tier=N` (captures) and the F1 debug menu set the tier by setting `Run.Gathered` to that tier's threshold.

## Constraints

- Sim changes stay deterministic in `src/Core` with xUnit tests (`dotnet test src/Core.Tests`).
- Art rules: the burst is her light (warm gold to white); nothing out-glows her except a moment of cleansing, and this
  is her own moment.
- Bump `GameVersion` and update GAME.md (the lumens section and changelog) and LIGHT-AND-GRAPH.md (her light's reach).

## Tests (Core)

- `TierOf` at, just below and just above each threshold; 0 below the first; 6 at and past the last.
- Gathering specks raises `Run.Gathered` and the tier; spending lumens (taking damage, firing) leaves both unchanged.
- The aura's and beam's range and the beam's half-angle grow by the stated steps from tier 0 to tier 1, and the
  half-angle stays within 35°.
- `LightTierReached` fires once per threshold crossed (twice if one pickup crosses two).
- A new dive starts at tier 0 while `Run.Energy` carries over.

## Left to the builder

- The burst's exact look and sound choice within the rules above.
- The HUD line's exact styling (thickness, spacing, pip shape) within the sketch.
- Where the per-tier factors are applied in code, as long as the table holds and pearls stack on top unchanged.

## My calls (for the user to check)

- Thresholds 1 / 2.5 / 4.5 / 7 / 10 / 14 and the per-tier steps in the table.
- The burst is visual only (no damage).
- The main HUD bar stays her lumens; the tier gets its own thin line, with no text.
- The existing lifetime effects of `Run.Energy` (1% glow strength per lumen held, the beam's look brightening) stay as
  they are.
