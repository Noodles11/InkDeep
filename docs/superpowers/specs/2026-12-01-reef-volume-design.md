# Reef volume: the open sea generated like the Reef Survey prototype

Status: design, awaiting approval. Source prototype: `D:\AI_Projects\maps` (Reef Survey, Godot 4 GDScript).

## Intent

The open levels' reef becomes one continuous 3D rock volume, generated on the fly around Clementine exactly as the Reef
Survey prototype does, instead of OpenSea's herringbone chunks of 2D heights. Because the rock is continuous in depth,
the screen can show it above and below her swimming layer, rock in front of her dissolves instead of being cut, and a
dive is a real sweep of the cut through the volume (the "MRI" look) rather than a blend between two height maps.

Why: the user wants the prototype's look and feel (continuous reef up and down the layer, smooth slicing on a dive) and
its streaming performance, and no longer wants the chunk layout.

## Goals

- Open levels' rock comes from the prototype's field (`reef_field.gd`): one seeded density over all signed coordinates,
  sampled through the cached noise lattice (`NoisePatch`), rock where density ≥ the seed's calibrated cutoff.
- Meshes come from the prototype's mesher (`reef_mesher.gd`): marching tetrahedra over 48 × 48 × 21 m tiles (4 m
  horizontal, 7 m vertical lattice, one-sample halo), seam-free between tiles and between depth bands, a cap quad per
  tile whose contour is computed per pixel from the tile's density texture with the same tetrahedra.
- Streaming as the prototype (`reef_world.gd`): tiles wanted by time-until-visible priority (look-ahead in her heading,
  neighbouring bands preloaded, a one-tile apron kept), at most 3 worker jobs, at most 2 uploads a frame, neighbouring
  bands share their boundary density planes, a camera-relative origin (InkDeep's existing window shift).
- The view shows rock 16 m above and 18 m below her layer; the cap is at the top of that view (see below).
- Occlusion: the prototype's dissolve. Rock on the camera side of her (camera-space depth past her) thins to 15–25 %
  pixel coverage through a shared 32 × 32 blue-noise threshold (`reef_dissolve_noise.tres`), the same openings through
  any stack of layers, with faint dashed contours on what dissolves. It replaces level_frame's `lf_see_cut`
  (see_through / see_cut texture) for everything that uses it.
- Diving: only down, a fixed 21 m (one band, three 7 m steps) per dive. The cut plane sweeps continuously through the
  volume over the dive; the level below is entered on landing as today (its own danger, creatures, boss, places).
- InkDeep's reef (`topdown_ground`, `reef_rock`), cap hatching (Lantern post pass) and water shaders draw it all.
- Places (POIs) are placed the prototype's way: per-kind rules (count, spacing, radius, habitat), scored on the field,
  and the density is nudged round each so its habitat (water) is guaranteed.

## Non-goals

- Free depth (ascending, swimming up and down at will). Depth stays one level per dive.
- Changing the sim to 3D. The sim keeps its 2D LevelMap window, read from the volume at her layer.
- Changing closed/template levels, boss arenas, the haven or dive caves.
- New art for places: they stand in open water as they already do when not in a template room.

## Anti-goals

- Seams, popping or a hitch when tiles stream in or on a dive (the reason to take the prototype's streaming).
- The sim's walls disagreeing with the drawn contour at her layer.
- Anything other than Clementine out-glowing the scene (dissolve contours and cap stay in the reef's own palette; the
  prototype's pink layer outline is not taken).

## Constraints

- Core stays deterministic and Godot-free (`src/Core`), tested in xUnit; any-thread pure functions for worker builds.
- CLAUDE.md workflow: build + tests before commit, bump GameVersion, keep GAME.md, DIVE.md and STREAMING.md in step.
- Same seed → same reef and places, whichever order tiles are built in.

## Approaches considered

- **A. New streamer, OpenSea reduced to places (chosen by the user).** Port field + mesher into Core with tests; a new
  Game-side streamer builds/uploads tiles; the sim's window is filled from the same density; OpenSea keeps only places and
  the lair; the chunk tree, passages, walls, templates, secret seals, roofs and arches are deleted. Largest diff, cleanest
  result.
- B. Keep OpenSea's chunk API and swap its inside for square tiles. Smaller diff, but sockets/ways/templates stay as dead
  concepts in the interface.
- C. Run the GDScript prototype beside the C# game. Slower, untestable in xUnit, two copies of the field. Dropped.

## The design (approach A)

### Core

- `ReefField`: brought to the prototype's current field: blend weights 0.37 / 0.31 / 0.23 / 0.09, Lobes (3, 2, 79),
  Detail (2, 1, 103), plus the `NoisePatch` lattice cache (`noise_patches`, `patch_density`) and `Sample` with the
  places' habitat nudge. (Calibration/Cutoff stay.) *Builder's call:* the old weights go; the reef changes for every seed.
- `ReefMesher` (new): the prototype's `build` (field fill with shared above/below planes, same-sign cube skip, six-tet
  split, edge-point cache, outward normals, wall triangle winding, cap quad) returning plain arrays (vertices, normals,
  colours/marks, indices, density, rock count). Units: metres, y down per band as the prototype.
- `ReefPlaces` (replaces OpenSea's place rules and chunk tree): the endless sea is split into regions; each region's
  candidates per kind are scored as `place_pois` scores (habitat sign × density − distance term) and kept against
  neighbouring regions' candidates by spacing; the existing rules carry over (no two places within 2 old chunks ≈ 36 m
  of each other, the lair, at most two pearl clams a level). Pure, cached, any thread.
- The sim's window: a function filling LevelMap heights from the density at her layer with the mesher's tetrahedral
  interpolation at 1 m: rock → a wall height over her plane (as today's tops, ~3 m), water → under it (−0.3 or the
  distance to rock below, capped). The same field the cap draws, so walls match.
- Dive landing: she may dive where the point 21 m below is water (today's `OpenBelow`, now on the volume); the landing
  spot is the nearest open water there.

### Game

- `ReefStreamer` (new, Game): the prototype's `plan_stream` / `launch_jobs` / `accept_finished_jobs` / `attach_chunk` in
  C#: tiles keyed (x, z, band), priority by `time_until_visible`, ≤ 3 jobs on the worker pool, ≤ 2 uploads a frame,
  apron kept, bands above and below kept for the view and the next dive. One streamer lives across levels (the volume is
  the run's), so a dive never rebuilds what is already there.
- Tile node: the mesh drawn with InkDeep's reef material (rock marks as `topdown_ground` expects: roughness 0 for the
  Lantern repaint), its density uploaded as an `RF` texture for the cap.
- Cap: the prototype's per-tile quad at the cut, drawn by InkDeep's ground shader with the cap mark (vertex alpha 0.5) so
  the post pass hatches it; its contour from the density texture (port of `section_density`). The cut height is a
  global uniform, so the dive's sweep is just that uniform moving: MorphSea / MorphCap / CUSTOM0 slide code is deleted.
- Dissolve: `lf_see_cut` in `level_frame.gdshaderinc` reimplemented as the prototype's camera-side dissolve (her
  position as a global; blue-noise texture as a global sampler), so every material using it (reef, flora, props) gets the
  same openings. SeeThrough / SeeAll / see_cut texture code goes.
- Dive: `StepSlide` moves the cut down 21 m with the prototype's accel/speed profile (13 m/s, 85 m/s²), the streamer
  preloading the band below; on landing the level below is entered over the same tiles. No `ShowBelow` sea copy.
- Window shift (`ShiftSea`), sim fill per tile as it arrives, decoration per tile (flora and biome props grown from the
  2D slice at her layer, on the worker) as today but keyed by tile.
- Deleted: herringbone chunk tree, passages, walls, fillers, AreaTemplates use in the sea, secret seals (`PlaneSeals`
  sea use, `SealView` sea use), sea roofs/arches, `SeaChunkMap` (debug map), chunk-keyed visited set. Tests for them go;
  `OpenSeaTests` is rewritten for places.

### Tests

- Field: lattice cache equals direct density (prototype's `verify_cached_field`); calibration within 5.5 % on
  independent points.
- Mesher: X, Z and band seams identical from both sides; reusing shared planes gives the same field either direction;
  vertices lie on the zero contour.
- Places: spacing, habitat at the centre, determinism, ≤ 2 pearl clams.
- Sim window equals the cap's density sign at sampled points.

## Decided by the user after the builder check

- **The cap sits at the top of the view, as the prototype's**: the volume is cut 16 m over her layer, walls rise tall
  round her, and the camera-side dissolve keeps her visible. The Lantern hatching stays on that cap. Her layer is marked
  on the walls by a thin line in a pale shade of the reef's own paint (not the prototype's pink: nothing out-glows her).
  The sim's walls are where the density at her layer is rock; their drawn height no longer matters to it.
- **No traps**: pockets of closed water may exist, but she is never put in one. Her start, every dive landing, every
  place and the lair lie only in water that reaches a spot she can dive from (water 21 m below), checked by a flood over
  the field's slice at her layer within a bounded radius, computed from the density itself (not from built tiles) so it
  is the same whatever order tiles stream in.

## Calls made after the builder check (marked as the designer's, correctable)

- **Chunk-keyed sea life moves to tiles.** Creatures, biome traps, light specks and features, bubble vaults, amphorae,
  charge stones, kelp beds and the visited set are keyed by the 48 m tile at her band. Their chances are rescaled so the
  amount per area stays the same; the trap budget becomes its per-area equivalent. Kelp curtains (hung on chunk joins)
  and secret rooms go with the chunks.
- **One field for the whole run.** The biome changes decoration and look only, not the rock; one calibrated cutoff at
  today's rock fraction (0.34), so band boundaries stay seamless.
- **Scale.** Vertical as the prototype (7 m steps, 21 m bands); horizontal lattice 2 m (mesher stride 1, not the
  prototype's 2), so gaps she swims through survive. If a tile's build is too slow on the worker, go back to stride 2
  and say so.

## Left to the builder

- Region size and scoring constants for places; the sim window's water depth encoding; tile counts kept per band;
  dissolve feather constants at InkDeep's 78° camera; how decoration is seeded per tile.
