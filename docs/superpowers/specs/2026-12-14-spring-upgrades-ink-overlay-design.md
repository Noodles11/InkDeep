# Spring upgrades and the ink overlay (design, approved 2026-12-14)

## Intent

Permanent upgrades happen in play, at the moment she banks lumens at a light spring, not in a shop before a dive. The
pause menu and the new upgrade popup share one overlay: the sea slows to a stop and blurs under spilled ink, while the
HUD stays sharp over it.

## What the player meets

- **Banking** at a spring works as now (hold the button, lumens pour into her jelly's bank).
- **A progress bar** floats under the spring's "N lumens banked" label: gold fill on a purple track, the share of the
  way to the next upgrade.
- **Threshold reached:** the upgrade popup opens at once, mid-banking. She picks one of up to three stat cards; that
  stat gains a level at once (it applies to the run in progress), the cards are discarded and play resumes. If the
  button is still held, banking goes on toward the next threshold.
- **Thresholds:** the next upgrade costs `4 + 2 × upgrades taken` lumens (4, 6, 8, …; all 35 levels ≈ 1330 lumens).
  Lumens past a threshold carry into the next. A save's existing `Jelly.Lumens` counts as progress. When every stat
  is at its top level the bar is hidden and banking only adds up.
- **Options:** three different stats from those not yet at their top (`WellTuning.MostLevel`); fewer cards when fewer
  remain. Mostly random, but the stat upgraded last weighs 3× as much.
- **A card:** the stat's emblem drawn in her light, its name, one line of what it does, then "Level 2 → 3" and the
  effect "+20% → +30%": the current value in purple, the next in gold.
- **Choosing:** arrow keys / D-pad and confirm, or the mouse. The chosen card flares gold and sends particles into
  her; the others dissolve into ink. Then the overlay withdraws.
- **The title screen's well** sells nothing any more: it only shows her levels (pips and effect). Starter pearls are
  no longer bought (`Jelly.Starters` left in saves is still honoured once).

## The overlay (pause menu and upgrade popup)

- Opening: over ~0.6 s the sim's time slows to a stop (the sim steps with a shrinking time scale; still once full),
  and the frame pass's edge treatment (`passage_frame`: radial blur and darkening vignette) floods from the edges to
  the middle like spilled ink, until the whole sea is blurred and darkened. Closing reverses it.
- The HUD (lumen bar, minimap, counters) is drawn after the frame pass and stays sharp on top.
- The bottom-left level info ("DEPTH 1 / Sunlit Reef") is shown only for a while after each descent, then fades; it
  fades in again while the overlay is up.
- The menu's contents have no panel: they fade in like the level info, centred, over a soft radial shadow for
  legibility. The pause menu keeps its tabs and buttons; its slide-in drawer and the camera close-in go.

## Approaches considered

- **Chosen:** extend the existing frame pass with an `overlay` amount (one shader, the same gradient by construction)
  and drive sim time from the overlay's blend.
- A separate full-screen blur layer over the 3D view: duplicates the gradient and costs another screen read.
- `Engine.TimeScale` for the slow-down: would also slow the menus' own animation and the HUD.

## Constraints

- Card choice is deterministic given a seed (Core, tested). Art rules: light is gold/white, corruption ink; Clementine
  stays the brightest thing (the card flare is a cleansing moment, brief).
- Docs: GAME.md (§ lumen bank, changelog), DESIGN-TOPDOWN.md (pause menu), version bump.

## Left to the builder

Emblem art per stat (simple drawn glyphs), particle counts and timings, exact fonts and spacing.
