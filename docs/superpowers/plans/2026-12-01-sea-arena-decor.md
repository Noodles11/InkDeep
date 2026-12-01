# Sea Arenas and Decorated Reef Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** No boss sublevel: every open level holds an optional boss arena placed like a place (a broad nudged area behind a boss seal), and the open reef is decorated like "The Approach".

**Architecture:** `ReefPlaces` gains one arena per slice (seeded by reef seed + slice), shaped by field nudges so mesh and sim agree; the lair goes. `PlaneWorld` gains a sea arena (boss + seal placed when its tile comes into the window, moved with the window). Open-level decoration reads a per-column surface of the tile's 3D density instead of the slice ramp.

**Tech Stack:** Godot 4.7.2 .NET C#, xUnit (`src/Core.Tests`).

**Spec:** `docs/superpowers/specs/2026-12-01-sea-arena-decor-design.md`

## Global Constraints

- Core (`src/Core`) stays deterministic and Godot-free; pure functions safe on any thread (tiles build on workers).
- Same seed → same arena, nudges and decoration whatever order tiles stream in.
- Arena disc radius `CaveLayout.ArenaRadius` (15 m); door width `CaveLayout.ArenaDoor`; seal `new WeakRock(at, doorHalf + TopDownGenerator.SealPast, -1, facing, TopDownGenerator.SealThick, SealKind.Boss)`, `SealTuning.BossHits` hits.
- Arena centre about `ReefPlaces.LairOut` (90 m, rename to `ArenaOut`) from the slice origin; no place within `ReefPlaces.Apart` (36 m) of its ring.
- No trap: start, landings, places are never inside the arena's ring or cut off by it.
- Boss optional: the arena never blocks diving (`ExitOpen` stays true on open levels; `CanDive` unaffected).
- CLAUDE.md boss rules: corrupted pearl is the only weak spot; on defeat it is cleansed and left at its exact place (`Placed`); no other creature inside the arena during the fight; boss shots are ink.
- Tutorial rift level: no arena.
- Before each commit: `dotnet build OctoShoots.csproj` and `dotnet test src/Core.Tests` both pass.
- Final task bumps `src/Game/GameVersion.cs` to `0.129.0` and updates GAME.md (§ open levels: places, lair, no traps; boss level step), DIVE.md, and any doc describing the lair or the boss level. Never edit `docs/archive/`.

## Review Focus

1. Landing from a dive onto the slice below when the arena of that slice is near the drop point: she must not land in the arena or its ring (Task 1 test).
2. Window shift during a boss fight: boss, its stands/sacs/lamps/shots, seal and arena centre all move by the same offset (Task 2 test).
3. Arena out of the window then back: a freed boss stays freed, its pearl reward not duplicated (Task 2 test).
4. Sea life and places never spawn inside the arena (Task 2 test; Task 1 spacing test).
5. Decoration never floats: every item lies within 0.5 m of the density's zero contour (Task 4 test on the surface function).

---

### Task 1: The arena as a place of the volume (Core); lair removed

**Files:**
- Modify: `src/Core/Gen/TopDown/ReefPlaces.cs`, `src/Core/Gen/TopDown/OpenSea.cs`
- Test: `src/Core.Tests/ReefPlacesTests.cs`, `src/Core.Tests/OpenSeaTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record ReefArena(Vector2 At, float Radius, Vector2 Door, Vector2 Outside)` — `At` centre, `Door` unit vector from centre to the door, `Outside` reachable diveable water outside the door (sea metres).
  - `public static ReefArena ReefPlaces.ArenaOf(long reefSeed, int slice, double cutoff)` (cached, any thread).
  - `public ReefArena? ReefPlaces.Arena` (null when the places were made with `arena: false`).
  - `ReefPlaces(ulong seed, long reefSeed, int slice, double cutoff, bool arena = true)`; `OpenSea(..., bool arena = true)`; `OpenSea.Arena => Places.Arena`.
  - `public static WeakRock ReefPlaces.SealOf(ReefArena a)` — the door's boss seal (sea metres).
  - `ReefPlaces.Nudges(x0, z0, reach)` includes the arena's water disc, ring rock and corridor water.
  - `ReefPlaces.Reachable(..., ReefArena? arena = null)` / `Settle(..., ReefArena? arena = null)`: cells inside `arena.Radius + RingWidth` of the centre count as not water.
- Removes: `ReefPlaces.Lair`, `LairOut` (→ `ArenaOut`), `OpenSea.DigHole` and the lair hole in `Fill` (Fill leaves `map.Holes` empty and `map.Shaft` the off-map dummy).

- [ ] **Step 1: Write failing tests** in `ReefPlacesTests`:
  - `Arena_IsSeededBySliceAndReef`: `ArenaOf(r, s, c)` equal across two `ReefPlaces` with different level seeds; different for slice s+1.
  - `Arena_ShapedByNudges`: sampling `ReefField.Sample` with the tile nudges covering the arena: centre and points at 0.8·Radius are water (< 0); points on the ring (Radius + RingWidth/2) away from the door arc are rock (> 0); the door point (`At + Door * (Radius + RingWidth/2)`) is water.
  - `Arena_OutsideReachesDiveableWater`: `Reachable(Outside, ..., arena)` is not null and lies outside the ring.
  - `Places_KeepOffArena`: over 3 seeds, every place from `In(±400 m)` lies ≥ `Apart + Radius + RingWidth` from `Arena.At`.
  - In `OpenSeaTests`: `Start_And_Landing_NeverInArena`: for points sampled on a 10 m grid within 40 m of the arena (slice and slice+1's), `Start(p)` and `Landing(p)` lie farther than `Radius + RingWidth` from that slice's arena centre; `Fill_HasNoLairHole`: `map.Holes` empty.
- [ ] **Step 2:** Run `dotnet test src/Core.Tests --filter "ReefPlacesTests|OpenSeaTests"` — expect the new tests to fail.
- [ ] **Step 3: Implement.** Arena centre: seeded angle from `(reefSeed, slice)` at `ArenaOut`, moved to the nearest spot whose raw slice water lets the disc be carved (builder's call: settle the centre with `Settle`, or accept as is — the nudges carve the disc). Door: toward the nearest reachable diveable water found from the ring's outside (`Reachable` with the arena), `Outside` that point; corridor water nudges from the door to `Outside` (cap its length; if longer than ~24 m, try another seeded angle). Ring rock: positive nudges at ≤ 1 cell spacing round the circle, skipping the door arc. Arena nudges apply on the bands `|band − slice| ≤ 1` as places' do. `Start`, `Landing`, `DiveLanding` pass the arena of the slice they search (`ArenaOf(reef, slice or slice+1, cutoff)`), always (conservative even when that slice has none). Candidates reject spots within `Apart + Radius + RingWidth` of the arena (replacing the lair check).
- [ ] **Step 4:** Fix callers the removal breaks (Game: `TopDownMain.Sea.cs` `Explore`'s `_dbgLair`, `TopDownMain.Arrows.cs` lair arrow, `DecorGround.Of(sea, t)`'s lair block) with the minimum change to compile (Task 3 and 4 finish them): the arrow and `--dbg-lair` point at `sea.Arena?.At`; DecorGround blocks the arena disc instead of the lair.
- [ ] **Step 5:** Run build and `dotnet test src/Core.Tests` — all pass.
- [ ] **Step 6:** Commit `Open sea: one boss arena a slice, shaped by nudges; the lair goes`.

### Task 2: The sea arena in the sim (Core)

**Files:**
- Modify: `src/Core/Plane/PlaneBoss.cs`, `src/Core/Plane/PlaneBossLight.cs`, `src/Core/Plane/PlaneSeaPlaces.cs`, `src/Core/Plane/PlaneSeals.cs`, and the `Map.HasBoss && … ArenaCenter` exclusions in `PlaneBlight/Blotters/Danger/Dens/Hazards/Inkwardens/Lashjaws/MurkRoster/Thumpsquirts/Tide.cs`
- Test: `src/Core.Tests/BossFightTests.cs` (or a new `SeaArenaTests.cs`)

**Interfaces:**
- Consumes: `ReefArena`, `ReefPlaces.SealOf` (Task 1).
- Produces:
  - `public void PlaneWorld.AddSeaArena(Vector2 at, float radius, WeakRock seal, Vector2 inSea, BossSpec spec)` — window coordinates; places the boss as `PlaceBoss` does (stands, sacs, lamps) without touching `ExitOpen`; adds a `SecretSeal` for the rock and the rock to the sim's rocks. Does nothing if this arena (by `inSea`) was freed earlier this level.
  - `public void PlaneWorld.RemoveSeaArena()` — boss, its shots, seal and rock gone (an unfreed fight is forgotten).
  - `public bool PlaneWorld.HasArena` — `(Map.HasBoss && !Map.Rift) || a sea arena is in`; `ArenaCenter`/`ArenaRadius` read the sea arena when in, else `Map.Exit`.
  - `ShiftWindow(by)` moves the sea arena: its centre, the boss (position, stands, rise target, heard point, sacs, lamps, waves), boss shots, the freed pearl, the seal and its rock.
  - `AddSeaLife` spots and `AddSeaPlace` never inside `ArenaRadius + 2` of the arena.
- [ ] **Step 1: Write failing tests** (a `PlaneWorld` on an open-style map as `OpenSeaTests` builds one):
  - `SeaArena_PlacesBossAndSeal`: after `AddSeaArena`, `Boss` at the centre, one `SecretSeal` of `SealKind.Boss` shut, `ExitOpen` true.
  - `SeaArena_SealOpensWithBossHits`: `SealTuning.BossHits` strikes on its emblem open it.
  - `SeaArena_ShiftMovesEverything`: shifting by (18, 0) moves `ArenaCenter`, `Boss.Position`, every stand, the seal's rock centre and emblem by (−18, 0).
  - `SeaArena_FreedStaysFreed`: free the boss (set its HP path as `BossFightTests` does), `RemoveSeaArena`, `AddSeaArena` again with the same `inSea` → `Boss` null, no second pearl.
  - `SeaArena_NoLifeInside`: `AddSeaLife` over a tile containing the arena adds no fish within `ArenaRadius`.
- [ ] **Step 2:** Run `dotnet test src/Core.Tests --filter SeaArena` — fail.
- [ ] **Step 3: Implement** (reuse `PlaceBoss`'s body by moving the `Map.HasBoss` gate out of it; keep template boss levels working for `--dbg-closed`). Replace the `Map.HasBoss && Vector2.Distance(…, ArenaCenter) …` guards with `HasArena && …`. The defeat path keeps the pearl `Placed` where it sat and the boss moving away (existing code); on an open level it must not touch `ExitOpen`/Crack.
- [ ] **Step 4:** Build + `dotnet test src/Core.Tests` — all pass (existing `BossFightTests` unchanged).
- [ ] **Step 5:** Commit `Sim: a sea arena — the boss placed with its tile, moved with the window`.

### Task 3: Wiring in the game; no boss levels

**Files:**
- Modify: `src/Game/TopDown/TopDownMain.Sea.cs`, `TopDownMain.Holes.cs`, `TopDownMain.Arrows.cs`, `TopDownMain.cs` (boss view creation, `_dbgBossLevel`), `BossView*.cs` as needed, `SealView` use for sea seals, `LevelView.cs` arena cover if it keys on `map.HasBoss`
- Docs: `docs/GAME.md`, `docs/DIVE.md`, `docs/DESIGN-TOPDOWN.md` (The Approach row: no longer reached in the crossover)

**Interfaces:**
- Consumes: Task 1 `OpenSea.Arena`, `ReefPlaces.SealOf`; Task 2 `AddSeaArena`, `RemoveSeaArena`, `HasArena`.
- [ ] **Step 1:** `OpenLevel`: `plan.Templated || plan.Rift` (boss levels are open). `SeaShape` builds `OpenSea(..., arena: !plan.Rift)`.
- [ ] **Step 2:** The arena comes into the sim with the tile holding its centre (`TileUploaded` / `AddSeaPlaces`, once while in the window) with `BossRoster.For(seed mixed with the level, cycle, depth, crossover: true, biome)` so levels of a depth vary; `RemoveSeaArena` when its centre leaves the window on a shift. The boss's view (`_boss`, `BossView`) shows a boss that appears mid-level and drops one removed; the seal's view shows and moves with `ShiftSea`.
- [ ] **Step 3:** Remove the lair: `DestinationOf`'s lair branch, the lair hole handling in `StepSea`, `HoleView`/`HoleEmblems` uses only if dead. The arena gets the boss arrow (`ReefKinds.Colour(ReefKind.Boss)`, "X") until its boss is freed. `--dbg-lair` becomes `--dbg-arena`: route to `Outside`, light the seal (or open it) and enter.
- [ ] **Step 4: Verify in the game.** Launch with `--dbg-arena` on a seed's depth-1 level and capture: the ring and door drawn, the seal shut, boss inside; open the seal, fight begins, `--dbg-free` frees it, pearl left in place; dive away afterwards works; also dive without fighting works. Launch level 5 of depth 1 (formerly The Approach): it is an open level.
- [ ] **Step 5:** Docs: GAME.md open levels (arena replaces lair, no traps wording, boss level step marked superseded in the crossover), DIVE.md if it mentions the lair, DESIGN-TOPDOWN The Approach row.
- [ ] **Step 6:** Build + tests; commit `Open sea: the boss arena on every level, no boss sublevel`.

### Task 4: The reef decorated as The Approach

**Files:**
- Create: `src/Core/Gen/TopDown/ReefSurface.cs`
- Modify: `src/Game/TopDown/DecorGround.cs`, `src/Game/TopDown/LevelView.Sea.cs`, `src/Game/GameVersion.cs`, `docs/GAME.md`, `docs/STREAMING.md`
- Test: `src/Core.Tests/ReefSurfaceTests.cs`

**Interfaces:**
- Produces: `public static float ReefSurface.Height(float[] density, float x, float z)` — `x, z` tile metres; metres relative to her plane: `+3` (`Top`, a wall) where her plane is rock; else minus the depth of the first rock below her plane in that column (found on the tile's lattice with `ReefMesher.Interpolate`, refined to < 0.25 m), clamped at `−ReefField.Band`.
- [ ] **Step 1: Write failing tests** `ReefSurfaceTests`: on a built tile (`ReefMesher` as `ReefMesherTests` builds one), at 200 hashed columns: where `Height < 0` and `> −Band`, `Interpolate` just above (+0.3 m) is water and just below (−0.3 m) is rock; where her plane is rock `Height == 3`; deterministic.
- [ ] **Step 2:** Run — fail. **Step 3:** Implement.
- [ ] **Step 4:** `DecorGround.Of(sea, t)` takes its height from `ReefSurface.Height`; `GrowSeaDecor` grows the approach's set over the whole tile: `Scatter`, `Gardens` (when `ReefLook.Painted`), the meadows and brain-coral bommies `DecorItems` draws from `Decorate`'s rules, and `BiomePropView.Scatter` on the floor — thresholds remapped to the volume's heights so rock tops and wall feet below her get growth (builder's call), blocked within the arena's disc ×0.6 and at places as now. Keep the wall flora at her plane.
- [ ] **Step 5: Verify:** capture an open level and The Approach (`--dbg-closed`, depth 1 level 5) at the same zoom; log the decoration count per tile; target: items per 100 m² on an open level ≥ 0.8× the approach's. No item floating or sunk in the capture.
- [ ] **Step 6:** Bump `GameVersion.Number` to `0.129.0`; GAME.md and STREAMING.md describe the decoration. Build + tests; commit `Open sea: the reef decorated as The Approach (0.129.0)`.
