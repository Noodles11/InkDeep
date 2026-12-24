# Ink Deep

This copy contains the [visual study](docs/VISUAL-STUDY.md), with the Lantern Passage art direction and in-game screenshots.

A top-down action roguelite in a darkening ocean.
- **Design:** [`docs/GAME.md`](docs/GAME.md) is the one current design; it lists the system documents that hold the
  details. Superseded designs are in [`docs/archive/`](docs/archive/), ideas not built in [`docs/proposals/`](docs/proposals/).
- **Theme guideline:** [`docs/THEME-BIBLE.md`](docs/THEME-BIBLE.md). It covers the pillars, palettes, corruption
  and freeing, audio, tone of voice, and the theme tests every feature must pass.

**So far:**
- **Levels.** New runs use `FiniteReef`. Eleven shrinking swim planes share one enclosed, seeded rock volume with
  chambers, caves, arches, carved places, and several shafts connecting each depth to the next. The deepest plane
  is the Bedrock Leviathan's arena. [The dive](docs/DIVE.md) describes the route and save behavior.
- **Simulation** (`Core/Plane`). The plane-locked sim: movement and dash, bubble shots that ease out, rest, merge
  and pop. It also has the Pufferling (corrupted ones to free, healthy ones about the reef) and ambushes, pearls,
  shells and the shop, shafts, Menace, and the Bedrock Leviathan.
- **The corruption war** ([`docs/CORRUPTION.md`](docs/CORRUPTION.md)): ink outgrowth over every level's floor that her
  light cleanses; Blightroot pylons that regrow it and starve when ringed by clean ground; murklings budding from it;
  gloomvines; valves of darkness; the boss arena as the condensation zone. The pufferling enemies are retracted for
  now (`PlaneOptions`).
- **Presentation.** The Godot layer: heightfield chunks, the tilted camera with depth focus, the reef below drawn
  through the hole she is nearest and the dive into it, each hole's rim in the colour of the reef it leads to, HUD and
  run clock, minimap with fog of war, pause menu (with the dive's chart), splashes, and the F3 debug map.

The game boots into the **title screen**: play (her jellies' save slots: wake one or make a new one), a seeded run, the
Sea-pedia, statistics, save & load and settings. **WASD** swims (north is up), **Space** dashes, **Shift** over a hole dives, the mouse aims, the **left
button** (or the arrow keys, which aim too) shines her beam (her one attack), **Ctrl** puts her glow out or lights it (dark, her beam dark too, she is unseen), **Esc** pauses, **Tab**
shows the whole level, **F1** the debug menu (jump to any level, switch any pearl on or off; a debug run is not saved), **F3** the debug map, **F4** the light map (a heat map, then the light alone), **R** regenerates from the seed field (Enter applies a typed seed).

**Controller** (rebindable with the keyboard and mouse in Settings → Controls, saved to `user://bindings.json`): left
stick swims, right stick aims (left alone, she aims the way she swims, at full range), **RT** shines her beam, **RB** puts her glow out or lights it, **LT** dashes, **X** dives, **Y** uses the active pearl (in a secret labyrinth, gives it up), **View (Back)**
holds the level map, **Start** pauses (Start or **B** resumes). In menus the **D-pad** moves, **A** confirms and **B**
goes back. Typing a seed and the debug keys (F1, F3, F4, R) are keyboard only.

## Running

```bash
godot
```

From this folder, `godot.cmd` opens the editor with the real Godot .NET executable
(`godot --run` starts the game). It builds the C# first and, in a fresh copy (a new clone), imports the assets once:
opened straight in Godot without that build, a new copy fails with "MusicManager.cs does not inherit from 'Node'" and
"the associated class could not be found" (run `dotnet build InkDeep.csproj`, or press Build in the editor). `dotnet test` runs the Core tests without Godot.
Arguments after `--`:
- Level and run setup: `--seed=KELP7Q2Z`, `--cycle=`, `--depth=`, `--level=`, `--pearls=a,b`, `--hp=`, `--boss-hp=`,
  `--calm` (no creatures).
- Where to start: `--at=start|arch|cave|exit|hole|shop|cache|treasure|ambush|mob|boss|vase|biome-site`.
- Automation: `--autopilot` (swims the shortest route to the exit), `--dive` (dives whenever it can), `--fire`,
  `--use-active` (uses the active pearl whenever it is ready), `--paused`.
- Views and capture: `--map`, `--f3`, `--no-focus`, `--capture=dir --frames=a,b`.
- Debug views: `--dbg-noshadow`, `--dbg-nossao`, `--dbg-nodecor`, `--dbg-nocanopy`, `--dbg-normals`, `--dbg-nobanner`, `--dbg-zoom=metres` (camera distance), `--dbg-slowmo=0.1` (game time slowed, e.g. to watch bubbles pop), `--dbg-surge` (a current surge through her canyon, 1 s in), `--award=id` (shows an achievement's banner; awards nothing), `--reset-profile` (clears the saved profile's achievements and unlocks), `--dbg-follow=mob|fish` (the camera on the nearest pufferling)
  (no boss title card).
- Any of these flags skip the title and start a run that is neither recorded nor saved.
- The title's own review flags:
  - `--title-sample` uses an example profile that is never saved.
  - `--title-card=stats|pedia|creatures|save|settings|seed` opens that card.
  - `--title-launch=new|continue` starts a run after a moment.

## Layout

```
project.godot, InkDeep.csproj   Godot 4.7 (.NET) project; compiles src/Game
data/items.json       items, synergies, transformations (validated on load)
data/creatures.json   the Depth 1 creatures' numbers (to be ported onto the plane)
src/Core/         pure C# (no Godot types)
  Plane/            the plane-locked simulation: movement, combat, economy, the boss, the run
  Gen/TopDown/      the level generator: LevelMap, terrain, the stages, validation, flood fill
  Gen/SdfMath.cs    distance-field primitives and blends used by the generator
  Items/            item model, catalog, loadout (stat order, synergies, transformations), pools, captions
  Creatures/        creature kinds and their catalog (creatures.json)
  Loot/             pickups, shells, chests, drop tables
  Run/              seed codes and per-system RNG streams
  Saves/            versioned save format, migrations, export codes
src/Core.Tests/   xUnit tests for Core
src/Game/Title/    title screen (the main scene): live-sea backdrop, menu, seed box, Sea-pedia, statistics, save & load, settings
src/Game/TopDown/ the game scene: level, combat and boss views, camera rig, HUD, minimap, menus, splashes
src/Game/Fx/      reusable art: flora, creature, clam and reef meshes, pearl materials, particles, sounds, sun light
src/Game/         controls (InputSetup), settings and save store, conversions
assets/fonts/     Baloo 2, Nunito and IBM Plex Mono (SIL Open Font License, licences beside them; see TitleStyle)
assets/shaders/   the reef's skin (reef_surface), each level's frame and the dive's portal (level_frame), the water pass (topdown_post), Clementine's bell and tentacles, bubble, pearl, boss, map and art shaders
docs/             the design (GAME.md first), the Theme Bible and the system documents; proposals/ and archive/
```

## Requirements

- Godot 4.7.2 **.NET** edition
- .NET 8 SDK
