# The dive

> **Since 0.156.0 the crossover is the only mode** (GAME.md §14). This page's havens (§4), leak caves, labyrinths,
> requests and chains (§7), experience and skill points, and the five-row dive graph's chart are removed from the code; what it says of
> them is history. Jellies, what she keeps and the camera still hold.

A new dive is one finite reef across Depths 1–11. Explore each swim plane to gather light and find places.
Choose a shaft, swim over its rim, and use the dive control to descend. Rock closes the outer wall at every
depth. The seed fixes the reef, POIs and shafts. A saved dive keeps the layout it started with.

## 1. Jellies and dives

Each new dive starts in Sunlit Reef. Four other habitats share the same reef and can appear on either side of
a shaft or during a descent. The current habitat appears beneath the depth on the chart. Discovered habitat
landmarks can be pinned for a return visit. See [Biomes](BIOMES.md) for the habitat and light rules.

- **A jelly is a save slot.** The title's jellyfish cards (docs/TITLE-MENU.md) are the three slots. Choosing
  one continues her dive where it stands, or starts a new one.
- **A dive** (`Jelly.Dive`, a `SuspendedRun`) runs Depth 1 to Depth 11 in the crossover, one open level a depth, each
  dive one depth down (`Biomes.Exits`; where she dives picks the biome below at a fork: GAME.md §4–5). The shelved dive
  ran down a graph of reefs instead (`DiveGraph`, docs/LIGHT-AND-GRAPH.md §6): five rows a depth, the boss alone on the
  fifth, each reef 2–3 holes down to reefs of the row below, then looping to the next cycle. It is saved at the start of every reef, with the reef she is
  on (its lane) and the reefs she has been on (`SuspendedRun.Lane`, `Reefs`).
- **Its seed** comes from the jelly's own seed and how many dives she has ended (`Dives.SeedOf`), so every dive is a
  different reef.
- **No tutorial, no levels** (0.130.0, 0.132.0). Every dive, a new jelly's first included, starts in Depth 1
  (`Dives.StartOf`, `LevelId.FirstRun`), and the tutorial's code is gone. A dive saved before 0.132.0 takes up at the
  depth she saw, at its start.
- **The finale.** In a new run a shaft at Depth 10 sweeps 21 m down to the dark Depth 11 arena. Clementine wakes
  the Hollow Moon with light or by touching it. Defeating it ends the run in victory: its ink runs off, her lost swarm
  rises past her for about 8.5 s (0.428.0, GAME.md §2), and then the summary shows. Losing the last light
  pip ends it in defeat. Both clear the suspended run and show the result. Use `--run-depth=10` or
  `--run-depth=11` to jump to either depth in a verification run. Legacy saves keep the Silent Reef and its
  63 m descent.

## 2. What she keeps

- **Always hers:** her level, experience, skill points and skills, the folk she has freed, and what is banked.
- **Banked:** the pearls she owns between dives (`Jelly.Passives`, her active one among them: she carries one at a
  time, as a run always has) and her shells (`Jelly.Shells`).
  A new jelly starts with the run's starting pearls.
- **Carried:** everything found in a dive since the last haven, pearls and shells alike. Reaching a haven banks it all (§4).
- **Dimmed** (her light spent): the dive ends. The reef holds still round her while her beams fold away and her aura
  draws in, and the screen fades to black behind her centred silhouette (`DeathVeil`). The silhouette holds
  in the centre and dissolves in a growing ordered dither. Once it is fully gone, the summary fades in
  (`TopDownMain.Death`, 0.171.0). The summary shows how deep she reached, what
  she lost and kept, the reefs she crossed (and the havens among them), the leaks she sealed, the light she freed
  (creatures and cores taken) and her shells, and the balance of her light (0.427.0, GAME.md §8). What she carried is lost, what is banked and always hers stays, and the
  next dive starts at the top again. (Verification: `--dbg-die=seconds` has one blow take all her light that long onto the reef.)
- **The save** (`SaveCodec`, version 3) keeps the dive where it stands: its seed, the reef she is on (with its lane),
  the reefs she has been on, the moment she left (resumed exactly), and the dive's totals for its summary. The moment is
  also saved each time she banks lumens (0.427.0); dying, diving or between levels the last one saved is kept. If the
  game was closed in the middle of writing, the save is read from its temporary file. The graph
  itself is made again from the seed. A save from before the graph takes up at the start of the same row's first reef
  (lane 0), all else it carried kept: the moment it held was of a level no longer made the same.

## 3. Camera

The game camera is straight down and orthographic. At normal body scale, it follows 22.32 m above Clementine,
40% closer than before (0.219.0). The default 16:9 view frames roughly 21 m vertically and 37 m across
(`CameraRig.Distance`, `Fov`). The camera tracks her eased size. Ordinary boss fights draw it in using `BossZoom`,
then ease back after the fight (`CameraRig.Tense`). The final arena uses wider framing. The sun's shadows reach 90 m
(`SunLight`). The Sunlit Shallows take
their dimmed look (`ReefLook.OpenShallows`) so the wider view never washes out.

**The way down** is a funnel tinted at its rim by the destination's colour, sinking dark to a black throat (0.253.0). A clear spiral
refracts the water and nearby lights as it travels inward (0.220.0).

**The level below is whole before she sinks (0.79.1).** At the lip of a dive she holds until the level below is made,
its corruption laid, and its sun's shade cast ahead on a worker (`SunMap.Prepare`, `SunMap.Ready`). Her own level
keeps its shade while the iris opens. Once the iris has opened most of the view (0.75 s in), the level below's shade
is put in place, read where that level lies (`SunMap.ShowAhead`, the `sun_offset` global). Arrived, it is already
the level's (`SunMap.Build` takes it at once). So a level never shows lit and is then covered in shade as she
lands, as it did while its shade was still being cast after she arrived.

**Between open levels the dive is a sweep (0.128.0, `TopDownMain.Slide.cs`).** No iris: the cut at her plane sweeps a
band (21 m) down through the reef volume (once the band below's tiles in view are uploaded: she holds at the lip till
then), as the Reef Survey prototype dives (`reef_world.gd` `depth_step`, a 21 m request): it speeds up at 85 m/s² to
13 m/s and brakes to stop at the band's foot, about 1.8 s. The reef rises past her by as much (`ReefStreamer.Depth`
lifts the tiles), so the walls change shape continuously under the hatched cap; the streamer keeps streaming with the
depth (the band below is preloaded, the next wanted as the cut nears it). The sim is held while she aligns
with the shaft and descends onto its landing. The level's life, the minimap and the arrows fade and the next depth's look blends in by how far the cut has
gone. At the band's foot the level below is entered on the same tiles: the streamer is handed on
(`LevelView.AdoptReef`), rebased a band down with its depth back to 0 in the same frame, so the image does not move.
Into or out of a template level (a boss's arena, a haven) the dive is the iris above (0.128.1): out of an open level the
reef volume's look (`reef_volume`) is put off at the 0.75 s moment the level below's shade is, so the template level
below gets its own see-cut, not the dissolve and mist (not sooner: the open level's walls, unclipped, would rise through
its cap); into an open level it is given a fresh streamer as she lands, which streams its reef from then on (seen
through the iris, before she lands, it has none yet).

**Plan the descent with the chart (0.141.0).** The circular HUD minimap shows charted water and Clementine's trail of
small yellow dots (0.175.0). Red dots follow living Murklings once they activate and bosses during an encounter
(0.182.0). Hold Tab or Select to stop and review the current reef. Use Q or the
controller shoulders to switch between Here and Below. The lower view keeps the same bearing and scale, shows the
local landing if there is one. On an enclosed reef, discovered shafts can be pinned on the chart and the HUD
reports when the swimmer reaches a dive site.

Secret chambers (0.211.0) stay covered by rock and off both chart views until Clementine swims inside.
Look for a faint sliver where light meets a reef wall. An aligned dash goes through the thin lip in either direction.
The chart records the room on entry and keeps it marked when the shells are gathered.

## 4. Havens

*(Shelved by the crossover: its levels have none, GAME.md §14.)*

A haven is a small safe sub-level behind a reef's mouth (`PoiKind.Haven`), as a leak cave or a secret's labyrinth is
(§6): made with its reef from its own sub-seed (`TopDownGenerator.GenerateHaven`, `HavenLayout`), entered by swimming
into the mouth at the end of its spur, left by its way out, back out of the mouth onto the reef.

- **Where** (`LevelPlan.Havens`, `PlaceRules.Haven`): about a third of the reefs from a depth's second row (34%), and
  always the first reef of each depth's second row, so every dive meets one; never on a boss's reef. (No reef of the dive's graph is a haven: Lantern Bay's hand-drawn reef is retired.)
- **Its shape** (`HavenLayout`, 80 m square, mirrored at random): a gate chamber where her way in is cut, a lagoon in
  its middle with the shop's cave off its far side, a market nook and a nook with the Tide Fan either side; the mirror
  in the lagoon, a home for each neighbour round the water.
- **Always bright and fully uncovered:** all of it is haven water (`LevelMap.Haven`), in the bay's warm look
  (`ReefLook.Bay`), as awake as a reef with every leak sealed. No leaks, no ink, no creatures; nothing harms her.
- **Always:** its shop, in its cave (a reef has no shop of its own now). Arriving heals her whole and banks all she
  carries (`BankDive`); what she buys, absorbs or is paid there is banked at once.
- **What else it offers** (`TopDownMain.PickHavenOffers`): a pick of the services she has unlocked (the folk she has
  freed, docs/FOLK.md), from one to all of them, its own for each haven: Tull's Tide Fan, Kip's mirror, Fennel's brood
  bed, Ottilie's pearl collector, Bubbles's dusk dance. What is not offered there is shut there (the mirror silted).
- **Its mouth stays open:** she may go back in while she is on the reef.
- **Verification:** `--dbg-havenin=seconds` takes her into the reef's haven that long after she is on it (a reef with
  one: `--dbg-dive --depth=2 --level=2`).

## 5. Folk as the depths' bosses

*(On the crossover branch no neighbour waits at Depth 1: its boss is Queen Clam, GAME.md §14.)*

The shelved dive has five depths, and each one's boss (on its fifth level) is a neighbour as the Leak made
her (`Dives.FolkBossOf`, `TopDownMain.DiveBoss`, `FolkBosses`): Depth 1 Grandmother Tull, Depth 2 Kip, Depth 3 Fennel,
Depth 4 Ottilie, Depth 5 Bubbles, each at her own level. Freeing her saves her as freed at once, unlocks her for every
later haven, and from then on her depth's boss is the Leak's own, Drippus Prime.

## 6. Leak caves

*(Shelved by the crossover: its levels have none, GAME.md §14.)*

The curse dens are leak caves now: where a level's curse den would be, at the end of its spur, a mouth is cut in the
rock (`PoiKind.LeakCave`, `TopDownGenerator.CutLeakMouths`, `LevelMap.Mouths`), weeping the Leak's ink. It leads into
a cave of its own, half a level's water (`DiveCaveTuning.Area`, `CaveLayout`'s area scale), a little meaner than its
level, its leak at its dead end. Each is made with its reef, from its own sub-seed (`LevelShape.Caves`,
`TopDownMain.PrepareCaves`), so the ride in and out is a short fade, the loader showing only if a cave is not ready.

- **Inside, it harms her** (`PlaneOptions.DiveCave`, `DiveCaveTuning.Sting`, 1.6 HP a second at any depth) for as long
  as its leak is open.
- **She can leave at any time,** by its way out, back out of its mouth into the level (`TopDownMain.DiveCaveWay`).
- **Sealing its leak** stops the harm at once, heals her whole and leaves a pearl she could be offered beside it
  (`RewardDiveCave`); its upwelling carries her out, and the mouth closes behind her.
- **The level waits as she left it:** going in keeps its state (`PlaneWorld.SaveLevelAnchors`, which leaves her run as
  it is) and the reef as it was made; coming out puts it back, out of the mouth she went in by, with all she gained in
  the cave and its harm still hers.
- **So does the cave:** one she leaves unsealed waits as she left it, should she go back in (till she leaves the reef).
- **The level keeps its own leak:** sealing that opens the hole onward, so the caves are a choice, never the way down.
- **Verification:** `--dbg-dive --at=mouth` starts by a level's mouth, `--dbg-steer=x,y` swims her in, and
  `--dbg-caveback=seconds` takes her back out that long after; `--dbg-cavein=seconds` takes her into a reef's first
  cave that long after she is on it, `--dbg-caverounds=n` so many times.

### 6.1 Secret labyrinths

A secret room is a sub-level too: where a level's secret would be, at the end of its spur, a mouth is cut as a leak
cave's is (`TopDownGenerator.CutSecretMouths`; `LevelMap.MouthKinds` says which mouth leads where), and across the water
before it stands a sealed wall with an X carved in it (`SealKind.Secret`), till her light fills the X and it slides
down. No ink weeps from it. Behind it is a labyrinth (`TopDownGenerator.GenerateLabyrinth`), made with its reef from its
own sub-seed.

- **The maze** (`Maze`): a grid of cells (9 a side at the first depths, one more each depth down to 13), grown as a tree
  from its entrance (mostly from the newest cell, now and then any: long winding runs with side branches), so every cell
  is reached; then about one dead end in eight is opened into a neighbour, for a few loops. Its heart is the dead end
  farthest from the entrance by its own ways.
- **Its walls are the reef's rock**: passages 4 m wide (wavering a little) between cells 8 m apart, the rock between and
  round them raised, terraced and eased as any level's, with the same decoration. It takes the look of the reef above it
  (`LookDepth`). Its way in and out is cut in its entrance cell's outer wall, going the way she swam into the mouth.
- **Reliable:** the maze is whole by construction; each attempt is checked whole (the heart swum to from the way in)
  and another attempt made if the walls' wavering pinched a passage shut.
- **Its reward lies at its heart:** the secret's shells, or now and then a pearl instead (`PlaneWorld.PlaceShells`,
  `SecretPearl`). Nothing lives in it: no murklings, fish, leaks or springs, and its water does not harm her.
- **Solved, its water carries her home** (`PlaneWorld.LabyrinthSolved`, its way home: DESIGN-TOPDOWN §4.7): once its
  reward is taken, a current wakes along the way from its heart to its way out and carries her there and out of its
  mouth, back onto the reef.
- **No map in it:** neither the minimap nor the whole level's map shows inside.
- **She can leave at any time** by swimming out by its way out; there is no key for it (her active pearl's key does
  nothing in a labyrinth).
- **The reef waits as she left it**, as for a leak cave. Leaving with the reward still there, the labyrinth waits as she
  left it too; its reward taken, the mouth closes behind her.
- **Verification:** `--dbg-mazein=seconds` opens a reef's first secret wall and takes her into its labyrinth that long
  after she is on it; `--dbg-mazeout=seconds` takes her back out that long after she is in; `--at=secret-in` starts before an
  opened secret mouth.

## 7. Requests and chains

- **The Tide Fan's requests** (`Requests.Dive`, `Requests.FillDive`): one fan for the whole dive, tied afresh in each
  haven once Tull is home, its asks at the depth she is diving and naming no cave. She carries two at most, works them
  on any level, and unties them at the next haven:
  - **Seal** three leaks on the way down (`RequestTuning.DiveSeals`; a leak cave's leak counts too);
  - **Prime:** free a murkling prime;
  - **Den:** seal the leak at the bottom of a leak cave;
  - **Ash:** wash a number of patches of ash off leak caves' walls.
  The posters' lines speak of the deep instead of a mouth. On a level, what a carried ask wants is ringed on the maps
  (the open leaks for a seal ask, the open leak caves' mouths for a cave or ash ask), with the hole once it is open, and
  the minimap's pointers show the way to each.
- **Requests and chains are saved at once** (`KeepJelly`): writing them never banks what she carries. In a haven, what
  she buys, absorbs or is paid is banked as it happens (`KeepBanked`).
- **The folk's chains** (`Chains.All`) lead on down the depth below the one their neighbour was the boss of, their
  steps naming depths, never places (`Chains.DepthZone`, `CycleZone`): reach a depth (or the next cycle), free primes
  or seal leaks in a depth, untie a request, reach a haven ("bring it home"), or find something at the bottom of a leak
  cave in a depth (going into one there finds it). The last step pays the neighbour's active pearl.

## 8. Building it

Each step is playable on its own:

1. **Jellies dive** (built): the slots start and continue dives, and dimming ends one (§1, §2).
2. **The camera** stands back (§3) (built).
3. **Havens** and their services (§4) (built).
4. **Folk bosses** for the depths (§5) (built).
5. **Leak caves** in place of the curse dens (§6) (built).
6. **Requests and chains** as dive goals (§7) (built).
7. **The open reef removed** (built): its map, zones, mouths, homeward current, charts, lost light, three active slots and
   great caves.
