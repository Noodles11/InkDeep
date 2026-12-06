# Ink Deep · Reef Survey

Reef Survey is a standalone browser prototype for a finite, seeded descent through one continuous reef. Each run has seven swim planes, starting with a broad shelf and ending in the Bedrock Leviathan’s arena. The prototype uses a dependency-free WebGL 2 renderer with InkDeep’s slate, turquoise, and warm lamp palette and the game’s local fonts.

## Open the survey

On Windows, double-click **Launch Reef Survey.cmd**. Keep the launcher window open while you use the survey. It serves the prototype on your machine and opens it in your default browser. It needs Node.js and a browser with WebGL 2. There are no packages to install.

From a terminal, this launches the same survey with a specific seed.

```powershell
node prototype/seeded-maps/preview.mjs --open --seed=LANTERN-7Q2Z
```

- **Run** shows the entire reef in a section cut. Turn off **Run cutaway** to inspect the outer shell. The view stretches the vertical axis for readability. Drag to turn it, right-drag to pan, and scroll to zoom. The glowing vertical tracks show the possible descents.
- **Swim** starts at the selected layer’s entry. Use WASD or the arrow keys to swim, or click water to swim there along a route through the reef. Pick up lumens to strengthen the lamp. At a dive site, press Shift, E, or **Descend** to follow the shaft down.
- **Map** looks straight down onto the selected swim plane. Select a layer in the depth chart to jump to it for inspection. Select a POI marker or its name under **Layer details** to inspect it.
- The overlays let you view biome colors, dive routes, POIs and life, the run cutaway, and the foreground rock cutout. Turn the rock cutout off in Swim to compare the same camera and position. Start a fresh run with **Generate** or the random-seed button. A browser refresh preserves the displayed seed.

## How the generator works

1. **Plan routes first.** Lay out tapering, offset footprints and choose several well-spaced shafts through each overlap. A weighted chamber graph connects the shafts and clearing sites. Extra edges make loops and short spurs make dead ends. Noisy distance-field stamps give the corridors varying widths and room shapes.
2. **Carve places into the reef.** Test usable shoreline or host rock before changing the terrain. Clams receive a rock-backed water alcove and a shelf below. Shops get an irregular mouth and a connected cavity with retained host walls and a roof. Clearances, surviving rock, and reachable water determine whether a candidate fits. A multi-source distance sweep finds expanses where another rock formation is needed so the swim camera has terrain in view.
3. **Build one reef volume.** Swim planes are views into one signed density grid. A rock rim reserved before carving seals the perimeter across swim planes and the depths between them, including diagonal corners. Solid end caps close the volume. Interpolate between the planes, add strata and arch roofs, and sweep the shafts through the gap. A shared mesh crosses every layer boundary, so camera motion through a shaft exposes the same rock from either side. The renderer uses a surface-nets mesh with vertices at the average of each voxel’s edge crossings. [Frisken Gibson’s SurfaceNets paper](https://www.merl.com/publications/docs/TR99-24.pdf)
4. **Populate the water.** A warped field of three-dimensional biome anchors lets boundaries continue across layers. Each biome supplies its own spawn labels and palette. Seeded minimum-distance placement scatters life and pickups while leaving space around POIs and shaft entries. The spacing sampler uses bounded candidate rejection. [Bridson’s Poisson disk sampling paper](https://www.cs.ubc.ca/~rbridson/docs/bridson-siggraph07-poissondisk.pdf)
5. **Reveal the swimmer.** In Swim, foreground rock between the camera and swimmer fades through an ordered screen-space dither around the viewing corridor. The shared screen pattern keeps openings visible through overlapping rock. The low rim at the swim plane stays opaque to show where the reef ends.

The 145 × 113 × 45 grid holds about 737,000 samples. Independent seeded streams drive the footprint, topology, placement, and spawns, so drawing or moving the camera cannot change a run. Generation and meshing happen in a Web Worker that transfers the density and mesh buffers to the viewer. Changing layers reuses those buffers. Hover over the worker timing at the bottom of the viewport for the generation and meshing breakdown.

## Verify a run

**Run checks** reports the sealed perimeter, seams, reachability, shaft clearance, rock coverage, POIs, and finale for the current seed. **Layer details** shows water share, distance to rock, connected regions, terrain features, and spawn counts.

```powershell
node prototype/seeded-maps/verify.mjs
node prototype/seeded-maps/verify.mjs --count=192
```

The verification uses the allowed **Swim** camera range. Its rock-coverage check includes the distance from a grid sample to the corner of its cell. Arena size is navigable area divided by the boss camera’s reference footprint of 24 × 17 m. The orbit and map cameras can zoom beyond the gameplay range for inspection.

## Integrate with InkDeep

The generator is independent of the browser and renderer. `generateRun(seed)` returns the sampled field, shared density slices, navigation masks, biome IDs, POIs, spawn descriptors, and dive links. The browser reads those records directly. `verify.mjs` exercises the contract using the same generator module.

For a Godot port, the equivalent integration points are [`ReefField.cs`](../../src/Core/Gen/TopDown/ReefField.cs) for the density and localized cuts, [`OpenSea.cs`](../../src/Core/Gen/TopDown/OpenSea.cs) for swim and landing queries, [`ReefPlaces.cs`](../../src/Core/Gen/TopDown/ReefPlaces.cs) for placement, and [`ReefStreamer.cs`](../../src/Game/TopDown/ReefStreamer.cs) for worker-built tiles. Use the existing camera and reef shader pipeline for rendering. The prototype’s biome names, metre scale, and seven-layer layout are tuning choices. The Bedrock Leviathan and other hostiles are survey representations, and combat and progression beyond the lamp belong to the game simulation.
