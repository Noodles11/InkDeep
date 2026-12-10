# Light Reach Tiers Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lumens gathered during a dive raise Clementine's light through six tiers (glow reach, beam reach and width,
neon tail length), marked by a burst and shown by a thin HUD line.

**Architecture:** A per-dive count `PlaneRun.Gathered` (never spent) feeds a pure tier function in a new
`LightTierTuning`. The sim applies the tier as its own multiplier where her aura and beam are set, and raises an event
per tier crossed. The view reads the tier for tail length, the HUD line and the burst.

**Tech Stack:** Godot 4.7 .NET (C#), deterministic sim in `src/Core`, xUnit in `src/Core.Tests`, shaders in
`assets/shaders`.

**Spec:** `docs/superpowers/specs/2026-12-10-light-reach-tiers-design.md`

## Global Constraints

- Thresholds in lumens gathered this dive: **1, 2.5, 4.5, 7, 10, 14** (tier 0 below 1, tier 6 at 14 and above).
- Per tier: glow reach **+8%**, beam reach **+6%**, beam half-angle **+1.5°** (still capped at
  `LightTuning.MaxHalfAngleDeg`, 35°), neon tail life **+15%**. Multiplied (reach, life) or added (angle) per tier
  reached: at tier n, reach × (1 + 0.08 n), beam × (1 + 0.06 n), angle + 1.5 n, tail life × (1 + 0.15 n).
- The tier follows lumens **gathered**, never lumens held: spending (damage, firing, the beam) never lowers it.
- Per dive only: `Gathered` is saved with the suspended run, never on the jelly. `Run.Energy` and its existing uses
  stay unchanged.
- No text names the tier anywhere (no caption, no stat-sheet line). The burst deals no damage.
- Art: the burst is her light (warm gold to white, `HerColor.Light` or the weapon tint), never the ink look.
- Do not commit (the user commits only when they ask). Build `dotnet build OctoShoots.csproj` and test
  `dotnet test src/Core.Tests` at the end of each task.
- Another session edits this checkout: edit on top of what is there, never revert unrelated changes.

## Review Focus

- One pickup crossing two thresholds at once (e.g. gathered 0.9 → 2.6): two `LightTierReached` events, tier 2.
- Gathering past the top tier: tier stays 6, `Progress` is 1, no further events.
- Quitting and resuming mid-dive keeps the tier (the suspended run round-trips `Gathered`).
- A beam already at the 35° cap from pearls: the tier adds nothing to its angle and never pushes it past 35°.
- A new dive after death starts at tier 0 while `Run.Energy` carries over.

---

### Task 1: The count, the tiers and the event (Core)

**Files:**
- Create: `src/Core/Plane/PlaneLightTiers.cs`
- Modify: `src/Core/Plane/PlaneRun.cs` (beside `Energy`, ~line 108)
- Modify: `src/Core/Plane/PlaneSpecks.cs:243`, `src/Core/Plane/PlaneFlora.cs:299` (the two `Run.Energy +=` sites)
- Modify: `src/Core/Plane/PlaneWorld.cs:96-101` (`PlaneEventType`: append `LightTierReached`)
- Test: `src/Core.Tests/LightTierTests.cs` (new)

**Interfaces:**
- Produces:
  - `public static class LightTierTuning` with `public static readonly float[] Thresholds = { 1f, 2.5f, 4.5f, 7f, 10f, 14f };`,
    `public const float GlowStep = 0.08f, BeamStep = 0.06f, AngleStepDeg = 1.5f, TailStep = 0.15f;`,
    `public static int Top => Thresholds.Length;`,
    `public static int TierOf(float gathered)`, `public static float Progress(float gathered)` (0..1 toward the next
    tier, 1 at the top).
  - `PlaneRun.Gathered` (`public float Gathered { get; set; }`): lumens gathered this dive.
  - `PlaneWorld.LightTier` (`public int LightTier => LightTierTuning.TierOf(Run.Gathered);`).
  - `void PlaneWorld.GatherLight(float worth, Vector2 at)`: adds `worth` to `Run.Energy` and `Run.Gathered`, and adds
    one `PlaneEvent(PlaneEventType.LightTierReached, at, Vector2.Zero, tier)` per threshold crossed, in order.
  - `PlaneEventType.LightTierReached` (Size: the tier reached).

- [ ] **Step 1: Write the failing tests** in `LightTierTests.cs` (world setup as in `LumenTests.World()`):
  - `TierOf_follows_the_thresholds`: `TierOf(0f)==0`, `TierOf(0.99f)==0`, `TierOf(1f)==1`, `TierOf(2.49f)==1`,
    `TierOf(2.5f)==2`, `TierOf(13.99f)==5`, `TierOf(14f)==6`, `TierOf(100f)==6`.
  - `Progress_runs_from_one_tier_to_the_next`: `Progress(0f)==0`, `Progress(0.5f)==0.5f`, `Progress(1.75f)==0.5f`
    (halfway 1→2.5), `Progress(14f)==1`, `Progress(50f)==1` (each within 1e-4).
  - `Gathering_a_speck_raises_gathered_and_spending_never_lowers_the_tier`: place a speck worth 1.2 on her, step;
    assert `Run.Gathered≈1.2`, `LightTier==1`, `Run.Energy` rose by 1.2; then hurt her (`Player.Hp -= 50`) and step a
    few times firing; assert `Run.Gathered≈1.2` and `LightTier==1`.
  - `One_pickup_across_two_thresholds_raises_two_events`: set `Run.Gathered=0.9f`; speck worth 1.7; step; assert two
    `LightTierReached` events with Size 1 then 2, and `LightTier==2`.
  - `Past_the_top_no_more_events`: `Run.Gathered=14.5f`; speck worth 1; step; assert no `LightTierReached`,
    `LightTier==6`.

- [ ] **Step 2: Run them to see them fail**
  Run: `dotnet test src/Core.Tests --filter "FullyQualifiedName~LightTierTests"` — Expected: build errors
  (`LightTierTuning` not defined).

- [ ] **Step 3: Implement** `LightTierTuning`, `PlaneRun.Gathered`, `PlaneWorld.LightTier`, `GatherLight`, and the
  enum value; replace both `Gain(...)`-adjacent `Run.Energy += x` lines with `GatherLight(x, position)` (the speck's
  and the flora's position), keeping their `Gain` calls and `SpeckGathered` events as they are.

- [ ] **Step 4: Run them to see them pass**, then the whole suite
  Run: `dotnet test src/Core.Tests` — Expected: all pass.

### Task 2: What a tier does to her light (Core)

**Files:**
- Modify: `src/Core/Plane/PlaneLight.cs` — `PlaceAura` (~765: aura `Range`), the beam step (~799: beam `Range`;
  ~807: `halfDeg`)
- Test: `src/Core.Tests/LightTierTests.cs`

**Interfaces:**
- Consumes: `PlaneWorld.LightTier`, `LightTierTuning.GlowStep/BeamStep/AngleStepDeg`, `LightTuning.MaxHalfAngleDeg`.
- Produces: aura range × `(1 + GlowStep * LightTier)`; beam range × `(1 + BeamStep * LightTier)`;
  `halfDeg = Min(<as now> + AngleStepDeg * LightTier, MaxHalfAngleDeg)` (the tier's degrees added before the cap).

- [ ] **Step 1: Write the failing tests**
  - `A_tier_lengthens_her_glow_and_beam`: a world with her beam on (as `BeamStatTests` sets it up); record
    `Aura.Range`, `Beam.Range`, `Beam.HalfAngle` at tier 0; set `Run.Gathered = 1f`, step; assert aura range ×1.08,
    beam range ×1.06 (within 1e-3 relative), half-angle +1.5° (within 0.01°).
  - `The_tier_never_widens_the_beam_past_its_cap`: a loadout whose `ShotSize` stat puts `halfDeg` at the cap (or set
    the stat high), `Run.Gathered = 14f`; assert `Beam.HalfAngle <= MaxHalfAngleDeg` in radians + 1e-4, ignoring
    later width factors by comparing against tier 0 with the same loadout (no change).

- [ ] **Step 2: Run them to see them fail** (`--filter "FullyQualifiedName~LightTierTests"`): the two new tests fail
  on the ranges.

- [ ] **Step 3: Implement** the three multipliers at the named sites.

- [ ] **Step 4: Run the whole suite**: all pass.

### Task 3: The tier is kept through a quit, and a new dive starts at 0

**Files:**
- Modify: `src/Core/Saves/SaveData.cs:219` (`SuspendedRun`: add `public float Gathered { get; set; }` beside `Energy`)
- Modify: `src/Game/TopDown/TopDownMain.cs:880` (save: `Gathered = _run.Gathered`) and `:1726` (restore:
  `_run.Gathered = saved.Gathered;` beside `LoadGrowth`)
- Test: `src/Core.Tests/LightTierTests.cs`

**Interfaces:**
- Consumes: `PlaneRun.Gathered`.
- Produces: `SuspendedRun.Gathered` (float, default 0; an older save without it reads 0).

- [ ] **Step 1: Write the failing tests**
  - `The_suspended_run_keeps_what_she_gathered`:
    `SaveCodec.Deserialize(SaveCodec.Serialize(new SaveFile { Run = new SuspendedRun { Gathered = 4.6f } })).Run!.Gathered`
    equals 4.6 within 1e-4.
  - `A_new_run_starts_with_nothing_gathered`: a `new PlaneRun(catalog, tuning)` after `BeginWithTreasures` with
    `Energy = 9f` set on it (as a jelly's carried energy is): assert `Gathered == 0` and `LightTierTuning.TierOf(run.Gathered) == 0`.

- [ ] **Step 2: Run to see the codec test fail** (property missing).

- [ ] **Step 3: Implement** the property and the two `TopDownMain` lines. Do not add `Gathered` to the jelly
  (`SaveDive`).

- [ ] **Step 4: Build and run the suite**: `dotnet build OctoShoots.csproj` 0 errors; tests all pass.

### Task 4: How it looks — tails, the burst, the HUD line, a debug flag (Game)

**Files:**
- Modify: `src/Game/TopDown/LightTrails.cs` — neon trail life (`Feed`: `Mathf.Clamp(LifeOf(shot), NeonLeast, NeonMost)`)
  × `(1 + LightTierTuning.TailStep * tier)`; add `public int Tier { get; set; }` on `LightTrails` (set by CombatView).
- Modify: `src/Game/TopDown/CombatView.cs` — `Sync(world)` sets `_trails.Tier = world.LightTier`; new
  `public void TierBurst(System.Numerics.Vector2 at, float reach)`.
- Modify: `src/Game/TopDown/TopDownMain.cs` — event loop (~2776): on `LightTierReached` call
  `_combat.TierBurst(e.Position, <her aura's range>)`, `_sfx.PlayGather()` at a higher pitch or a chime of your choice
  from `Sfx`, `_haptics.Pulse(0.25f, 0.15f, 0.12f)`; argument parsing (~768): `--light-tier=N` sets
  `_run.Gathered = LightTierTuning.Thresholds[N-1]` once the run exists (beside `_startPearls`, ~1711; N=0 leaves it).
- Modify: `src/Game/TopDown/HudView.cs` — a thin gold line under the lumen bar (same width, ~3 px, a gap of ~4 px)
  filling left to right with `Progress`, and six small pips at its right end, one lit per tier; set each frame from
  `Track(world, ...)` (~292). Shown when the lumen gauge is (`_adventure`), and arriving with it (`Arrive`).
- Test: visual (captures).

**Interfaces:**
- Consumes: `PlaneWorld.LightTier`, `LightTierTuning.Progress`, `LightTierTuning.Top`, `PlaneEventType.LightTierReached`,
  `PlaneRun.Gathered`, `LightTierTuning.Thresholds`.

- [ ] **Step 1: Implement the tails** (`LightTrails.Tier`, the life factor).
- [ ] **Step 2: Implement `TierBurst`**: a ring of her light (`HerColor.WeaponTint ?? HerColor.Light`) expanding
  from her to `reach` and fading within 0.6 s, laid on her plane. Reuse `Shockwave(at, reach, 0.6f, visibleRing: true,
  refract: false)` if its ring reads as light; otherwise neon `LightTrails` strokes around a circle growing with age.
  No damage, no text.
- [ ] **Step 3: Implement the HUD line and pips** in `HudView`.
- [ ] **Step 4: Implement `--light-tier=N`** and the event handling.
- [ ] **Step 5: Build**: `dotnet build OctoShoots.csproj` — 0 errors.
- [ ] **Step 6: Capture and look**: run the Godot console build (`Godot_v4.7.2-stable_mono_win64_console.exe --path .
  -- --seed=ORRERY7B --run-depth=1 --dbg-shadow --calm --shoot --dbg-zoom=10 --capture=<dir> --frames=40,60,80`) twice, `--light-tier=0` and `--light-tier=6`; compare: longer beam and
  glow, longer tails, the HUD line full with six pips at tier 6, empty with none at tier 0. Then a run without the flag
  picking up specks to see one burst (frames around a pickup crossing 1 lumen).

### Task 5: Version and docs

**Files:**
- Modify: `src/Game/GameVersion.cs` (next minor version after the current one)
- Modify: `docs/GAME.md` — the lumens section (a "Light tiers" bullet: count, thresholds, effects, HUD line, burst,
  per dive) and a changelog entry at the top of the list.
- Modify: `docs/LIGHT-AND-GRAPH.md` — her light's reach: the tier factors on aura range, beam range and half-angle.
- Modify: `docs/superpowers/specs/2026-12-10-light-reach-tiers-design.md` — Status: built, with the version.

- [ ] **Step 1: Bump the version and write the docs.**
- [ ] **Step 2: Final check**: `dotnet build OctoShoots.csproj` 0 errors; `dotnet test src/Core.Tests` all pass.
