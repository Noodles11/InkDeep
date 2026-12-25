# Ink Deep V2: plan

Approved 2026-12-24 with one correction: the mockup is a reference for the generator's shapes and is shown nowhere in the
game. Stages 1 (0.427.0) and 2 (0.428.0) are built. Each stage gets its own short task plan before its code is written, and its rules move to
GAME.md and the system documents as it ships.

## Intent

The player should always know three things: what the dive is for (the lost swarm), why it went wrong (the balance of her
light), and what waits below (the funnel). The reef should be readable from its shape alone.

**Not goals:** new pearls, new Murkling kinds, a new boss, save migrations (saves may break), text explaining the story.

## What is there now

| Topic | Today |
|---|---|
| Lamp reserve | The beam stops drinking at 0.05 lumens and shines at 12%, but `StepLumens` takes the passive fade with no floor, so the fade alone can end a dive. Shots and the active pearl have no floor either. |
| Full carry | A cloud she cannot take stays. The level's planned lumens survive the simulation window moving; creatures' drops and the tiles' lumens are deleted once 110 m of window has left them (`DropWhere`). |
| Deposits | Kept in memory. Written at the next depth, on leaving to the title or closing the window. A crash loses them. An upgrade is written at once, without the deposit that paid for it. |
| Death screen | "Lumens lost" is gathered minus banked. Nothing tells hits, shots and fade apart. Its last line still speaks of a meter filling with ink. |
| Biomes | Terrain is carved first, then biomes are laid over its water. All seven share one carver. In 20 seeds a depth holds 3 biomes on average, and 180 of 200 depths hold more than one. |
| Places | Spring: a cave about 38 m from her landing. Shop, clam: a random wall that fits. Secret: any thick rock. Crab Deal: about 48 m from the landing. No elite nest: any Murkling may come out elite. |
| Funnels | 2–3 a depth, all to the same next depth, each landing her elsewhere on it. 6 m mouth, rim in the colour of the biome under it. |
| Story | The Hollow Moon is the last fight and is not tied to her family. The Theme Bible's truth is a human aquarium (the Tank, never built). |

One reef takes 315 ms to generate, so 1,000 seeds are about 5 minutes on one core.

## Decisions this plan makes

1. **The Hollow Moon is the ending.** The aquarium, the pipe and the Hand leave the Theme Bible for `docs/archive/`, with
   pillars 2 and 6 rewritten. The corruption is the ink; it needs no human source.
2. **One or two biomes a depth**, the main one at least 60% of the water. Three to a depth leaves each about 40 × 40 m on
   the deep ones, too small to show a wreck or a ring of courts. Biomes still run through several depths and meet.
3. **The mockup is a reference for the generator only:** kelp as long parallel channels with cross-cuts, wrecks as a
   straight keel with ribs to both sides, grottos as round rooms on narrow necks. It adds nothing to the screen or the map.
4. **Only hits and drinking can end a dive.** Fade, beam, shots and the active pearl all stop at the reserve.
5. **Elites:** every depth from 2 to 10 has one nest with a certain elite in it. The random chance for others is halved.
6. **Light pulses are only drawn.** They wake nothing and are never gold or red, so they are not taken for lumens or cores.

## Stage 1. Her light, told truthfully

- **Last spark.** `Spend` for fade, beam, shots and the active pearl takes `BeamReserve` as its floor. At the reserve
  her lamp and shots are at 12% and free; the active pearl is refused, as it is now when unaffordable.
- **Light left behind.** Lumens left by the window go to a per-level list in sea coordinates and come back with it, as
  the planned ones do. Lumens she passed while full get a small gold mark on the minimap and Tab map until taken.
- **Deposit saved at once.** When she lets go of the button (or picks an upgrade) the bank and the level's moment go to
  the one save file in one write, so both are kept or neither. If only the temporary file survived a crash, it is read.
  The moment is captured on the main thread and written on a worker; the capture's cost is measured first.
- **Balance of the dive.** A ledger in `PlaneRun`, saved with the run: started with, gathered, healed, banked, spent on
  shots, on pearls, on the beam, faded, lost to hits by source. The death screen shows a bar of these shares, and one
  sentence naming the last blow, the light she had before it and the largest loss. Fade is its own line, since without it
  the sums would not agree.

*Done when:* tests show that fade, beam, shots and pearls never go below 0.05 and that a hit can; that lumens dropped
500 m of swimming ago are still there; that a save reloaded after a deposit holds the deposit and not the same lumens;
that the ledger's sums equal her light at every step of a random dive.

## Stage 2. The lost swarm

- **Start.** As she lands on Depth 1, 9–12 small blurred lights of different colours and strengths sink away under her on
  the lower reef layers and go out one by one in about 6 s. She can swim from the first moment.
- **Pulses.** In open water, off her path, a small light comes quickly (0.15 s) and fades slowly (2.5 s). About one in
  90 s on Depth 1 to one in 25 s on Depth 10. Each time her light has been off for 4 s, one chance in three of an answer:
  three to five beats from one far spot, in the rhythm of her own swimming pulse. Depth 11 is silent. (As built: a third
  of the rare pulses alone would have been an answer every few minutes, and only by chance while she waits in the dark.)
- **The bottom.** Each quarter of the Hollow Moon's health already puts out one gonad; now a few of the swarm's colours
  show through the ink there for a moment. When its pearl is cleansed, the ink runs off, the lights of Depth 1 come out
  of it one by one and rise past her. No text.
- **The goal** stands on the new-dive page: "Find your lost swarm. Dive to Depth 11 and cleanse the Hollow Moon's pearl."

*Done when:* captures show all four; pulses never brighter than her bell; the simulation's results are identical with
pulses on and off.

## Stage 3. Biome first, rock second

New order: footprint → biomes → funnels → structure → rock → places → life. The reef stays one continuous volume, and a
dive still draws five of the seven biomes, Sunlit Reef always first.

- `BiomeLayout` measures the footprint instead of finished water. Its size limits are checked on the water afterwards.
- Each biome gets a structure: a plan of channels, rooms and pillars for its part of a depth, cut by the existing stamps
  plus a straight-edged and a ring-shaped one. Each also sets how rough its walls are and how far open water may reach
  (today no water is more than 16 m from rock, which rules out the Abyss).

| Biome | Shape on the map |
|---|---|
| Sunlit Reef | wide bays, islets, natural arches |
| Kelp Forest | long parallel channels, cross-cuts, clearings |
| Shipwreck Graveyard | one long straight keel, ribs off both sides, square holds |
| Lost Atlantis | courts, rings and axes, mirrored, smooth walls |
| Spore Grottos | round rooms joined by narrow necks |
| Treasure Shoals | many small caves in branching clusters |
| Abyss | one great void, lone pillars, deep clefts |

- **Where two meet**, the first keeps its channels and the second brings its walls, pillars and growth: a wreck in kelp,
  courts broken off into the void.
- **3a, for your eyes:** black-and-white maps of all seven, eight seeds each, on one sheet, before any of it enters the
  game. **3b:** the game switches over.

*Done when:* you accept the sheet; a test that sees only the black-and-white map names the biome right in at least 90%
of 500 seeds; generation stays under 600 ms.

## Stage 4. Places by topology

`ReefTopology` reads a finished depth: dead ends, junctions, loops, necks, rooms, and the distance by water from every
landing. Rooms are carved from it, then it is read again to check them.

| Place | Rule | Clue in the water |
|---|---|---|
| Light Spring | quiet branch in the central half, near a large junction (its cave and round hole stay) | bright plankton, no Murklings |
| Pearl Clam | among the three farthest dead ends, still in open view against its wall | flecks of nacre on the rock |
| Shell Shop | side chamber by a busy junction | scattered shells |
| Secret Chamber | rock between two or three neighbouring rooms | thin crack, light bent oddly |
| Elite Nest | large room with one to three ways in | warped water, ink stains |
| Crab Deal | sheltered bay near the rim | claw marks, empty shells |
| Biome Landmark | the biome's own feature: keel's end, central court, largest grotto, widest void | its own piece of architecture |
| Dive Shaft | rooms open on both depths; a depth's funnels lead to two biomes where it has two below | spiralling water, outline of the depth below |

Shell caches and relics stay as they are. Each place tries its rule, then one looser version of it. How often the looser one was used is reported, not hidden.

**Validation:** 32 seeds in every test run; `INKDEEP_SEEDS=5000` for the full one, spread over the cores. It checks that
each place exists, keeps its rule, does not overlap another and can be reached from every landing.

*Done when:* 5,000 seeds without an unreachable or missing place, and the looser rule under 5% for each kind.

## Stage 5. How each biome plays

| Biome | Rule | Builds on |
|---|---|---|
| Sunlit Reef | none of its own: room to explore, and the first hunts | |
| Kelp Forest | with her light off in thick kelp, hunters lose her; Murklings also lie in wait there | kelp groves, hunters |
| Shipwreck Graveyard | her shots bounce once off the hull's iron | the ricochet of pearls |
| Lost Atlantis | mirrors turn her beam; the symmetry of a court tells where its hidden room is | mirror plates |
| Spore Grottos | lit spores open: they slow whatever is in the cloud, her too | the Spore Nursery |
| Treasure Shoals | richer finds, deep side branches, more guards | places' weights |
| Abyss | far threats show as faint movement before her light reaches them; pillars as bearings | sensing the unseen |

*Done when:* each rule has a test and is felt within a minute of entering the biome in play.

## Stage 6. The funnel as a window down

- **Size.** Mouth 9 m instead of 6 m, with the water round it widened to match; no closer to other places than now.
- **The picture.** The real rock of the depth below, round the very spot she would land on, seen through the spiral.
  Over it, double-exposed with a slight colour split at the edges, pictures from a pool of captures of the game.
- **Angle of light.** Unlit: only the outline and the biome's tint. Lit, the side she shines from chooses what comes out,
  blending as she swims round it:

| She shines from | It shows | True source |
|---|---|---|
| south | structure of the biome below | the next depth's rock |
| east | tracks of its creatures | that biome's creatures |
| north | how dangerous it is: more ink and red cores | the depth's Menace, a nest near the landing |
| west | a glint of something rare, or nothing | Crab Deal, landmark or nest within 45 m of the landing |

- **It never lies.** Everything comes from the next depth as generated. Two funnels of one depth differ because their
  landings do.
- **The pool.** About 40 pictures, 512 px, made by a script with the game's own capture mode: three of each biome, one of
  each creature and place. No bought or painted art.

*Done when:* a test compares every hint with the depth below on 500 seeds; captures from four sides differ; no more than
0.5 ms a frame on your machine.

*Built (0.434.0), where it differs:* 31 pictures of 384 px, not 40 of 512: three of the four animals in the biomes' lists
(glass shrimp, mantis shrimp, firefly squid) are kept out of the game, so a funnel must not promise them; the east shows
the Murklings' tracks instead, and the cuttlefish where it lives. Her beam lights the whole funnel, not only its cone.

## Order

| Stage | Size | Needs |
|---|---|---|
| 1. Her light | medium | |
| 2. The lost swarm | small | |
| 3. Biome first | very large | 3a accepted by you |
| 4. Places by topology | large | 3 |
| 5. How biomes play | large | 3 |
| 6. The funnel | medium | 3 and 4: it shows what they make |

Each stage ends playable, with its own versions, tests and documents.

## Risks

- **Stage 3 replaces the ground everything stands on.** Springs, shops, secrets, kelp, streaming and many of the
  generator's tests assume today's carver. That is why the maps are accepted on paper first.
- **Wide voids** may show the edge of loaded tiles and cost frame time. Measured in 3b before the Abyss is tuned.
- **Free shots at the last spark** could be used to fight for nothing. They do 12% damage; if that is still too much,
  they stop altogether.
- **The generator's version changes**, so dives saved before stage 3 will not load.
