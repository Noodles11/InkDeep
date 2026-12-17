# Spring upgrades and the ink overlay Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Stat upgrades offered as three cards the moment banked lumens cross a threshold at a spring, and one ink-blur
overlay (sim slowing to a stop) behind both that popup and the pause menu.

**Architecture:** Thresholds and the weighted offer live in Core (`WellTuning`, tested). TopDownMain watches the banked
progress, opens a new `UpgradePopup` control, applies the level to jelly and run. One `_overlay` amount (0..1) in
TopDownMain drives the frame pass (`passage_frame` uniform `overlay`), the sim's time scale and the HUD's level info.

**Tech Stack:** Godot 4.7 .NET (C#), xUnit, Godot shaders.

**Spec:** docs/superpowers/specs/2026-12-14-spring-upgrades-ink-overlay-design.md

## Global Constraints

- Threshold: `4 + 2 × upgrades taken` lumens; carry-over; `Jelly.Lumens` is the progress.
- Offer: 3 distinct stats not at `WellTuning.MostLevel` (5); the last upgraded weighs 3×; fewer when fewer remain.
- Card: current value purple, next gold. Bar: gold fill, purple track.
- Overlay: ~0.6 s in, ~0.4 s out; HUD sharp; no menu panel, soft radial shadow.
- Version 0.282.0; GAME.md + DESIGN-TOPDOWN.md updated; `dotnet build OctoShoots.csproj` and `dotnet test src/Core.Tests` green.

## Review Focus

- Every stat at its top: no popup, bar hidden, banking still works.
- Crossing two thresholds in one long hold: the second popup opens after the first is chosen.
- A run without a jelly (custom seed): the popup still works, levels apply to the run only.
- Pausing while the popup is up: Esc does not open the pause menu over it.
- Death or level change while the overlay is up: overlay and popup reset at once.

---

### Task 1: Core thresholds and the weighted offer

**Files:** Modify `src/Core/Plane/PlaneLumenBank.cs`, `src/Core/Saves/SaveData.cs`; Test `src/Core.Tests/WellTests.cs`

**Interfaces — Produces:**
- `WellTuning.Threshold(int taken) -> float` (4 + 2·taken)
- `WellTuning.Taken(IReadOnlyDictionary<string,int> levels) -> int`
- `WellTuning.Offer(IReadOnlyDictionary<string,int> levels, string? last, Random rng, int count = 3) -> List<string>`
- `Jelly.LastUpgrade : string?`
- `Cost`, `CostOrNull`, `PearlCost`, `CostBase`, `CostStep` removed.

- [ ] Tests: `Thresholds_rise_by_two_from_four` (0→4, 1→6, 5→14); `Offer_gives_three_distinct_stats_below_the_top`;
  `Offer_skips_stats_at_the_top_and_gives_fewer_when_few_remain` (all but two at 5 → 2 ids; all at 5 → empty);
  `The_last_upgrade_is_offered_more_often` (2000 seeded offers: last id appears in > 55% of offers; a plain one < 50%).
- [ ] Run, see them fail; implement (weighted pick without replacement); run green; well test of costs removed.

### Task 2: Upgrade popup and banking threshold in play

**Files:** Create `src/Game/TopDown/UpgradePopup.cs`; Modify `src/Game/TopDown/TopDownMain.cs`, `src/Game/TopDown/SpringView.cs`;
Create `assets/shaders/spring_bar.gdshader`; Modify `src/Game/Title/WellCard.cs` (view only).

- `UpgradePopup : Control` — `Open(IReadOnlyList<string> ids, IReadOnlyDictionary<string,int> levels, Vector2 her)`,
  `bool IsOpen`, `event Action<string> Picked`, `Shut()`. Cards drawn in `_Draw` (emblem glyph, name, one line,
  "Level n → n+1", effect current purple → next gold); left/right + confirm, mouse hover/click; on pick: chosen card
  flares, particles fly to `her`, others dissolve; contents fade like the level info, radial shadow behind.
- TopDownMain: progress `= (jelly?.Lumens ?? 0) + run.Banked − bankSaved − _spentNoJelly`; when `≥ Threshold(taken)` and
  not all at top and no menu open → open popup. On `Picked`: subtract threshold (jelly or `_spentNoJelly`), level++ on
  jelly (if any) and run, `LastUpgrade`, `run.Refresh()`, chime.
- SpringView: `public float Progress = -1` → billboard bar under the label (`spring_bar.gdshader`, instance `progress`).
- WellCard: buttons and pearl purchase removed; shows pips and effect only.

### Task 3: Ink overlay for pause and popup

**Files:** Modify `assets/shaders/passage_frame.gdshader`, `src/Game/Fx/Fisheye.cs`, `src/Game/TopDown/TopDownMain.cs`,
`src/Game/TopDown/PauseMenu.cs`, `src/Game/TopDown/HudView.cs`

- `passage_frame`: `uniform float overlay` — an ink front with a wobbling edge floods from the edges to the centre,
  blur and darkening at full there. `Fisheye.SetOverlay(float)`.
- TopDownMain: `_overlay` toward 1 while pause or popup is open (0.6 s) else 0 (0.4 s); the sim's accumulator gets
  `delta × (1 − overlay)²`, held at 1; input neutral while a menu is open; the camera close-in removed.
- PauseMenu: no drawer, no panel style, centred, fades, radial shadow.
- HudView: level info fades after arrival (no longer held by VisualStudy); `Overlay` property shows it.

### Task 4: Docs, version, verification

- GAME.md (lumen bank section, §14 0.282.0), DESIGN-TOPDOWN.md (pause menu), GameVersion 0.282.0.
- Build, tests, captures with `--dbg` popup/pause frames.
