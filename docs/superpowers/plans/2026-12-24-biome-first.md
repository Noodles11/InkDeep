# Biome first, rock second: task plan

**Spec:** [Ink Deep V2 plan](../specs/2026-12-24-ink-deep-v2-plan.md), stage 3. **Branch:** `biome-first`.

**Goal:** each biome is known from its black-and-white shape alone.

**How:** a biome's structure is one pure function: the cells it may carve and the sites it must reach go in, a density
comes out (negative is water, as in `FiniteReef`). The sheet, the tests and later the game call the same function, so
what is accepted on paper is what is built.

## Limits that hold for every task

- The grid is the reef's own: cells of 2 m, one plane per depth (`FiniteReef`, `ReefField.Cell`).
- Depth 1 is about 272 × 204 m, Depth 10 about 128 × 100 m. A shape must read on both.
- A neck is never narrower than 4.6 m, so she fits through at her largest.
- Only cells inside the footprint and off its rim are carved.
- The same seed always gives the same map.

## 3a. The sheet (nothing in the game changes)

*Built 2026-12-24, accepted by the user the same day.* Besides the plan: every neck is at least 4.6 m wide, measured finer than the map (2,100 maps)
(`BiomeStructure.Clear`), and the recognition test learns and is tried on different reefs.

**Task 1. The shapes.** New: `src/Core/Gen/TopDown/BiomeStructure.cs`, `src/Core.Tests/BiomeShapeTests.cs`.

`static float[] BiomeStructure.Plan(string biome, bool[] area, int width, IReadOnlyList<Vector2> sites, ulong seed)`

Tests, for all seven biomes on real footprints of Depths 1 to 10:
- all water is one piece and holds every site;
- nothing outside `area` is carved;
- the same seed gives the same map, another seed another;
- open water is never more than 16 m from rock, but in the Abyss.

**Task 2. Told apart by shape.** In the same test file: features of the black-and-white map only (how wide water and rock
are, which way walls run, how well it mirrors), learnt from one set of seeds and tried on 500 others, at a random depth so
the footprint's size gives nothing away. At least 90% named right.

**Task 3. The sheet.** `INKDEEP_MAP_SHEET=<folder>` makes the test write the maps; one picture, seven rows, eight seeds.
**The user accepts it before 3b starts.**

## 3b. The game switches over (after the sheet is accepted)

*Tasks 4 to 6 built 2026-12-25 (0.431.0).* A biome's size is counted in depths, not cells: by area the last of five took
four of the ten small deep depths. The sky's openings stop at the depth above, or they would cut its shape to pieces.

**Task 4. Biomes from the footprint.** `BiomeLayout.CountWater` counts the footprint's cells, not finished water. One or two
biomes a depth, the main one at least 60%. The size limits are checked again on the finished water.

**Task 5. Funnels, then structure.** `FiniteReef`: footprint → biomes → `PlanDives` → `BiomeStructure` for each biome's part
in place of `CarveGraph`. `KeepRockInView` leaves the Abyss alone.

**Task 6. Where two meet.** The first biome keeps its channels, the second brings its walls, pillars and growth.

**Task 7. Everything standing on it.** (Done 2026-12-25; stage 4 replaced its place rules.) Springs, shops, clams, secrets, kelp, sky openings and streaming still find their
places. The full suite, 32 seeds; generation under 600 ms (315 ms today).

**Task 8. In the game.** (Done 2026-12-25.) Captures of all seven, frame time in the Abyss, version, GAME.md §4, BIOMES part of the documents.

## What is most likely to go wrong

- Places (shop, clam, secret) need thick rock or a quiet wall: the Sunlit Reef and the Abyss have little of either.
- The Abyss's wide water shows the edge of loaded tiles and costs frame time.
- Hunters and hidden Murklings were tuned on today's passages.
- The generator's version changes, so dives saved before 3b will not load. (Accepted: saves may break.)
