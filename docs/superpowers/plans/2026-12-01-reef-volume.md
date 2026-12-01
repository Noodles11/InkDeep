# Reef Volume Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The open levels' reef becomes the Reef Survey prototype's continuous 3D volume: streamed marching-tetrahedra
tiles, a cap at the top of the view, a camera-side blue-noise dissolve, and a dive that sweeps the cut 21 m down.

**Architecture:** Core gets the prototype's field (with its lattice cache), mesher, a reachability flood and place
planner, all pure and xUnit-tested; `OpenSea` shrinks to the level's view of the volume (window fill, places, lair,
landing). Game gets a `ReefStreamer` (the prototype's `plan_stream` / jobs / uploads) that owns tile nodes across levels;
InkDeep's `topdown_ground` draws tiles and their caps; `level_frame`'s cutout becomes the dissolve on open levels.

**Tech Stack:** Godot 4.7.2 .NET (C#), xUnit, Godot shading language.

**Spec:** `docs/superpowers/specs/2026-12-01-reef-volume-design.md` (prototype source: `D:\AI_Projects\maps`).

## Global Constraints

- Core (`src/Core`) stays Godot-free and deterministic; builders are pure and safe on any thread.
- Same seed → same reef, places and lair whatever order tiles are built or asked for.
- Field units: a field cell is `ReefField.Cell` = 2 m; one field y step is `ReefField.VerticalCell` = 7 m; a band is
  `ReefField.Steps` = 3 steps = `ReefField.Band` = 21 m. Tiles are 24 × 24 cells = `ReefField.Tile` = 48 m square.
- Mesher stride 1 (2 m lattice). If a tile build on a worker exceeds 25 ms median (`--dbg-perf` SPAN), switch to
  stride 2 (4 m) and say so in the commit.
- Her plane is field y = `slice × Steps` (a lattice plane): today's `ReefAt(p, slice)` sign is preserved there.
- Rock fraction 0.34, one cutoff for the run (`ReefField.Cutoff(Calibration(reefSeed), 0.34)`).
- View: 16 m above her plane (`ViewAbove`), 18 m below (`ViewBelow`); the cap is at her plane + 16 m.
- Dive: down only, 21 m, prototype profile 13 m/s top speed, 85 m/s² acceleration.
- Streaming: ≤ 3 worker jobs, ≤ 2 tile uploads a frame, look-ahead 116 m, stream margin 28 m, one-tile apron.
- Places: no two places (any kinds) within 36 m; at most two pearl clams a level (existing `ClamTuning.MostPearls`).
- No pink: her layer's line on walls is a pale shade of the reef's own paint; nothing out-glows Clementine.
- CLAUDE.md: `dotnet build OctoShoots.csproj` and `dotnet test src/Core.Tests` pass before every commit; bump
  `src/Game/GameVersion.cs` in the switch-over task; keep `docs/GAME.md`, `docs/DIVE.md`, `docs/STREAMING.md` in step.
- Commit with `git add -A -- ':!*.uid'` (plus `git add -u` for deleted `.uid` files), message ending
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`, then `git push`.

## Review Focus

1. **Tile seams at negative coordinates** (west/north of her start): tiles at x, z < 0 must meet their neighbours with no
   crack. Test in Task 2 builds tiles at (−1, −1) and (0, −1).
2. **Landing where 21 m below is rock but nearby is water**: the dive must land in the nearest reachable water, never
   inside rock. Test in Task 4 (`Landing_is_reachable_water`).
3. **Window shift while tiles are still building**: a tile finishing after the window moved must fill the window at its
   own place, not the old one. Covered by Task 6's verification run (`--dbg-explore`, 3 minutes, no `HITCH > 100 ms`
   from fills, no sim wall where the drawn cap shows water) and by `Fill_matches_tile_density` in Task 4.
4. **Start of a run with no reachable dive spot nearby** (a large enclosed pocket at the origin): start must move to
   reachable water. Test in Task 3 with a synthetic field (`Pocket_start_moves_out`).
5. **Re-entering an open level after a boss level / haven** (slice jumps by more than one): the streamer must drop
   tiles of bands it no longer needs and rebuild, not reuse a wrong band. Covered in Task 7 (`Rebase` on slice change).

---

## File Structure

Core (`src/Core/Gen/TopDown/`):
- `ReefField.cs` (modify): prototype field, `NoisePatch` lattice cache, `Sample` with place nudges.
- `ReefMesher.cs` (create): one tile's mesh arrays + density.
- `ReefReach.cs` (create): flood over a slice to reachable dive water.
- `ReefPlaces.cs` (create): places and lair over the endless slice.
- `OpenSea.cs` (rewrite): the level's sea over the volume (window fill, start, landing, places in a rect).
- `AreaTemplates.cs` (delete; only the sea used it).

Core plane (`src/Core/Plane/`): `PlaneSeaPlaces.cs`, `PlaneSeaFeatures.cs` (drop ways/secret-room args).

Game (`src/Game/TopDown/`):
- `ReefStreamer.cs` (create): plan / jobs / uploads / tile nodes, across levels.
- `LevelView.Sea.cs` (rewrite): hosts the streamer's root, tile materials, decor per tile; morph/cap/canopy code goes.
- `TopDownMain.Sea.cs` (rewrite): window, places, life, decor per tile; explore debug.
- `TopDownMain.Slide.cs` (modify): the sweep.
- `SeaChunkMap.cs`, `DecorGround.Of(OpenSea, Chunk)` (delete / replace by a tile overload).

Shaders (`assets/shaders/`): `level_frame.gdshaderinc` (dissolve), `topdown_ground.gdshader` (volume cap, layer line, slide
code removed); `assets/reef_dissolve_noise.tres` (copied from the prototype); `project.godot` (shader globals).

Tests (`src/Core.Tests/`): `ReefFieldTests.cs` (extend), `ReefMesherTests.cs`, `ReefReachTests.cs`,
`ReefPlacesTests.cs` (create), `OpenSeaTests.cs` (rewrite).

---

### Task 1: The prototype's field with its lattice cache

**Files:**
- Modify: `src/Core/Gen/TopDown/ReefField.cs`
- Test: `src/Core.Tests/ReefFieldTests.cs`

**Interfaces:**
- Produces:
  - constants `Cell = 2f`, `Steps = 3`, `VerticalCell = 7f`, `Band = 21f`, `TileCells = 24`, `Tile = 48f`
  - `double Density(long x, long z, long y, long seed)` (cells, steps; prototype blend 0.37/0.31/0.23/0.09; configs
    WarpX (5,4,13), WarpZ (5,4,29), Shelf (5,−1,41), Masses (4,3,61), Lobes (3,2,79), Detail (2,1,103))
  - `sealed class NoisePatches` built by `static NoisePatches Patches(long x0, long z0, long y0, long seed, int halo)`
    with `double Density(long x, long z, long y)` (exactly `Density`, from cached lattice corners)
  - `readonly record struct Nudge(long X, long Z, long Y, float Radius, float Sign)` (cells; Sign −1 water, +1 rock)
  - `float Sample(long x, long z, long y, long seed, double cutoff, IReadOnlyList<Nudge> nudges, NoisePatches? patches = null)`
    (prototype `sample`: raw − cutoff, plus each nudge's constrained delta with falloff radius+4 and |dy| < Steps)
  - `Calibration`, `Cutoff` unchanged.

- [ ] **Step 1: Write the failing tests** in `ReefFieldTests.cs`:
  - `Patches_equal_direct_density`: for tiles (0,0,0), (−4,−2,12), (13000000001,−18000000001,69000000000), every third
    point of the 27×27 xz lattice with halo and y −1…4: `Math.Abs(direct − cached) < 1e-12`.
  - `Calibration_holds_on_independent_points`: targets 0.2, 0.43, 0.75 over 2048 points hashed as `verify.gd`'s
    `verify_coverage` → `|actual − target| < 0.055`.
  - `Nudged_point_is_its_habitat`: a water nudge at a point whose raw sample is rock → `Sample ≤ −0.139` at its centre.
  Remove tests asserting the old blend's values, if any.
- [ ] **Step 2: Run** `dotnet test src/Core.Tests --filter ReefFieldTests` → the new tests fail (no `Patches`, `Sample`).
- [ ] **Step 3: Implement** the members above, ported from `maps/reef_field.gd` (`NoisePatch`, `noise_patches`,
  `patch_density`, `sample`); `Density` takes integer cells now (callers that pass metres / 2 round with `Math.Floor`).
- [ ] **Step 4: Run** `dotnet test src/Core.Tests` → all pass (old OpenSea tests that pin reef shapes may need their
  expected seeds updated; change only expectations that pinned the old field's values).
- [ ] **Step 5: Commit** "Reef field as the prototype's, with its lattice cache".

### Task 2: The tile mesher

**Files:**
- Create: `src/Core/Gen/TopDown/ReefMesher.cs`
- Test: `src/Core.Tests/ReefMesherTests.cs`

**Interfaces:**
- Consumes: Task 1's `Sample`, `Patches`, `Nudge`, constants.
- Produces:
  - `sealed class ReefTile { int X, Z, Band; float[] Density; System.Numerics.Vector3[] Vertices, Normals; int[] Indices; int Rock; byte[] Pixels; }`
    (Pixels: the prototype atlas snapshot of her band plane; `Rock` count of rock cells; the last 4 vertices / last 6
    indices are the cap quad)
  - `static class ReefMesher` with `const int Row = TileCells + 3, Plane = Row * Row, Points = Plane * (Steps + 3), CapIndices = 6`,
    `static int Index(int x, int z, int y)`, and
    `static ReefTile Build(int x, int z, int band, long seed, double cutoff, IReadOnlyList<Nudge> nudges, float[]? above = null, float[]? below = null)`
  - `static float Interpolate(float[] density, System.Numerics.Vector3 grid)` (prototype `interpolate_density`, grid in
    lattice units: x, z cells; y steps from the band's top).
  - Vertex positions in tile metres: x, z in [0, 48], y from 0 at the band's top down to −21; normals the prototype's
    `outward`; winding the prototype's `wall_triangle`.
- [ ] **Step 1: Write the failing tests** (port of `verify.gd` `verify_seams` / `verify_cut_field`):
  - `Seams_match_on_x_z_and_band` for tiles (0,0,0), (−1,−1,4), (0,−1,4) and huge coords as Task 1: the edge sets on
    the shared faces (by `face_edges`/`face_point` keys, cap vertices excluded) are equal from both sides.
  - `Shared_planes_give_the_same_field`: building with `above`/`below` from neighbours gives `Density` equal to building
    alone, both directions.
  - `Vertices_lie_on_the_contour`: every 5th wall vertex → `|Interpolate(density, v / (Cell, −VerticalCell, Cell))| < 1e-5`.
  - `Cap_is_the_last_quad`: last 6 indices reference the last 4 vertices, at y 0.
- [ ] **Step 2: Run** `dotnet test src/Core.Tests --filter ReefMesherTests` → fail (no type).
- [ ] **Step 3: Implement** `ReefMesher.Build` from `maps/reef_mesher.gd` with STRIDE 1; the edge cache a
  `Dictionary<long, int>` keyed `a * Points + b`; patches built only when a plane is not copied.
- [ ] **Step 4: Run** the tests → pass; print the mean build ms in a `[Fact]` output line (`ITestOutputHelper`) and note
  it in the commit message.
- [ ] **Step 5: Commit** "Reef mesher: the prototype's tiles".

### Task 3: Reachable water

**Files:**
- Create: `src/Core/Gen/TopDown/ReefReach.cs`
- Test: `src/Core.Tests/ReefReachTests.cs`

**Interfaces:**
- Produces: `static class ReefReach` with
  `static System.Numerics.Vector2? Nearest(System.Numerics.Vector2 from, Func<long, long, bool> water, Func<long, long, bool> diveable, int reach = 48)`
  — a breadth-first flood over 2 m lattice cells (`water(x, z)` in cells) from the cell of `from` (sea metres), or,
  when that cell is rock, from the nearest water cell within `reach` cells by ring search; returns the centre (sea
  metres) of the nearest flooded cell that is `diveable` and whose flooded component also holds at least one diveable
  cell, or null if none within `reach` cells. The flood is bounded to the square of `reach` cells round `from`.
  `diveable(x, z)` = water at her plane and water 21 m below (her slice + 1) with the cell's 4 neighbours water too.
- [ ] **Step 1: Write the failing tests** with synthetic grids:
  - `Open_water_returns_itself`: all water, all diveable → `from` cell centre.
  - `Pocket_start_moves_out`: `from` inside a closed ring of rock (radius 5 cells) whose inside is not diveable; outside
    diveable → result outside the ring.
  - `Sealed_world_returns_null`: no diveable cell in reach → null.
- [ ] **Step 2: Run** → fail. **Step 3: Implement.** **Step 4: Run** → pass.
- [ ] **Step 5: Commit** "Reef reach: never start or land in a closed pocket".

### Task 4: Places, lair and the level's sea over the volume

**Files:**
- Create: `src/Core/Gen/TopDown/ReefPlaces.cs`
- Modify: `src/Core/Gen/TopDown/OpenSea.cs`: add the new members below to the existing class; the old chunk members stay
  (the Game still uses them) until Task 6 deletes them
- Test: `src/Core.Tests/ReefPlacesTests.cs`, `src/Core.Tests/OpenSeaTests.cs` (new tests added; old ones deleted in Task 6)

**Interfaces:**
- Consumes: Tasks 1–3.
- Produces:
  - `sealed record ReefPlace(PoiKind Kind, System.Numerics.Vector2 At, float Radius)` (sea metres).
  - `sealed class ReefPlaces(ulong seed, long reefSeed, int slice, double cutoff)` with
    `IReadOnlyList<ReefPlace> In(System.Numerics.Vector2 min, System.Numerics.Vector2 max)` and
    `ReefPlace Lair { get; }`. The sea is split into 72 m regions; each region rolls one candidate per kind of
    `OpenSea.PlaceRules` (kind order and `OnceIn` kept, rescaled per area: a region is 8 old cells, an old chunk 2,
    so a kind's chance per region = 4 / `OnceIn`), placed at the best of 16 hashed spots scored as `place_pois`
    (−density at her plane − 0.23 × distance from the region's middle / 36 m), kept only if `ReefReach` finds it in
    reachable water and no place of a higher roll lies within 36 m (all regions within 36 m consulted; same answer from
    any region). None within 3 regions of the origin region. The lair: 90 m from the origin in the seed's direction
    (as today's `LairCells × Cell`), moved to the nearest reachable water; no other place within 36 m of it.
  - Every kept place contributes a water `Nudge` of its radius / 2 cells at her plane; `ReefPlaces.Nudges(long x0, long z0, long reach)`
    returns those touching a tile (for the mesher and the window).
  - `OpenSea` (new members): `OpenSea(ulong seed, Biome biome, ulong reef, int slice)`, `ReefPlaces Places`,
    `double Cutoff`, `int Slice`, `long ReefSeed`, `bool OpenBelow(Vector2 sea)` (field at slice + 1 < −0.05 at the
    nearest lattice point, nudges ignored), `Vector2 Start(Vector2 near)` (`ReefReach.Nearest`, never null: widen
    reach ×2 up to 4 times, then return `near`), `Vector2 Landing(Vector2 from)` (same as `Start` on the level below),
    `void Fill(LevelMap map, Vector2 origin, ReefTile? only = null)` — heights of the window from the field at her plane
    sampled at every 1 m map sample with `ReefMesher.Interpolate`'s triangle split (from the given tile's `Density` when
    `only` is set, else from `Sample` directly): rock → `Top` (3 m), water → `−0.3 − min(2, depthToRockBelow)` where
    depth is read on the plane 1 step down; the lair's hole dug as today's `DigHole`; returns nothing.
- [ ] **Step 1: Write the failing tests:**
  - `ReefPlacesTests.Places_are_36m_apart_and_deterministic`: over a 1 km square, all pairs ≥ 36 m; asking regions in
    reverse order gives the same list.
  - `ReefPlacesTests.Places_sit_in_reachable_water`: each place's centre samples `< −0.139` and `ReefReach.Nearest` of
    it returns a point within 2 m.
  - `ReefPlacesTests.Lair_is_about_90m_out`: `Lair.At.Length()` in [70, 130] for 20 seeds.
  - `OpenSeaTests.Fill_matches_tile_density`: for a tile, every map sample inside it: `map[x,y] > 0` ⇔
    `ReefMesher.Interpolate(tile.Density, (x/2, 0, z/2)) ≥ 0`.
  - `OpenSeaTests.Landing_is_reachable_water`: for 50 hashed points, `Landing` lies in water at slice + 1 and in
    `ReefReach` of the level below.
- [ ] **Step 2: Run** → fail. **Step 3: Implement.** **Step 4: Run** all Core tests → pass.
- [ ] **Step 5: Commit** "Reef places, lair and the window over the volume".

### Task 5: Shaders — the dissolve, the volume cap, her layer's line

**Files:**
- Modify: `assets/shaders/level_frame.gdshaderinc`, `assets/shaders/topdown_ground.gdshader`, `project.godot`
- Create: `assets/reef_dissolve_noise.tres` (copy of `D:\AI_Projects\maps\reef_dissolve_noise.tres`)

**Interfaces:**
- Produces (shader globals in `project.godot`): `reef_volume` (float, 0 off / 1 on), `reef_plane_y` (float, world y
  of her plane), `reef_player` (vec3), `reef_camera_back` (vec3), `reef_view` (vec2: below 18, above 16),
  `reef_dissolve_noise` (sampler2D, the .tres).
- `level_frame.gdshaderinc`: `bool lf_see_cut(...)` returns `lf_reef_dissolve(world, frag)` when `reef_volume > 0.5`
  (the prototype's dissolve from `maps/reef.gdshader` lines 64–84: ahead along `reef_camera_back`, feather, coverage
  0.15–0.25, threshold from the noise texel) and the old cut otherwise. Add `float lf_reef_dissolved(vec3 world, vec2 frag)`
  returning the dissolve amount for the murk/contour (`maps/reef.gdshader` lines 113–118, in the reef's own tones).
- `topdown_ground.gdshader`: a volume cap is a vertex with `COLOR.a` 0.5 and `COLOR.b` 1; its vertex shader puts it at
  `reef_plane_y + reef_view.y` (only the band holding that height keeps it, as the prototype's `cut` test) and its
  fragment reads the tile's `density_field` (new `uniform sampler2D density_field : filter_nearest`) with the
  prototype's `section_density`; `into` (metres into the rock for `see_hatch`) = density / max(|∇density| in metres, 1e-3)
  using `fwidth`; discard where density < 0. Wall fragments outside `[reef_plane_y − reef_view.x, reef_plane_y + reef_view.y]`
  discard when `reef_volume > 0.5`. Her layer's line: walls within 1.2 px-widths of `reef_plane_y` mix 60 % toward
  `reef_rock * 1.6` (no hue of its own). Delete `slide`, `cap_morph`, `cap_f`, `cap_s` and the CUSTOM0/CUSTOM1 code.
- [ ] **Step 1: Implement** the above. **Step 2: Run** `dotnet build OctoShoots.csproj` and a template level capture
  (`--seed=REEF22XY --depth=2 --dbg-closed --capture=DIR --frames=60`) → identical look to before (`reef_volume` 0).
- [ ] **Step 3: Commit** "Shaders: the reef volume's dissolve, cap and layer line (off until the sea uses them)".

### Task 6: Switch the open sea to the streamed volume

**Files:**
- Create: `src/Game/TopDown/ReefStreamer.cs`
- Rewrite: `src/Game/TopDown/LevelView.Sea.cs`, `src/Game/TopDown/TopDownMain.Sea.cs`
- Modify: `src/Game/TopDown/LevelView.cs` (SeeThrough/SeeAll/SeeCut unused on open levels; `OfSea`, `SeaChunks` go),
  `src/Game/TopDown/DecorGround.cs` (tile overload), `src/Core/Plane/PlaneSeaPlaces.cs`, `src/Core/Plane/PlaneSeaFeatures.cs`,
  `src/Game/TopDown/TopDownMain.cs` (callers), `src/Game/GameVersion.cs`, docs
- Delete: `src/Game/TopDown/SeaChunkMap.cs`, `src/Core/Gen/TopDown/AreaTemplates.cs`, OpenSea's chunk members
  (herringbone, parents, links, fillers, plans, walls, sockets, seals, roofs, arches, kelp curtains), their tests.

**Interfaces:**
- Consumes: Tasks 1–5.
- Produces:
  - `ReefStreamer : Node3D` with `void Reset(long reefSeed, double cutoff, Func<long, long, long, IReadOnlyList<Nudge>> nudges, int slice)`
    (drops all tiles when `reefSeed` or `cutoff` differ, or `|slice − old| > 1`), `void Rebase(int slice)`,
    `void Step(System.Numerics.Vector2 herSea, System.Numerics.Vector2 heading, float speed, float viewHalfX, float viewHalfZ)`,
    `float Depth { get; set; }` (metres the cut has swept below her slice's plane, 0…21, for the dive),
    `event Action<ReefTile> Uploaded`, `IEnumerable<ReefTile> Tiles`, `ReefTile? TileAt(int x, int z, int band)`,
    `ShaderMaterial Material { set; }` (the level's `_ground`; each tile gets `Duplicate()` with its `density_field`
    and is tracked in LevelView's `_materials`).
    It is `reef_world.gd`'s `plan_stream`, `time_until_visible`, `want_chunk`, `launch_jobs` (`Task.Run`, ≤ 3 in
    flight, one per column), `accept_finished_jobs` (≤ 2 uploads a frame, drop stale), `attach_chunk`, with bands
    `slice − 1 … slice + 2` and the band below preloaded with priority as the prototype's depth reversal term.
  - `LevelView`: `ReefStreamer Reef` (created in `ShowSea`, survives `LevelView` swaps by reparenting to the next
    level's view on landing); `void ShowTileDecor(ReefTile t, SeaDecor decor, Node3D props)`.
  - `PlaneWorld.AddSeaLife(Vector2 min, Vector2 max, Vector2 inSea, Vector2? place)` (ways and sealed parameters go;
    secret-room code in PlaneSeaFeatures goes; chances per area unchanged: they were per chunk of 2 cells = 648 m², a
    tile is 2304 m², so per-tile counts ×3.56 rounded by the tile's own roll).
  - `TopDownMain.Sea`: per frame `Reef.Step(...)`, `SetGlobals()` (`reef_volume` 1 on open levels else 0, `reef_plane_y`,
    `reef_player`, `reef_camera_back` from the camera basis z), on `Uploaded`: `Sea.Fill(_map, _seaW, tile)` when it
    overlaps the window, sun map, decor (`LevelView.GrowSeaDecor(OpenSea, ReefTile)` on the worker inside the job),
    kelp beds (Kelp Forest) from today's `PlaceKelp` rules moved to `OpenSea.Kelp(ReefTile)` and added to `_map.Kelp`
    by `Fill`, places `Sea.Places.In(tileMin, tileMax)` → `_world.AddSeaPlace`, life once a tile lies whole in the window. Window
    shift keeps its 18 m step. `--dbg-explore` picks a random reachable water point 60–120 m away
    (`ReefReach.Nearest`) and routes there; `--dbg-lair` routes to `Places.Lair`; `--dbg-secret` and F3's chunk map go.
- [ ] **Step 1: Write the failing test** `OpenSeaTests.No_chunk_api_left`: reflection over `OpenSea` finds no member
  named `Build`, `ChunkAt`, `Neighbours`, `Linked`, `SocketsOf`, `UnsealAround` (guards the deletion).
- [ ] **Step 2: Implement** the switch; delete the old members and their tests (`OpenSeaTests` old cases,
  `LabyrinthTests` sea-seal cases only).
- [ ] **Step 3: Run** `dotnet build OctoShoots.csproj` and `dotnet test src/Core.Tests` → pass.
- [ ] **Step 4: Verify in the game:**
  `... --seed=REEF22XY --depth=2 --dbg-explore --dbg-perf --capture=DIR --frames=60,600,1800` → reef walls rise over
  her with the hatched cap above, rock in front dissolves to a speckle, her layer line visible on walls, no seams;
  console has no `HITCH` above 100 ms after the first second and SPAN `tile build` median ≤ 25 ms.
  Send the captures with SendUserFile.
- [ ] **Step 5:** bump `GameVersion` to 0.127.0; update `docs/GAME.md` §5 Open levels and §11, `docs/STREAMING.md`
  (tiles, priorities, jobs, uploads), stating chunks, secret rooms and kelp curtains are gone.
- [ ] **Step 6: Commit** "Open sea: the Reef Survey volume, streamed (0.127.0)".

### Task 7: The dive sweeps through the volume

**Files:**
- Modify: `src/Game/TopDown/TopDownMain.Slide.cs`, `src/Game/TopDown/TopDownMain.cs` (dive start/finish, `OpenBelow`),
  `docs/DIVE.md`, `src/Game/GameVersion.cs`

**Interfaces:**
- Consumes: `ReefStreamer.Depth`, `Rebase`, `Reset`; `OpenSea.Landing`.
- Produces: `StepSlide` drives `Reef.Depth` 0 → 21 with the 13 m/s, 85 m/s² profile (the prototype's `depth_step` with
  a 21 m request); the reef root rises by `Depth` so the cut sweeps; at 21 the level below is entered with
  `Reef.Rebase(slice + 1)` and `Depth = 0` (same tiles, positions recomputed, same image); her landing is
  `Sea.Landing(at)`, she drifts there during the sweep. `MorphSea`, `SetSlide`, `ShowBelow`'s sea copy, `SeeAll`,
  `_slideCut` are deleted. `CanDive` on open levels uses `OpenSea.OpenBelow` or a reachable landing within 12 m.
  Entering a non-adjacent slice (after a boss level or the haven) calls `Reset`.
- [ ] **Step 1: Write the failing test** `OpenSeaTests.Landing_within_12m_when_below_is_open` (the dive's precondition).
- [ ] **Step 2: Implement.** **Step 3: Run** build + tests → pass.
- [ ] **Step 4: Verify:** `--dive --dbg-dive --capture=DIR --frames=` every 6 frames over the dive → the walls change
  shape continuously (no cross-fade), the cap stays on top, no frame with missing tiles; landing frame matches the
  next frame of the new level. Send a strip of 4 captures.
- [ ] **Step 5:** bump to 0.128.0; `docs/DIVE.md` and GAME.md §4 describe the sweep. **Commit** "The dive sweeps 21 m
  through the reef (0.128.0)".
