# Playing on a phone: streaming from the PC

The game is C# on Godot 4 with the Forward+ renderer, so it cannot be exported to the web (Godot 4 cannot export C#
projects to the web, and web builds only have the Compatibility renderer). To play on a phone, the PC runs the game and
streams it. The phone and the PC must be on the same Wi-Fi; a 5 GHz network, or the PC on a cable to the router, keeps
the lag down.

## The launcher

`tools/play.bat` brings the C# build up to date and starts the game full screen at its title, from Godot 4.7.2 .NET
where winget installs it (set `INKDEEP_GODOT` to its executable to use another install). Any arguments go on to Godot.
It starts Godot's own executable, never winget's `godot` link on the PATH: run through the link, Godot looks for its
.NET assemblies beside the link and stops ("Assemblies not found").

## Steam Link (recommended)

On the PC:

1. Install Steam and sign in.
2. **Games → Add a Non-Steam Game to My Library… → Browse…** and choose Godot's own executable (Steam often adds
   nothing when a `.bat` is chosen):
   `%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe`
   (paste the folder part into the dialog's address bar), tick it and **Add Selected Programs**.
3. In the library, right-click the new entry → **Properties…**: name it *Ink Deep*, then either
   - set **Target** to the launcher, `"D:\AI_Projects\InkDeep\tools\play.bat"` (with the quotes; it also brings the
     C# build up to date), or
   - leave the target and set **Launch Options** to `--path "D:\AI_Projects\InkDeep" --fullscreen` (it plays the last
     build: run `tools\play.bat` once after changing the code).
4. **Steam → Settings → Remote Play**: turn Remote Play on.

On the phone:

1. Install **Steam Link** from the store and open it; it finds the PC on the Wi-Fi. Pair it (it shows a PIN to type
   into Steam on the PC).
2. Start **Ink Deep** from the library.

The controller:

- **On the PC:** leave the Xbox controller connected to the PC; the game reads it directly.
- **On the phone:** pair it to the phone over Bluetooth; Steam Link sends its input to the PC. Steam may then present
  it to the game as its own virtual controller: if the buttons come out wrong, turn **Steam Input** off for Ink Deep
  (its Properties → Controller → *Disable Steam Input*).

The game has no touch controls: play it with a controller.

## Alternatives

Parsec, Chrome Remote Desktop, or Moonlight with Sunshine stream the PC's screen just as well; start the game on the
PC with `tools\play.bat` and connect from the phone.

## The reef's own streaming (open levels, 0.127.0)

Not the screen's streaming: this is how an open level's reef volume comes in round her (`ReefStreamer`, the Reef Survey
prototype's `reef_world.gd`; GAME.md §5, Open levels).

New runs generate `FiniteReef` once per seed off the main thread. The simulation window and mesh workers
sample the same finite lattice. Secret chambers are carved once the swim planes, shafts, sky openings and
landmarks are set (0.211.0). Their original rock density is kept for rendering the roof until entry.
Tile requests remain asynchronous and a shaft sweep can reuse the same neighboring terrain.

The reef uses contiguous paths through that lattice to decide whether water has open sky. The renderer reads the
same coverage as hostile spawn placement (0.209.0). Older finite-reef saves rebuild their original terrain and use its
local ceilings for lighting.

- **Tiles:** 48 × 48 m (24 field cells of 2 m) by one 21 m depth band (three 7 m steps), keyed by tile x, z and band.
  Her slice's band has its top at her plane. The bands in view ((0.390.0) 8.75 m over her plane, its three sheets over her, to 21 m under it) are drawn, the one
  under them is kept ready for a dive.
- **Priorities:** visible tiles load first. The next requests reserve room for two growth tiers and eight degrees of
  lower tilt, then look ahead along her movement. The base 28 m margin and 116 m look-ahead grow with her body size.
  Tiles just outside the requested area are kept as an apron. A fresh reef stays covered until all visible terrain
  bands have uploaded.
- **Jobs:** at most 3 builds on workers at a time (`Task.Run`), one a column; a band's boundary planes are copied from
  its neighbour above or below when that is built. A tile is built by `ReefMesher.Build` (about 2.5 ms median on a
  worker, `--dbg-perf`'s `SPAN tile build`), its mesh arrays and density bytes readied there.
- **Uploads:** at most 2 finished tiles a frame are uploaded. Each has a mesh and a 27 × 162 density texture.
  Tiles touching a hidden chamber's carve carry a second density channel that restores its original cap and wall outline.
  Each of her band's tiles then fills its part of the sim's window, brings its
  places and grows its decorative kelp and corals on a worker (`LevelView.GrowSeaDecor`), on the walls,
  the reef below her plane and the walls' tops under the cap (`ReefSurface` sampled every
  0.5 m, the band above's lattice built again there for the tops; GAME.md), shown one tile a frame (`SPAN ShowTileDecor`).
- **A dive:** it waits until the band below's tiles in view are uploaded (`ReefStreamer.BandReady`), then the cut
  sweeps the band down (`ReefStreamer.Depth` 0 → 21 m, its tiles lifted by as much, the bands wanted and shown
  following the depth: DIVE.md §3); then the streamer goes on with the level below (`ReefStreamer.Rebase`): its tiles
  kept and moved up a band, those of the four bands round her new plane (−2 to +1) built again with its places' water nudges, shown meanwhile
  (the nudges reach the plane her band shares with the one under it, so that one takes them too: whichever builds
  first, the shared plane is the same).
