# Ink Deep — the game

The one current design of the whole game, as it is built, and the decided plan for what is not built yet. Start here.
Every other document goes into one part of it in detail. Where two documents disagree, the order of trust is: **this
page**, then the system documents (§0), then DESIGN-TOPDOWN.md, then anything in `archive/`.

> **The crossover is the game** ([proposals/CROSSOVER.md](proposals/CROSSOVER.md), §14). Since 0.156.0 it is its only
> mode: the shelved dive's havens, leak caves, curse dens, requests and chains, experience and skill points, its chart
> and its hand-drawn maps are gone from the code, and `Run.Crossover.On` with them. Where this page or a system document
> still names one of them, it is history, not the game.

## 0. The documents

| Document | What it holds |
|---|---|
| **GAME.md** (this page) | The whole game in brief, and the decisions that bind the rest. |
| [THEME-BIBLE.md](THEME-BIBLE.md) | The guideline: theme, pillars, lore, look, sound, voice, and the theme tests every idea must pass. |
| [LIGHT-AND-GRAPH.md](LIGHT-AND-GRAPH.md) | Light as life: her aura and beam, what light does, charge stones, murklings hunting light; the dive as a graph of reefs; places and sub-levels. |
| [DIVE.md](DIVE.md) | Jellies (save slots), what she keeps and loses, the camera; its havens, leak caves, requests and chains are removed (0.156.0). |
| [ADVENTURE.md](ADVENTURE.md) | Leaks, the ink, fish that turn, corrupted fish, the abyss reef, her oral arm and the HUD's gauge, Crab Deals. |
| [CORRUPTION.md](CORRUPTION.md) | The corruption war: every corrupted creature, meters and corruption rings, Drippus Prime, Queen Clam, light springs, her corruption meter. |
| [FOLK.md](FOLK.md) | The five neighbours: who they are and their boss fights (their haven services and chains are removed, 0.156.0). |
| [PEARLS.md](PEARLS.md) | Every pearl, synergy and transformation, how a pearl's look is derived, the crab's pearls. |
| [BOSS-GENERATOR.md](BOSS-GENERATOR.md) | The rules every boss keeps, and the generator that rolls bosses. |
| [TITLE-MENU.md](TITLE-MENU.md) | The title screen, its cards, statistics, the Sea-pedia, saves and settings. |
| [VISUAL-SHOWCASE.md](VISUAL-SHOWCASE.md), [ART-LOOKS.md](ART-LOOKS.md) | The painted look (the Blue Hollow), her beam's light, and the earlier looks. |
| [DESIGN-TOPDOWN.md](DESIGN-TOPDOWN.md) | The detailed rules and numbers of the plane: movement, camera, the level generator, lighting, UI. Parts are out of date (§13). |
| [STREAMING.md](STREAMING.md) | Playing on a phone: why there is no web build, the launcher (`tools/play.bat`), Steam Link and its alternatives. |
| `proposals/` | Ideas not built: the deeper fish, the reef redo, the beam pearls plan, the project review. |
| `archive/` | Superseded designs and the reasoning behind built features (the 2D and 3D designs, the open-reef RPG, the old proposals). Read for history, never for rules. |

## 1. The game in one breath

A top-down action roguelite in a darkening ocean. Clementine, a small bioluminescent jellyfish, the last of her bloom,
dives after her family through a reef poisoned by the Leak. Her light is everything: it is how she sees, how she frees
the corrupted, how she seals the leaks, and it is her life. Every pearl she swallows becomes part of her light; every
creature she defeats is freed, not killed; every depth ends with a neighbour to bring home.

The pillars, the tests and the voice are in the Theme Bible. A new dive has eleven depths through a continuous
reef, and the game saves it at every arrival.

## 2. The story

Told in full in THEME-BIBLE §4. In brief: the reef's oldest tale is of the jellyfish who failed the Dragon King's errand
and lost her bones; jellyfish have drifted ever since. When the Crack opened and warm light rose out of it, the reef
believed the Dragon Palace was lit again, and its folk swam to it and came back corrupted. Clementine's bloom went in one
current. She dives to finish the errand. No Palace is lit at the bottom: the ink took her swarm one by one and turned them
into the Hollow Moon. Cleansing its pearl on Depth 11 frees them, and that is the ending (0.428.0).

**The lost swarm** (0.428.0, `LostSwarm`, `LostSwarmView`) tells this without a word. All of it is only drawn: it wakes
nothing, lights nothing, never changes the simulation, makes no sound, and is never gold or red.
- **They sink away.** As a dive starts on Depth 1, 9 to 12 small blurred lights of different colours and strengths sink
  under her and go out one by one in 6 s. She can swim from the first moment. The dive's seed says who they are.
- **Pulses.** A small light comes in 0.15 s and fades over 2.5 s in open water, off the way she swims, 0.62 to 0.95 of
  half the screen's height from her: about one in 90 s on Depth 1, one in 25 s on Depth 10, none on Depth 11.
- **An answer.** Each time her light has been out for 4 s there is one chance in three that somebody answers: three to
  five beats from one far spot, on the beats of her own bell. Then none for 40 s.
- **In the Hollow Moon** and as it is freed: §7.

## 3. Clementine

- **Her body** (THEME-BIBLE §5): a clear glass bell with four glowing gonads and a glowing rim, four oral arms and eight
  hair-thin tentacles. With her beam off only the gonads, a faint line round the bell and the tentacles' tips shine
  (0.410.0). She swims in pulses, lurch then glide, and drifts and bobs when left alone.
- **Moves** (DESIGN-TOPDOWN §2.2): free swimming on her plane; the **ink dash** (a burst, briefly untouchable, leaving a
  slowing ink cloud); holding the dash key does nothing more (the fast swim is gone since 0.360.0). A dash reads fast: she leaves afterimages, copies of
  her bell every 0.55 m along her way in her light's colour, fading over 0.32 s (`BellView`, bell_ghost.gdshader), and
  the camera leads 2.4 m the way she dashes, easing back after. When she is shoved (her shot's recoil, a hit's knock)
  the view leans a little the way she went and eases back, further the harder the shove (0.239.0).
- **Her light** (LIGHT-AND-GRAPH §2):
  - her **beam** is the lamp she carries (0.185.0). It starts on and Ctrl or RB toggles it. The radial aura is dormant
    in the crossover. Rock and creatures cast shadows. At normal power, the full cone reveals enemies.
    The beam gradually dims below 0.15 lumens. At 0.05 lumens, its faint reserve reveals enemies for free
    when its inner cone reaches their centre. Any light can reveal a Murkling's shell while it is illuminated.
    Only hits and enemy drain take her below it (0.427.0). The lamp charges stones, opens seals and
    reveals enemies, including bosses. Shots deal damage.
  - her **bubble shots** (since 0.65.0 the right trigger, a mouse click, or the arrow keys, which aim and shoot at once;
    back since 0.57.0, as before 0.13.0): thrown
    bubbles of light that ease out, rest and merge, each a small lantern burning the corrupted it lights;
- **Her life is her light: her lumens** (0.159.0, §8 "Lumens"). One pool pays for everything she does: hits take from
  it, her beam draws from it above reserve, and every shot and use of her active pearl costs it. Murklings drink it. It comes
  back from loose lumens (specks), the creatures' drops (cores, their specks) and healing pearls, and from nothing else
  (0.263.0: no place gives lumens, and light sources no longer charge her; springs heal no more: she banks there,
  0.256.0). She carries at most her lumen carry (2 lumens, half a lumen more a level at the well): full, she gathers no
  more till she spends or banks some (0.263.0). Nothing she does herself takes her last 0.05 lumens (0.427.0, her last
  spark): only a hit or a creature's drinking can put her out, and then the dive ends (DIVE §2).
- **Her active pearl** is used with a tap of its own button and costs lumens, each pearl its own price
  (0.08 to 0.25, 0.440.0; no recharge); she carries one at a time.
  Held, the button stops the sea and shows what the pearl does, using nothing (0.409.0); at a spring it banks instead.
- **Her whirl** (0.412.0, `PlaneWhirl.cs`, `WhirlTuning`): she turns faster and faster for 1.2 s, to 26 rad/s, and
  slows as she sped up, coming to rest as she passes the way she aims.
  - **Maelstrom** (0.2 lumens) holds her at full speed for 2 s. Used again before she slows, it costs nothing and
    does nothing.
  - **By hand** it is free: her aim (the mouse or a stick) turned one way at 10 rad/s or more for a turn and a quarter
    sets her off to full speed, and from then on 5 rad/s keeps her there (each averaged over 0.2 s). Let go, she slows
    as from the pearl.
  - **Her beam** turns with her. From 80% of full speed it widens, and at full speed it is one round light (sim and
    picture: `WhirlBlur`), thinner than the cone; her other rays and the rays born of it at walls rest meanwhile.
  - **The water** round her (3 m as she begins, 6 m at full speed) pushes everything loose out and round, up to
    16 m/s at her bell, less toward its edge: light things and creatures' shots at any speed, Murklings and other small
    creatures from 15% of full speed, elites and primes from 40%, Inkwardens, Thumpsquirts and pots from 55%. Past half
    speed she throws off whatever clings to her. Rooted things, stands, bosses, lumens and her own shots stay put. It is
    drawn as the dive funnels' spiral run outward (`reef_water_motion` `her_whirl`).
- **Light bombs** (0.247.0, `PlaneLightBombs.cs`): she starts every dive with 3 and drops one where she is (G / LB). It
  bursts 3 s later, or at once if a shot (hers or a creature's) or any blast reaches it (0.250.0: her own shots
  pass it until she has left it, so it can chain), as her other blasts do (the same flash and rings): 8 shots' damage at its middle, 35% at its 4.5 m
  edge, shoving what it reaches (0.252.0: twice the knock right by it, falling off steeply to a nudge at its edge; her
  grenades' blasts alike), walls sheltering. It hurts her too (0.248.0): 20 HP at its middle, 35% at its edge
  (more with the level's menace), and throws her out of it; dying to it reads "Her own light bomb". It looks like a
  lumen twice the size, violet, a small gold-white X on its heart; as its fuse runs it pulses faster and faster (once
  a second to eight), each pulse turning it a lumen's gold-white and its X black for a moment. A shop's third stand sells 2 for 12 shells (one bomb
  on the stand); bought, they fly to her counter as shells do. The HUD counts them right of her shells. A level resumed
  mid-fuse loses the bombs then ticking (they are not in the saved moment); her count is kept.
  (0.265.0) **Dormant bombs** lie through each reef level's water she can reach (`PlaceDormantBombs`, not on the
  final arena): 2 × the Menace's golden-ratio factor of them (2 on Depth 1, 4 on Depth 6, 7 on Depth 11), none within
  12 m of her landing nor 10 m of each other. Unlit, one is only a purple X, its fuse still; any light on it
  (`LightAt` ≥ 0.12: her glow, her beam, a shot's light) wakes it as if just dropped, and it bursts 3 s later as hers
  do (a shot's light wakes it rather than setting it off; a blast still sets it off at once). They move with the
  window; a resumed level lays them out afresh (not in the saved moment).
- **Aim assist** (0.168.0) gives shots and the beam a small nudge toward a nearby visible enemy already close to her
  aim. It is off by default. Change it in Settings under Controls or from the pause menu during a dive.
- **Clinging murklings** can be shot while they circle her (0.170.0). Aim assist can nudge a shot toward them.
- **Controls:** move, aim, shoot (RT / LMB / arrows), beam on/off (RB / Ctrl), dash, dive,
  active pearl, light bomb (G / LB), review pearls, pause. (The camera's tilt by hand, 0.138.0, was removed in 0.353.0: the view is always overhead.) (0.65.0 renamed the beam's and the shot's actions, so bindings saved for the old
  ones are left behind.) Every one can be rebound, on the
  keyboard and mouse and on a controller (`InputSetup`). Twin-stick aim on a controller.

## 4. The dive

**New runs (0.186.0, habitats 0.192.0).** `FiniteReef` builds an irregular, downward-tapering reef from the dive seed. Its biomes are
laid out first and each depth's water takes the shape of its biome (0.431.0, BIOMES.md), one piece of water behind a solid outer wall. From Depth 1 to 10, several marked
shafts let Clementine choose where to descend. Water spirals inward over each shaft's downward funnel. The whole
funnel is the way down (0.246.0: she may dive anywhere within its mouth, 9 m since 0.434.0, 6 m before), and it has the
water round it to itself: rock and other places keep off, and nothing loose drifts over it. Its rim is tinted the destination's colour and it sinks dark toward its centre, black at the throat (0.253.0;
from 0.197.0 to 0.252.0 a light in that colour rose from the throat). Since 0.246.0 the funnel is shaded too, so
it shows over the open water's dark: the spiral's crests catch a faint cool light from the north-west and shade the
other side, and the water darkens toward the throat (`topdown_post`'s `funnel_shade`). The HUD shows the
bound dive control while she's over a shaft, and how many of the depth's lumens are still trapped.

**The funnel is a window on the depth below (0.434.0, `DiveHint`, `FunnelWindowView`).** Unlit, it shows the outline of
the rock round the very spot she would land on, in the tint of its biome. When her beam goes down it, the side she shines
from chooses the picture that comes up over that rock, one passing into the next as she swims round (over its middle, the
side her beam comes from):

| She shines from | It shows | Read from the depth below |
|---|---|---|
| the south | the shape of the biome | its biome at the landing |
| the east | tracks of what lives there: ink smears where most Murklings glide, strings of drops where most throw; the cuttlefish where it lives | the biome's own creatures, less those kept out of the game |
| the north | danger: ink from the rim and red cores, the more the deeper, and more with an elite's nest near | depth, a nest within 45 m of the landing |
| the west | the nearest rare thing (a crab's deal, a nest, a landmark), or nothing | within 45 m of the landing |

It never lies: `DiveHintTests` reads every hint again from the depth itself. The funnels over the last arena show danger
alone, from every side. The pictures are the game's own, taken by `tools/funnel-pictures.ps1` into `assets/funnel`.

**The way down in the dark (0.424.0):** with her light off, grains of light 2.4 m apart mark the way to the nearest funnel
by water (`WayDown`: Dijkstra over the whole depth's 0.5 m cells from its funnels, a step dearer the nearer the rock, so
the way keeps to the middle; a hidden chamber's walls stay rock till it is found). They are a hint, not a sign (0.426.0):
faint turquoise specks, each of its own tone and size, strewn a little about the way on the second reef layer under her
plane (`PaperLayers`: its parallax, fog and blur; on the floor where that lies higher, in a tunnel), a little brighter within a circle half the
screen's height across round her. Nothing in them tells which end the funnel is at. The way stays put while she keeps within 5 m of it, and is found anew once she strays. Her light
back on, they fade (`WayDownView`; `--dark` starts with her light off).

**The water does not draw toward the funnels (removed in 0.281.0):** nothing carries her or anything else to the
nearest way down, and no shimmer runs in to it. The swirl over a shaft itself stays.
Each dive sweeps 21 m onto the same stream of terrain tiles. A
dive begins in Sunlit Reef and draws four more habitats from the catalog, one below the other, one or two to a depth.
Where neighboring habitats meet, their colors, haze, decoration and wildlife blend
across the boundary. The dive chart names the current habitat under the depth and records discovered landmarks.
Terrain and the matched shafts hold their shape while the habitat changes.
**The reef prototype (0.194.0, launch with `--reef=crossover`; `FiniteReef.CrossoverRock`).** The same plan cut into
the crossover's own rock: the base is `ReefField`'s warped 3D noise (72% rock at her planes, 50% on the steps between,
each step with its own cutoff), and each depth's water, alcoves and shafts are carved into it as before. There is no flat band of rock between depths:
a passage carries a step or so up and down as a tunnel, and elsewhere the noise's caverns and masses show over and
under her water. The boss's depth is carved alone as before. Off by default; the plan's tests hold either way.

The other habitats are Kelp Forest, Shipwreck Graveyard, Lost Atlantis, Abyss, Treasure Shoals and Spore Grottos.
Each has its own look, animals, plants and optional landmark, and one silhouette that fills it, so it reads at a glance
(0.205.0; [Biomes](BIOMES.md)). Clementine's beam can bring a beacon to life,
charge a wreck's salvage hold or wake a cloud of spores. Depth 11 holds the Hollow Moon, with Bedrock
lighting in the arena. See [Biomes](BIOMES.md) for the catalog and the light reactions.

Suspended runs keep their original terrain, habitats and chart coordinates. Runs started on the finite reef
before the catalog retain the first finite reef's habitat field.

New runs open shafts through the whole reef above some of the water on each swim plane (0.209.0).
The open-water targets from Depth 1 through Depth 11 are 70%, 62%, 54%, 47%, 39%, 31%, 23%, 16%, 8%, 0% and 0%.
The seeded openings form patches. The generator preserves existing dive shafts and keeps each swim plane connected.

- **A jelly is a save slot** (three on the title). Choosing one continues her dive or starts a new one (DIVE §1).
- **No tutorial, no levels** (0.130.0, 0.132.0): every dive starts in Depth 1, and every dive down goes one depth
  deeper: a run is Depths 1 to 11, one open level each, the HUD naming only the depth (`LevelId.Depth` is the depth
  the player sees; its `Level` is always 1 in the crossover). The tutorial and its generator code are gone. Dive prompts
  appear at the shaft (0.191.0, `PlaneWorld.CanDive`). Saves from before (version 3)
  take up at the depth she saw, at its start (`SaveCodec` 3 → 4).
- **The depths** (`Run.Biomes`, `LevelPlan.Depths` = 11; Menace 0 at Depth 1 to 1 at Depth 11):

  | Depth | Biome | State |
  |---|---|---|
  | 1–2 | Sunlit Reef | built; the dive from Depth 2 forks (by where she dives) |
  | 3–4 | Kelp Forest or Shipwreck Graveyard | built |
  | 5–6 | Sunken Ruins | built; the dive from Depth 6 forks |
  | 7–8 | Alien Wreckage or Drowned Temple | built |
  | 9 | Atlantis | built |
  | 10 | The Silent Reef (Atlantis's empty approach) | built (0.131.0) |
  | 11 | Bedrock, the dark arena of the Hollow Moon | built (0.208.0) |

  Since 0.358.0 no depth 1–10 has a boss arena in its finite reef (`FiniteReef.Arena` is none; elites instead, §6);
  an older run's open sea still has one on every depth but 10. The looks were drawn for
  five depths: two depths share each (`ReefLook.For`).
- **The dive's reef graph** (`Run.DiveGraph`) is kept only as the roll every level's plan is drawn from
  (`LevelPlan.For`), so the levels stay the same; its havens are never planned and nothing shows the graph (the pause
  menu's chart is gone, 0.156.0).
- **Between open levels the dive is a sweep** (0.128.0, DIVE §3): the cut at her plane goes 21 m (a band) down
  through the reef volume, the reef rising past her so its walls change shape under the hatched cap, while she drifts
  to her landing; the level below then starts on the same tiles with the same image. Into and out of a boss's arena
  the dive is the iris.
- **What she keeps** (DIVE §2): her treasures and freed folk always; her pearls and shells for the run.

## 5. A reef

- **Its leak** (ADVENTURE §1): a brittle star of ink over the shut hole, seen only in light. Its ink spreads as dots
  through the water, and murklings bud out of it (ADVENTURE §4). Sealing it with her light opens every hole of the reef, sends
  a wave of light out that dissolves the ink and briefly shows the corrupted it touches. (The game's levels place no
  leaks: its murklings come out of the dark, §14. The sim keeps the leak for its tests.)
- **Its places** include shops, shell caches, Crab Deals, clams, elites' nests, dive shafts and secret chambers. Each stands where
  the reef's own rooms and passages call for it, and has a clue in the water near it (0.432.0, BIOMES.md "Where its places are").
- **Secret chambers** (0.211.0) are seeded pockets carved after the reef, shafts and other landmarks are set.
  A depth can hold one wherever solid rock backs onto a swimmable wall; since 0.262.0 every depth holds one (where none
  fits it may stand nearer the depth's places, under a thickened roof and floor, or in a small outcrop of rock raised
  in open water that cuts no water off and roofs no sky). Light reaching the wall shows a faint slit (0.288.0: a
  fracture, as wide as a small break in the rock edge's line where it meets the edge, which shows with or without
  light, thinning to a hair toward the chamber).
  Dash into it to get inside. Entering cuts away the roof, charts the chamber and reveals a cache of shells (4–8 since
  0.263.0, 14–20 before). (0.263.0) Its walls hold six crystals (`PlaneWorld.VaultCrystals`), dark till the chamber is
  opened, then lit for good; shattered, they leave their shells as any crystal does. Its seal (the entry lip) is
  carved through as a round mouth when the reef is made, hidden and shut to her (`LevelMap.InChamberSeal`) till she
  dashes through it or a light bomb bursts at it (`BreakSecretSeal`): then it stands open for good, and the chamber is
  opened (`OpenSecretChamber`).
  Dash back through the same slit to leave (0.262.0: the dash takes her through a little off its axis). Existing suspended runs keep the reef geometry they
  started with.
- **Its light** comes from springs where she banks her lumens and charge stones in the reef walls (any harm shatters a stone for
  0 to 5 shells, 0.255.0: LIGHT-AND-GRAPH §2.5; 0.262.0: each whole point of her luck shifts that range up one, 1 to 6,
  2 to 7…). The stones shine at full
  strength from the first frame and keep the reef around them lit (0.167.0, `ChargeStoneView`, `LightMemory.Keep`).
  Their hue can still come from her light. Under a roof the reef they light takes their colour (0.215.0), at a third
  of their former brightness (0.218.0).
- **Darkness under rock** (0.209.0) leaves open water at its usual brightness. Under a roof, the terrain is almost black.
  The roof shadow feathers into open water. Clementine draws above the darkness. The beam, shots, crystals and
  other lights reveal the reef, blending their colours according to how much light reaches each point. Unlit walls
  within roughly 7 m of Clementine at her starting scale have a faint outline.
  The beam also casts a warm gold glow through its full cone, with feathered edges visible in open water (0.212.0).
  At a wall, the beam spreads above and below the swim plane (0.210.0). The bright patch follows the rock's slope
  and tapers toward the sides of the cone. The beam and its reflection share soft shadows along the rounded reef edge. Hostiles can spawn
  in roofed water only where the light is low enough. A pearl clam can open when its guard has no valid spawn nearby.
- **Plankton blooms** glow in response to light. Each bloom drifts as one cyan cloud with a fine grain and wisps
  that feather out into the surrounding water (0.213.0).
- **Clams** (`PlaneClams.cs`, `ClamRoomView`): (0.263.0) every reef depth but the boss's holds one clam with a pearl,
  the one standing against its rock (0.267.0, `FiniteReef.SetPlaces`: in her plane's open water, the wall two cells
  (4 m) behind it, so the clam nearly touches the rock, water before it and along the wall, on a shelf of rock at the
  step under her plane, and no sky cut through its wall or shelf; before, it lay in an alcove carved into the rock,
  under its roof and her plane's rock cap, out of sight: an alcove still where no wall fits); now and then (8%, 6% more a point of luck, at most 45%:
  `LuckTuning.SecondClam`) a second (unguarded since 0.264.0: it opens in her light like the first). Further clams
  (the open sea's) hold murklings. Light opens a clam once and for good. Its upper valve swings back and the pearl spills its light,
  or a murkling comes out at her. A loose pearl casts its colours and pattern on the floor.
  A clam is 5 m across. One keeping a pearl lies a little ajar (10°): a sliver of the pearl's light shows
  at its mouth and a fifth of its light spills over the floor before it opens (a murkling's clam lies shut). Pearls
  are drawn half again as big (0.63 m: `CombatView.PearlRadius`), and a shop's price tags twice as big.
- **Streamed reefs** (`OpenSea`, `ReefStreamer`, `TopDownMain.Sea.cs`). On a new dive, the tile streamer reads
  `FiniteReef` for both terrain and simulation. The outer wall is reserved before corridors and POIs are carved,
  so the swim planes and spaces between them are enclosed. A shop is a round chamber deep in the rock at the dead
  end of a very narrow tunnel carved to it from the sea (0.292.0, below), a clam gets a shallow shelf, and the seed
  fixes their positions before the tiles are built.
  - **The shop's chamber** (0.292.0, `FiniteReef.AddShopChamber`): from a water cell at the rock's edge a tunnel runs
    straight along the lattice 3–7 cells (6–14 m) into solid rock, then opens on a round chamber 6 m across its
    radius (5 m where the rock is thin, a 2–7 cell tunnel). The tunnel is one cell of water with its sides held to
    thin rock, so its walls stand about a metre either side of its middle (about 2 m wide); a full cell and more of
    rock walls it, and 1.5 cells wall the chamber. The sky cuts no column through either and carves none of their
    walls (`_shopKeep`). Only where no tunnel fits anywhere (about 2 depths in 100) does the old open alcove stand in.
    Four crystals by the chamber's wall, a quarter round apart and off the tunnel's mouth, each one of eight colours
    and never two alike (`Poi.Crystals`, `PlaneEconomyTuning.ShopCrystalColours`), light the room in their colours
    (`ShopCrystalView`, ReefDarkness), dimmer than her.
  The original layout notes below still describe rendering and streaming, as well as terrain for older saves.
  - **The volume** (`ReefField`, `ReefMesher`): one seeded density over the whole sea (2 m cells, 7 m steps), rock
    past one calibrated cutoff for the run (a third of it rock: `OpenSea.RockFraction` 0.34), meshed by marching
    tetrahedra in tiles of 48 × 48 m by 21 m depth bands (`ReefField.Tile`, `Band`), seam-free between tiles and bands.
    Each level is the next band of the run's one volume (`TopDownMain.SliceOf`): her plane is the top of her slice's
    band (drawn at `LevelMap.SwimBand`), the level below lies 21 m under it.
  - **What is drawn**: the walls from 18 m below her plane to 0.35 m over it (`reef_view`, 0.209.0), cut there by a cap (each
    tile's last quad, laid at that height by `topdown_ground`, its rock read from the tile's density texture) that the
    Lantern look hatches; her layer marked on the walls by a thin line in a lighter shade of the reef's own paint; rock
    under her plane fading into the deep water over the view's lower half. Its depth reads in flat layers (0.144.0, replacing
    the smooth height tint of 0.134.0–0.143.0): under her plane the Lantern look's paint steps down every 3.5 m
    (`topdown_post`'s `study_layer_*`), the first layer lifted 1.6× (eased in over half a metre under the plane, 0.145.0: a
    hard step right at the cut flickered in rows with the depth buffer's precision), each one below 0.74× the one above, hazier (12% more
    of the deep water's colour) and blurred 1.2 px more, the lowest sinking into the void; a drifting sheet of haze lies at
    each step, so the lower a layer the more sheets cover it. Rock over her plane is painted a near-black silhouette (her
    light still shows on it). **Clear value ranges** (0.201.0, `topdown_post`'s `band_under`, `band_over`, `layer_*`):
    everything seen under her plane reads as the water, mid-dark (0.42 of the depth's sea colour, which here darkens
    only a little with the menace, so deep depths' water stays mid-dark too), its own light and shade kept at 30% and
    flattened further each layer down (×0.6) and a little darker (×0.9), so walls going down no longer shine pale; the
    open deep under her water is that band too; what is dark there (rock cut at her plane, its hatched cap) and rock over
    her plane are held to 0.06 of it, always darker than any water. Her light still lifts both. The whole frame is graded to its biome's one hue (`ReefLook.Grade`, the `reef_grade` global:
    teal in the Sunlit Reef, green in the Kelp, olive in the Shipwreck and the Ruins, cold blue in the Alien Wreckage, jade
    in the Temple, violet in Atlantis, blue-grey in the Silent Reef and Bedrock): rock and water fully, creatures partly,
    and anything bright (her, her light, pearls, bursts) not at all. The corners darken. Rock **over her plane** is
    half-faded as in the crossover branch (0.141.0, `lf_reef_dissolve`:
    a blue-noise dither from her plane, half of it kept from 1.5 m up; 0.194.0 removed it all, 0.195.0 brings it back),
    except where it hangs over her plane's water: a ceiling or a depth's lid is cut away whole there (0.195.0,
    `topdown_ground`'s `over_her_water`, the sign of the density at her plane straight under it), so only walls rising
    from her plane's rock show the grain; nothing is cut out round her any more (the
    cutout of 0.133.0–0.140.0 and its outline are gone). Her swimming layer and the rock under it always show; where
    the rock over her plane is gone the cut through the reef at her plane shows the old cutout's hatched cap (`reef_plane_cap.gdshader`, a
    quad per tile at her plane, its rock read from the tile's density): near-black, a grey fine-liner along its edge and
    bands of hatching along it. **The reef's boundary at her plane** (0.141.0, `reef_plane_line.gdshader`, the cap's
    next pass), the very edge the sim collides with (the density at her plane: `OpenSea.Fill`), is drawn everywhere over
    the rock: a faint thin line in the dark (barely there since 0.244.0: `line_alpha` 0.04 → 0.1, 0.05 where the sky
  does not reach; it was 0.16 → 0.45), plainer within a few metres of her (2 → 7 m since 0.194.0; it had reached
    16 m, most of the screen, so her light made no difference), thicker (by 2.4 px) and much brighter wherever her
    light (aura, beam or lamp) falls on it. Since 0.146.0 it is drawn in the depth's hue (`ReefLook.Grade`, `line_hue_bright`) away from her
    and turns white as it thickens close to her or in her light; and its course is rounded, the density blended across
    the lattice by Catmull-Rom (through the lattice's own values) instead of the wall mesh's tetrahedra, so it has no
    sharp corners (it may stray a little from the rock's facets within a lattice cell).
    The line never moves (0.408.0; from 0.148.0 it was pushed back in front of her): the sim's wall is the drawn line
    itself (`ReefContour`), and her bell stops at it.
  - **Water below her plane** (`topdown_post`): submerged reef softens and fades into the water with depth.
  - **Streamed** (`ReefStreamer`, docs/STREAMING.md): tiles wanted by how soon each comes into view, built on workers
    and uploaded at most two a frame; one streamer serves a run of open levels, so a dive keeps its tiles.
  - **The sim's window:** the sim's map is a 110 m window onto the sea that follows her, filled from the volume's
    density at her plane (`OpenSea.Fill`: rock a wall, water under her plane), each of her band's tiles filling its
    part as it arrives, the field itself where no tile is yet; once she is a cell (18 m) from its middle it moves on a
    cell and the whole world moves back with it, so no coordinate grows large; the sun's shade is cast again for it
    (36 m past the window on every side: `SunMap.Wide`).
  - **Its places** (`ReefPlaces`, `OpenSea.PlaceRules`): the sea is split into 72 m regions; each kind rolls in each
    region (a shop or a trap clam 4 in 8, a shell cache 4 in 9, a relic 4 in
    35) for a spot in its deepest water near the region's middle, moved to the nearest water from which she can dive;
    no two of these places within 36 m of each other or of the boss arena's ring, none within 54 m of the sea's origin.
    Regional clams hold murklings and send no pearl call. The density is nudged round each
    place, so its water is always there. Places come into the sim with the window and with her band's tiles
    (`PlaneWorld.AddSeaPlace`), set up as on any level and seeded by where they lie; everything moves with the window.
  - **She is never trapped:** her start, every dive's landing and every place lie in water that reaches a spot she can
    dive from (`ReefPlaces.Settle`, a flood over the field at her plane), never inside the boss arena's ring or cut
    off by it.
  - **Arrival routes** (0.141.0, `SeaRoutes`): the start of each inhabited reef opens with two marked leads, a light
    spring and a pearl clam. Placement searches swimmable routes from her actual
    landing and favors separate bearings. The spring is where she banks lumens, and repels murklings. The clam waits for its guard to be
    freed, then opens in her light. It is the only clam with a pearl on that depth. From depth 4 an eligible reef
    has a 50% chance of one Crab Deal, with at least one depth between deals. New points of interest of the same kind
    are placed at least 24 m apart (0.198.0). (0.288.0) The arrival spring is the level's one: every level has it (a
    tight arrival takes the reachable water nearest a 39 m swim; (0.420.0) on the reef it lies in its own cave,
    under a round hole in the overhang, `FiniteReef.Well`), and the streamed tiles bring no more.
    The detours and arena are optional.
    Depth 10 keeps its bare reef.
  - **Dive chart** (`SeaChart`): the north-up minimap restores the early crossover's circular, inked reef chart
    (0.175.0). Small yellow dots show Clementine's trail over the charted water (on the
    minimap only its last 24 m, in dots half as big, 0.302.0; the full chart shows it all). Red dots track illuminated,
    triggered Murklings and engaged bosses. Her trail and known landmarks use fixed sea coordinates. Hold the map control
    for Here and Below views. Click a landmark to pin it, or select it with the D-pad and confirm.
    The chart routes the pin through charted water and
    shows a bearing where the route is incomplete. Below shows local terrain, the projected arrival, and the biome
    boundary on fork depths. The chart and pin are saved with the current reef.
  - **Dive forecast** (0.141.0): the chart's Below view names the actual destination and the landing. The HUD
    shows the bound dive control while Clementine is over a usable shaft (0.191.0).
  - **Its boss arena** (`ReefPlaces.ArenaOf`, `OpenSea.Arena`; docs/superpowers/specs/2026-12-01-sea-arena-decor-design.md):
    every depth's open level holds one but Depth 10's, which is empty. The ordinary arena sits about
    90 m from the slice's origin in a direction seeded by the reef and slice, a clear disc of 15 m (`CaveLayout.ArenaRadius`) in a
    16 m rock ring with one door, a water corridor from the door to diveable water outside, all made by the field's
    nudges. The door is shut by a boss seal (`ReefPlaces.SealOf`, `SealKind.Boss`), opened by her light as any boss
    seal. It comes into the sim once its disc and its seal lie in the window (`PlaneWorld.AddSeaArena`, before the
    places and life of the same refresh, which keep out of it; whatever life is inside goes) and leaves once its middle
    has left it. It is never added while she is in its door or inside its seal's line (she could swim in while it was
    out of the sim): it waits for a later move of the window, so its seal never shuts on her. Inside waits the depth's boss (`BossRoster`, its seed mixed with the level's, so a depth's levels
    meet different ones), fought as on a boss level and holding its corrupted pearl; freed, the pearl is cleansed and
    left where it sat, and that boss never comes back while the level lasts. The fight is **optional**: she may dive
    anywhere at any time, fight or not, and nothing on the level waits on it. A sea arena's door is never barred (a
    boss's `Blockade` holds only in a template boss level's arena): she may always leave. While she fights within 6 m of the
    arena's rim the window holds still; if it moves with a fight under way (she left it), the fight is forgotten and
    the boss is fresh when the arena comes back. The arena's "X" shows from the start until its boss is freed.
    Every shot in flight (hers and the boss's) is cleared when the window moves, except lobbed ink bombs (the boss's
    `ArcBombs`) and murklings' shots, which move back with the window. The former boss levels are open sea. Depth 11
    is the dedicated final arena (§7).
    **On the finite reef** (0.288.0, `FiniteReef.Arena`, `PlaceArena`): each of Depths 1–10 has its own, a round
    clearing of 15 m carved as a node of the depth's passages (so it has one or more open ways in), at least 6-9 m of
    reef from its rim to any landing or shaft, the depth's places 12 m clear of it, its secret chamber 7 m and its
    landmark 8 m. It has no ring and **no seal**: the boss waits unseen (`BossStage.Waiting`) and comes as she swims in.
    She may leave at any time, and so may a boss that chases her; only freeing it gives its pearl, and she may dive on
    without it.
  - **The dive** (`TopDownMain.Slide.cs`, 0.128.0; since 0.140.0 she turns head-down over the sweep's first fifth
    and rights herself over its last, `BellView.DiveTurn`, her glow kept at half): on an open level whose way on is another she may dive wherever
    her landing on the level below lies within 12 m (`OpenSea.CanDive`, `DiveReach`; `PlaneWorld.OpenBelow`). The
    cut sweeps a band down through the volume (`ReefStreamer.Depth` 0 → 21 m, the reef rising by as much) with the
    prototype's profile (13 m/s top speed, 85 m/s², braked to stop at the band's foot), the sim held, while she drifts
    to her landing (`OpenSea.Landing`), this level's life fades and the next depth's look blends in by how far it has
    gone. At 21 m the level below is entered on the same tiles (`LevelView.AdoptReef`, `ReefStreamer.Rebase` and
    Depth 0 in one frame), so no frame jumps.
  - **Where the dive forks** (from Depth 2 and from Depth 6, one way down to each biome below:
    `Biomes.Exits`): the sea round the slice's origin is cut into as many equal sectors as there are ways, turned by an
    angle seeded by the reef and the slice (`OpenSea.WayDown`); where she dives picks the way (the first sector the
    first biome: Kelp Forest or Alien Wreckage, the second Shipwreck or Drowned Temple). The depths below keep that
    branch through the biome.
  - **The cut at her plane** (0.133.0): the reef's inside at her plane is filled with the hatched cap, seen through the
    half-faded rock over it, and its edge is drawn over everything, bold in her light (0.141.0; §5, What is drawn).
  - **Its creatures** (`PlaneWorld.AddSeaLife`): each 48 m tile, once it lies whole in the window, brings the reef's
    own fish at a chunk's old chance per area (×3.56, the tile's own roll rounding the count), the clownfish and tangs
    at three times and the chromis schools at two and a half times a template level's (0.143.0): clownfish in twos and
    threes, swimming free (no anemones since 0.402.0, `PlaneSeaPlaces.AddClowns`), tangs, chromis schools, pufferlings, at open spots apart from its place and from her, seeded by where it
    lies. Fish beyond the window leave the sim and come back with their tile.
  - **Its corruption, hazards and specks**: murklings out of the dark round her as on a crossover level; each tile
    brings its share of its biome's traps and of a tidy level's light specks (`SeaTiles`, the window's area in tiles),
    specks the first time only.
  - **Its light features** (PlaneSeaFeatures.cs): the first time a tile lies whole in the window, by its chances its
    biome's light features (a chunk's half chance per its area) and its share of a level's charge stones (no light
    spring since 0.288.0); a tile out of the window altogether takes them with it and brings them back as she left them. Each
    tile also brings its bubble vaults (0.147.0: every Poisson disk point of the tile, in sea coordinates so tiles meet
    with no seam, where rock lies near) and the charge stones' trio (no amphorae since 0.288.0). An open level carries her luck
    (`LevelMap.Luck`, since 0.147.0; before, 0 there) for the vaults' density and a light spring's pool.
  - **The reef's decoration** (0.200.0): kelp and corals grow on the seabed, walls and ledges. Coral gardens include
    sea fans, sea rods, staghorn, elkhorn and brain corals. Each tile grows its scenery on a worker
    (`LevelView.GrowSeaDecor`), using the actual rock surface to place it. Since 0.218.0 it never fills in on screen:
    a level loading behind its cover, or her landing from the title, waits until every tile in view has its decoration
    (`ReefStreamer.DecorReady`), and a dive grows the level below's on the band below during the sweep (with that
    level's own sea), the cut waiting just before that band comes into view until it is in; she lands on it as it is.
  - **Still apart from a template level:** no shop gates, crab's fake walls or tunnels.
- **Holes down** (0.95.0, `TopDownGenerator.OpenHoles`, `LevelPlan.DiveHoles`; on open levels 0.96.0 to 0.121.0, none since): a template level but a boss's has one
  to three holes down (one always, a second half the time, a third on about one level in six), each a place on the
  path. She may dive down any of them at any time, and nowhere else (no dive clock). Each is an opening in the reef
  floor: the floor sags into it over 5 m, its rim wavers (no circle), the lip rounds over into the drop, the slope
  eases off at a wall's foot so the hollow follows the rock, and the ground fades into the dark of the deep as it falls
  (`topdown_post`'s `holes`, `hole_shade`). No light of its own, no ring; once she has found one (or a school has
  shown it her), its emblem shows with an arrow pointing down (`EdgeArrows.Down`).
- **Its life**: healthy reef fish (clownfish in anemones, blue tangs, schools of chromis, pufferfish, flounders) going
  about their day. (Since 0.233.0 the game places none of the reef fish, anemones or flounders, `PlaneOptions.ReefFish`,
  for the frame rate.) Reef fish are drawn at twice their former size (0.167.0), with chromis now drawn at half that
  scale (0.199.0). A school in her light forms a shining arrow toward the
  nearest secret chamber she has yet to find (0.262.0: toward nothing else, at its crack). After ten seconds of light,
  the school reveals that chamber's emblem for good (`ReefFishTuning.RevealSeconds`) and goes on pointing at it until
  she is inside. The ink leaves the fish healthy. Currents, geysers and the reef director keep the
  reef moving while Clementine is away.
- **Where she is shown**: the minimap (her surroundings, the unseen left clear since 0.303.0; since 0.327.0 only the
  rock's outline and hatching in its ring's gold, on a light dark shade, brighter where she has been, 0.328.0; no
  north mark), the chart (the dive).
  Holding Tab / Select spreads the minimap's map over the whole screen on the pause menu's blur (0.323.0, the blur
  0.324.0; 0.231.0 had taken any map on Tab away): the whole level framed in its middle, what she has not seen of it
  darkened so its edges show (its swimmable water and 8 m round it, 0.328.0; filled whole and rimmed in a subtle violet
  line, 0.329.0), and only the rock's outline and hatching
  drawn, in the ring's gold (0.326.0). Places are badges in their colour with
  a drawn sign (`PlaceEmblem`). Every place she has found and not finished that lies beyond the minimap's reach waits
  at its rim, its badge with a small arrow pointing its way (not the dive shafts, found all over the reef).
  (0.374.0) On the Tab map her mark is white in a soft glow, pulsing while the button is held, so she is found at
  once. A tap (under 0.25 s) leaves the map on the screen instead, 22% seen, with no blur and the sea going on under it
  (the minimap hidden meanwhile), till the next tap.
  (0.427.0) A lumen she came within 8 m of with no room for it is a small gold dot on both maps until she takes it.

## 6. The corrupted

The Leak's creatures give off no light: they are seen only where light falls on them. Each carries a corruption meter;
emptied, it is freed, leaving a core of light.

- **Murklings** (ADVENTURE §4) come out of the dark on every reef (§14), each kind in its own habitat (0.251.0,
  CORRUPTION Habitats): a brood of regular ones packed round one spot that wakes together and is the only place new
  ones bud, a lesser one grazing in each lumen bed, a big one holding each wide chamber, Backwakes in long channels, a
  Teleporter in the darkest place, and clear water (round a light spring, or where she comes in) with none. The
  ordinary roster is half basic murklings and half throwers. Primes are placed as cave or template guards and are the only ones that throw ink.
  The deeper (the Menace), the bigger, harder and the more of them: since 0.259.0 the Menace works as a golden-ratio
  factor, G = φ^(2.5 × Menace) (× φ every four depths: 1 on Depth 1, 1.62 on Depth 5, 2.62 on Depth 9, 3.33 on Depth 11),
  on every Murkling's hit and meter (× G, in place of its drawn growth, which stays a look) and on their numbers (× √G:
  those at a reef's start, the brood, a shoal, how many may be near her). Their bud rate, dash speed and throws still
  follow the plain Menace.
  - **Threat ratings** (0.259.0, `PlaneMurkThreat.cs`): each Murkling is rated once, on its first step after it buds,
    T = (H / I) × (M / D) / L: its hit on her H (9 for a basic one's touch, 10.5 for a strike since 0.354.0, × its size and G, over her
    body), every I seconds (1.5 basic, 2.2 the striking kinds), against how long she needs to free it, its meter M over
    her fire power D (a plain shot's damage over the time between shots, with her stats; 45 a second bare), as a share
    of her light L then. Under 0.225 it is easy, under 0.675 normal, else hard; no colour tells
    the band since 0.413.0. The rating never changes after, in a fight or as she grows. Her beam wakes an easy one
    in 2 s, a normal one in 1.2 s, a hard one in 0.5 s, and its specks are worth × 1, φ, φ².
  Their size is their corruption (0.5–1.5 m; since 0.354.0 their body is `BodyShare` of it, so a regular one's shell
  is twice her radius, 0.7 m) and their size
  is how they go for her (0.151.0, CORRUPTION, Murklings): none throws; within 6 m a small one winds up and flings
  itself at her, stretched along its dash, and sticks to her and drinks her light; a middling one strikes her and
  knocks her away (harder the bigger it is); a big one swims within 12 m of her, then stops and draws her in so hard only a dash breaks free. Each
  wears a faint pixel-wide outline in the reef boundary's hue; they wear no ring. Only the black shell squashes and
  stretches. The core grows as the shell takes damage. A dormant Murkling drifts as a small lumen cloud (0.359.0):
  light gathers the cloud into its core. Only her light (her glow, beam, shots and blasts) reveals its shell (0.361.0: a
  lumen's, a plant's or a crystal's no longer does); her beam stops at the shell's edge and lights the rim facing her as it lights
  the reef's walls, only along its rim, a few pixels in, in the rim's own red (0.415.0). Clementine's beam and shot light make it aware and hold it still.
  Its core and its outline, all round, are red whenever its shell shows, aware or triggered (0.413.0): the outline barely there, and
  plainer where her light falls on it (0.415.0). Her light on it for its band's wake time or a hit triggers it, and it throws
  out three red rings of its outline as it turns (0.242.0), its core flares and it starts attacking.
  The shell disappears whenever the light leaves it. A triggered Murkling hunts her (0.359.0, CORRUPTION "Hunting"):
  it sleeps again only once she has been 28 m away for 5 s, and while her beam shines on its side it circles the
  edge of her glow toward her back before it strikes. Its wind-up is the old slingshot (a C bent back
  from her), its dash a tear drop thick toward her with a dithered tail; a big one's pull is hot air drawn in to it
  (0.154.0). One clinging to her circles her close, drinking her light through a tube of dithered black specks
  streaming to her with a thin line of her light streaming back up its middle, its core wiggling. A hit brightens
  the core. Triggered Murklings immediately close ground or begin their attack if in range. Later light can dazzle them.
  Every Murkling shell is drawn and hittable at 1.5 times its original radius (0.226.0). Health, movement, and
  attacks use the original size scale.
- **Sucker division** (0.221.0) starts when a lesser Murkling has drunk 0.04 lumens from Clementine and the black
  shell has doubled its starting radius. It lets go, copies its core, and pinches into two original-size Murklings
  over 1.5 s. It can take damage while splitting. The two share its remaining health and rush Clementine as soon as
  they separate.
- **Backwakes** (CORRUPTION) sometimes come out of the dark from Depth 2. A Backwake flees from the light that woke it,
  leaving a wake four times its old length in open water (0.165.0). It rests round while the ribbon tightens, then
  stretches and accelerates back along the same curve. Swim across the arc and strike from the side.
- **Teleporters** (0.189.0, CORRUPTION) are spherical Murklings found across all biomes from Depth 1. When woken,
  they implode in a springing ripple and fade back in near Clementine. They pause for 1.5 s once fully formed,
  then wind up and blink toward her before dashing. After the pause, each nonlethal hit has a 50% chance to trigger
  another teleport (0.221.0).
- **Elites** (0.358.0, `PlaneElites.cs`, in place of the bosses of Depths 1–10): any Murkling may come out elite as it
  is made (not primes, their pieces, a split one's pieces, turned fish or division daughters; never on Depth 11), on
  its own random stream so the levels stay the same. The chance is 1.5% on Depth 1, 6% on Depth 2 and 1.75% more a
  depth to 20% on Depth 10, × (1 + ¼ the danger step) (0.432.0, half of what it was). Every depth from the second to the
  tenth has one **nest**, a large room where an elite sleeps for certain; broken, it does not come back. An elite has one modifier; a second with 25% (Depth 1)
  to 45% (Depth 10) × the same danger factor (at most 70%), each further one half as likely, four at most. They are
  drawn without repeats from ten: **Armoured** (meter × 3), **Cruel** (hits × 3), **Swift** (swims × 1.6, winds up and
  throws ÷ 1.6), **Tiny** (body × 0.6, same meter and hit), **Vengeful** (a ring of 6 ink drops on each hit of hers,
  at most every 0.6 s), **Regrowing** (8% of its meter back a second after 2 s unhit), **Leech** (each hit on her
  heals it 15% of its meter, clinging 15% a second), **Splitting** (two lesser plain ones come out as it breaks),
  **Shaded** (her beam burns it at half) and **Spiteful** (a ring of 10 ink drops as it breaks). Its threat rating
  counts them. Each modifier is a violet outline of its shell, its battle cry's ripple held still, each 0.13 m farther
  out than the last, drawn while its shell is seen. Freed, its lumens are × (1 + modifiers), it leaves 2–4 shells a modifier (a pot's), and a pearl with
  3% × modifiers × (1 + 0.15 × luck), at most 20%, from the bosses' pool while any is left
  (its class as with 1 more luck for each modifier past the first: PEARLS.md "Classes and modifiers").
- **Kept, switched off** (CORRUPTION; ADVENTURE §3–4): the war's creatures (Blightroots, Blotters, Thumpsquirts,
  Inkwardens, Lashjaws, their dens) and the fish that turn (spiked, tadpole and shoal murklings, Hearthguards).
- **Planned** (proposals/DEEP-FISH-PROPOSAL.md): two fish of their own for each depth.

## 7. Bosses

- **Only the Hollow Moon** (0.358.0): Depths 1–10 have no boss arena and no boss; elites (§6) take their place. The
  reef bosses below (the folk, Drippus Prime, the generator's) are kept in the code, switched off.
- **Reef bosses hold a corrupted pearl**, their weak spot. Lighting it cleanses the pearl and washes the arena clean.
  The ordinary arenas leave the cleansed pearl as a reward (BOSS-GENERATOR §0, CLAUDE.md).
- **The folk** (FOLK.md): the five neighbours as the Leak made them, one a depth, each fight built round finding her
  pearl (Tull's sigh, Kip's flank, Fennel hiding in the kelp, Ottilie shielding hers, Bubbles's ink sacs). Freed, each
  goes home to the haven and opens something there.
- **Drippus Prime** (CORRUPTION): the Leak's own boss, a murkling prime grown huge; every birth costs it some of its body.
- **The Hollow Moon** (0.208.0) is Depth 11's final boss. Clementine arrives in darkness. Her light or contact wakes
  the jelly and its four dithered red gonads gradually light up. Clementine's beam reveals its ink-black outline.
  The bell is twice her size at entry and has 3,200 HP. Every quarter lost fades one gonad.
  The jelly circles slowly and throws ink, reversing if Clementine circles it. It adds Murkling summons at 75% HP,
  returning volleys at 50%, and a telegraphed copy of her last attack at 25%. Summoning holds it still and fully
  exposed for three seconds as red pulses run inward along its oral arms, then sends a knockback wave.
  The first encounter starts with a plain volley. On each new encounter it retains its passive pearls and draws
  one additional pearl from the eligible pool. Defeating it completes the dive.
  It is made of her lost swarm (0.428.0, §2). With each quarter it loses, three of their colours show through the ink
  for 2.4 s. Freed, its ink runs off and its shadow goes with it. The lights of Depth 1 come out one by one and rise past
  her for about 8.5 s, and then the summary shows (a press after 2 s goes on at once).
- **The boss generator** (BOSS-GENERATOR): rolls bosses within hard fairness budgets, with Queen Clam as its reference.
- Each boss is met in a short cut-in (`BossIntro`), real animals, no cartoon faces.

## 8. Pearls and builds

- **A closed list of 32 pearls in four families** (0.436.0, whole since 0.441.0, [PEARLS.md](PEARLS.md)): twelve Shots (Tri-Shot,
  Scatter Shotgun, Helix Shot, Spin-Up Machine Gun, Charge Rifle, Ricochet, Piercing, Split, Heavy and Concussion Rounds,
  Longshot Lens, Grenade Launcher), eight Optics (0.438.0: Deep Lens, Split Beam, Mirror Light, Stern Light, Ghost Light,
  Afterglow, Burning Glass, Ember Glass), six Biology (0.439.0: Lumen Magnet, Slipstream, Regrowth, Slow Pulse, Thick
  Mesoglea, Cast-Off Light) and six Active (0.440.0: Tide Pulse, Maelstrom, Bubble Shield, Daybreak, Prism Pearl,
  Sounding). The families do not overlap: shot pearls
  leave her beam alone, and optics pearls her shots. Every one has a price: Tri-Shot's volley costs twice the light, each of Ricochet's bounces leaves
  75% of its force, Piercing Rounds push nothing away, Split Rounds cost 1.5×, the Longshot Lens starts at ×0.7, a
  Concussion Round's bang wakes sleepers within 6 m, an optics pearl gives a dimmer, shorter or narrower beam or a lamp that
  uses her light faster, a biology pearl makes her slower, carry less, take harder hits or go dark after a dash, an active pearl costs lumens a use, and the others pay in range, wait, charge, stray, speed or fuse. A
  pearl's card tells what she has now and what she would have, its price and its synergies. She takes it by staying at it
  for 0.6 s. Each pearl is held once. Clams, shops, elites and the crab offer the same list (`PlaneRun.InPlay`).
  Tide Pulse is hers from the start, and so is the minimap.
- **Four builds of three** (0.441.0, `items.json` "synergies"). **Sniper** (Charge Rifle, Deep Lens, Piercing Rounds): a full
  charge hits a creature still asleep twice as hard. **Light Storm** (Tri-Shot, Ricochet Rounds, Split Rounds): the halves
  bounce too. **Pacifist** (Slipstream, Lumen Magnet, Tide Pulse): each Murkling her wave pushes drops 0.03 lumens, once.
  **Lighthouse** (Split Beam, Mirror Light, Maelstrom): after the whirl her beams keep turning for 5 s, wake what sleeps
  and hold what they light. Four pairs stay: Cathedral, Pearl Necklace, String of Pearls, Depth Charge. A pearl that goes on
  a begun build of three is offered twice as often.
- **Supply** (0.441.0): about 25 pearls to a dive that visits every place, 15 of them free. A relic place without a treasure
  holds a pearl half the time and shells otherwise.
- **Grenade Launcher.** A fast light round slows, arms with a flash and detonates on armed contact or at the end of
  its fuse. The damage falls off from the center, the pressure wave pushes creatures away, and solid walls block the
  blast. Scatter Shotgun spreads three smaller grenades. A full Charge Rifle round travels farther and has a wider,
  stronger blast. With both, a quick release spreads three and full charge fires one. See `PlaneGrenades.cs`. Since
  0.249.0 each round is drawn as one of her light bombs (violet, its X, steady: no pulse in its short fuse); its trail,
  halo, light and burst stay a grenade's (`CombatView`, `LightMote.Dress`).
- **Classes (0.423.0).** A pearl is found Common, Rare or Legendary, by her luck; the better two add one modifier of that
  pearl's own (more damage, a quicker charge, a wider blast, fewer lumens), on her shots only. The odds, the 155
  modifiers and the rules are in [PEARLS.md](PEARLS.md) "Classes and modifiers".
- **Lumens, her one resource (0.159.0)** (`PlaneLumens.cs`, `LumenTuning`): she is made of light, so everything she
  does is paid from one pool, her health counted in lumens (1 lumen = 150 HP inside the sim: a 100 HP of hits plus what
  her light and shots need). She starts a new dive with 0.5 lumens. The normal refill limit is 1 lumen.
  - **What costs:** her beam uses 0.0001 lumens per second above its 0.05-lumen reserve, and only while it lights a
    creature of the ink or a boss (0.204.0, `BeamOnMob`): shone on rock or water it costs nothing. Each shot costs 0.0005 times
    its damage against a plain shot (`PayShots`). An active pearl costs 0.08 to 0.25 lumens (`ActiveCost`; `ActiveNotReady` governs whether
    she can pay). Swimming and the dash are free (the dash keeps its cooldown;
    Slipstream's costs 0.01).
  - **Her last spark** (0.427.0, `LumenTuning.ReserveHp`, `LastSpark`): her light's fading, her beam, her shots and her
    active pearl stop at 0.05 lumens. There her beam and her shots go on at 12% and for free, and the active pearl is
    refused, as it is whenever it would leave her less than that.
  - **Her light fades** (0.359.0, `PlaneOptions.LightFades`, `LumenTuning.FadeAt`): while her beam is on it fades at a
    steady rate, and with the beam off not at all (0.410.0): her starting half lumen is gone in 300 s on Depth 1 if she gathers nothing, 10% faster each depth
    below (Depth 3: 250 s). The rate does not change with the lumens she holds, so every lumen gathered is more time; some optics pearls make it
    faster (0.438.0, `BeamSheet.Fade`). It
    replaces the old glow drink (0.00005 a second); it stops where the sea is barren (the Hollow Moon's approach and arena).
    It stops at her last spark (0.427.0).
  - **What gives:** specks and freed Murkling cores add their worth past her refill limit, up to her lumen carry
    (0.263.0, `PlaneRun.Carry`, `LumenCarryTuning`: 2 lumens, +0.5 a level at the well): at it she takes only what fits
    from a speck and leaves the rest, and a speck no longer drifts to her. Since 0.263.0 a light source (`InLightSource`)
    no longer charges her, a light room drops no specks and a cleared den no orb. A light spring heals no more, and
    the shop sells no healing (0.256.0). A heart is only taken once she has lost a quarter pip (`Hurt`).
  - **What she leaves waits** (0.427.0, `ReturnLeftSpecks`): creatures' drops the simulation's window has moved away from
    are kept where they lie for the whole level, as its own loose lumens are, and come back with it. They are no part of
    the level's count. Those she passed while full are marked on her maps (`MarkedLumens`).
  - **Lumen colours and her light's colour** (0.296.0, `LightSpeck.Hue`, `PlaneCore.Hue`, `LightMix`): a lumen is red,
    green, blue or white. Loose lumens are white; a creature's lumen (a freed murkling's core, a mob's drop) is red,
    green or blue, a third each, and shows its colour only once it is loot (in a murkling its core glows as before).
    Every lumen she gathers is added, by colour and worth, to her jelly's light mix (`Jelly.Mix`), kept for good in her
    save slot: she starts with her own half lumen of white, and lumens she loses or spends take nothing out of it. Her
    light's colour is that mix, mixed as light mixes and scaled so its strongest band is 1 (`LightMix.Colour`): her beam
    and shots on white light, her body and glow with her warm gold as the white, and (until 0.317.0, when it
    became always white) the lumen bar's fill in her light's tint. Example: white 0.5, red 0.2, green 0.33 (1.03 in all) give an olive tint; blue 0.15 then pulls it a
    little toward blue (1.18). A beam colour picked in the F1 menu overrides it.
  - **The lumen bank** (0.256.0, `PlaneLumenBank.cs`, CORRUPTION.md "Light springs"): in a light spring (the gonad well)
    she holds the action button (F / Y; "Hold F  Bank your light" on the HUD) and 0.35 lumens a second pour out of her
    into her jelly's bank, as a swarm of moths flying up off her bell. It stops at half a lumen, so banking never kills
    her. (0.427.0) What she banks is hers the moment she lets go of the button (or picks an upgrade): the bank and the
    level's very moment go to the save in one write (`SaveDeposit`), so the banked lumens are never in her or in the sea
    as well. With no moment to save, neither is written.
  - **The balance of the dive** (0.427.0, `PlaneLightLedger.cs`, `PlaneRun.Light`): every change of her light goes
    through `SetLight`, which tells what it was for: gathered, healed, banked, shots, active pearl, beam, faded, the
    crab's price, or a hit and what dealt it. What she started with and gained less all the rest is always what she
    holds. The end of a dive shows it as a bar with its key, how much is gone for good (all but the banked), and a
    sentence: the last blow, what she had before it, and what cost her the most.
  - **Upgrades at the spring** (0.283.0, `WellTuning.Threshold`/`Offer`, `UpgradePopup`, `TopDownMain.Upgrades.cs`): her
    banked lumens are progress toward her next upgrade, which costs 4 + 2 × the upgrades she has taken (4, 6, 8…; all
    40 levels ≈ 1720 lumens, 0.348.0); what passes a threshold carries on. (0.420.0) The way to the next one is
    the spring's circle of light (CORRUPTION.md "Light springs"): a disc of light slides in over the spring, the reverse of
    an eclipse, and the whole circle is an upgrade; no bar, no count, no dots. The circle whole for half a second (or
    she in a spring with the threshold reached, 0.318.0), the upgrade popup opens over the ink overlay (below): up to three different stats not yet at their top,
    at random but the one she raised last three times as likely. Each card shows the stat's emblem in her light, its
    name, a line of what it does, then its level and effect now (purple) → next (gold). She picks with the arrows and
    confirm or the mouse (none taken in its first 0.8 s; it cannot be closed without a pick): the stat is a level up at once (on her jelly for good and on the run under way), the card
    flares and its light flies into her, the others run with ink, and play resumes; still holding, she banks on.
    Debug: `--dbg-upgrade` opens it 1.5 s in (`=pick` also picks).
  - **The ink overlay** (0.283.0, `passage_frame`'s `overlay`, `TopDownMain.StepMenu`): under the pause menu, the
    upgrade popup and the growth drawer the sea slows to a stop (its time scaled by (1 − flood)², held once full) while
    the edges' blur and dark flood in to the middle like spilled ink, a wavering front, in 0.6 s (back in 0.4 s). The HUD
    (lumen bar, minimap, counters) stays sharp over it. The level's name, bottom left, shows only for a while after she
    arrives and again under the overlay. A menu's contents have no panel: they fade in in the middle on a soft radial
    shadow (`UpgradePopup.Shade`).
  - **A level's loose lumens** (0.256.0, `PlaneLevelLumens.cs`): the reef is made whole as the dive starts, so as she
    lands each level lays out a fixed set of lone loose lumens, at least 16 m apart, through the water she can reach from
    her landing: 3 + depth of them (4 on Depth 1, 13 on Depth 10), all of a run's (85) worth 1.5 lumens together, so
    each is worth ≈0.018 (0.257.0). A whole dive thus holds her own 0.5, these 1.5 and what creatures drop. They are kept for the whole
    level: the view brings in those it covers and lets go of those it leaves, which wait where they were (the sea's
    tiles stream no other lumens). While she is on an exit funnel (within its mouth), the dive prompt says how many are
    left (0.434.0; before, a label over the funnel): "12 lumens still trapped" counts those not yet gathered
    (creatures' drops never count; one a creature drinks is gone from the count); at none, "all lumens freed". Gathering
    every one pays 10 + 5 × depth shells as she lands on the next level ("All lumens freed: +15 shells").
  - **The well** (`WellCard`, `WellTuning`): before a new dive (Dive on her card, when no dive is under way), her stat
    levels for good, shown only (0.283.0: it sells nothing; the levels are chosen at the springs, above; it opens only
    once she has a level; it opens with Dive in focus; X on a controller dives from it, and from any title menu dives as
    Dive on her card does). Starter pearls are bought no more (ones bought before are still given once).
    - **Her stat levels** (five at most): each stat shows its level as pips, the real change beside them and the next
      level's. Shot damage +10%, fire rate +8%, shot
      range +10%, swim speed +5%, dash cooldown −8%, lumen carry +0.5 lumens (0.263.0: 2, 2.5, 3… up to 4.5; it
      replaced max light), lumen magnet +0.5 m (0.348.0: 1.5, 2… up to 4 m past her body; 0.355.0: from 3 m, up to 5.5 m), luck +1, each per level. Her levels apply on every dive of hers (`PlaneRun.Levels`).
  - **Size (dormant since 0.225.0:** `PlaneOptions.LumenSize` is off, so `PlaneWorld.BodyScale` and `CameraScale` stay
    1: she keeps one size and the camera one distance, and everything sized to her body is sized as at 1; the code and
    its tests remain, the tests turning it on**)** (0.178.0): each whole 0.2-lumen increment in the current pool changes her bell scale and collision radius.
    Spending or losing light reverses the growth at those same thresholds. The camera moves in proportion to the
    bell's eased scale, holding its apparent size as the reef changes scale around her. Murkling damage and
    corruption depend on their size relative to hers. Their shells grow with each deeper reef's Menace.
  - **Light tiers** (0.227.0, `PlaneLightTiers.cs`): `PlaneRun.Gathered` counts the lumens she gathers this dive
    (specks, a flower's gift; never spent, saved with a suspended run, not kept on the jelly, so a new dive starts at
    0). At 1, 2.5, 4.5, 7, 10 and 14 she reaches tiers 1 to 6 (`PlaneWorld.LightTier`): per tier her glow reaches 8%
    further, her beam 6% further and 1.5° wider (still capped at 35°), and her shots' neon tails last 15% longer. Each
    tier reached raises `LightTierReached` (one per threshold crossed): a ring of her light spreads to her glow's reach
    in 0.6 s with a rising chime and a haptic tap, no words, no damage. No HUD line shows the tier (its gold line and
    pips under the lumen bar were removed in 0.281.0). Debug: `--light-tier=N` starts a dive at that tier.
  - `Run.Energy` keeps what she has gathered this dive: each lumen makes her glow 1% stronger
    (`PlaneWorld.LumenBoost`) and her beam brighter to the eye (`PlaneWorld.BeamGlow`, 40% to full). Since 0.243.0 it
    is not kept on the jelly: a new dive starts at 0 (a suspended dive keeps its own).
- **Light specks and growth (0.77.0)** (`PlaneSpecks.cs`, `PlaneGrowth.cs`; `PlaneOptions.Specks`, on in the
  crossover):
  - **Specks:** motes of light worth 0.02–0.06 lumens each (0.159.0: smaller and more of them).
    - On a finite level, thirty lie in open water, six more per depth. Seeded noise groups them into schools of up to
      six with open water between. In the open sea, the same density field sets each tile's share. They start at least
      6 m away. Their hearts keep a minimum screen size as the camera moves away.
    - A freed creature leaves one light at its defeat site. A murkling leaves a cloud worth what its core was
      (`LumenTuning.Of` its light, 0.314.0; until then its settled core stayed as a dot), whose remaining light stays
      there if her carry fills. Other creatures leave a loose speck (base worth 0.016–0.048).
      A freed boss drops a whole lumen.
      Drops fill up to six nearby specks and keep their full lumen value (0.219.0).
    - Each is a cloud of light's particles (0.311.0, `LumenClouds`, `lumen_particle.gdshader`): the magic particles'
      fine-tip "+" and "*", white and ecru (a freed creature's in its red, green or blue), each glowing on its own
      (HDR-bright, so the scene's glow blooms round it; 0.314.0 dropped its soft halo and the warm patch of light on
      the water under it), about one particle per 0.012 lumens (4 to 40, `SpeckTuning.MoteWorth`), spread through its
      `Spread` (0.55 m loose). Since 0.348.0 the particles are the sim's (`LightSpeck.Motes`), and each has its own big
      soft additive halo (ten times its drawing, faint, so a cloud's add up to a soft glow) that pulses on its own
      phase (about 2.4 s a beat, each a little apart).
      Now and then (0.362.0, once every 5–10 s a cloud, a sleeping Murkling's disguise too) one particle flashes: a
      bright point with four long thin rays in an X, in the lumen's own colour (shape 3 of `lumen_particle`), that
      grows to 1.4 m and shrinks away again in 0.3 s, turning half a turn clockwise all the while.
      Until 0.310.0 each was a steady gold-white dot (`light_mote.gdshader`), as a dormant murkling's core still is.
    - The cloud never moves of itself (0.311.0: no wander, no drift to her): only a fling's last way, slowing, and the water
      (the current, a blast's or her wave's push: `StepLocalWater`) carry it. A dormant murkling still wanders as the
      lumens did (0.153.0), so it no longer passes for one.
    - Each loose cloud is worth three times a speck of before (0.06–0.18 lumens, `SpeckTuning.Least`, `Most`); a freed
      creature's drop is worth what it was (`DropWorth` a third as large) and bursts out from its middle as wide as its
      shell's shards fly (`DropSpread` 1.2 m, slowing with their drag). Since 0.354.0 it has at least 16 particles
      (`DropMotes`): half a dot 0.12 m wide where its core was (`DropDot`), half a splash round it from 0.35 of the
      spread out (`SplashFrom`).
    - It is a light like any other in the registry (a 4 m reach): it shows the murklings near it (`SpeckSees`), and
      they come to drink it.
    - She gathers its particles one by one (0.348.0; before, the whole cloud at a touch, its particles sucked into
      her): each within 0.45 m of her body is hers, and blinks out on its own (it swells and flares for 0.3 s). Within
      her **lumen magnet**'s reach (3 m past her body since 0.355.0, 1.5 m before; +0.5 m a level at the well: `Stat.LumenMagnet`) a particle
      leaves its cloud and is pulled in, faster the nearer (0.387.0: 4 m/s at the reach's edge, up to 22 m/s at her, easing
      into its way within a few hundredths of a second; it never flies past her), so near her it falls straight into her;
      out of reach again it slows and stays where it is. Full (her carry), none is drawn or taken. Each particle's worth
      is added to her lumens (past her max). A murkling drinking a cloud thins it (its last particles first).
    - Lit by her, a cloud does not pulse (0.311.0; from 0.291.0 to 0.310.0 every lumen beat in her beam).
  - **Murklings and specks:** a murkling that drinks a speck keeps what it drank and grows stronger by it. Each unit
    raises its corruption by 30%, its size by 7% (to 1.6 × a murkling's) and its drain by 15%. Freed, it throws it all
    out again as specks.
  - **Growth (dormant since 0.159.0:** `PlaneWorld.CanGrow` is false, as her lumens are her health now; the code and
    the drawer stay for later). Her energy was laid, any amount (a float), on what she would grow, for good
    (`PlaneRun.Grow`, `GrowthStat`).
    - Her light: power (+8% a unit), coherence (+0.04), pulse (+0.3 Hz), beam width (+5%), and her red, green and blue
      bands (+0.12 a unit, the mix only). These are laid over the light her pearls make, or the F1 gauges', and so
      reach her beam, her shots and her colours.
    - Her body: max health (+4), dash cooldown (−3%, to no less than 35%), swim speed (+3%).
    - She may grow only while she has energy and is at a light spring (her healing pool), spent or not. Every crossover
      level short of a boss's now has one.
  - **The upgrade drawer** (`GrowthMenu`) slides in when, in a spring with energy to lay, she presses the action button
    (the active pearl's, F / Y; there it opens the drawer instead of using the pearl), the HUD saying so meanwhile
    ("F  Lay your energy"). Before 0.149.0 it opened by itself as she swam in.
    - At its top a bubble of light (the vial), its specks swirling inside as many as the energy left; under it the
      lumens left as a tiny count, 0.00001 a lumen (0.116.0; the count only: what they grow is unchanged).
    - Below, every characteristic with its bar. Held (the mouse, or A or Enter on it), its row takes her energy as long
      as it is held (two specks a second, flying from the bubble into the bar in small steps; since 0.112.2), and what is
      laid stays laid when it is let go; the bar fills and its number climbs (gold until it is kept) as the specks arrive.
    - **Reset** sends what is not kept back into the bubble. **Mutate** keeps it, and the energy is spent. Leaving
      unkept is a reset.
  - Her energy and growth are saved with her dive and with her jelly, as her skills are.
  - `--dbg-grow=N` opens the drawer with N energy; `--dbg-lay=Power,Blue,…` clicks its rows. Tests: `GrowthTests`.

- **Pearls are swallowed** in a short ritual and circle her bell. Each has its own
  procedural engraving (`PearlKey`) and caption.
- **Pearl calls (0.162.0).** Uncollected pearls, including pearls in clams, call Clementine (0.261.0: a shop's stands
  no longer do); since
  0.164.0 only the nearest one, once every 2 s (`PearlCallView.CallEvery`). Since 0.194.0 a call is a warm, bright light
  swelling and fading at the screen's edge on the pearl's side (`PearlCallGlow`, `pearl_call_edge.gdshader`: the hit
  flash's shape in her light), stronger the nearer the pearl (full within 6 m, faint from 60 m); a pearl already on the
  screen does not call. (Before, a curved hot-air ripple with a trail of sparks ran toward her.) [Finding a pearl](PEARLS.md#finding-a-pearl)

## 9. Growth and the jelly

- **She grows with her light's energy** (§8, `PlaneGrowth.cs`), laid at a light spring. Experience and skill points
  are gone (0.156.0; an old save's are ignored).
- **Her look**: a new save is made on the title's jelly card (`LookForm`): no name to give (since 0.111.0 every save is
  Clementine's, its card named by its place, "Save 1" to "Save 3", and showing where her dive stands: its depth and
  its time so far, or the depth the next begins at), and since 0.121.0 nothing to choose: she wears the default gonads (`JellyLook`); nothing changes them (the haven's mirror is gone since 0.123.0). **Her colours are not picked
  (0.76.0):** every jelly's colours follow her light, as her beam and her shots do (`HerColor.FollowLight`, each frame
  from `PlaneWorld.HerSpectrum`: her colour words, or her light set by hand in the F1 menu). Her light is the
  spectrum's colour; her bell and arms a deeper, richer shade of its hue; her tentacle tips a paler one; her glow and
  the warm pool under her follow. Her plain warm gold light gives the tangerine she always had.
  The F1 menu's **Beam and shot colour** picker previews a shared visual tint for the beam, shots and their trails
  during the play session (0.213.0). **Automatic** returns to the colour from her light and pearls.

## 10. The folk

- **The folk** (FOLK.md) are bosses only: freed, a neighbour goes home and is never fought again. Their homecoming
  services in the haven, the Tide Fan's requests and their chains were removed with the haven (0.156.0).

## 11. On the screen

- **The reef's layers** (0.118.0, the Lantern look): a wider lens nearer her (50° at 37.2 m, her plane framed as
  before) draws the layers apart by their parallax; her plane (−0.5 to 2 m over the swim level) stays sharp, and every
  layer above or below it is blurred the more the farther it lies from it (1.1 px a metre, to 11 px: topdown_post's
  `study_paint` gathered over a disc), the deep ones darker too (to 55% at 14 m under the focus).
- **The reef drawn on fine-grained paper** (0.244.0; finer in 0.245.0): the painted reef's floor and walls, lit or
  not, lie under a dense, even grain as fine as sand, fixed to the world (so it never crawls as the camera moves):
  each grain up to 10% lighter or darker, and in the darks a faint trace of the paper's pale blue
  (`topdown_post`'s `reef_grain` 1, `paper_ink`). No blotches or fibres: it softens the reef rather than lying over it
  as noise. What stands clear of the terrain at her plane (a creature, a boss) stays clean, as Clementine does.
- **The Lantern look, 0.126.0:** the lamp now uses the crossover's beam-only controls (0.185.0). Under her plane
  the layers blur less (`study_blur_below_px` 0.35 px a metre, to 4 px), the stone's noise fades out and the water's
  veil thins, so what lies below reads by its own shape (the next slice's tops lighter than its open water); the
  frame's screen-fixed grain is gone (it hid the parallax). The water's bending (her swells, the leaks' hot air, the
  currents, the wakes: topdown_post's `water_bend`) now bends the Lantern look too, 1.6 × (the hot air 2.5 × more). Her
  dash's afterimages move with the window (BellView.Shift: they were strewn across the jump, even ahead of her). The
  cap's hatching is a lighter shade of the reef top's own paint, not lines of its own.
- **Refraction waves** (0.220.0) bend the scene and its lighting. Pull waves curl inward in front of a Magnet
  Murkling, and an inward spiral flows into a dive funnel from its mouth. The funnel's rim is tinted the
  destination colour and it darkens to black at its throat (0.253.0).
- **Only rock takes the reef's paint** (0.120.0, the Lantern look): the rock and floor shaders mark their pixels
  (roughness 0 in the normal buffer) and the post repaints only those; a crab, a clam's ribbed shell, a vase or any
  other object keeps the look its own shader gives it.
- **Hits and deaths**: a creature's lit shell flashes when struck. Landed hits on visible enemies and the start of a
  sustained burn no longer hold the frame, nor does a hit Clementine takes (0.237.0). A lit Murkling's shell implodes on defeat with a ripple in the water.
  It leaves its lumen reward, drawn like every lumen: a dormant murkling's gold core (0.237.0). Regular enemies have twice their previous health (0.203.0).
- **The water's colour by depth** (0.116.0, the Lantern look; `visual_study.gdshaderinc`'s `study_sea`): what lies
  under her plane and the open deep are washed in the water's colour, turquoise in the first depths and sinking to a
  dark blue as the depth's menace grows (`reef_menace`).
- **The cutout and the hatched cap** (0.115.0, from inkdeep-cubes; DESIGN-TOPDOWN §12): in a sub-level the rock on
  the camera's side of her is sliced off flat 0.5 m over her plane while it hides her, showing the cap inside all the
  rock: near-black, a grey fine-liner and bands of hatching along its edge.
- **The reef volume's look** (0.127.0, open levels): the walls rise round her to a hatched cap 8 m over her plane and
  fall 18 m below it into the deep water; the rock over her plane is half-faded where it rises from rock and gone where
  it hangs over her water (0.195.0), the cut at her plane is filled with the hatched cap, and its edge is drawn over everything, bold in her light; her layer is a thin pale line on the
  walls (§5, Open levels).

The [Lantern Passage visual study](VISUAL-STUDY.md) uses procedural chalk-matte reef textures and three lamp shapes, with the crossover's camera (merged in 0.114.0: its tilt and zoom, no yaw, no lead toward her beam). It runs on the same swim-plane simulation with its own light and Murkling tuning.

- **The HUD** (0.178.0, `HudView`): one slim rounded bar (8 px since 0.193.0), top centre, 70% of the screen across.
  Its fill is centred on the screen's middle (0.193.0): it grows and shrinks from the middle out, with no dark track
  behind it (0.195.0). (0.263.0) The bar is full at her lumen carry (she gathers no more past it), the fill from the
  middle her lumens (0.259.0–0.262.0 it was fixed at 2 lumens), so its length always reads the same (until then it was her next size step and rescaled at each). (0.258.0) The fill is white, but the
  middle half lumen (her own, the bank's floor) stays in her gold, and below half a lumen the whole fill is red; no
  purple. Diagonal hatching in the
  bar's middle marks the amount her active pearl would spend, and the pearl itself hangs there (0.409.0); both turn grey
  while she cannot pay the cost.
  No number sits under the bar (0.204.0; until then the exact count did). Since 0.382.0 the corners hold: top left
  her shells with the light bombs a row under them (each icon, its number after it; the outlined font and her 3D
  shell since 0.340.0); top right the optional clock with the danger's marks under it, ending at the margin; bottom
  right the minimap, the messages' line ending left of it. (0.195.0–0.381.0 the minimap stood top right, the clock
  under the bar's right end, and from 0.301.0 the shells, bombs and danger's marks one under another under it.) The level's depth and habitat stay at the bottom left the whole dive (0.195.0; the
  minimap keeps only its hint). The
  boss's bar and messages come in under it. Messages slide down from the top edge. Nothing else stays on
  the screen.
- **Low health** has no screen effect since 0.196.0 (the violet edge veil is gone).
- **Taking a hit** (0.182.0): a brief red glow appears at the screen edge on the side the blow came from. Its
  reach into the screen increases with the damage dealt.
- **On the reef**: corruption rings round the corrupted she can see; the pearl she is absorbing on its own card.
- **Readable at a glance** (VISUAL-SHOWCASE, "The order of the eye"): outside her light the reef is grey and quiet and
  never outshines her; what she
  cannot see near her troubles the water and is heard (CORRUPTION, "Sensing the unseen"). A wholly cleansed reef gets
  its full colour back.
- **The pause menu**: Stats, Pearls, Achievements (0.156.0).
- **The title** (TITLE-MENU): the three jellies over a live sea; statistics; the Sea-pedia; settings.
- **The codex** (0.89.0, TITLE-MENU §4.4): the Sea-pedia's places, creatures, bosses, reef life, plants, waters and
  stones, and biomes, each entry locked until she first finds it in play (enters the place, faces the creature, sees
  the fish or plant, reaches the biome), which unlocks its details.
- **A tidy level** (0.91.0, LIGHT-AND-GRAPH.md §23): each level holds only 2–3 of its biome's light features, about a
  third of its water is left quiet (no features or specks), loose things stand in chambers not passages, and specks,
  and wall glows give off less light. (A light spring: CORRUPTION.md, light springs.)
- **The spectral survey and the keystones** (0.90.0, LIGHT-AND-GRAPH.md §22): every plant and animal that answers light
  fills in as she lights it by ember, bloom, frost and white light, watches it in the dark and lights it with a pulse; a
  complete entry gives its lore in the Sea-pedia, and a biome surveyed whole raises its depth's Atlantean keystone piece
  (four, in the Sea-pedia's Keystones tab).

## 12. Decided and not yet built

- **The Abyss's own content:** its creatures, and the old catfish of the keystone.
- **The lore's folklore frame** (THEME-BIBLE §4): the folk's lines, the Sea-pedia and the bosses' cut-ins carry the tale
  of the jellyfish's errand and the Palace, piece by piece across many dives.
- **The rest of the pearls** on the beam, status effects, transformations (proposals/BEAM-PEARLS-PLAN.md).
- **The next steps of the project review** (proposals/MASTERPIECE-REVIEW.md §9): playtests, the light grammar for
  pearls, the tide clock and a 30-minute mode, sound as a system, co-op.

## 13. Known gaps between the documents and the game

- **DESIGN-TOPDOWN.md** still carries rules from before the beam and the dive: bubbles as her attack and their ammo
  orbs (§2.3), sand dollars and hearts (§7), the inherited item and hub rules, seven depths counted to the Tank as built
  (§8). The beam, cores, lumens, shells and the dive in this page and the system documents replace them. It should be
  rewritten into the system documents and then archived.
- **Code from the open reef** is still in the game (`PortalView`, the region and current-ride code in `TopDownMain`,
  `PlaneReef`, the three active slots in `PlaneRun`); its comments point to archive/RPG-PROPOSAL.md. It should be removed
  or brought under the dive.
- **Active recharge** (0.159.0): active pearls no longer recharge (they cost lumens), so the active-recharge stat
  (Brain Coral's "+35% active item recharge speed", `Stat.ActiveRecharge`) and `PlaneRun.ActiveCharge` do nothing yet.
  The stat should become something else, or a discount on an active's cost.

## 14. The crossover, built so far

The crossover (proposals/CROSSOVER.md) is being built step by step (its §15). Since 0.156.0 it is the only mode: the
switch (`Run.Crossover.On`) and the sim's `crossover` parameter (`LevelPlan.For`, `TopDownGenerator.Generate`) are gone,
and the tests that only tested the dive's rules with them. See **0.156.0** below for what was removed.

- **0.441.0, four builds, and the pearls' list closed.** Sniper, Light Storm, Pacifist and Lighthouse: three pearls each,
  a bonus each (§8). A pearl that goes on one she has begun is offered twice as often. Relic places without a treasure hold
  a pearl half the time, and 6 to 9 shells otherwise. The card of a pearl that completes a synergy says what it does. The
  list stands at 32 pearls and eight synergies (`PearlBuildTests`).
- **0.440.0, the six active pearls.** Each has its own price in lumens: Tide Pulse 0.08, Sounding 0.1, Bubble Shield 0.15,
  Maelstrom 0.2, Daybreak and Prism Pearl 0.25 (all were 0.15). New are Daybreak (a burst of light holds everything of the
  ink within 12 m still for 3 s, and the sleepers it reached wake after) and Sounding (a ping charts the reef within 50 m, its
  hidden room too, and turns hunters within 20 m toward her). Bubble Shield now keeps her own shots in. Prism Pearl's three
  are shades of her gold, not red, green and blue, each shot at 45% of its damage and lumens, and the picture's colours no
  longer come apart as she splits. All four can be found, with 20 modifiers; an active pearl's card names the one it
  replaces and both prices.
- **0.439.0, the six biology pearls.** Each changes her body and takes something for it: Lumen Magnet (lumens come from 8 m,
  she carries half a lumen less), Slipstream (a longer, sooner dash that goes through creatures, for 0.01 lumens each),
  Regrowth (half of what a hit knocks out of her can be gathered back for 4 s, but hits take 25% more), Slow Pulse (her lamp
  uses her light half as fast, she swims 12% slower), Thick Mesoglea (hits take 35% less, she swims 15% slower and dashes
  shorter) and Cast-Off Light (a dash leaves a glowing double that hunters go for, her own lamp out for as long). Each with
  five modifiers, 135 in all. A pearl's card shows her dash, her swimming, what a hit takes and what she carries now and
  with it (`BodySheet`).
- **0.438.0, the eight optics pearls.** Each changes how she looks for creatures: Deep Lens (a beam 1.6× as long and half as
  wide), Split Beam (three weaker beams), Mirror Light (one reflection off rock), Stern Light (a second beam behind her),
  Ghost Light (through walls up to 3 m), Afterglow (light stays 2.5 s and wakes none), Burning Glass (held on one creature
  it burns up to 30% of its corruption) and Ember Glass (a deep red that wakes nobody and holds no hunter back), with 40
  modifiers. A dimmer beam wakes sleepers slower and holds hunters less far round. The card lists her beam's length, width,
  brightness, reflections and how fast her lamp uses her light, now and with the pearl.
- **0.437.0, every shot pearl has its price, and the card tells it.** The six that had none: Tri-Shot costs twice a plain
  shot's light a volley, Ricochet's bounces leave 75% of the force (Lively Bounce all of it, Gathering Force 150%), Piercing
  Rounds push nothing away, Split Rounds cost 1.5×, the Longshot Lens starts at ×0.7 and reaches ×1.6 at 15 m (Near Lens
  starts it at ×1.2, Instant Focus at ×1.6), and a Concussion Round's bang wakes sleepers within 6 m, rock between or not.
  Near a pearl the card now lists her numbers before and after, better or worse, with the price and the synergies it leads
  to. A pearl is taken by staying at it for 0.6 s (a gold ring fills), not by brushing past.
- **0.436.0, the pearls' four families.** The first step of the closed list of 32 (§8). Shot pearls change her shots and
  leave her beam as it is: Tri-Shot no longer splits it, Ricochet no longer reflects it, Helix no longer weaves it, and the
  Charge Rifle and the Machine Gun give it no rhythm. The 63 pearls that could not be found any more are gone, with ten
  constellations, the five lantern forms and all that only they used (fireflies, echoes, coloured beams, frenzy, merging
  shots), and the achievement for a full bubble. Every pearl is held once (Ricochet and Heavy Rounds no longer pile up).
  Luck counts to 5. The Hollow Moon draws its pearl from five of the shot pearls. The minimap is hers, not a pearl's.
- **0.435.0, solid things on the page.** Clams, crabs, wrecks' holds and receivers have a form out of her light, in the
  greys of the e-ink, and their own colour in it; they were black blots. A rare dive that could not be built (no room for a
  depth's light spring in one of its tries) now is. Depth 11 no longer keeps the last biome's rule under its name.
  In a few dives of thousands a crab's bay or a shop stood at a funnel's edge, or a depth had no secret chamber: no more.
  (ART-LOOKS.md, "E-ink".)
- **0.434.0, the funnel is a window down.** A way down is 9 m wide and shows the depth it leads to: the rock round her
  landing, and in her light, by the side she shines from, the biome's shape, the tracks of its creatures, how dangerous it
  is, or something rare near the landing. All of it is true of that depth. Nothing loose drifts over a funnel any more, and
  the count of trapped lumens is in the dive prompt. (§4.)
- **0.433.0, every biome has a rule.** Dark among the kelp nothing finds her, but Murklings lie there too; a wreck's iron
  throws her shots back once; Atlantis is full of mirrors and hides its secret room where symmetry says; lit spore caps open
  into a cloud that slows whatever is in it; the shoals' far branches end in guarded hoards; in the Abyss the water stirs
  toward her from what moves out in the dark, and the pillars are on her chart. A line under the biome's name tells the rule
  as she comes in. (BIOMES.md "How each one plays".)
- **0.432.0, places by topology.** Each place stands where the reef's rooms and passages call for it: the clam at a far
  dead end, the shop off a busy junction, the spring on a quiet branch in the middle, the crab in a bay by the rim, a secret
  chamber in the rock between rooms, a landmark at its biome's own feature. Every depth from 2 to 10 has an elite's nest;
  elites elsewhere are half as common. Near a place its clue lies in the water: nacre, shells, ink stains, scratches. Where
  two biomes lie below, a depth's funnels lead to both. (BIOMES.md "Where its places are", §6 Elites.)
- **0.431.0, every biome has a shape.** The reef's generator is turned round: footprint, then biomes, then shafts, then the
  water of each depth cut in its biome's own shape, then rock and places. A biome is known from the minimap alone
  (BIOMES.md): bays, kelp channels, a wreck's keel and ribs, mirrored courts, round grottos, branching caves, one great void.
  The five follow each other down, about two depths each, one or two to a depth, and grow into each other where they meet.
  No neck is too narrow for her at her largest. The sky over a depth no longer cuts holes through the depths above.
  Dives saved before this do not load.
- **0.430.0, the unlit reef is e-ink.** Whatever none of her light falls on (her beam, her glow, the lumens) is shown as
  electronic paper shows a picture: no colour, eight greys from ink to a dim matt paper, the steps between them dotted.
  Her light alone brings the colours out; a crystal or a coral only tints the paper a little. Depth is told by light and
  shade: each sheet has its own grey, a higher sheet throws a shadow on the lower ones, the foot of a wall is darker and
  the rim that faces the light is pale, so terraces and the funnel's spiral stand out where they used to sink into the
  black (ART-LOOKS.md, "E-ink"). The blotches on the rock no longer break along straight lines.
- **0.429.0, combat and banking sounds.** Her shots and the blows they land each have four variations. Her own bell
  makes a lower sound when she takes damage. A waking Murkling gives one of three roars, fainter at a distance.
  At a spring she hears lumens flowing while she banks them and a single chime when the deposit ends.
- **0.428.0, the lost swarm** (the second stage of Ink Deep V2). The dive has a goal, and it stands on the page of save
  slots: find the lost swarm. Its lights sink away as a dive starts, small pulses come and fade in open water, one may
  answer her when her light is out, their colours show in the Hollow Moon as it weakens, and freed they rise past her
  before the summary. The Hollow Moon is the ending: the aquarium, the pipe and The Hand are archived. (§2, §7.)
- **0.427.0, her light, told truthfully** (the first stage of Ink Deep V2). Only a hit or a creature's drinking can end a
  dive: her light's fading, beam, shots and active pearl stop at 0.05 lumens, where her beam and shots go on faint and
  free. Creatures' drops no longer vanish when she swims far off, and lumens she passed while full are gold dots on both
  maps. What she banks is saved as she lets go, with the level as it stands. The end of a dive shows where her light came
  from and went, and what ended her, in place of "Lumens lost". (§8 "Lumens".)
- **0.426.0, a fainter way down, arms that only trail.** The grains that mark the way down in the dark are faint turquoise
  specks on a reef layer under her, with no swell running along them, and lead out of the shops too. Her oral arms no longer sting what they brush:
  they are only drawn.
- **0.425.0, no arm snap.** Her oral-arm snap (0.183.0) is gone, with its button (the right mouse button and B are free),
  its streak, afterimages and jet of water. The Hollow Moon's reflection copies her last volley only.
- **0.424.0, the way down in the dark, pearls that light themselves.** With her light off, sparse grains of light mark the
  shortest way to the nearest dive funnel, round the rock and in the middle of the passages (`WayDown`, `WayDownView`).
  A pearl lying in the reef glows over its whole face, so its colours and engraving read in the dark.
- **0.423.0, pearl classes.** A pearl is found Common, Rare or Legendary, by her luck: 1% Legendary with none, 40% with
  the five levels the springs give. Rare and Legendary ones have a modifier of their own (65 in all: a shotgun of twice
  the damage, a rifle charged in 0.8 s, a Maelstrom for a quarter of the lumens), on her shots only and at no more
  lumens. A better one of a pearl she has may turn up and replaces hers. The card names the class and the modifier, the
  pearl has a silver or a gold rim and flashes round it as a lumen does (once and three times a second), its card is
  foil crossed by a silver or a rainbow streak, a shop asks 140 or 200 shells for them, a Crab Deal's is never Common. Shop pearls show their
  engraving like the others. (PEARLS.md "Classes and modifiers".)
- **0.422.0, no rainbow in the spring.** The gonads cut out of its light stay dark while she is in it too, but for her beam.
- **0.421.0, a runner on the spring's rim.** The spring's circle of light has a soft rim, and the four gonads are openings
  cut out of it that come in with it. A streak of light with a shot's tail always runs round the spring, three lumens
  flickering at its head (not to gather): once round a second, twice while she banks. (CORRUPTION.md "Light springs".)
- **0.420.0, the spring's circle of light.** The light spring lies in a cave of its own, most often at a tunnel's dead
  end, under a round hole in the overhang (`FiniteReef.Well`). The way to the next upgrade is no longer a bar and a count
  but the light falling through the hole: a disc slides in over the spring as she banks, the reverse of an eclipse, and
  the whole circle is an upgrade; taken, it calmly goes out. The emblem is the four gonads alone, barely glowing,
  brighter in her beam, all the rainbow's colours running round it while she is in it. The slanting ray, the ring, the
  "+0.70 banked" over her and the upgrade dots are gone. (CORRUPTION.md "Light springs".)
- **0.419.0, a bright sea under the dark.** The reef and the water are painted evenly bright at every depth, and the dark
  is only the light that does not get there: less from above the deeper the dive, less on the sheets under her, none
  under an overhang. Her beam now uncovers the bright paint instead of laying a haze over a black one: a warm pale
  light on cool water, gold on rock. Crystals, corals and lumens uncover it too, in their own colour, at most about
  half as much as she does. Out of the light the view is about as dark as before. The last of the three steps.
- **0.418.0, lit by one map.** Fish, kelp, the reef's lines and thrown ink take their light from the light map, as the
  water and rock do. Seen in the dark: kelp and fish under an overhang no longer glow there, only where light falls on
  them (her beam, a crystal, an opening). In open water nothing changes. The second of three steps.
- **0.417.0, a light map to look at.** F4 (or the F1 menu) shows how much light reaches every point of the view, from
  every source at once, as a heat map (0 dark, 1 full, over 1 brighter), then as the light alone on a flat bright board.
  The game looks as before: the first of three steps to lighting everything from one map (ART-LOOKS.md, "The light map").
- **0.416.0, the light outside the overhang.** Swimming under an overhang turned the whole screen the deepest depth's
  dark indigo, the open water past it too. Now only what lies under the overhang is dark: the water and rock outside keep
  their colours and light, seen from under it, and her beam its own colour there. The shade's edge on the rock is soft.
- **0.415.0, a quiet outline.** A Murkling's outline is barely there, in the same red; where her light lands on it it shows in
  that red too, no longer white, as wide as before. A magnet Murkling's one core sits in one of its ends, not its middle.
- **0.414.0, one core each, a faint smoke.** A magnet Murkling has one red core in its middle (at its back as it curls
  into a horseshoe), as every other has, in place of a red and an indigo one at its ends. The smoke off a lit Murkling
  is subtle: about a fifth of the specks, scattered, each fading toward the smoke's end and sides.
- **0.413.0, Murklings are red.** A Murkling waking in her light had a gold outline (0.229.0) and its threat band's
  colour on its core and smoke, so an easy one looked green until it turned on her. Now its core, outline and smoke are red
  from the moment its shell shows, and the outline keeps its core's colour all the way round, but where her light falls on
  it. The threat bands still set the wake time and the reward; no colour tells them.
- **0.412.0, the whirl.** A new active pearl, **Maelstrom**, and the same by hand: she turns about her own axis up to
  four turns a second, her beam running together into one round light, a spiral of water round her throwing
  everything loose away (§3, Her whirl). Whirling to full speed by hand the first time earns "Spin Cycle", which puts
  Maelstrom among the pearls offered.
- **0.411.0, clearer gonads and a lit bell.** The halo round her gonads is narrower and less than half as strong, so
  their horseshoes read as shapes. While her beam is on her whole bell shines a little: a white, very clear gradient,
  near nothing at her middle and more toward the margin (`clementine_glass` `lamp`).
- **0.410.0, dark with her beam off.** While her beam is off only her gonads shine, with a faint plain line round her
  bell and the tips of her tentacles; the glass, its specks and organs, the tentacles' threads and her arms go out,
  eased over 0.2 s (`BellView._dark`, `clementine_glass` and `clementine_trail_shared` `dark`). Her light no longer
  fades meanwhile (`StepLumens`).
- **0.409.0, her active pearl on the HUD.** It hangs from the middle of the lumens bar in a thin rim of the hatching's
  colour (`ActivePearlView`). While she cannot pay for a use, the pearl, its rim and the hatching are grey (the hatching
  was red); once she can, they flash and take their colour back. A tap of its button (F / Y, let go within 0.25 s,
  `TapOrHold`) uses it, now on the release; held, it uses nothing: the sea slows to a stop under the ink overlay and
  the pearl slides clear of the bar and grows down in 0.45 s, eased at both ends, its light spreading from the top of the screen in
  the pattern it lays on the floor out of a clam (`pearl_glow_card`), what it does written under it. Let go, it all
  runs back.
- **0.408.0, hard rock.** The reef's soft edge is gone: she no longer sinks into the rock, rises over it or stretches
  its line. The sim's wall now lies exactly on the drawn line (`ReefContour`, shared with the light's own trace; it had
  stood about half a metre out in the water, which the soft edge hid), and her whole bell stops at it. Only a dash
  through a hidden chamber's crack passes through rock.
- **0.407.0, one name.** The project, its files, assemblies and namespaces are InkDeep everywhere. A run
  saved in play before this starts its level over.
- **0.406.0, the dark reef's outline.** Where no light falls on it (hers, another's or the sky's), the rock round
  Clementine is drawn by a thin violet line with the minimap's hatching just inside it, in a circle 3/4 of the screen's
  height across, fading at its rim (`reef_shoreline`'s `dark_*`). Lit, the rock looks as before.
- **0.405.0, a smoother stretch of the reef's line.** Pushed back in front of her where she presses into the rock, the
  line now eases off over twice the length (`line_bend` 3.6 m, was 1.8), so it stretches in one smooth arc, the hatching
  inside it following. Only the line: how deep she goes is unchanged.
- **0.404.0, nothing over her bell.** Murklings kept off her met her 0.35 m body while her bell is drawn 0.55 m
  wide, so a crowd's shells lay over it. Now a murkling's whole shell is held outside her bell as drawn
  (`BodyTuning.Bell`, `PlaneWorld.OffHer`), once more after the crowd's own pushes; touching, an elite's pull, a
  backwake's return and a clinging one's circle all go by it. Her body against rock is unchanged.
- **0.403.0, a murkling's glare.** A woken murkling's brow only cuts its core's light away above a line (the shell's
  own black shows there), so no black half-disc shows round it as it is struck; the line slants down toward her side
  of the screen (`lid_lean`), a glare her way. A woken murkling stays seen out of her light.
- **0.402.0, no anemones at sea.** The open sea grows no anemones any more; its clownfish come in twos and threes and
  roam free as the tangs do, each on a layer of its own (a template reef level keeps its anemones).
- **0.401.0, fish and plankton on the reef's layers, drawn in 2D.** The reef fish, their anemones and the plankton
  blooms are drawn on the paper canvas (`ReefFishView`, `PocketView`, `PaperLayers`; their 3D drawing only while the
  camera tilts). Each is on a layer: 0 her plane, 1–5 the sheets under her, −1 to −3 the sheets over her, seen as that
  layer is (`paper_layer.gdshaderinc`): with the sheets' parallax, hidden by rock over it, fogged, lit by her light and
  blurred as the sheets there blur. A blue tang takes a layer of its own from all of them; a clownfish family takes its
  anemone's (the anemone drawn on it too); a chromis school stays on her plane, where it forms its arrow. Out of the
  layers in focus (her plane and the sheet next to it either side) a fish is drawn as its blur, a soft oval of its
  colours. A plankton bloom shows on three layers next to one another, one of them her plane (from −2..0 to 0..2), as
  copies that glow together, the two off her plane with the cloud spread anew, each blurred as its layer.
- **0.400.0, elites and hunters in the open sea, no lesser Murklings, half of them hunt.** The open sea's world now
  takes the game's Elites and Hunters (before, it left them off, so no elite and no hunter came out at sea). No
  lesser Murkling is made with `PlaneOptions.Leeches` off: a budded one's size is rolled again till it is not lesser,
  a lumen bed's grazer and a Splitting elite's pieces are not made (Splitting is not drawn as a modifier), and no
  shoal comes out. Half of the budded Murklings hunt (`HunterTuning.Share`, from its seed, `Murkling.Hunter`); the
  rest fall back asleep once her light leaves them, as before 0.359.0.
- **0.399.0, a gentler elite pull and no leeches.** An elite Murkling's pull now starts 5 m beyond its body for
  the smallest elite (was 12 m) and it senses her 6 m past that, so it no longer drags her from off screen; its pull
  (4 m/s, at the edge 85% of that, larger elites up to × 1.3) slows her but never beats her swim, so she always gets
  away by swimming as well as by dashing. Lesser Murklings no longer cling to her and drink her light
  (`PlaneOptions.Leeches`, off in the game): their dash strikes her and they bounce off as a regular one does.
- **0.398.0, angry Murklings that burn out, paper grain over all the water, and the overhang's dark by place.** A woken Murkling is red whatever
  its threat band (green read as friendly) and a dark lid closes over the top of its core on a slant. In her light a
  dithered smoke of its colour streams off its shadowed side, away from the light. Freed, no creature flies apart in
  shards any more: its core burns the shell out from the middle to the edge, dithered behind a white-hot front, the
  light swelling out into the lumen cloud it leaves (no more ruby and gold streaks). The paper's fine grain is laid
  over all the water, the dark deep and the blurred edges too (`paper_water`, `passage_frame`). The overhang's dark lies
  where the overhang is, not on the whole picture when she is under it: deeper the further in, softly lighter past its
  mouth and under a hole in it, and the water under it dark seen from outside too (`reef_overhang_map`, ART-LOOKS.md).

- **0.397.0, no invisible walls for the Murklings.** The way round the rock (PlaneNav) kept the open water it had
  found on the first window of the open sea: once the window moved on (every 18 m she swam) or a tile came in, it
  judged the way by rock that was no longer there, so a Murkling after her stopped at an invisible wall and went round
  rock that did not exist. It is now found again whenever the map changes. A dormant Murkling's haunt also moves with
  the window (it used to swim off 18 m after each move).
- **0.396.0, rock with big blotches, see-through by a dither.** The rock's texture is five times larger, big irregular
  blotches (about 7 m), different on every sheet, and no longer shades the rock: it is a mask, a dark blotch
  see-through and a light one filled. The sheets under her dither their dark blotches away so the sheet under each
  shows through; her plane's rock shows the colour of the sheet under it there; the overhang is again partly
  see-through (75%) when she is not under it, by an ordered dither its blotches add to, not by a blend.
- **0.395.0, a lower sheet over her never shows inside a higher one.** Where a higher sheet of the overhang begins only it
  is drawn: the blur no longer carries a lower sheet's colour or outline into it (a higher sheet's blur still spreads a
  little over a lower one, as something nearer the eye does).
- **0.394.0, a solid, dotted overhang; six sheets under her.** The overhang is drawn whole (was 70% seen), so only its
  highest sheet shows and nothing under it shows through at its edge; its rock's dotted texture is now laid crisp over
  its blur, so the whole overhang is dotted as the sheets under her are. Under her only six sheets (to 10.5 m, was
  twelve to 21 m), the sixth wholly blurred and a quarter seen.
- **0.393.0, the overhang's darkness deepens as she swims under it.** It is now the share of the water within 2.5 m of
  her that the overhang covers (her plane's rock left out, so rock over rock still never counts): half dark at the
  overhang's edge, wholly dark 2.5 m under it, none 2.5 m out, following her smoothly (a 0.15 s ease instead of 0.391.0's
  0.8 s fade).
- **0.392.0, a new sound for her shot.** Each shot of hers plays the new shot sound (`audio/sfx/shot.wav`) whole, as
  loud as before, a touch apart in pitch; the slices of the old run of shots are gone.
- **0.391.0, the overhang darkens smoothly, and only over her.** The darkness under the overhang now comes only from
  rock right over her (one of the three sheets over her plane), not from rock within 5.5 m of her, so swimming up to a
  rock's edge no longer darkens the screen and rock hanging over rock never counts. It eases in and out over 0.8 s
  instead of stepping with the distance, and the overhang's fill fades by the same measure.
- **0.390.0, twelve sheets under her, three over her.** Under her plane the reef's sheets now reach 21 m (twelve, 1.75 m
  apart, was ten to 18 m): the first crisp, each lower one more blurred, the twelfth wholly blurred and a quarter seen, a
  backdrop to the rock over it (the fog ends at 21 m at 75%, was 99% at 18 m). Over her only three sheets, 2/3 further
  apart (2.92, 5.83 and 8.75 m over her, fixed to her height rather than the reef's): the first crisp, the second a little
  blurred, the third more. Only these three count as the overhang that darkens the world (about 30% of Depth 1's water
  lies under them). The sheet canvases cost about 1.7 ms less GPU time a frame at 1028 × 749.
- **0.389.0, no hitch as the window moves on; damage numbers stay put.** Each time she swims on a cell (18 m) the open
  sea's window moves with her, and that frame was a hitch of 25–56 ms. Now only the strips of the sim's map the window
  newly covers are filled (the rest moved over), the sun's wider map is filled on its worker, and the new tiles' plants
  are made a few a frame: the frame takes 10–20 ms. Damage numbers move with the window too: a number rising as it moved
  showed 18 m off, often across the screen from any creature. Her shots, darts, falling debris and ink clouds now move
  with it as well (they were cleared, so her light vanished mid-fight), and so do her light's afterimages and the
  lumens' (they streaked 18 m across the screen). No specks on rock any more (the overhang's grain is gone), and the
  water's motes are half as strong and drawn only over open water.
- **0.388.0, dark under the overhang.** Swimming under an overhang the whole view goes very dark: the water and rock
  take the deepest depth's colours and only what her beam, her glow or another light reaches shows, the rock's edges
  lit; the overhang itself turns fully see-through. Only two sheets show under her: the third is blurred and 1% seen,
  as the deepest is otherwise. All of it eases in from the bottom up over the same 5.5 m off the overhang's edge as
  its see-through.
- **0.387.0, lumens fall into her.** Gathering was slow: a particle her magnet took drifted to her at 1.2 m/s, 5 near
  her. Now it is pulled in at 4 m/s from the reach's edge, up to 22 m/s at her, turning toward her within a few
  hundredths of a second and never flying past her: a cloud at the edge of her reach is hers within half a second
  (1.55 s before). Verification: `--dbg-perf` started straight into a level warms and compiles every shader first, as
  the title's dive does, so its timings are play's (a Murkling's first ripples or core cost 45–90 ms only unwarmed).
- **0.386.0, drawn lumens leave a streak.** A lumen's particle her magnet draws to her leaves the same short neon
  afterimage her shots do (`LightTrails.Follow`): a bright line, near white, behind it as it flies, gone within 0.3 s.
  Its points lie closer than a shot's (a drawn particle moves slower than a shot), so even a slow one leaves a line.
- **0.385.0, the Kelp Forest stands from the floor.** Where a level's biome is the Kelp Forest, giant kelp grows in
  groves with clearings between them (`KelpForest.Grow`, a noise field the same on every level): each strand is rooted
  on the rock under its column as deep as it reaches (at most 54.5 m), rises 14 m over the forest's highest plane (never
  through rock) and never reaches the plane of the first level under the forest. Swimming over a forest, its tips show
  below her; inside it, she pushes through ribbons running from above her down out of sight. They sway with the water
  and part around her, the Murklings, mobs and fish (`KelpView`, a verlet chain per strand near her), and while a
  blade passes over her a thin warm-white line rings her bell (`canvas_bell_outline`). Cosmetic for now: kelp blocks
  nothing. `--at=kelp` / `--at=kelp-west` place her in (or west of) the thickest grove near her start.
- **0.384.0, less garbage per frame.** The sim's light queries (plants, fish, water pockets, the teleporter) passed
  `LineOfSight` as a method group, a new delegate on every call: thousands a frame, growing as the level fills. One cached
  delegate (`PlaneWorld.Sight`) cuts the sim's allocations about fivefold late in a level (15 MB/s to under 3), so fewer
  garbage-collector stalls. `--dbg-perf` also prints each sub-viewport's GPU/CPU time. Nothing looks different.
- **0.383.0, the shell counter always shown.** Top left it reads 0 before her first shell (it was hidden till then);
  the light bombs under it line up with it, icon under icon and number under number.

- **0.382.0, a corner each.** The minimap moves to the bottom right corner; her shells and light bombs to the top
  left; the clock and the danger's marks to the top right. The messages' line keeps left of the minimap.

- **0.381.0, crystals light their corner.** A glowing crystal lifts the dark round it far more (its light 1.6, was a
  third), paler in its colour so it lights more than it tints; shattering one leaves its corner dark.

- **0.380.0, her beam brighter up close.** What her beam lights (the water, the rock, a wall, a creature) is the
  brighter and the tighter the nearer it is to her bell, and farther off spread, dimmer and soft-edged, still seen;
  smoothly all the way. (The sim's light already fell off with distance; this is how it looks.)

- **0.379.0, the far sheets out of focus.** The further a sheet lies from her plane, down or up, the more it blurs,
  its outline with it; the sheets over her are no longer hatched.

- **0.378.0, one pace for the whole reef, and rough rock.** The sheets over and under her differ in colour only as
  much as the levels darken going down (8 m of sheets is one depth's step), the colours change smoothly through a dive,
  and all rock is rough and porous, its texture fixed to its own sheet.

- **0.377.0, sand in the shallows, indigo in the deep.** The reef's palette follows the dive: in the first depths her
  plane's rock is pale underwater sand under clear turquoise water; halfway down the slate-sage and navy of 0.368.0;
  at the bottom a darker indigo. A level's menace greys it at most half as much as before, so the deep keeps its hue.

- **0.376.0, the deep fades instead of fogging.** No fog specks under her plane: each sheet down fades into the
  water, the deepest only 1% seen, so something is felt down there without being seen. Over her the faint plankton stays.

- **0.375.0, a lighter overhang.** The rock over her is 70% seen (was 90%), and only 5% once she is under it (was
  50%), easing in from 5.5 m off its edge (was 4.5 m).

- **0.374.0, a map to keep on the screen.** On the Tab map she is a white mark in a pulsing glow. A tap of Tab /
  Select leaves the map over the play, very see-through, till the next tap; holding it opens it as before.

- **0.373.0, louder shots.** A shot is now as loud as a shell picked up (11 dB louder than before; a volley still
  softer per shot the more fly at once).

- **0.372.0, silver shells.** Shells to collect stay silver in the dark instead of going black, and each flashes once,
  as a lumen does, when her beam finds it (and again when it finds it anew).

- **0.371.0, no bubble.** The rock over her is drawn everywhere, its lines and hatching too, a flat fill a tenth
  see-through so the way under it shows, half see-through once she is under it or within 4.5 m of its edge. Her bubble
  of light is gone: the world's colour now follows her glow, the lumens and her beam.

- **0.370.0, seeing through the overhang.** Swimming under an overhang, the flat rock over her turns see-through (40%),
  so her own plane's edges show through it; it eases in from about 3 m before she reaches the overhang's edge.

- **0.369.0, the whole reef in view.** The sheets under her are drawn everywhere, not only in her bubble of light; out
  of the bubble the rock over her is a flat colour, the highest sheet at each point, lighter the higher it lies,
  sliding with its parallax as she swims, fading into the veils of her bubble.

- **0.368.0, cool water, gold light.** A colour-theory pass over the whole view, its palette in one place: a sea-navy
  water (no longer violet), slate-sage rock, each sheet under her a step nearer the water, a pale cool haze over her;
  her light the one warm colour (gold rock and gold rims where it falls); colour in three tiers (60% out of her light,
  82% in her bubble, full in her beam); navy shadows and vignette instead of black, cave mouths a cool white.

- **0.367.0, outlines in the colour of the sheet under them.** Each sheet's outline and hatching, her plane's and
  those over her, are drawn in the colour of the sheet one step under it, so every rim reads as the deeper rock showing.

- **0.366.0, hatched rock and greyer dark.** Her plane's rock and every sheet over it are hatched just inside their
  outline like the minimap, in the outline's own colour; a higher sheet's hatching covers the ones under it, so they
  never overlap. Out of her bubble of light and her beam the world loses 40% of its colour.

- **0.365.0, fog over the whole screen.** The grain now covers the whole screen, the open water too, not only her
  bubble of light: out of the bubble it is the deepest sheet's (so it does not give away the reef she cannot see), its
  specks a shade lighter than the water so they show on it.

- **0.364.0, a quieter fog.** The grain now mostly covers the sheets under her: it grows steeply with depth (20% a
  metre down, 45% at 4.5 m, 90% at the deepest), its specks fainter near her plane. Over her it is only a touch: 3% to
  1% of a sheet, pale sea-blue and faint.

- **0.363.0, the fog's grain.** Every sheet of the reef over and under her plane is now covered with fine half-seen
  specks of the water's colour, fixed to the sheet so they move with its parallax, sparse high over her (3%) and
  denser the deeper the sheet (12% just under her plane to 80% at the deepest), so the deep rock reads as if seen
  through a fog of particles. Her plane's rock has none. (Replaces the deep sheets' dither on the paper canvas.)

- **0.362.0, lumens flash.** Now and then (every 5–10 s a cloud) one of a lumen cloud's particles flashes into a
  four-rayed X star in the lumen's own colour, growing and shrinking again in 0.3 s as it turns clockwise. A sleeping
  Murkling's lumen cloud flashes too.

- **0.361.0, only her light shows a Murkling; lumens light plainly.** A Murkling is revealed (its shell shown, its
  lumen cloud gathered) only by her light: her glow, her beam, her shots and her blasts' flashes; a lumen's, a plant's
  or a crystal's light no longer shows it (`IlluminatingMurkling`). A lumen's light no longer turns the reef to her
  warm palette: it only brightens the reef round it, its colours kept (`ReefWarmLights` lists it as plain,
  `reef_plain_lit`, on the paper canvas).

- **0.360.0, no fast swim.** Holding the dash key past its burst no longer keeps her swimming fast
  (`Tuning.SprintMultiplier`, `PlaneBody.Sprinting` and `PlaneInput.DashHeld` are gone): a dash is its burst alone.

- **0.359.0, her light fades and the Murklings hunt.** Her light fades on its own: half a lumen in 5 minutes on
  Depth 1, 10% faster each depth, so gathering is how she lives. A woken Murkling no longer falls asleep when her
  light leaves it; it loses her only 28 m off for 5 s, and while her beam shines on its side it circles the edge of
  her glow to her back before it strikes. A sleeping Murkling now looks like a small lumen cloud that gathers into
  its core when her light finds it. `--dormant` puts two sleeping ones beside her.

- **0.358.0, elites instead of bosses.** Depths 1–10 lose their boss arenas (`FiniteReef` carves none); any Murkling
  may come out elite with one to four of ten modifiers, likelier and with more of them deeper and with the danger,
  each a violet outline of its shell (its battle cry's ripple held still), freed for more lumens, shells and now and then a pearl (§6 Elites). The big
  Murkling's size grade is `MurkGrade.Big` now (was `Elite`). `--elite` buds four elites round her for captures.
- **0.357.0, shells sound like shells.** Picking up a shell plays one of five shell and ceramic clicks at random
  (never the same twice running, `Sfx.PlayShellPick`), levelled to the crystal's shatter; light bombs keep the old
  gather.
- **0.356.0, a capped recoil and a rising shine.** Her guns' kicks no longer stack without end: all of them together
  (machine gun, grenades, pellets, a charged rifle) give her at most 6 m/s at once, coming back at 3 m/s a second
  (`GunTuning.KickMost`, `KickBack`). A lumen's shine rises a semitone with each one gathered within 0.6 s of the
  last, up to an octave; a pause starts it low again (`Sfx.PlayShine`).
- **0.355.0, the highest rock covers and a wider lumen magnet.** The reef's sheets over her plane no longer draw
  every sheet's outline: the highest covers those under it, so under a massif only its outer outline shows and a lower
  sheet only where it sticks out past it (ART-LOOKS, "The highest covers"). Her lumen magnet reaches 3 m past her body
  by default (`SpeckTuning.Magnet`, 1.5 m before; still +0.5 m a level at the well).
- **0.354.0, smaller, harder-hitting Murklings that watch her light.** A sized Murkling's body is `BodyShare` (0.52)
  of its full size, so a regular one's shell is twice her radius; grades, loot, hops and pulls still read the full
  size. Its hits are × 1.5 (a strike 10.5, a touch 9: a regular ram takes 0.07 of a lumen on the first depth), and the
  threat bands × 1.5 with them (normal from 0.225, hard from 0.675). Its core follows her whenever her light is on,
  asleep or awake, and never comes nearer the shell's edge than 0.12 of its radius (`BlightView.EyeRoom`: a round
  shell's radius, a triangle's inner circle, a bar's or comma's half width, less the core). Its outline is 1.4 px
  wider (`murkling_ruby` `edge_px`). A freed one's lumen cloud is half a dot where its core was and half a splash
  round it (`SpeckTuning.DropDot`, `SplashFrom`, `DropMotes`). An elite's pull now counts her as touching when she
  reaches its shell (`Hull`), not its smaller body.
- **0.353.0, one look on 2D canvases.** The minimal reef on paper is the game's only look: the painted look, the
  studies, felt tip, watercolour, the "original" visual style, the `reef_art` global and all `--look=`,
  `--spatial-*`, `--canvas-*`, `--paper-mesh`, `--paper-spatial` and `--cpu-reef-lights` comparison paths are gone, as
  are the kelp beds, the flora and the shoreline pass that look 8 never showed, and their shaders. The camera no
  longer tilts by hand (C / Select): the view is always overhead. ART-LOOKS.md lists what still draws through 3D.
- **0.352.0, the paper renderer enabled by default.** Look 8 uses the canvas path on RenderingDevice builds.
  Opaque boss skins, clam valves and solid props use a screen-space raster with a depth test between parts. They
  retain the original reef lighting and shadow casters. Gate carvings use the canvas and test against their moving
  walls. In open water, canvas actors can also read the opaque raster
  alongside the reef sheets. Use `--spatial-solids` to compare opaque surfaces or `--spatial-actors` to compare
  the original renderer.
- **0.351.0, animated terrain on the 2D canvas.** Overhead enclosed levels draw sliding and rising sealed walls,
  the rock beside an opened gate, cave-mouth roofs, and draining sand covers on the paper canvas. The existing
  reef and sand materials still shade them, and their original mesh poses still cast shadows. Use
  `--spatial-heightfield` for comparison.
- **0.350.0, a bubble of light.** The reef's sheets under her plane and over it show only round her (whole to 2.5 m,
  gone by 9 m, their shorelines by 12 m); her plane's rock is always drawn. Under the rock what lies over her fades to
  15% round her; an unfaded sheet over her casts a soft 13% shadow down the screen. Shorelines over open water (cave
  mouths) are thicker and brighter, and higher sheets have thinner shorelines than lower ones (ART-LOOKS.md).
- **0.349.0, the reef warm in her light, cool out of it.** The minimal reef's rock (and the open deep) takes the warm
  palette where her glow, her beam or a lumen's light falls, and the cool sea greens and blues of before everywhere
  else (`reef_paint_lit`, `ReefWarmLights`: her glow and the lumens near her, on every level). A lumen's light also
  gives the rock back its full colour, as her beam does. The F1 menu's reef colours can still hold either palette.
- **0.348.0, lumens gathered particle by particle, with a magnet.** Each particle of a lumen's cloud is the sim's own
  (`LightSpeck.Motes`), with its own big soft additive halo (ten times its drawing) pulsing on its own phase. She
  gathers them one by one, each blinking out as she takes it; within her lumen magnet's reach (1.5 m past her body)
  they leave the cloud and drift lazily to her. The magnet is a new stat at the springs (+0.5 m a level, up to 4 m).
- **0.347.0, 2D terrain in enclosed levels.** The paper renderer draws the ground, hatched cut surfaces, cave lids,
  and tunnel roofs to 2D canvases. They supply their height and normals to the existing lighting and depth pass.
  Secret lids keep their separate sealed and open shapes, and the original meshes still cast their shadows.
  Use `--spatial-heightfield` to compare with the original render.
- **0.346.0, GPU light mixing and HDR water composition.** The paper renderer accumulates point lights and crystal
  washes into a GPU light field, using the existing wall and body ray stops. The actor canvas puts the lit water
  image into HDR before transparent effects. Depth and roughness keep opaque objects in the scene pass, and the final
  canvas frame supplies blur, colour grade, and the menu flood. `--canvas-post` also enables the water resolve on its own.
- **0.345.0, the deep blurred, not hidden.** The fog is back to 0.341.0's (all of it only at 18 m). Instead the
  sheets under her plane blur along a curve, near crisp down to the fourth (7 m) and twice as wide as before at 18 m,
  and before the blur a growing share of their rock is dithered out to the water's colour, so the deep reads as a
  grainy haze.
- **0.344.0, a shallower view down.** The fog under her plane closes in at 8.75 m: the fourth sheet under her
  (7 m) is the last still seen, faint, and everything lower is the open deep's colour. The shorelines' darkening
  follows it (a shade under the rock from 6 m). (Undone in 0.345.0.)
- **0.343.0, paper washes in enclosed levels.** Pearl light on the floor and unlit transparent scenery draw on the
  optional Look 8 actor canvas. The enclosed terrain carries its original height and normals on flat sheets and
  still shades and casts shadows through the scene pass. The painted post skips the screen mip chain it does not read.
  The Hollow Moon's bell and strands use canvas with a tilted camera. They and other camera-projected canvas
  effects convert the camera's clip range to the scene depth range before testing occlusion.
- **0.342.0, shorelines darker in the deep.** A shoreline under her plane is drawn darker the lower its sheet lies:
  lighter than its rock near her plane, a shade darker than it from 10 m down, so the deep ones do not catch the eye.
- **0.341.0, shorelines underfoot and a thicker deep.** The sheets under her plane draw the same half-seen shoreline
  as those over it, crisp over their defocus and fading with their fog, and only on the rock (nothing swimming over it
  is struck through). A fog thickens with the depth, so the deepest sheet is all but the open deep's colour.
- **0.340.0, the counters as they were.** The shell and bomb counters are back to their look of before 0.336.0: her
  shell as the small 3D shell, the light bomb as a violet orb with a gold-white X, and their numbers in the outlined
  font (no leading zero); the danger's marks too. `PixelHud` is gone.
- **0.339.0, a warm reef and water with depth.** The minimal reef is painted warm by default: ochre rock at her plane
  (to sand over it), rust, rose and plum down to 18 m. The F1 menu's "Reef colours" switches back to the cool sea green
  to deep blue (the `reef_palette` global, `paper_water_paint`). The open deep is no longer near black: it is the
  layers' colour run carried on 5 m past the deepest drawn (23 m), plum in the warm palette and navy in the cool.
- **0.338.0, shorelines overhead and a smooth stack.** Each reef sheet over her plane draws its shoreline again, a thin
  half-seen line (a lighter stroke of what is under it, `paper_sea_layer_above`, read in `passage_frame`), fading out
  toward the top of the 18 m stack. While diving, a sheet rising past her plane eases in over its first 1.75 m (veil and
  line), and a sheet entering the view 18 m down sinks out of the open deep's colour (`reef_layer_colour`), so no layer
  pops in or out at either end.
- **0.337.0, the lumens bar as it was.** The lumens bar is back to its smooth look of before 0.336.0 (no pixel grid,
  outline or shadow); the counters stay pixel art.
- **0.336.0, a pixel-art HUD.** The counters and the lumens bar are drawn as chunky pixel art, all in code
  (`PixelHud`): a 5×7 pixel font for their numbers (two digits, `03`), white with a black outline and a dark drop
  shadow; her shell (a nautilus, its coil winding in) and the light bomb as small pixel sprites, shadowed the same; the
  danger's marks in the pixel font. The lumens bar is snapped to a 2-pixel grid, a black outline round it, a drop
  shadow under it and its fill's bottom row a shade darker (`lumen_gauge`). The 3D shell no longer sits on the counter
  (only those flying in are 3D).
- **0.335.0, tilted canvas combat fragments.** Look 8 projects tumbling fragments and oral-arm afterimages on canvas,
  retaining each vertex's height through the motion so the reef and solid bodies can cover them.
- **0.334.0, hits you can read.** Hurt, her bell flinches: it draws in by a fifth at once and opens again within
  half a second (`BellView.HurtShrink`). A creature struck is tinted red for a beat (0.2 s), as in a twin-stick
  shooter, not lit in her light (`hit_flash.gdshader`, the Murkling's `hit`, the pufferling's, a clam's and a boss's
  `flash`). Her fast shot no longer leaves sparks or motes of dust where it lands: it splashes like a drop on water, in
  light, glowing streaks flung back in a wide fan (`CombatView.Splash`), smaller where it only ran out.
- **0.333.0, tilted canvas light motes.** Look 8 keeps light bombs, Murkling cores and corrupted lumens on canvas
  under a tilted camera, using the same wall depth and world position for beam colour. Freeing a Murkling before
  Clementine's aura has been created now leaves the light list intact while the game checks its visibility.
- **0.331.0, canvas boss effects and slanted afterlight.** Look 8 draws the landing effects, warning rings, reach
  lines, ink clouds, and corruption projectiles on canvas. The shapes retain their animated height for occlusion.
  Their original shadow casters supply the scene's shadows. Shot afterlight, combat particles, and lumen glyphs
  now follow tilted and perspective cameras on the same canvas.
- **0.330.0, canvas actors in enclosed levels.** The Look 8 actor canvas draws in caves and arenas as well as over the
  streamed reef. It reads the scene's visible depth there so the same walls and roof cuts cover the same actors.
  The Hollow Moon's bell, arms, and attack marks draw on canvas. On the title, Clementine and the selection shot
  follow the original perspective camera through the menu and dive.
- **0.329.0, a whole level on Tab, rimmed in violet.** The Tab map's level is filled, no holes where rock islands
  stand inside it, its outline smoothed, and a subtle thin violet line runs round it (`topo_map`'s `level_rim`).
- **0.328.0, the level's outline on Tab, a brighter seen minimap.** The Tab map darkens the level's swimmable water
  on her plane and 8 m round it (`MinimapView.Reach`, from the finite reef), not a rectangle, and frames that outline.
  The minimap brightens what she has seen and lost its north mark (north is always up). Both maps are shown with
  their alpha premultiplied, so faint washes and line edges keep their strength (`minimap_mask`).
- **0.327.0, a line minimap.** The minimap too draws only the rock's outline and hatching in its ring's gold, no
  water or rock filled in, on its light dark shade.
- **0.326.0, a line map on Tab and a shaded minimap.** The Tab map frames the whole level and darkens what of it she
  has not seen, so its edges show; it draws only the rock's outline and hatching, in the minimap ring's gold, with no
  water or rock filled in (`topo_map`'s `lines_only`, `level_box`). The minimap's circle carries a light dark shade
  under its map.
- **0.325.0, softer map edges.** On the minimap and the Tab map the edge of what she has seen fades out over about
  six chart cells (12 m) instead of a narrow band (`topo_map`'s `seen_at`).
- **0.324.0, the Tab map on the pause blur.** The whole-screen map lies on the pause menu's blurred, darkened frame,
  there at once and gone at once (no flood in or out).
- **0.323.0, the minimap over the whole screen, with badges.** Held Tab / Select now shows the minimap's own map
  over the whole screen, everything she has charted and found framed in its middle, the unseen left clear over the
  game (`MinimapView.Full`; the dive chart stays for `--map`). The places on both are TopoMap's badges again
  (`PlaceEmblem`): a disc in the place's colour, ink-rimmed, with a drawn sign (a clam, a shell, a cross for a spring,
  a sun for a light room…); at the minimap's rim each carries a small arrow pointing its way.
- **0.322.0, places at the minimap's rim and the map on Tab.** Every found, unfinished place out of the minimap's
  reach waits at its rim with an arrow pointing its way (dive shafts aside). Holding Tab / Select opens the whole
  level's map again (the binding "Level map (hold)").
- **0.321.0, a rim-lit shell, a capped knockback and no black kelp.** On paper her beam lights a Murkling's shell only
  along its rim, never flooding in across its face as if it were round. No shot throws a creature faster than 16 m/s
  (about 1.8 m), however charged or boosted (`KnockTuning.Fastest`; blasts keep their own shove). The minimal reef grows
  no kelp fronds or coral fans again: they read as black weed all over it.
- **0.320.0, canvas light particles and bubble films.** The overhead canvas draws lumen clouds, magic and ink particles,
  light bombs, and the films of bubble vaults, shop orbs and Bubble Shield. The glyphs use one upload per batch and
  retain their flight and pickup animation. The film uses the same glints, soap bands, and dithered dissolution.
- **0.319.0, a dot for every upgrade.** Before the spring's upgrade bar, a gold dot for every upgrade she has taken;
  the bar shortens from its left to make room.
- **0.318.0, banking shows gold and the upgrade cannot be missed.** What she banks shows gold past her fill on the
  lumens bar the whole time she holds the button, and drains away 0.8 s after she lets go (a hit's red part waits
  0.8 s too). The upgrade popup also opens while she is in a spring with the threshold reached (before, only on a step
  she was banking, so a threshold reached on her last banked bit could be missed), and takes no pick in its first
  0.8 s, so a press already under way cannot choose for her.
- **0.317.0, a white lumens bar that says no.** The bar's fill is always white, whatever her light's colour (no gold
  middle). Pressing to bank at a spring with no more than her own half lumen makes the bar swell a little and ease
  back (`HudView.Refuse`).
- **0.316.0, the lumens bar stays white when she is low.** Below her half lumen the bar no longer turns red.
- **0.315.0, her loss shows on the lumens bar.** When she is hurt, the lumens she lost show red past her fill (her
  lumens drop at once); hits within half a second add to the same red part, which then drains away smoothly
  (`HudView.Hurt`, `lumen_gauge.gdshader` `loss_fill`).
- **0.314.0, a freed murkling's loot is a cloud too.** A freed murkling leaves a burst cloud of particles worth what
  its core was, not a core dot. The particles glow brighter (HDR, blooming) without their soft halo, and no warm patch
  of light lies on the water under a lumen.
- **0.313.0, paper combat canvas preview.** `--canvas-actors` adds Clementine, Murkling shells and cores, shots, trails,
  afterimages and shatter to the overhead canvas. They use the reef height texture for wall occlusion and keep the
  same beam contacts and light sources.
- **0.312.0, native water compositor preview.** `--canvas-water` lights and distorts the open reef's 2D sheets on an
  HDR canvas, with the original beam masks, layered focus and water currents. Legacy opaque models still shade in the
  spatial pass and transparent effects keep their existing draw order.
- **0.311.0, lumens as clouds of particles.** Each lumen is a cloud of the magic particles' "+" and "*", glowing
  steadily on their own; loose clouds lie in patches as before, each worth three times a speck of before. They never
  move of themselves, only with the current or a blast; she gathers a cloud by touching it and its particles are sucked
  into her. A freed creature leaves a cloud worth what its lumen was, bursting out as wide as its shell's shards fly.
  A live murkling's core is unchanged.
- **0.310.0, a murkling's core watches her.** Once a murkling has spotted her its core eases toward her side of its
  shell (a third of the way to the edge), shrinks a little in her light, and a shot knocks it along the shot's way to
  the shell's back edge (0.22 s, eased out) and at once back to the middle (0.45 s, same ease); a shot meanwhile pushes
  it on from where it is, along the new way. Only the core moves: the shell stays (`BlightView.Eye`).
- **0.309.0, native canvas reef preview.** `--canvas-reef` draws the layered reef, continuous cut and illuminated
  shoreline with 2D canvas items. Their height still supplies the actor depth test. The shoreline skips light reads
  outside the outline, reflections and secret-chamber crack.
- **0.308.0, planar sucker and Backwake shells.** A sucker's hooked silhouette keeps its feeding tube anchor and
  pinches smoothly into two daughters. A Backwake is round at rest and stretches into a dithered tear while swimming,
  with its long ink trail drawn in the swim plane. Beam contacts, wake outlines and shatter use the posed silhouettes.
- **0.307.0, planar reef scenery.** Pearl clams, crab deals, pots, relics, mirrors, lightglass and seals use planar
  geometry. Depth keeps the painted surfaces, opening valves, reflected light and moving seals aligned with the reef.
- **0.306.0, planar reef life.** Fish schools and pufferlings use planar geometry with depth for their poses,
  lighting and shadows. Look 8 streams the kelp canopies and coral fans on the reef's parallax layers.
- **0.305.0, planar boss rendering.** Boss rigs, pearls and arena effects use planar surfaces overhead. The same
  poses and shaders still use depth for lighting, shadows and wall occlusion. The Hollow Moon draws indexed ribbons
  for its arms and tentacles and batches the warning marks for its attacks.
- **0.304.0, motes over her plane, and a soft edge on the minimap.** Tiny pale motes on four layers above her
  (`ParallaxMotes`, `water_motes.gdshader`), each nearer layer sliding faster than the reef and its dots larger and
  fainter, so her movement reads in the flat view; they drift slowly and sit under the frame pass's blur and overlay.
  The minimap's edge of what she has seen is a soft curve, not the fog grid's steps.
- **0.303.0, the minimap clear where unseen.** What she has not seen yet is left transparent on the minimap (the game
  shows through), not filled grey as rock (`topo_map.gdshader`'s `fog_clear`); the chart is unchanged.
- **0.302.0, a shorter, finer trail on the minimap.** The minimap draws only the last 24 m of her trail, in dots half
  as big; the full chart still shows all of it.
- **0.301.0, beams thrown off walls read as beams, and the counters stacked.** The rays born at walls keep her own
  beam's crisp edges again (only their last fifth softens) and glow a little brighter than in 0.300.0, still fainter
  than hers and under it. Under the minimap the shells, the light bombs and the danger's marks stand one under another,
  flush with its right edge.
- **0.300.0, softer light thrown off walls.** The rays born where her light meets a wall (a mirror, a bounce, a fork,
  light bent through rock) are fainter in the water, their edges soft and their crossings a soft glow instead of hard
  steps, and none is drawn over her own beam: hers covers them (LIGHT-AND-GRAPH.md, born rays drawn).
- **0.299.0, her beam's edges stay straight in waves, and no light thrown back from a wall she is against.** Her
  beam's light is read where each pixel is, not through the water's waves (topdown_post): her push wave and the wakes
  shifted pieces of its cone sideways and broke its edges. The picture and the other lights still bend with the water.
  A wall (rock or a mirror plate) nearer than 1.5 m throws none of her light back (LIGHT-AND-GRAPH.md §18): up against
  the rock, the thrown cone shone out of her the other way, broken.
- **0.298.0, planar reef landmarks.** Dive funnels, spring emblems and rays, and wall and shop crystals use planar
  meshes overhead. Depth and lighting still follow the surfaces. Each crystal cluster draws its shards together.
- **0.297.0, sepia beyond her light, and the save slots over the ink overlay.** On the minimal reef the darkest
  places keep half of their light (was 8%), so the reef's contours still show there, if barely; the rock (only the
  rock) is a little desaturated, and her beam alone gives it back its full colour where it falls (ART-LOOKS.md, look 8). On the title, Play no longer dives to the jellies floating in the sea: the
  ink overlay of the pause menu and the upgrade popup floods in and the save slots stand over it as cards in a row;
  choosing one (or Back) draws it back the same way, the sea sharp again (TITLE-MENU.md).
- **0.296.0, coloured lumens colour her light.** Loose lumens are white; a creature's lumen is red, green or blue
  (a third each) and shows its colour once it is loot. Every lumen she gathers joins her light's colour for good, in
  her save slot, mixed by worth with her own half lumen of white; her beam, shots, body, glow and the lumen bar follow
  the mix (§8 "Lumen colours and her light's colour").
- **0.295.0, planar pickups and bubbles.** Loose lumens and freed cores batch their glow sprites. Bubble films use a planar cap that keeps their depth fade, iridescence and light response.
- **0.294.0, planar combat effects.** Projectiles, dash afterimages and shatter fragments use planar meshes in
  the overhead paper view. Fast shots and dash afterimages batch their draws. Shatter cuts the visible face
  of the shell into fragments and keeps the original ink, glint and dissolve. The world depth pass still
  clips effects at reef walls. Use `--spatial-effects` to compare with the original effects renderer.
- **0.293.0, flat Murkling silhouettes.** The overhead paper view draws the rammer as a rounded triangle, round shells as discs, and the magnet as a rounded bar that bends into a horseshoe. The triangle tumbles during hops and aims one corner before a dash. The magnet keeps both cores, its paddle motion and the one-second bend. The beam, wake ripples and defeat fragments use the same planar geometry as the visible shell.
- **0.292.0, the shop in a chamber in the rock.** Each depth's shop is a round chamber deep in the rock, reached
  only by a very narrow tunnel (about 2 m) from the sea, a dead end; four crystals of different colours round its
  wall light it (§ Streamed reefs). `--at=shop` finds it on the reef.
- **0.291.0, dropped lumens gathered as loose ones; lumens beat in her beam.** A freed murkling's lumen drifts to
  her within 2.6 m and gives the loose lumen's flash and shine. Any lumen her beam is on beats four times a second (§5).
- **0.290.0, 2D actor drawing.** In the overhead paper view Clementine's bell is rasterized on a small HDR 2D canvas using the same glass shader. Her ribbons and Murkling wake outlines use planar geometry. Round, undeformed Murkling shells use a disc that reconstructs their depth and normals for the original lighting. Their full poses remain available to beam tracing and shattering. Dense particle bursts upload their sprite transforms and colours together. Use `--spatial-actors` for comparison.
- **0.289.0, a touch wakes a murkling; the funnel's count only on the funnel.** Any dormant murkling she touches
  wakes at once, lit or not (before, one she swam into in the dark stayed passive; CORRUPTION.md). An exit funnel's
  "lumens still trapped" shows only while she is on it, within its mouth (§5).
- **0.288.0, a boss arena on every depth, one spring, no amphorae.** Each of Depths 1–10 of the finite reef has its own
  boss arena (`FiniteReef.Arena`): a 15 m clearing joined to the passages, with no seal; its boss comes as she swims in,
  either of them may leave, its pearl is given only when it is freed, and the way down never waits on it (§5, Its boss
  arena). Every level has exactly one light spring, the arrival route's (`SeaRoutes`, now always laid; the streamed
  tiles bring none). A depth has one shop, as before, now checked. No amphorae are placed, the Sunken Ruins' own
  included (only `PlaneOptions.Vases`, off). A secret chamber's slit is a fracture: wide where it meets the rock's
  edge, with a small break in the edge's line there, thinning toward the chamber (LIGHT-AND-GRAPH.md).
- **0.287.0, dormant reef life.** Glass shrimp, mantis shrimp, firefly squid, shy anemone, giant kelp, sunflower
  sponge, night lily, fluorescent coral and healthy pufferlings stay in the code but are no longer placed
  (`PlaneOptions.DormantLife`, off in the game; `FaunaTuning.Dormant`, `FloraTuning.Dormant`). The cuttlefish and the
  sun anemone remain; light rooms of a dormant plant are gone with it, and with the pufferlings the adventure's
  pufferfish Inkwardens (LIGHT-AND-GRAPH.md §19 and §21, DESIGN-TOPDOWN.md).
- **0.286.0, no motes behind her beam.** A coloured beam no longer gives off its colour's motes (ember sparks, frost
  snowflakes and pale cold mist, bloom spores and leaves): they hung in the water 1-2 s after the beam had swept on, an
  afterimage of where it had been, and cost particles every frame (`BeamView.Motes.cs` removed; LIGHT-AND-GRAPH.md §10).
- **0.285.0, a rounded reef, soft layers.** Her plane's rock is cut by the smooth contour (no more straight and 45°
  edges from the lattice), the layers under her blur linearly with depth, so the deepest drawn barely shows, and the sheets over her are only a faint
  veil, softer and fainter the higher they are, instead of the dot screen (ART-LOOKS.md). The shoreline ripples with
  the water an elite murkling's pull bends (CORRUPTION.md).
- **0.284.0, the reef overhead as a screen of dots.** Over the water the sheets above her plane no longer show only
  their edge: each lays a sparse screen of dark ink dots (the occlusion cutout's grain) over everything there, her too,
  so one sheet dims a little and where all of them overlap it is dark, with her still seen through (ART-LOOKS.md).
- **0.283.0, upgrades at the spring and the ink overlay.** Banked lumens no longer buy anything at the well: each time
  they reach the next threshold (4 + 2 × upgrades taken) a popup offers three stat cards there and then, the stat she
  picks is raised at once, and a gold-on-purple bar under the spring's count shows the way to the next. The pause menu
  and the popup stand on one ink overlay: the sea slows to a stop as blur and dark flood in from the edges, the HUD
  sharp over it, the contents with no panel on a radial shadow; the pause menu's drawer and camera close-in are gone.
  The level's name shows only after arriving and under the overlay. (Spec and plan: `docs/superpowers/specs|plans/
  2026-12-14-spring-upgrades-ink-overlay*`.)
- **0.282.0, a continuous 2D reef cut.** The paper canvas draws the current swim-plane cross-section at its exact height throughout dives. The roof paint keeps the underlying depth for water and light effects. The canvas reuses its terrain image while the camera, tiles and roof state are steady. Look 8 skips jobs for decoration it does not draw.
- **0.281.0, no drift to the exits, steady arms and a smoother frame.** The water no longer draws toward the nearest
  way down: the exit current that carried her into a funnel while she held still (`PlaneExitCurrent.cs`), the funnel
  flow that carried other bodies there and the shimmer running in to it (`exit_flow_*`) are removed. The rest of the
  moving water stays (wakes, pressure waves, local currents), cheaper: a wake's path is sampled every 1/16 s (was
  1/32; still every 0.4 m when fast) and looked up in metre cells, so the water's step fell from about 3 ms to 1-2 ms,
  and its refraction map (`WakeField`) is baked on a worker thread and shown a frame later (was 2-4 ms a frame on the
  main thread). Her light's afterimage (`LightMemory`, the reef keeping her beam's colour a moment after it moves) is
  removed: the reef shows only the light on it now. An unlit Murkling that bursts no longer leaves a flat black ball collapsing where it was (it read as a hole in the picture); only the water's inward pull and ring show it, and a lit one still collapses as its ruby shell. Her bell loses its fringe of 140 fine hairs (too small to see), and her oral arms and fibres glow steadily
  (no current, beads or flaring tips). A slow frame now catches up at most 3 sim steps (was 8), so one hitch no longer
  snowballs into the next. The reef's two shaders share one instance-uniform slot for `see_floor` (it flooded the log
  with warnings). A level in play runs at 55-60 fps on the test machine. Loading a new level (the streamed reef and its paper canvas) still costs time while it comes in.
  The paper reef under her plane loses its square edges and shows its depth: every sheet's patch is now cut by the
  reef's smooth contour at its own sheet's depth (the cells proven solid on the worker were drawn whole, standing
  past it as sharp squares; and the sheet's number, sent to the 2D canvas in a vertex colour, was converted to linear
  on the way, so a sheet was cut at another depth's contour and whole patches dropped out as black squares: it rides
  in the UV now). Each sheet down is drawn in sparser dots (thinning evenly to a sixth by 16 m; they paled and were
  gone by 8 m) and every 3.5 m (two sheets) a clear step darker, in five tones, the deepest (14 m on) in the full
  pigment; and the sheets lag further behind her plane as the view moves (`ParallaxDistance` 70, was 110): several
  layers of reef read below her.
  Then the minimal reef was recoloured from the debug view of its layers: flat colour (no flecks, no paper tooth),
  her plane's rock a muted green and the layers under it running from a sea green through teal to a deep blue 18 m
  down, the open deep past them darker still, all drained toward grey by the corruption (`reef_layer_colour`; the dot
  density and five tones above give way to it). Her beam and shots are plain white by default
  (`HerColor.DefaultWeaponTint`; the F1 menu's picker sets another colour, its Automatic the spectrum's), and on the
  reef her beam brightens what it lights and tints it with its colour, the layers seen through it (the wash of lit
  pigment toward the bare paper is gone). The screen shake is toned down and capped: a jolt is 0.6 of what it asks,
  at most 0.3 (a 0.09 m sway), and hits in a row only top it up to the cap; her lean from shoves no longer piles up.
  The paper reef now also draws as many sheets over her plane as under it (18 m, `PaperSeaCanvas`): over her plane's
  own rock each in its colour, a step lighter a sheet up to a pale sage (`REEF_PEAK`), with the parallax nearer the eye;
  past her plane's rock, over the water (darker there, under the rock), only each sheet's faint edge (40%), so the run
  of the rock overhead and its tunnels show (`paper_sea_layer_above`, her plane's sheet drawn as their mask). The view's tilt-shift band became a radial blur
  vignette of the same strength, sharp in a round middle. The minimap has a gold ring (her light's, as the lumen bar's
  gold) 2 px clear of it, and the gold tier line under the lumen bar is gone.
- **0.280.0, underwater paper parallax.** In the overhead view submerged reef sheets scroll in a 2D canvas. The swim-plane rim remains fixed to collision. Reduced motion keeps all sheets aligned.
- **0.279.0, cached paper layers.** Each streamed sheet records its solid pigment and open water in a 2D mask. The rounded edges and secret chamber covers still sample the live reef field.
- **0.278.0, a shell lit only where her beam lands.** A ruby murkling's rim line brightens only where one of her
  traced rays lands at it and is a faint trace elsewhere: a prime's top and bottom, past where her beam stopped at its
  near side, no longer glow.
- **0.277.0, no stall when a creature breaks.** A body's pieces are cut on a worker thread (they took a third of a
  second to a second in the frame it fell, a prime's most), from fewer triangles (at most about 4000, 120 pieces), the
  shell flying apart a frame later; and only a body one of her beams can reach is laid out for the beam's light
  (DrawnBodies), the rest cost nothing.
- **0.276.0, the paper reef's rounded edge.** On the paper look the rock's sections are cut by the reef's field read
  smooth across (Catmull-Rom, as the shoreline her beam stops at), so its edge lies on that rounded line instead of
  the lattice's straight facets and corners. A light room's faint ring on the floor between its plants is gone.
- **0.275.0, her light runs right up to a creature's shell.** Her beam's rays in the view stop on a creature's body as
  drawn, not on the round body the sim uses (`DrawnBodies` under the reef's roof, a grid of each body's posed triangles
  seen from above, traced through by `ReefBeamField`; `BeamShadow.Lay` in the open sea; `BlightView.BodyOf`), so the
  light falls onto its shell and runs along its edges (a comma's hollow, a tetrahedron's corner) with no dark gap, and
  its shadow is its own shape. The sim's light (what is lit, what stops it) is unchanged. A shatter throws grit with its
  pieces: a couple of tiny flakes per piece off its cracks, each flying on its own.
- **0.274.0, a prime's pieces surface.** A freed prime breaks into three murklings (was five, flung out) in a triangle
  inside its outline, each surfacing a moment after the burst, one after another, out of a ripple in the water and
  growing to its size (eased out). They are made whatever the light (before, on roof-lit levels a prime freed in her
  light left none).
- **0.273.0, creatures break as they are shaped.** A freed creature's shatter is cut from its own body as it was
  posed when it fell (a magnet Murkling's horseshoe or straight tube, a prime's sphere, a Lashjaw's head), not from a
  round outline: small rounded chips about 25 cm across, shaded smooth, each piece flying off as before. A Murkling's
  shell breaks so instead of swelling; other creatures are found by the nearest body in `BlightView` (`BodyAt`), the
  round shards left for one not found. A ruby Murkling's lit outline is drawn only on the side toward her (it glowed
  on its far flank, as if lit from inside).
- **0.272.0, layered paper reef.** Streamed rock is drawn in flat sections on the paper branch. Collision, chart discovery and the animated swim-plane cut use the original density field. Title cards, the chart and pause drawers carry the sheet texture.
- **0.271.0, one Murkling defeat effect and reward.** A Murkling's shell swells and bursts around its original core.
  Other creatures use the Voronoi shatter. Collecting a Murkling core fills up to her lumen carry and leaves any
  remainder in place.
- **0.270.0, the minimal reef on paper.** `--look=8` now draws the scene on watercolour paper: the sheet sea-green
  drained to grey with the menace, a cold-pressed tooth over everything, the rock one pigment laid on as granulated dots
  that end crisp at her plane and thin out only with depth below it (no hatching or shoreline, only the smooth contour
  and her beam's wavy glow on it), plants and fish stamped in
  their own hues, a dark mask over it all with the lights as smooth cutouts, and every light washing the pigment
  paler (docs/ART-LOOKS.md).
- **0.269.0, defeated creatures shatter.** A creature freed by her light now breaks into Voronoi shards of glossy ink,
  hairlines of light along their cracks, lit by the lumen freed at its middle, that fly apart, tumble, cool to ash and
  dither away within 1.2 s (`ShatterView`). That lumen is the one to gather: every freed creature now leaves exactly
  one, still, at its middle (no more chance of none, no fling).
- **0.268.0, a minimal reef to compare.** `--look=8` draws the reef as plainly as it can be, the game otherwise
  unchanged (its generation, boundaries, crystals, places and light as they are): all the rock one colour, a cool slate
  draining to ash with the depth's menace, its depth told only by a smooth gradient into the deep; the cut through the
  rock at her plane hatched along its edge with a fine-liner, as the old cutout's cap was; no decoration (habitat
  things, coral, plants, kelp); the ink look's paper grain over the picture; the darkest depths a little less dark
  where unlit, so the rock's contours are almost seen (docs/ART-LOOKS.md, look 8).
- **0.267.0, the reef's clam stands in sight, and explosions boom and hits splat.** A reef depth's pearl clam no
  longer lies in an alcove carved into the rock, under its roof and her plane's rock cap where it could not be seen or
  found: it stands in her water against a wall, nearly touching the rock, on a shelf of rock beneath it
  (`FiniteReef.SetPlaces`; the sky openings cut later keep off its wall and shelf). `--at=reef-clam` now starts her
  in front of it instead of six metres west (often inside the rock behind the old alcove). Every explosion (ink
  bombs, creatures of ink bursting, Blightroots, Thumpsquirts, a boss's ink sac, geysers, the Pistol Shrimp's bang and
  light bombs) plays one new sound, `rocket.wav`, louder the bigger and nearer, in place of the ink bomb's splat and
  the light bomb's snap. A creature struck by her light plays `wet_splat.wav` in place of the kick, a crystal
  shattering `glass_shatter.mp3`, a lumen gathered `lumen_shine.mp3`, and a mob waking an underwater cry
  (`mob_wake.ogg`, on the new `MurklingWoke` event and on `MobNoticed`).
- **0.266.0, a deep reef runs about four times faster.** Measured on a Depth 10 reef with `--dbg-perf` (no vsync):
  13 to ~51 frames a second in the editor's Debug build, ~55-60 built for release, with nothing in the picture
  changed. Her beam set its shadow as a global shader texture
  each frame, and the currents their flow texture: setting a global texture, even the same one, has Godot rebuild
  every material that reads one (~8 ms a frame and much of the GPU's time); both are now set only when the texture is
  new. The reef's crystals keep their light (`ReefDarkness`): its rays over the rock are worked out once, and a
  creature near one only re-lights the cells its body shadows (~12 ms). The water's wakes ask the costly line test
  only of the strongest stroke reaching a point (`WaterMotion.FlowAt`), and skip strokes that pass well clear.
  Her light's afterimage (`LightMemory`) finds what her beam reaches with one fan of rays across its cone
  (`PlaneWorld.SightReach`, the line-of-sight rule along a ray) instead of a sight line to every cell, visits only the
  cone's box, and keeps what charge stones lit for good as a floor set once instead of relighting it every frame.
  (A level also ran slower the slower it ran: the sim catches up in fixed steps.)
- **0.265.0, dormant bombs.** Light bombs now also lie on each reef level, dormant: a purple X that waits until any
  light touches it, then ticks and bursts like one she dropped. The higher the Menace, the more of them (2 to 7).
  (`--at=dormant-bomb` starts a capture 4 m south of one.)
- **0.264.0, the reef's second clam has no guard.** A reef level's luck-rolled second pearl clam was the open sea's
  guarded clam, which stays shut in her light until its guard Murkling is freed (and for good if that guard never
  spawns); it is now a plain pearl clam that opens in her light. (`--at=reef-clam` starts a capture beside a reef
  level's own clam.)
- **0.263.0, lumens only from loose light and creatures; lumen carry; crystal vaults; a pearl clam on every level.**
  No place gives lumens any more: a light room drops no specks, a cleared den no orb, and standing in a light source
  no longer charges her. A new stat, lumen carry, caps the lumens she holds: 2, and half a lumen more a level bought at
  the well (it replaces max light); full, she gathers no more till she spends or banks some, and the light bar is full
  at her carry. A secret chamber's walls hold six crystals, dark till it opens; its shell cache is smaller (4–8). Its
  seal breaks open for good, a round mouth, when she dashes through it or a light bomb bursts at it. Every reef depth
  but the boss's holds a clam with a pearl (its carved alcove's), and now and then, likelier with luck, a guarded
  second.
- **0.262.0, luck in the crystals, a vault on every level.** Each whole point of luck shifts the shells a crystal
  leaves up one (0 to 5, then 1 to 6, 2 to 7…). Every depth now holds a secret chamber, and a school of fish in her
  light points only at the nearest one she has not found, at its crack, until she is inside. The dash through a
  chamber's crack forgives a little off its axis, and the reef's soft edge no longer pops her into one unfound. (The
  game still places no reef fish, since 0.233.0, so no schools appear yet.)
- **0.261.0, quiet shops and a straight dive in.** A shop's pearls and deals no longer call her from off the screen.
  Diving in from the title she stays head down the whole way and rights herself only as she lands (until now she
  turned upright after a second of sinking).
- **0.260.0, the well in the way less.** The well opens before a new dive only when her bank buys something (so a
  first run goes straight in), with its Dive button in focus. X on a controller dives from any title menu: from the
  well at once, elsewhere as Dive on her card does.
- **0.259.0, threat colours and the golden-ratio Menace.** Each Murkling is rated once as it buds by the share of her
  light a fight to the end would cost her (§6 "Threat ratings"): green easy, red normal, burgundy-purple hard, on its
  core and outline. Harder ones wake sooner under her beam (2, 1.2, 0.5 s) and leave more light (× 1, φ, φ²). The
  Menace is now × φ every four depths on Murklings' hits and meters, and × √ that on their numbers. The light bar no
  longer rescales: it is full at 2 lumens (and stays full above).
- **0.258.0, the well's count and a gold-and-white bar.** Over each found light spring, "2.35 lumens banked" (her
  jelly's bank, counting up while she banks, in the funnel label's style). The light bar drops purple: her lumens fill
  it white, the middle half lumen stays in her gold, and below half a lumen the fill turns red. The Sea-pedia's spring
  entry no longer says it heals (it has not since 0.256.0).
- **0.257.0, a scarcer, dearer well.** A whole run's loose lumens are now worth 1.5 lumens together: 3 + depth lone
  lumens a level (4 on Depth 1, 13 on Depth 10), each ≈0.018 and at least 16 m from the next, instead of 50 and more in
  clusters. The well's prices rise: a starter pearl 2 lumens, a stat level 3, 5, 7, 9, 11, so upgrades come every few
  runs.
- **0.256.0, the lumen bank.** Light springs (the gonad well) heal no more: there she holds F / Y and her lumens pour
  into her jelly's bank as a swarm of moths off her bell, down to half a lumen, the amount floating up as she lets go.
  Before each new dive the well (a card after Dive) spends the bank on a random starter pearl or on stat levels for
  good, shown as pips with their real numbers. Shops sell no healing. The death screen shows the lumens lost.
  Each level lays out a fixed set of loose lumens as she lands, kept for the whole level; the
  exit funnel shows how many are still trapped, and gathering all of them pays shells on the next level.
  `--dbg-bank` steers her into the nearest spring and banks from 1 s to 3 s.
- **0.255.0, crystals shatter.** Any harm shatters a glowing crystal (a charge stone): a shot, hers or a creature's,
  within 0.7 m of it, or a blast reaching it. Its light goes out, its shards tumble out in its colour, and it leaves 0
  to 5 shells, each count as likely. `--dbg-crystal` fires her gun at the nearest one.
- **0.254.0, corrupted lumens.** The creatures' throws (every `MurkShot` but the Hollow Moon's) are drawn as red
  lumens as big as the throw, over her beam; inside her main beam a throw's heart shows the beam's colour negated
  (blue in her gold), so it reads through the light. When one goes it bursts like her shot, in its red and sized to
  it (CORRUPTION: A prime's attack). `--dbg-throw` also sends a slow throw up her beam at her.
- **0.253.0, the funnel sinks into the dark.** An exit funnel now darkens toward its centre, black at its throat, with
  the destination's colour on its rim (`dive_funnel.gdshader`); the light in its throat is gone (`HoleView`'s throat
  `OmniLight3D` and `ReefDarkness`'s glow stamp), and the open water's shading over it darkens deeper (to 80%).
- **0.252.0, blast pressure falls off.** A blast shoves twice its knock right by it, falling off steeply to a nudge at
  its edge (`PressureShove`, light bombs and grenades). Ripples in the water lose their push as they spread (a fifth
  left at their reach), drawn the same, and a blast's ring now shows on open water as a faint blurred band in the exit
  funnels' tint (topdown_post's `blast_ring`).
- **0.251.0, Murkling habitats.** Murklings no longer appear at random. Each kind has a home: a brood of regular ones
  that wakes together (and is the only place new ones bud), a lesser one grazing on each lumen bed and splitting as it
  drinks, a big one holding each wide chamber and drawing the lumens to it, Backwakes in long channels, a Teleporter in
  the darkest place that only comes back in the dark, and clear water round a light spring (or her start) with none.

- **0.250.0, bombs go off when hit.** A light bomb bursts at once when a shot meets it (hers, once she has moved off it,
  or a creature's) or any blast reaches it, so one bomb sets off the others near it.

- **0.249.0, the launcher throws light bombs.** The Grenade Launcher's rounds now look like her light bombs (violet,
  the small X), with the grenade's own trail, glow and burst. A light bomb's heart now covers what lies behind it
  instead of adding light to it, so its violet and X read even inside her beam (a lumen still adds its light).
- **0.248.0, bombs bite back.** A light bomb's burst now hurts Clementine too if she is in it (20 HP at its middle, 35%
  at its 4.5 m edge) and throws her clear; its X turns black, not violet, on each pulse.
- **0.247.0, light bombs.** She starts each dive with 3 light bombs and drops one with G / LB: a violet lumen twice the
  size with a small X, pulsing faster and faster (each pulse a lumen's gold-white, the X violet) until it bursts 3 s
  later as her blasts do, hurting all round it out to 4.5 m. A shop's third stand sells 2 for 12 shells; they fly to
  the new counter right of her shells.
- **0.246.0, one number a volley; funnels you can see.** Hits landing on one spot within 0.3 s (a spread's pellets)
  add up in one floating number, which pops again as each lands. The exit funnels are shaded (the spiral's crests lit
  and shadowed, the water darkening to the throat) so they show over the open water, and the whole 6 m funnel is now
  the way down (it was the middle 2 m).
- **0.245.0, sand-fine grain, no lantern shoal, no blast bubbles.** The reef's paper grain is now a dense, even grain
  as fine as sand (no blotches or fibres), so it softens the reef instead of lying on it as noise. The lantern shoal
  (small dark fish with blue photophores, in the kelp forest and the alien wreckage) is gone from the game. Blasts draw
  no bubble any more (neither the hot-air lens nor the fizz): only their flash and their pressure rings.
- **0.244.0, the reef drawn on paper.** The reef's floor and walls now lie under a paper's grain fixed to the world,
  its pits darker in her light and faintly pale in the dark; creatures and Clementine stay clean. The reef's boundary
  line out of her light is now barely visible.
- **0.243.0, her light is the dive's.** The 1% stronger glow per lumen (and the brighter beam) counts only what she
  has gathered this dive: her energy is no longer kept on the jelly, so every new dive starts from 0.
- **0.242.0, a hit you can feel.** Her shot landing on a creature now reads on the creature itself, and is over in
  about 0.15 s: a small white-hot spark where it went in (`CombatView.Spark`), the creature flashing in her light even
  when it is hidden in the dark (her light touched it, so a murkling's shell shows for that flash: `BlightView.Hit`), and
  its shell pressed in along the shot and springing back. The damage numbers stay. Gone: the grey steam and hot-air
  ripple of a hit (her shots are light only), the line left in its jelly and the neon spray back toward her. A
  Murkling no longer pulses rings while her light rouses it (its gold outline stays): it throws out three red rings only
  as it turns alert.
- **0.241.0, her shots leave no hot air.** Her shots are light only: they no longer stir the water behind them, so
  they leave no wake of shimmering hot air (`TrackWaterWakes` skips them; the creatures' shots still leave theirs).
- **0.240.0, underwater blasts.** Her grenades and her cavitation burst as an underwater blast
  (docs/superpowers/specs/2026-12-10-underwater-blast-design.md): a flash of warm white light (a real light,
  LIGHT-AND-GRAPH §1: it reveals creatures, at most 4 at once), a bubble of hot air that swells in 0.09 s, holds
  trembling and is crushed by the water at 0.2 to 0.26 s (topdown_post's blasts: a lens over it and a shimmering film),
  the light cut with it, then a rebound ring and a fizz of bubbles; a pressure ring runs 4.5 × its radius (at most
  18 m). (0.252.0) Every outward ripple loses its energy as it runs, a fifth of its push left at its reach
  (`WaterRipple.Damping`), and a blast's ring carries a faint blurred band in the funnels' tint so it shows on open
  water. The Starburst's burst and a small creature's get the bubble alone; the corruption's bigger blasts the bubble,
  the pop and the ring, no light. At most 8 bubbles at once (`BlastView`). Reduced motion keeps the old plain ring.
  (Since 0.245.0 no bubble is drawn, neither the lens nor the fizz: a blast is its flash and its rings.)
  `--dbg-blast`: her beam off and a blast every two seconds beside the nearest murkling or rock.
- **0.239.0, the view leans with a shove.** Each time she is pushed, by her own shot's recoil or by a hit's knock, the
  camera eases a little the way she went and back (`PlaneBody.Pushed`, `CameraRig.Lurch`: a critically damped spring,
  the kick's size by the shove's speed to the power 0.6, at most 1.2 m; about 0.8 m for a 9 m/s knock, a few
  centimetres for a plain shot). Off with camera shake or reduced motion.
- **0.238.0, every lumen with a core's grain.** A lumen (loose or dropped) and a murkling whose shell is unseen are
  drawn with the dithered heart and wide spill of a dormant core inside its shell, not the smaller smooth dot
  (`LightMote.LumenClip`: a clip past the mote's edge picks that look in `light_mote` and cuts nothing).
- **0.237.0, no hit pause; every lumen alike.** No hit freezes the picture any more, hers or a creature's (the hold
  of 0.194.0 and 0.219.0 is gone). Every lumen looks like a dormant murkling's gold core, always: the loose ones no
  longer grow with their worth, and a freed murkling's dropped core is one gold mote (never red, one for a magnet's two
  poles) shining gold on the reef (`SpeckView`, `CoreView`, `ReefDarkness`).
- **0.236.0, no reef line under the spindle.** Where her beam's contact lights a wall, the reef's thin outline fades
  out under it (`reef_plane_line`), coming back only where the spindle tapers away.
- **0.235.0, her light's grids cost less (frame rate).** The look is unchanged; only the work behind it is cut.
  The afterimage (`LightMemory`) ages and writes only the cells still showing light, not the whole level's grid, and
  tests the line of sight to a cell under her beam only where the beam would change it (15 ms to 2–4 ms a frame). The
  reef's light under a roof (`ReefDarkness`) clears and packs only each row's span of cells that is lit now or was last
  time (1.7 ms to 0.3 ms); `LineOfSight` checks the weak rocks with a plain loop (no garbage). In a calm scene the
  frame rate went from 25 to 53. `--dbg-perf` now lists the afterimage as "light memory".
- **0.234.0, her beam lights a murkling's near rim.** A murkling's shell as seen now stops her light (`GatherBodies`,
  0.85 of a body being where the rays stop, so the shell's edge), and the beam ends there instead of halfway in. The
  beam field (`ReefBeamField`) takes a ray stopped by a body as a contact, as it does the reef's walls, so the shell
  catches the beam as the reef does: the rim facing each beam takes its tapered contact (the spindle), moving with the
  shell and the beam each frame, and the side away from her none (`murkling_ruby`). A faceted shell is taken as a
  circle 0.8 of its reach, an elite's horseshoe as its whole circle.
- **0.233.0, a bare floor under her plane.** For the frame rate, no decoration is drawn below the swim level: no
  coral, sponge or grass on the rock (`LevelView`), no kelp beds (`KelpView`) or abyss kelp (`AbyssView`), and the
  game places no reef fish, anemones with clownfish or flounders (`PlaneOptions.ReefFish` off). Each habitat's
  signature things (`BiomePropView`) stay, as do the plants and animals that answer her light (`FloraView`,
  `FaunaView`) and fish a boss frees.
- **0.232.0, burst shells and moving water.** Defeated Murkling shells swell and dissolve, throwing ruby and gold streaks
  from their cores. A pressure wave spreads along the shell's outline. The cores hold their pose as collectible lumens.
  Swimmers' wakes, pressure waves and local currents move nearby bodies and loose objects. Water drag acts faster on
  smaller bodies, and rock shields bodies from flow on the other side.
- **0.231.0, solid bodies; no map key.** Clementine and the murklings no longer pass through each other: each
  murkling's body is its visible shell (a faceted shell's 0.8 of its reach), and after every step overlapping bodies
  are pushed apart, the smaller further, never into rock (`PlaneBodies.cs`, `BodyTests`). Murklings bump each other the
  same way without harm. A murkling touches her (clings, rams, hurts) where its shell meets her; a clinging one circles
  just outside her. The minimap has no "Tab · chart" hint and no longer opens into the whole level's map: the Tab /
  Select binding is gone (the whole map stays for review, `--map`).
- **0.230.0, title-menu lighting.** The title shares Clementine's gameplay beam and unmodified shot. The letter
  silhouettes cast shadows and catch the beam in tapered highlights. Selecting an item fires into it and starts the
  Murkling wake rings before the word dissolves and the menu transitions.
- **0.229.0, gold wake outline.** While Clementine's light wakes a Murkling, its outline is gold all the way round its
  visible silhouette. The faceted shell's outline and rings are traced from its corners on the screen, so no edge is
  left out (its bevels missed the edges turned away from the camera).
- **0.228.0, true bounced light, whole gonads.** A ray of her light that bounces off or bends through rock or an optic
  wall is drawn as her beam is (the same colour, falloff and look), not with the passage shading that turned it into a
  violet cone with a pale wedge where it began. Her bell's four gonads are whole on the title and the loading screens
  (they showed her health there, as a gauge, since those worlds are not adventures).
- **0.227.0, light tiers.** The lumens Clementine gathers in a dive raise her light through six tiers (at 1, 2.5, 4.5,
  7, 10 and 14 lumens): each reaches her glow 8% further, her beam 6% further and 1.5° wider, and her shots' neon tails
  15% longer. Spending never lowers a tier; a new dive starts at none. A ring of her light marks each tier, and a thin
  gold line with six pips under the lumen bar shows the way to the next. Debug: `--light-tier=N`.
- **0.226.0, Murkling warning rings.** Two seconds of Clementine's light wake a Murkling, with gold rings pulsing
  throughout. Shells and their hit area are 50% larger at the same combat strength.
- **0.225.0, one size.** Clementine no longer grows or shrinks with her lumens, and the camera no longer zooms with
  them. The growth code stays in, switched off (`PlaneOptions.LumenSize`).
- **0.224.0, steady camera in fights.** The camera no longer zooms in or out while Clementine fights: it follows her
  size only once she has gone 3 s without shooting, hitting or being hurt, and then drifts there gently.
- **0.223.0, homing arcs.** A homing shot bends at most 60° off the way it was fired, so its trail is a clean arc
  of that size at most, the same at any shot speed. A homing volley spreads across nearby creatures instead of every
  shot taking the nearest.
- **0.222.0, light-painted shots.** Her shot is a single glowing particle with a short neon afterimage that fades
  in about a fifth of a second (shot size, colour and pearls still change it). A hit leaves a bright straight line in
  the creature where the shot went in, sprays neon streaks back toward her in a narrow fan and flashes briefly.
  Harder hits push creatures further.
- **0.221.0, Murkling wake-up and division.** Ambient light reveals dormant Murklings. Clementine's light can
  trigger them. Teleporters pause after materializing, and suckers grow and divide by drinking her light.
- **0.220.0, softer shadows and mixed light.** Roof shadows feather into open water. Beam and point lights blend
  by their intensity. The beam reveals enemies without harming them. Magnet waves and dive spirals use clear refraction.
- **0.219.0, stronger hit feedback and closer framing.** Damage dealt holds the impact frame for 0.16 s. Lumen batches hold at most six specks. The camera follows 40% closer.
- **0.218.0, calmer crystals, one beam, steady decoration.** Crystals light the reef at a third of the strength. Her beam split by multishot pearls reads as one continuous fan, with no seams or gaps between its rays. The reef's decoration no longer pops in while a level loads or after a dive.
- **0.217.0, welding shots.** Her shots are a white-hot tip with a sharp flare, a hair-thin trail that fades fast, and welding sparks and fizzing bubbles thrown off as they fly. Pearls, shot size and light colour still change them.
- **0.216.0, smoother reef lighting.** Each lit stretch of reef tapers at both ends where the beam meets it. Crystal light feathers over the rounded shoreline.
- **0.215.0, coloured crystal light.** The reef a crystal lights under a roof takes the crystal's colour.
- **0.214.0, clearer lumens.** Idle specks are gone from the water. Floating lumens appear as steady dots that light a little of the reef around them.
- **0.213.0, plankton clouds and light tint.** Plankton drift in grained clouds. The F1 picker tints the beam and shots together.
- **0.212.0, warm beam.** The whole cone reads in open water. Its shadows and wall contact sweep smoothly over the reef.
- **0.211.0, secret chambers.** Faint cracks in the reef walls lead to hidden shell caches that can be reached with a dash.
- **0.210.0, flashlight on the reef.** The beam leaves a tapered patch of light and a soft glow where it meets a wall.
- **0.209.0, roofed reefs.** The camera looks straight down again. Seeded openings keep pockets of the reef bright, and
  light reveals almost-black water under the rock.
- **0.208.0, the Hollow Moon.** A dark jelly with four phases replaces the final boss on Depth 11.
- **0.207.0, damage numbers:** the damage her light deals to creatures and bosses floats up as a number: shots,
  bursts and snaps at once, her steady burn gathered every 0.4 s. A fixed size on the screen whatever the camera's zoom
  or tilt, pale warm gold in a slim face, outlined to read (Corruption, "Damage numbers"). Hits on her still show none.
  (Since 0.246.0 hits landing on one spot within 0.3 s, a spread's pellets, add up in one number that pops again.)
- **0.206.0, unused code removed:** nothing in play changes. Gone are files nothing used (the folk's chibi
  portraits, `BossIntroArt` and `FolkPortrait`, which broke the no-faces rule; old creature meshes, `LineFx`,
  `InkStains`, `WovenFish`, the old `Loot` model; five unloaded shaders), the woven-reef look prototype (`--woven`,
  which only ever reached the template levels), the freeze, burn, poison, slow and charm chances on her shots
  (no pearl gave them; Giant Squid Eye's crit stays) and about 60 members nothing called. A save made partway
  through a level in 0.205.0 restarts that level once.
- **0.205.0, one silhouette a habitat:** each habitat's signature thing is drawn, and fills it: the Kelp Forest's
  kelp rising from the floor almost everywhere to a canopy just under her plane, the Treasure Shoals' glinting coins
  heaped along the reef's edges, Lost Atlantis's columns and the Abyss's chimneys standing up out of the deep, the
  Spore Grottos' tall spore stalks, the Shipwreck's whole hulls, the Sunlit Reef's coral fans (Biomes, `BiomePropView`).
- **0.204.0, beam cost, lit pickups, no vaults, the bar, the minimap:** her beam costs lumens only while it lights a
  creature of the ink; shells and pearls take on a purple outline in her light; no bubble vaults; the light bar is her
  next size step in purple with her lumens filling it white, and no number under it (§5, The HUD); the minimap no longer
  stays hidden after a death (dying set the HUD's dive flag, and a new run never cleared it).
- **0.203.0, Murkling awareness:** shells show only in light. Dormant Murklings pass for lumens, aware ones hold
  still, and triggered ones attack with red cores. Regular enemies have double health, and Murkling defeats shed no particles.
- **0.202.0, the water draws toward the way down:** a faint shimmer runs to the nearest open funnel, stronger
  near it, and drifts her slowly toward it while she holds completely still (§4).
- **0.201.0, layers read apart, murklings in her light:** water is always mid-dark, rock always darker, the layers
  below her muted (§5, What is drawn), at every depth; in her light a murkling's outline kindles in its own colour,
  as the reef's line does (CORRUPTION.md, Shell lighting).
- **0.196.0, no low-health veil:** the screen's edges no longer darken as her health drains (`LowHealthVeil` and
  `low_health.gdshader` removed); a hit's red edge glow stays.
- **0.195.0, camera, HUD and the reef's walls:** the camera tilts further (56°) with a stronger tilt-shift and draws
  back only every 0.5 lumens; the light bar has no dark track; shells sit under the minimap and the level's depth and
  habitat stay bottom left; rock over her plane is half-faded again as in the crossover branch, cut away whole where it
  hangs over her water, and the walls are cut 8 m over her plane (was 16 m).
- **0.194.0, calls, hits and the reef's line:** a pearl's call is a warm light at the screen's edge on its side
  (stronger the nearer, none while it is on the screen) instead of the hot-air ripple; each hit she takes freezes the
  picture for a split second; the water has no grain (no film grain, and the rock over her plane is gone 1.5 m up
  rather than half kept); the reef's boundary line is plain only close to her, so her light is what makes it stand out.
  A reef prototype, off by default (`--reef=crossover`, §4): the crossover's noise rock with the seeded plan cut into it.
- **0.193.0, HUD and camera:** the light bar is slimmer and its fill grows and shrinks from the screen's middle, the
  active pearl's cost hatched there; the place emblems no longer show on the screen (the minimap keeps them); the
  camera tilts further (64°, was 72°); her death's silhouette is hers alone again (the dive-in's render layer, 0.187.0,
  had shared `DeathVeil`'s, so the whole reef lit up in it).
- **0.192.0, seeded habitats:** every dive starts in Sunlit Reef and draws four more habitats from the catalog
  (`data/biomes.json`, `BiomeLayout`), blended where they meet, with optional landmarks her beam wakes; the round
  minimap names the habitat under the level's title (§4, BIOMES.md; merged from the `seeded-reef` branch).
- **0.187.0, diving in:** starting a run from the title (new or saved) no longer cuts to a loading screen: she
  settles centre screen with the game's camera and dives on while the game builds itself between frames, the reef
  rising round her as she lands and the HUD sliding in after (TITLE-MENU.md §5, "Starting a run").
- **0.186.0, finite seeded reefs:** new runs dive through a finite reef built from the dive seed (`FiniteReef`,
  §4): chambers and passages behind an outer wall, several marked shafts down from each depth, a three-dimensional
  biome field, the Bedrock Leviathan's arena at Depth 11 (merged from the `seeded-reef` branch).
- **0.181.0, reef framing and lumen schools:** fewer bubble sites are active as Clementine grows and the camera pulls back.
  Reef tiles are requested for upcoming growth and tilt, and the loading cover stays until the visible terrain is
  ready. Lumen pickups cluster in seeded schools and keep a readable screen size. The camera defaults to 72°
  and tilts faster with either control.
- **0.180.0, firing crosshair:** Clementine's four-gonad crosshair grows into a flower as projectile counts per volley
  cross 3, 6, 10, and 20. It swells and settles on each volley for both mouse and controller.
- **0.179.0, magnet murklings:** they swim with alternating paddle strokes along the tube's ends. Each stroke
  pushes against the water and turns the body through its offset from the center. The tube and horseshoe morph
  into each other over one second with a small overshoot. The horseshoe holds station while it pulls.
- **0.178.0, growth from lumens:** Clementine starts with 0.5 lumens. Each whole increment of 0.2 changes her size
  and the camera matches it. The HUD shows the rest in purple. Murkling corruption and damage scale with their
  size relative to Clementine, and their shells grow with Menace.
- **0.177.0, tetrahedron murklings:** regular murklings roll through short slingshot hops with a pause between them.
  Their longer, faster attack dashes keep the shell steady and carry full speed to the end. The corner aimed at
  Clementine flashes before the launch. Both distances scale with the shell's edge length.
- **0.176.0, bubble vaults and murkling cores:** a dash pops vaults within reach. Near her plane the vaults are
  nearly the same size, with smaller, fainter bubbles rising from below. Murklings keep their shell size when hit.
  Their cores grow as they take damage and fill the shell on defeat. Larger murklings hit harder and leave more
  light in their cores, and larger elites pull harder and from farther away.
- **0.173.0, elite murkling:** the horseshoe has a rounded back, long parallel arms and flat poles.
- **0.172.0, murkling silhouettes:** lesser murklings curl into thick commas with blunt hooks. Regular murklings
  are rounded triangles that turn a corner into their charge. Elite murklings straighten at rest and curl into
  a two-cored horseshoe to pull, sending waves from the opening that faces Clementine.
- **0.169.0, vaults gone above:** a bubble vault is no longer shown above her reach: rising past it, it dithers away
  quickly in a breath of hot air and starts anew below. Her light reaches only bubbles within her reach, and fills
  any of them, full or empty (§5 "Bubble vaults").
- **0.167.0, lumens as loot:** a freed mob leaves only lumens (its specks; murklings their core too): no shells from
  any creature, Lucky Sea Glass's extra shells per foe included. Healing orbs are gone: wherever one could lie (a
  prime, a den's payout, a pot, a bubble vault) it is an orb's worth of lumens (0.12) spilled as specks.
- **0.166.0, the elite pull:** an elite murkling swims to her till she is within 12 m of its body, then stops and
  draws her in faster than she swims anywhere in that reach (only a dash breaks it); its hot-air current runs on into
  its body and its outline wiggles and frays in a dither while it pulls.
- **0.164.0, focus and calls:** bubble vaults out of her reach are drawn out of focus; a murkling's ripple rings as it
  wakes grow twice as far (to 1.5× its size); only the nearest pearl calls, once every 2 s, with fewer sparks.
- **0.161.0, vaults in open water:** bubble vaults lie anywhere in open water on the Poisson disk points (no longer
  against rock), bubble-free patches by noise stay empty, and one that rose out of sight starts anew 6–18 m away,
  never in the same spot (§5 "Bubble vaults").
- **0.160.0, rising vaults:** every bubble vault rises along its rock from under her plane past it and on out of
  sight, open to her shots only for about 10 s as it passes her plane; more of them (4 m apart), and only those that
  hold something glow in her light (§5 "Bubble vaults").
- **0.159.0, lumens:** her one resource (§8 "Lumens", `PlaneLumens.cs`): health, glow, beam, shots and active pearls
  all paid from it, 1 lumen (150 HP) to start; specks past her max, light sources and springs up to it; charge stones
  always glow and the trio is gone; active pearls cost 0.15 a use and no longer recharge; Whale Song removed; growth at
  springs dormant; the HUD is one lumens bar (§11): the bell, the health beads, the pearl's charge and the lumens line
  are gone. Specks are smaller and more of them.
- **Her death** (`DeathVeil`, DIVE §2): the screen fades to black behind her centred silhouette. The summary
  fades in after the silhouette has fully dissolved (0.171.0).
- **0.156.0, one mode:** removed the dive's havens (and the hand-drawn map loader, `HandLayout`, Lantern Bay's
  `data/maps/haven.json`), leak caves, curse dens, the Tide Fan's requests and the folk's chains, experience and skill
  points (the pause menu's Level up tab, the HUD's old bell gauge), the dive chart tab, the minimap view (`MinimapView`),
  the ash, the folk's bay talk, the haven's fan and their save fields (old saves still load; their fields are skipped),
  the liquid murkling body's drawing path (`BlightView`'s lenses, `murk_hole.gdshader`: the game's murklings are ruby)
  and the `RequestRibbons` view setting. Kept on purpose: `--visual-style=original`, `--no-ink`, `--dbg-tilted` (launch
  flags for comparison); the sim's `PlaneOptions` switches its tests set (`RubyMurklings`, `Glow`, `InkMurklings`,
  `Adventure`); and, still in the code though the game's levels never reach them, the leak and its staples and seals,
  the secret rooms' labyrinths, the dive generator's non-template caves, the ride doors of region mouths and the dive
  graph (whose roll the plans keep).

- **Step 1 (0.49.0), shelving:** the game's camera is straight down and orthographic (`CameraRig.Flat`), framing
  the same ground the tilted one did at her (`--dbg-tilted` brings the tilted view back for comparison); the title's
  sea keeps the tilted view. Its levels have no havens and no leak caves or curse dens (and so no Tide Fan,
  requests or folk homes to reach). Skill points are shelved: no level-up message, no pulse on her bell or the
  HUD, and the pause menu has no Level up, Requests or Chart tab. Still to shelve: experience itself, and the hole
  rims that name a curse den's reef (the dive graph goes in step 2).
- **Step 2 (0.50.0), template caves and the dive clock:** every level but the tutorial's and a boss's is built from
  cell templates (`LevelPlan.Templated`, `CaveLayout.FromTemplates`, `CaveTemplates`): a 5 × 5 grid of 18 m cells
  (18, not the proposal's 22, so the grid fits inside the level's rim), a Spelunky walk from one row to the far one,
  side cells up to two deep and the odd loop, the whole grid turned or mirrored any of eight ways. Each used cell takes
  a template that opens where it is joined (sockets 6 m wide in the middle of a side), turned and mirrored, its chunk
  slots filled at random; then the walls are pushed back 3 m from the water (0.85.0: roomier passages and chambers than
  the cells draw, `CaveLayout.Widen`; only rock joined to the level's edge gives way, so rock islands, the rooms' cells
  and the arena keep their size, the arena's doorways 12 m wide; its water band ×1.45, `WidenedWater`) and the rock
  edges are eroded with noise, and the generator's own stages (walls, passes,
  arches, decoration) build on it. Ten Sunlit Reef cells and one room cell so far. A room cell holds a place that
  lives in a cave (a Crab Deal; a clam lay in one until 0.93.0, now it takes a POI mark) behind a short spur; an open place (a shell cache) takes a POI mark;
  a place that finds neither is left out. Mob marks fill the spawn table by tag (lone, pack, thrower, ambusher,
  guard), and the marks are kept on the map (`LevelMap.MobMarks`, `PoiMarks`) for the rosters and places of later
  steps; the ink creatures still come from the corruption's Blightroots as before. No secret rooms (a labyrinth is a
  second layer). A template level has no shaft and no holes: after **30 seconds** on it (`DiveClock`; 2 minutes before 0.66.0) she may dive
  anywhere, and nothing else is asked (not even that no fight is on). A ring round her bell on the HUD fills over the
  30 seconds; when it is full a soft chime and a message say so, the prompt shows for a few seconds and the ring
  breathes. The level below is shown under her only once she dives. `--dbg-diveclock=s` starts each level's clock
  that far on (verification).
- **Step 3, first part (0.51.0), shells, bubble vaults, shops:**
  - **Shells by worth** (`ShellKind`, `ShellWorth`): cowrie 1, scallop 3, conch 8, nautilus 25. On a template level
    each shell of a find is rolled by the find's richness (a freed creature's, a pot's, a cache's, a vault's) and the
    depth (the menace), so the rarer shells lie deeper and better hidden; elsewhere every shell is a cowrie, as before.
    A shell's size grows with its worth. While light falls on the shell, rarer shells glow brighter. The counter
    counts each in by its worth as it lands. Where her own light falls on a shell or a lying pearl it takes on a purple
    outline, as strong as her light on it (0.204.0, `lit_outline`, `PlaneWorld.HerLightAt`).
  - **Bubble vaults** (`PlaneVault`, `VaultView`): **not in the game since 0.204.0** (`PlaneOptions.Vaults` off; the
    tests still build them). Since 0.147.0 a level has no count of them: they lie on Poisson disk
    points (`PoissonTile`) 4 m apart (6 m before 0.160.0), the spacing shrinking with her luck (÷ 1 + 0.15 a point, never under 2.5 m:
    `VaultTuning.SpacingFor`), anywhere in open water with room round it (since 0.161.0; before, only against rock),
    off the shaft and the quiet water and out of the **bubble-free** patches: water where the level's noise (2-octave
    Perlin, 16 m a unit, in sea coordinates) is under −0.12, about a third of it (`PlaneWorld.BubbleFree`). The
    templates' vault marks, `v`, are no longer used. Bubbles are about 0.65 m in radius within reach
    (0.61–0.69 m, independent of their contents). Each is empty 55% of the time, carries lumens 10% of the time (0.12, spilled as
    specks), and otherwise holds 1–5 shells. What it holds
    shows inside it only in her light. Her beam brightens the bubble. A shot or a dash through it pops it and
    spills its contents.
    **They rise** (0.160.0, `PlaneVault.Height`, `VaultTuning.Slow`): each comes up from 7 m under her
    plane, small and far below, passes through her plane slowly (0.24 m/s: about 10 s within 1.2 m of it, `Band`,
    the band where shots and dashes pop it). Since 0.169.0 none is shown above the band: as it rises past it, it dithers away
    in 0.45 s (`plane_bubble`'s `dissolve`) in a breath of hot air (the post pass's `heats`, from `VaultView.Heats`),
    and a quarter metre on (`Gone`, about a second later) it starts anew from below holding
    something new (`Generation`), never in the same spot: 6–18 m from where it was, in open water with room for it and
    not bubble-free (0.161.0, `Respot`; with no room found it waits out of sight and tries again). Each starts somewhere on its way, so they come by one after another. Her light
    reaches only one within her reach (0.169.0; before, within 2.5 m, and only one holding something): any such
    bubble, full or empty, fills with it and glows; none below the band does. Under her reach a bubble is drawn out of
    focus. Its rim softens, and its film gets progressively smaller and fainter with depth below the swim band.
    It glows only while her light is on it (0.149.0): her light drains from it in a quarter second once it leaves
    (`VaultTuning.Settle`), with no afterglow and no light of its own, so in the dark only its smooth outline and a faint
    soap film show. Its film carries a soap bubble's swirling thin-film colours (`plane_bubble`'s `soap`, brighter toward
    the rim). (0.147.0's dithered film is gone.) Its outline melts into the water (0.150.0): the film thins away
    toward its silhouette (`soap_edge`), its brightest ring just inside, so it has no hard edge; it is drawn over the
    half-faded rock above her plane (`vault_bubble.gdshader`, not depth-tested: that rock's blue-noise dither used to
    speckle a lit vault), its film thinner than her own bubbles (`VaultView.FilmAlpha`) and her light filling it only
    softly (`LanternMost`), never a milky white orb.
    `--at=vault --dbg-vault` shines at one (verification).
  - **Shops:** with no havens, a template level from its second row on holds a shop 45% of the time
    (`LevelPlan.CrossoverShop`), in a room cell like a Crab Deal, with the shop's stands as before.
- **Step 3, second part (0.52.0), light pips and pools by place:**
  - **Light pips** (`LightPips`, `PlaneRun.Pips`, on for the crossover's runs): her health counts in half pips of
    100/12, so 6 pips at the start (more as pearls raise her most). A hit takes whole half pips, one to four by how
    hard it was after the menace (`HitHalves`: one per 12), so hits read and count; a drain (a murkling clinging, the
    curse's dark) still drinks steadily, and her pips show it rounded up. (Healing orbs gave back a whole pip until 0.167.0;
    the shop's top-up gave two until 0.256.0.) On the HUD the pips are beads of her warm light strung down her first arm, a half pip a lit
    half bead, the empty ones dark; the last pip breathes, and the arm flashes as one is lost.
  - **Pools by place** (`PlaneRun.Offer`): on a template level a clam offers from the treasure pool, a shop from
    the shop pool (its pearl priced by quality, 50 + 25 a quality step: 50 to 150 shells). A pool with nothing
    left falls back to every pearl she may be offered. Light shrines were removed in 0.171.0.
  - Step 3 is now built but for the active pearl charging by freeing creatures (§6), which comes with the rosters.
- **Step 4 (0.53.0), the boss level** (superseded in the crossover by the open levels' boss arenas, §5 Open levels;
  it still holds for `--dbg-closed`)**:** a boss level is a template level too (`LevelPlan.Templated` now holds for
  every crossover level but the tutorial's rift; since 0.85.0 the tutorial's first level is a template level too, free
  swimming with no leak to seal). Its walk ends in the **arena**: the 2 × 2 block of the last two rows
  round where the walk would end, carved as one round cave (`CaveLayout.ArenaRadius`, 15 m, its wall wavering a
  little) with a doorway to each cell joined to it; the walk's cells past where it first enters the block are left
  out. The generator's own boss stages work on it unchanged: the sealed boss walls across each doorway, the Crack in
  the middle. Its clock opens no dive: when it has run, **the current rises** (`PlaneTide.cs`, `TideTuning`): the
  water flows toward the arena from everywhere along the level's own ways (down the distance through the water to
  the arena's middle), 1 m/s at first and 0.5 m/s more every 5 s, to 9 (faster than she swims within about a
  minute). It carries her, the free-swimming creatures (murklings not budding or clinging, mobs, Thumpsquirts,
  Blotters), the reef's fish, shells, orbs, freed light, loose pearls and ink clouds; rooted things stay. Inside the
  arena it is still. A creature it brings within 3 m of the arena's rim **dissolves into ink** there (a dark bloom
  and a gurgle) and adds 4% of the boss's own light to its corruption, to at most 60% more; a fish just leaves. It
  stops when the boss is freed; the Crack then opens as before and is the way down (the **vortex**, restyled with the
  ink look). The HUD's ring turns to a swirl of ink once the current runs, and she is told ("The current rises").
  **Queen Clam** is the first depth's boss (`BossRoster.For`; no neighbour waits there), so the first
  depth plays through: four template levels with the dive clock, then her arena, then the next depth. Not done: the
  current is not drawn yet (only what it carries moves), and the second vortex at a branch waits for the depths'
  branches (step 7).
- **Step 5 (0.54.0), treasures:** the treasures are listed in `data/treasures.json` (`TreasureCatalog`, checked on
  load like the achievements: ids unique and known to the game, `Treasures.Known`, one a depth). The first three:
  the **Pearl Altar** (depth 1, the Sunlit Reef), the **Spare Bell** (the Kelp Forest) and the **Shell Urn** (the
  Shipwreck Graveyard; since step 7 both of depth 2, one for each branch, found by biome). Each depth hides its
  treasure on one of its levels from the second to the one before the boss's (`LevelPlan.RelicLevel`, from the
  depth's own stream): a **relic place** (`PoiKind.Relic`) on the POI mark farthest from the walk's own cells. It
  pushes out a shell cache or the Crab Deal if the level is full; it is never named under the minimap and never shown
  by the Brass Compass. There the treasure lies as the real old object (a worn stone block with three hollows, a
  ship's bronze bell gone dull green, a sealed clay urn), glinting now and then with a small warm light. She takes it
  by touching it: its banner ("Treasure", what it does every run), and it is the **jelly's for good**
  (`Jelly.Treasures`, saved at once). Once she has it, its place holds a pearl from the secret pool instead. From the
  next run on, the treasures she has wait in the **start cave**, round where the run's first template level starts
  (`PlaneRun.BeginWithTreasures`, `PlaneWorld.PlaceStartCave`): the **Pearl Altar** offers three pearls of quality 1
  to 3 on the altar ("altar" pool); touching one fades the other two (`PlanePearl.Choice`). The **Shell Urn** lies on
  its side with 15 shells spilled before it (a conch, two scallops, a cowrie). The **Spare Bell** gives her one more
  light pip for the run (`PlaneRun.ExtraHp`). A run continued from a save keeps the bell's pip but has no start cave.
  Not done: the guarded and light-puzzle hiding places (a relic lies in a side cell for now), the other treasures of
  §5.2, and treasures on the title screen's jelly card.
- **Step 6 (0.55.0), the ink look** (CROSSOVER.md §12): a stage at the end of the water pass (`topdown_post`'s
  `ink_look`, `CameraRig.SetInk`), on for crossover runs (`--no-ink` shows the painted look to compare). It works on
  what is drawn before that pass (the reef, the rock, the floor's things); Clementine, her shots and the particles,
  drawn after it, keep their own look. Outside her light the world is **flat washes**: the rock in ash greys, the water
  and the floor under it near-black blue ink, the light stepped into four tones with a **halftone** (a 45° dot screen)
  at each step's soft edge, so a shadow is a flat fill, never a gradient. **Dithered (0.74.0; softer in 0.74.1; everywhere since 0.74.2):**
  the whole picture under the pass (the rock and what stands on it, the water and the floor, her light on them) is
  drawn in nine tones of brightness, the steps between them an ordered 8 × 8 Bayer dither fixed to the world (0.05 m a
  cell, so it never crawls as the camera moves), blended in at 75%, its hue kept so the biome's tint never speckles;
  the washes' soft edges dither too, in place of the dots (`topdown_post`'s `dither`, `dither_scope` 2, `bayer8`,
  `dither_world`; `CameraRig.SetDither`). Since 0.112.1 only the rock and what stands on it are dithered
  (`dither_scope` 0), so the water reads clear; `--no-dither` turns it off, `--dither-water` and `--dither-all` widen it,
  to compare. Clementine, her shots and the HUD are drawn after the pass and stay clean. **Brush lines** in ink: the caves' outline
  where the rock rises through her plane (a fine pen's, about a pixel wide since 0.101.0, its weight barely wavering,
  fixed to the rock so it never crawls, with dry-brush gaps), a lighter floor contour a few metres down, and a line round whatever lies at her plane. In **her
  light** (and what she has cleansed) the world keeps its colour, stepped a little, and the caves' outline is traced
  in **coral and magenta light**; only the rock's is (the terrain's height from the sun's map tells it apart): a
  creature or a boss in her light keeps its ink line, never a neon one. Her glow in the water is a **sunset**: white at
  her, gold, hot coral, a magenta rim at the edge of her reach. The **paper's grain** (a fine tooth, fibres, a sheet's
  unevenness; `Fisheye.InkGrain`) is off since 0.112.1, so the water reads clear (`--grain` lays it again). This uses magenta as the warm end
  of her light, the accent CROSSOVER.md §12 allows on this branch. Not done: her bell's own colours, the cyan of the
  deep biomes' machines, and the interface's ink frames.
- **Step 7, first part (0.56.0), the route, the first branch, bosses and rosters by biome** (CROSSOVER.md §8–10):
  - **Biomes** (`Run.Biome`, `Biomes.Of`): depth 1 is the **Sunlit Reef**; depth 2 the **Kelp Forest** or the
    **Shipwreck Graveyard**; depth 3 the **Sunken Ruins** (and the depths below it too, until step 8 builds theirs).
    Every crossover level carries its biome (`LevelPlan.Biome`, `LevelMap.Biome`), and its name is the place's name
    on arriving.
  - **The first branch:** Queen Clam's arena opens **two ways down**: the Crack across it is two vortices end to end
    (`TopDownGenerator.SplitCrack`), both opening when she is freed; the prompt over each names the biome below ("dive ·
    the Kelp Forest below"), and each glows in that biome's colour (green, rust; only in the painted look so far: the ink
    look keeps colour only in her light). The way she takes is kept down the whole depth (`LevelId.Branch`, saved with a
    run, `SuspendedRun.Branch`); the two branches are different levels (their own streams), and both bosses' arenas
    lead on to the Ruins. The crossover's way on is its own route (`Biomes.Exits`): an ordinary level's next is the
    graph's first exit with her branch kept, a boss's the next depth's first level, once or one way for each biome below.
  - **Bosses by biome** (`BossRoster.For(…, biome)`): the neighbours the Leak made move in as the biomes' bosses,
    **Sleepy Old Tull** (the Kelp Forest), **Nine-Fin Kip** (the Shipwreck Graveyard) and **Many-Armed Ottilie** (the
    Sunken Ruins), each with her corrupted pearl as before, at her depth's Menace; in the crossover she is nobody's
    neighbour (freeing her sends no one home: the folk's homes are shelved).
  - **Rosters by biome** (`Biomes.Roster`): each mob mark's tag takes the biome's own creatures: the Sunlit Reef's
    the common reef's; the Kelp Forest's barracuda, moon jellies and nudibranchs, its urchins in wait; the Shipwreck's
    morays and crabs in its holds; the Ruins' morays in its walls. A place's guardians come from the roster too. The
    Kelp Forest has the kelp's dense beds (the Sunlit Reef now the common few).
  - **Treasures by biome** (`TreasureCatalog.InBiome`): a biome's levels hide its own treasure, so the Spare Bell lies
    in the Kelp Forest and the Shell Urn in the Shipwreck Graveyard, both at depth 2; the Ruins have none yet.
    `data/treasures.json` is checked for known biomes, one treasure a biome.
  - `--branch=1` (with `--depth=`) starts on the second branch (verification).
  - Not done: the biomes' own cell templates, chunks, hazards and looks (every biome still uses the Sunlit Reef's
    cells and the depth's palette); the war's creatures in the rosters (the ink creatures still come from the
    Blightroots); the vortices' colour in the ink look; the Ruins' treasure. Tull's, Kip's and Ottilie's fights are their
    folk fights as they were, not tuned for the crossover's arena.
- **Her light and her shots (0.57.0):** her **glow was gone** in the crossover from 0.57.0 to 0.113.0, when it came
  back scaled by her unspent energy (see Her light above); the glow's toggle still has no default button. Her **beam is her light**: it shows the creatures in the
  dark and what a bubble vault holds. Early versions let it burn creatures and exposed boss pearls. Her **bubble
  shots are back** as her attack (right mouse, right bumper; `--shoot` for
  verification). In the ink look **her light is clean**: what her beam lights shows in its own colour, smooth, never
  stepped or halftoned, coming in quickly at the beam's edge; outside it the washes and dots are as they were. (The
  caves' outline is still traced in coral and magenta light where she lights it.)
- **Her light's afterimage, her shots' light, the vaults in the dark (0.58.0):**
  - **The afterimage** (`LightMemory`): where her beam and her shots' light have fallen, the reef keeps its colour
    for 0.1 s after the light has moved on (0.3 s before 0.76.1), then fades back to the muted ash over 0.5 s (was 1.3 s), its edge softened over about a metre. A grid of quarter-metre cells
    over the level, each the light it last had and how long ago, traced as the post pass draws her beam (its fan to
    where it stops, cut by rock) and her shots' light; the post pass takes the larger of it and her light now
    (`her_after`, `her_after_rect`). Only the cells still showing light are aged and written each frame (0.235.0).
  - **Her shots' light** shows the reef round them in its colour, as her beam does: the harder a shot hits, the wider
    and stronger (their lights' cap raised, `CombatView.LightMax`, so a hard shot outshines a plain one).
  - **Bubble vaults lie in the water's dark**: out of her light (her beam, her shots', their afterimage) a vault's film
    all but sinks from sight (`plane_bubble`'s `dark`), only a faint cold-white rim and a faint pale light of its own
    (`VaultView.OwnGlow`) showing it from afar; lit, it shows as before, and what it holds.
  - `--dbg-sweep` turns the auto-fire's aim round her (verification of the afterimage).
  - (0.58.1) Her beam lights its cone alone, right up to her bell: no lit disc round her (reef_show's `rs_beam`).
  - (0.71.1) Her light reaches only so high: the floor below her and the rock rising a little above her plane are
    lit, but it fades out 2.6–4.0 m above her plane (`rs_height`; 1.8–3.2 m in 0.71.1, raised in 0.71.2), just under the
    lowest arch (5 m up), so an arch or a cave's roof over her is never lit (her beam, her aura, her shots' light and
    their afterimage alike).
- **Step 7, second part (0.59.0), the biomes' cells and looks:**
  - **Cells by biome** (`CaveTemplates.KelpForest`, `Shipwreck`, `SunkenRuins`, `VariantsOf`, `ChunksOf`): five cells
    each, one of every shape a cell can take (a cross, a T, a straight, a bend, a dead end; turned and mirrored they open
    every way), with chunk lists of their own. The Kelp Forest's are wide open water among a few rounded rocks (its kelp
    beds stand in them); the Shipwreck's square holds and decks, a beam or a stack of crates in them, a keel down a long
    hull and ribs along its walls; the Ruins' a forum, an atrium round its pool, a colonnade, a temple's cella over its
    steps, a shrine's niche. Every passage is at least 4 m wide (narrower ones close up under the reef's walls and its
    corridors), so their levels are made as readily as the Sunlit Reef's (about 1.1–1.6 attempts). A level takes its
    biome's cells (`CaveLayout.FromTemplates(…, biome)`); a shape a biome lacks falls back to the Sunlit Reef's.
  - **Looks by biome** (`ReefLook.Of`, `ForBiome`): a biome's look is its depth's painted look blended halfway to its own
    palette, the Kelp Forest's greens, the Shipwreck's rust and old timber (the drawn Galleon's), the Ruins' marble,
    warm sand, terracotta and faded fresco blue (`ReefLook.Ruins`); so her light finds each biome's own colours. Used for
    the level's environment, its flora, the dive's look from one to the next, and the map.
  - A pickup placed along a template level's straight two-point corridor no longer divides by zero
    (`PlacePickups`), and a failed attempt is logged with its reason.
  - Not done (then): the biomes' own dressing and hazards (the third part, below), and the Ruins' treasure.
- **Step 7, third part (0.60.0), the biomes' dressing and hazards:**
  - **Gardens by biome** (`LevelView.Gardens`): the Kelp Forest grows sea grass and a few sponges under its kelp, no
    reef corals; the Shipwreck and the Ruins only a thin growth of sponges, fans and sea grass (a third and two fifths of
    the reef's).
  - **Their own things** (`BiomePropView`, for the look only): the Shipwreck's planks, barrels, crates and now and then a
    rusted cannon, on its floor and its wall tops; the Ruins' standing column drums, fallen columns, cut blocks and
    amphorae lying on their sides. A scatter from the level's seed, off the start, the ways down and the places; drawn in
    the scene, so the ink look greys them out of her light like the reef.
  - **Hazards** (`PlaneHazards.cs`, `HazardTuning`), one a biome, none in a boss's arena, none the corruption's (her
    light does nothing to them):
    - the Kelp Forest's **tangles**: inside a kelp bed (within 85% of its radius) she swims at 60% of her pace;
    - the Shipwreck's **falling debris**: every 3.5–6.5 s a timber falls from the wreck above where she is heading
      (her velocity a second on, up to 3 m astray); its shadow and a pale ring show for 1.3 s, then it lands across her
      plane (a thud, a small shake) and sinks; under it (within 1.2 m) she is hit (14, before the menace);
    - the Ruins' **dart traps**: six a level, set in walls (a carved stone face, its mouth a faint pale glow) facing a
      clear run of water; when she crosses one's line (within 0.9 m of it, up to 11 m out, in its sight) it clicks,
      glints warm and 0.35 s later fires a bronze dart at 12 m/s down its line (10 on a hit), then rests 2.5 s.
  - The traps' mouths, the darts and the debris ring are drawn after the ink pass with a faint light of their own, so a
    hazard shows in the dark as a vault does. `--at=dart` stands in front of a trap (verification).
  - Not done: kelp walls her beam burns through, urchin beds as a hazard of their own, the Shipwreck's cannons that
    fire when a creature passes, amphorae to break, light-locked doors; the biomes' rock itself (its shapes and its
    surface are still the reef's); the Ruins' treasure.
- **The biomes' ink (0.61.0, 0.63.0):** in the ink look each biome's muted reef (out of her light) is washed in its own
  colour, always dark, never quite black (`CameraRig.SetInkBiome`, topdown_post's `ink_tint`): the Sunlit Reef blue, the
  Kelp Forest green, the Shipwreck red, the Ruins yellow; its water leans the same way. Every biome has the reef's own
  pattern, fixed to the reef so it never crawls: a 45° dot screen at the soft edge of each tone (`ink_screen`) and
  scattered polyps drawn darker into its unlit rock (`ink_motif`). (0.61.0 tried a pattern a biome; 0.63.0 went back to
  the one.) Her light shows the reef in its own colours over all of it.
- **Relief and things on the reef (0.63.0):** the unlit rock has **relief** (`ink_relief`, from the reef's surface height
  in the sun's map): its slopes lit from the north-west and shaded away from it, crests lighter, the hollow at a wall's
  foot darker on the rock and on the floor before it, the higher rock a little lighter, and a fine grain of stone through
  it all; so the walls stand up out of the floor. **What stands on the floor or the rock** (higher than the terrain under
  it by half a metre: the biomes' things, kelp, sponges and fans) is washed as rock is, and outlined in ink out of her
  light (`art_outline_in`), so it reads in the dark. **Larger pieces** (`BiomePropView.Pieces`), a few a level, far
  apart, on the open seabed under her plane: the Shipwreck's broken hull sections (a keel, ribs curving up both sides,
  planks on them) and fallen masts with their yards; the Ruins' crumbled building walls (runs of cut blocks broken down
  unevenly, some fallen beside them, on the floor and on the rock tops) and fallen arches (two column stumps and a
  lintel). Known: a straight seam in the terrain at the edge of some levels shows as a dark band.
  (0.61.1) The wash kept as dark as the plain ink look (its tint a lean, not a lift). Every crossover level records the
  cells it was built from (`LevelMap.Cells`), and each biome's levels are checked to be built only from its own (and the
  room cell): no two biomes share a cell.
- **Step 7, fourth part (0.62.0), the rest of the biomes' hazards and the Ruins' treasure** (`PlaneHazards.cs`):
  - the Shipwreck's **rusted cannons** (four a level, against walls, a faint glow at the muzzle): anything that swims
    across the line before one sets it off, her or a creature; 0.6 s later it booms (a shake) and fires a heavy ball at
    7 m/s, 14 m out; the ball hits whatever it meets first, her (16) or a creature (40), and rests 4 s. Lure the
    creatures across them;
  - the Kelp Forest's **kelp curtains** (two a level, across the middle of side passages): a close row of tall strands,
    a faint green glow along it; it stops her, her shots and her light, till her beam holds on it 0.6 s: then it parts
    (its strands sink aside) for 3.5 s and closes again behind her (never on her);
  - the Ruins' **amphorae** (its own pots, the breakable vases of old, holding shells) and a **light-locked door** on a
    side passage (a seal her light opens, `TopDownGenerator.RuinsDoors`);
  - the Ruins' treasure, the **Oil Lamp** (`Treasures.OilLamp`, a bronze temple lamp): her beam reaches a quarter
    farther every run (`PlaneRun.BeamReach`).
  - `--at=curtain` stands before a curtain (verification).
  - Not done: urchin beds as a hazard of their own (urchins are the Kelp Forest's ambushers), the doors' own look (a seal
    looks like the reef wall), and the war's ink creatures in the rosters.
- **Step 8, first part (0.64.0), depths 4 and 5:** the **Sunken Ruins'** arena branches again (`Biomes.WaysBelow`), to
  the **Alien Wreckage** (4a) or the **Drowned Temple** (4b); both lead on to **Atlantis** (depth 5, and the depths below
  it till the Crack is built). Each has five cells of its own (`CaveTemplates.AlienWreckage`, `DrownedTemple`,
  `Atlantis`: hexagonal halls, conduit runs and pods; a cenote's stepped court, a causeway, an altar court, a shrine's
  stair; an agora round its fountain, an avenue, a palace's corner, a gate, a sanctum), its chunks, its roster, its look
  (`ReefLook.AlienWreck`, `Temple`, `AtlantisLook`: dark glass and cold cyan; carved grey-green stone, jade and ochre;
  gold-veined marble and orichalcum) and its ink's tint (cyan, orange, violet), its vortex's colour, its gardens; the
  Temple and Atlantis take the Ruins' stone things. Their bosses: **Bubbles** in the Alien Wreckage, **Fennel** in the
  Drowned Temple; Atlantis's machine-fused beast is still to come (Drippus Prime stands in). Not done: their hazards
  (conduits that carry her beam, field pulses, rolling boulders, pressure plates, glyph doors, Atlantis's machines),
  the Alien Wreckage's own things, the Crack, the keystone pieces, new jellies.
- **No way down to find (0.65.1):** a dive-anywhere level (`LevelMap.DiveAnywhere`: a template level but a boss's) shows
  no exit: no "way down" sign on the maps or in their legend, and none named as she swims into it (`LevelMap.Shown`).
  Its cave's walk still ends there (the generator's own), and a boss level shows its Crack as before.
- **A 30-second dive clock, one light (0.66.0):** the dive opens after **30 s** on a level (`DiveClock.Seconds`; gone
  in 0.95.0: she dives down a level's holes at any time, §5); a boss
  level's current keeps its own two minutes (`TideTuning.After`). **All her light is one light:** her shots' light shows
  the reef in its colour now and lingers after as her beam's does (0.1 s, fading over 0.5 s), by the same numbers in the
  post pass and the light memory (`LightMemory.ShotSpread`, `ShotShown`, `CameraRig.SetShotLight`); and her shots light
  a wider, stronger area than before (`CombatView.GroundRadius` 2.1 m, `GroundStrength` 0.45; shown about √3 × as wide).
- **The danger clock and murklings out of the dark (0.67.0)** (`PlaneDanger.cs`, from the cube reef's danger clock):
  a crossover level has no leaks for the corruption to bud from, so its **murklings come out of the dark** instead.
  (0.251.0: they are placed in their habitats and new ones bud only at the brood, CORRUPTION Habitats; what follows
  is the fallback for a level with no room for a brood.) A level starts with as many as an inked reef would (4 + 8 ×
  Menace, in its dark, at least 18 m from where she comes in); more come out of any dark spot 9–20 m from her, one every 9 s ÷ (1 + Menace), while fewer than 4 + 5 × Menace
  are within 26 m of her: **more the deeper**. The **danger clock** climbs in five steps over 30 minutes of the run's
  play (0.123.0: the run's clock, `PlaneWorld.RunBefore` + the level's time, no longer each level's own 2.5 minutes)
  (`DangerTuning`): each step after the first, they come 35% more often and 30% more may stay round her: **more the
  longer the run goes**. None come during a boss's fight or in its arena, and a boss level's clock stops once its boss is
  freed. The HUD shows the step as trembling red exclamation marks beside her bell (none at first, four at the most).
  (0.67.1) **They hunt by light alone** where she has no glow: every murkling (seekers, throwers, primes, shoals) goes
  for the brightest light it sees, her beam (then her) or a shot's light (then that bubble); with her beam off and no
  shot in the water she is all but invisible to them. A light-seeker sees her beam as the shaft it makes in the water,
  from the side too, by how near it is to the beam's axis at 60% of its strength (`LightQuery.Seen`,
  `LightTuning.SideSeen`), so the beam draws them from outside it. (The 0.67.0 presence, a faint light of hers only
  the creatures felt, is gone.) Where she has a glow (the dive), they sense her near them lit or not, as before.
- **The rock is a hard wall (0.408.0)** (`ReefContour`, `PlaneWorld.HerFits`): the reef's wall is exactly the line as
  drawn, for her, the creatures and the light alike, and her whole bell as drawn stops at it, at any size. Only between
  rock on two sides, closer than her bell is wide, does she squeeze through (as far as her plain 0.35 m body goes), so
  growing never shuts her in. The one way through rock is a dash through a hidden chamber's crack. (From 0.68.0 to
  0.407.0 the edge was soft: she sank up to 1.1 m into it, slowed, lifted and pushed back out.)
- **The murklings' looks and the wakes, brought over from the cube branch (0.69.0)** (cherry-picked from
  `inkdeep-cubes`; its own docs came with them, in CORRUPTION.md, ADVENTURE.md and VISUAL-SHOWCASE.md):
  - **wakes** (expanded in 0.184.0): Clementine, creatures, the creatures' shots (hers none since 0.241.0: they are light), rising bubbles, drifting pickups and the snapping
    arm leave soft, motorboat-like refraction in their path. Faster movement leaves a longer trail, which fades
    after it stops. `WakeField` follows the camera's coverage and keeps old trails in place as the reef streams.
    The disturbed water catches a little light in the dark, and Reduced Motion softens it;
  - **murklings as small black holes**: a lightless body, a photon ring and the water bent and whirling round it while
    her light is on it, its core in her light's colour, its ink peeling off toward her and burning away, the water drawn
    in as it regrows, an implosion when freed (`murk_hole.gdshader`; the liquid body and its lens are gone since 0.156.0, the murklings ruby);
  - her beam strips the corruption off what it lights in layers of violet brackets (no longer shimmering the water);
  - a murkling's birth shows only where light falls on it, rising with a hot-air ripple of the water.
  (Not brought over: the cube branch's camera changes and its own cube-reef systems.)
- **The camera, and the lit edges' colour (0.70.0):**
  - from the cube branch: the camera **holds its distance with creatures round her**; only a boss's battle draws it in
    (`CameraRig.Tense`, `BossZoom`); dashing, it leads a little the way she dashes, and fading copies of her bell trail
    the dash (`bell_ghost.gdshader`);
  - where her light traces the reef's edges in the ink look, the line is the **biome's own colour** (its ink's tint
    made bright, wavering a little toward white): the Sunlit Reef blue, the Kelp Forest green, the Shipwreck red, the
    Ruins yellow, the Alien Wreckage cyan, the Drowned Temple orange, Atlantis violet; no longer always coral and magenta.
- **Her shots as a gun (0.71.0)** (`PlaneGun.cs`, `GunTuning`, `PlaneOptions.Gun`, on in the game), her light its
  ammunition: a shot flies straight and fast (2.3× the bubbles' speed) to its range (1.6× theirs) and goes out there,
  no easing, hovering or merging; it shoves what it hits hard (4× a bubble's shove) and kicks her back against her aim,
  barely (since 0.112.3: 0.2 m/s for a plain shot, never more than 0.5 m/s however strong the volley, `RecoilMost`). **Her pearls set how it fires:** a plain shot is a pistol; more shots a throw (Multishot,
  a cone) make a **shotgun**, its pellets scattered ±4° and ±12% in speed, short (55% of the range), its kick 2.2× a
  plain shot's; a charged throw (Pearl Diver) is a **rifle** round, faster and farther (× 1 + 0.8 × the charge), shoving
  harder (× 1 + 2 × the charge), through what it hits once fully charged, its kick × 1 + 2.5 × the charge; the stream
  (Sardine Run) a **machine gun**, each shot's kick a third of a plain one's. **The Hammerhead is a real shotgun**
  (0.134.0, `ShotSpec.Pellets`): each volley 10 to 16 pellets at random within ±14° of her aim, short (40% of the
  range), and a hard kick back on her, 6 m/s since 0.135.0, past `RecoilMost` (her beam keeps its 5-ray floodlight);
  **every gun's kicks summed** (machine gun, grenades, pellets, a charged rifle; 0.356.0, `GunTuning.KickMost`) give
  her at most 6 m/s at once (about 0.35 m to a stop), coming back at 3 m/s a second (`KickBack`), so no mix of
  pearls throws her far;
  since 0.135.0 it also lowers her fire rate stat to two thirds (`fireRate` × 0.667: half as long again between
  volleys, and her beam's ticks slower by as much). **Her shots'
  shape costs rate** (0.134.0, `PlaneCombatTuning.ShotDelay`): after a volley she waits the plain wait × (1 + 0.1 a
  shot past the first + 0.5 a 100% of extra size + 0.3 if explosive), at most 2.6×, so a Hammerhead's 13 pellets wait
  about 2.2×. **The crosshair shows it** (0.180.0, `TopDownMain.Crosshair.cs`, `PlaneWorld.ShotLoad`): each volley
  starts a small swell, then the gonads regain their colour clockwise as the next shot loads. The center dot
  stays lit. Higher projectile tiers add gonads and enlarge the ring. Both mouse and controller use the same
  procedural arcs, antialiased at the current screen size. The look is the same bolt of light,
  stretched along its flight the faster it goes, its trail a tracer; each shot kicks the view a touch (no sparks
  sprayed from her at the muzzle since 0.112.3). Since 0.149.0 a fast shot leaves an afterimage, a near-straight line of
  its light fading in about a fifth of a second (`LightTrails`), and where it strikes something (rock, a creature, a pot)
  it bursts in a spray of sparks of its light thrown back off it, with a brief bloom (`CombatView.TracerImpact`; the
  impact event's Size is 0 where it only ran out of range, which keeps the two motes of dust; since 0.334.0 both are a
  splash of glowing streaks, `CombatView.Splash`, a small one where it ran out). Since 0.222.0 it is
  light painting: the shot is one glowing particle (`light_shot.gdshader`, no flare) and its afterimage a neon line
  (`LightTrails` neon passes: glow, saturated tube, white-hot thread), brightest a moment after the particle passed
  and drawn on to where it struck. A hit sprays neon streaks back toward her in a narrow fan (`CombatView.Spray`),
  and a creature struck shows a small white-hot spark where the shot went in, gone in a few frames (`CombatView.Spark`,
  0.242.0; it replaced the line left in its jelly and the neon spray of 0.219.0). The welding sparks of 0.217.0 are gone.
  A creature defeated (0.269.0, `ShatterView`, `shatter.gdshader`) breaks apart: since 0.273.0 its own body, posed as
  it fell (a Murkling's shell with its blend shapes, `BlightView.PosedSurface`; any other creature's meshes nearest
  the defeat, `BlightView.BodyAt`), its triangles split fine (to ~9 cm, at most 36000 a burst) and shaded smooth, cut into
  rounded chips about 25 cm across (a seed in each 25 cm cell its surface passes through; each chip drawn to a soft
  minimum of its Voronoi borders a little inside them, carried in COLOR and cut in the shader, so a crack shows round it; and grit, two 1-3.5 cm flakes a piece off its
  cracks, 0.275.0); with no body found, its outline (its `Outline` radius, a ragged 14-gon) cut into 6-12 Voronoi
  shards (`VoronoiCells`), each a thin slab domed like its shell with a hairline of light along its cracks. The lumen it held is freed at its middle that same step and stays there to be
  gathered: every creature freed leaves exactly one, still, where it was (`StepSpecks`; before, a 90% chance of specks
  flung out of it). It flares as the shell breaks (a `LightMote` over it) and is what lights the shards: the faces
  turned to it, by their distance from it. They fly out from where it was and on
  along the blow, slowed by the water within the second, tumbling and sinking a little; the cracks cool, the ink drains
  to ash, and each shard is dithered away (a 4x4 ordered dither) at its own moment, all gone in 1.2 s. One mesh and one
  draw a burst (at most 16 at once), drawn after the water's post so her beam does not wash the ink; each frame only
  its age is set. `--dbg-shatter` breaks one in her beam every 90 frames of a capture.
- **Her light as physics (0.72.0, phase 1 of proposals/LIGHT-WORLD.md):** her light has a spectrum (red 640, green
  530, blue 465 nm), so a wavelength, a frequency and a photon energy; a coherence; and each biome's water and rock are
  matter (`PlaneOptics.cs`, `BiomeOptics`; `PlaneOptions.Optics`, on in the crossover). The full rules are in
  LIGHT-AND-GRAPH.md §17.
  - Her colour words move her power along the spectrum (0.6 a copy, total kept).
  - Each biome's water drinks each band at its own rate and scatters (Beer–Lambert). Her **reach** is how far her light
    gets before 35% is left, against her plain light in the reef's water (0.55–1.5). Her beam's length takes it, and
    her beam's burn takes her **punch** (potency × what the water left at mid reach, against the reef's).
  - Her shots take her potency (blue burns harder per unit of light, red less), fly slower in dense water (the
    Temple's brine), and lose power to the water as they fly (at least a quarter kept).
  - Her gun's shots meet the biome's rock by its material:
    - they ring off a mirror (the wreck's iron most often);
    - they pass through a thin wall bent by Snell's law and come out its far side (the Alien Wreckage's crystal,
      Atlantis's quartz, the Temple's black glass);
    - or the wall drinks them and glows with the share it stores (the Ruins' gilt sandstone most). A wall glow is a
      light: the murklings see it.
  - The view draws a spark where a shot bounces, a flash where it leaves a wall, and the stored glow on the water.
  - Tests: `OpticsTests`.
- **The lit world, phase 2 (0.73.0): her beam divided at walls, mirror plates, lightglass, the light card.** The rules
  are in LIGHT-AND-GRAPH.md §18.
  - **Her beam is divided where it meets the biome's rock** by its material: a mirror's share springs off as a ray of
    hers (the wreck's iron, the Temple's black glass, Atlantis's orichalcum). A crystal's share goes into a thin wall,
    bends and comes out the far side as a ray (Alien Wreckage, Atlantis, the Temple). The share a wall stores glows on
    after her light leaves (the Ruins, the kelp).
  - **Mirror plates** stand in the Shipwreck's (3), the Temple's (4), Atlantis's (4) and the Alien Wreckage's (1)
    water. They throw her beam and her shots back whole, and they turn when she pushes their end.
  - **Lightglass panes** stand across the Alien Wreckage's passages (4), Atlantis's (2) and the Temple's (1), red, green
    or blue. She and the creatures cannot pass them. Only the pane's own colour of her light goes through (her beam
    tinted the pane's colour; a shot passes that share of the time). Rung by that colour long enough, a pane shatters,
    leaving two shells: her plain light does it slowly, a light of its colour fast.
  - **The light card** heads the pause menu's Stats: her light's wavelength and frequency in its colour, her reach,
    punch and halo in this water, and the water and rock she is in.
  - `--at=optic` starts her facing the first plate or pane. Tests: `OpticWallTests`.
- **Her light by hand, and the F1 menu a drawer (0.75.0).** The debug menu (F1, any time in a run) slides in from
  the right as the pause menu does (`DrawerStyle`), all of it one scroll (the wheel, or the right stick). Its
  **Clementine's light** section sets her light by hand (`LightSettings`, `PlaneWorld.ManualLight`, PlaneOptics.cs):
  - one gauge for each characteristic: the red, green and blue bands (0–2: their mix sets her colour, the total
    kept), power (× 0.25–3: her beams' burn and her shots' damage, and her beam's brightness), coherence (0–1), beam
    width (× 0.3–2.5 of its half-angle) and pulse (0–8 Hz: her light swelling and ebbing ± half);
  - a swatch of its colour, and a read-out of its wavelength and frequency, and its reach, punch and halo in this
    level's water (`PlaneWorld.Preview`);
  - moving a gauge sets it by hand ("Set by hand" off gives it back to her pearls; "From her pearls" starts the
    gauges again from what her pearls make: `PlaneWorld.PearlLight`). It holds for every level after, in any level
    (the water's effect only with optics), and marks the run a debug run. Her beam is drawn in the spectrum's colour
    while it is set by hand.
  - `--dbg-f1` opens the menu 20 frames in; `--dbg-light=r,g,b,power,coherence,width,pulse` starts her light set by
    hand. Tests: `OpticsTests`.
- **Her shots take her light as her beam has it (0.75.1).** Where it is relevant, her shots follow the same light as
  her beam (`ShapeOpticsVolley`, `ShotColour`, PlaneOptics.cs):
  - **Colour:** each shot carries her colours when it is thrown (`PlaneShot.Light`: her colour words mixed, or Neon
    Rave's one at a time) and is drawn in them, its halo, lantern and trail too (`CombatView.ShotTint`: a prism's hue
    first, then her light set by hand, then her colour words). They act on what it hits as her beam's do, at once:
    - ember leaves it burning on;
    - frost chills it 0.35 of the way to a standstill (faster with more frost);
    - bloom and sunfire mark it for when it is freed;
    - lull (bloom + frost) makes it lose her;
    - ember on what frost has stilled shatters it.
    Bosses take no colours.
  - **Power and pulse:** with optics or her light set by hand, her potency, power and pulse scale their damage, and so
    their light.
  - **Width and reach:** her beam's width scales their size, and her reach in this water scales their range.
  - **Coherence:** it sets what the water takes from them, as for her beam (§17).
  - Her light's physics is now worked out at the start of each step, so the first shot of a level takes it too.
    Tests: `OpticsTests`.
- **0.78.0:**
  - The crossover's HUD, top left (`HudView.DrawBars`; since 0.94.0, in place of plain bars): her bell seen from above
    (a scalloped rim, a moon jelly's four horseshoe gonads, open toward its middle since 0.116.0), filling from the bottom with the active pearl's charge in
    its colour; charged, the gonads light up and breathe, and it flashes as the pearl is used. The pearl sits at the
    bell's lower left. Her health is a row of beads of her light to the bell's right (one per pip, a half bead a half
    pip, empty ones dark glass); last in the row (0.95.0) her light's energy, its lumens, as a mote of light with its
    count beside it at the shells' size; her shells under the row. The old bell gauge stays dormant.
  - (Hidden since 0.193.0, `TopDownMain.ArrowsOnScreen`: places show on the minimap alone.) Arrows at the screen's
    edges point to places off screen in their colours (`EdgeArrows`,
    `TopDownMain.Arrows.cs`): rooms, caches, shrines, light springs, and the boss's arena while its boss waits. They
    supplement the dive chart in the crossover. The boss arena, nearest shop and two arrival leads show from the start; every
    other place (a cache, a clam, a shrine, a den, a crab's deal, a haven, a hole down, a light room, a light spring) only once she
    has been there (`PlaneWorld.Visited`, `LightRoom.Found`, `LightSpring.Found`) or (0.93.0) a school of fish in her
    light has shown it her (`PlaneWorld.Revealed`; a secret too, "?", until she has been in), and none once it is done
    (`PlaneWorld.PoiDone`: a cache's shells all gathered, a clam opened and its pearl taken or its murkling out, every stand of a shop, a shrine or a
    deal sold, a curse den cleared; a light room opened; a spring spent with no energy of hers to lay).
  - Her shots and dashes pop bubble vaults within reach (`VaultShotTests`).
  - The orthographic camera defaults to 90° from horizontal (`CameraRig.FlatTilt`, 0.209.0). Tilt reaches from 32° to overhead.
    Its blur (`passage_frame`) is a radial vignette since 0.281.0 (was a tilt-shift band): a round middle about 0.4 of
    the screen high in focus round her, blurring toward every edge as hard as the band's did.
    The camera draws back or in only once per 0.5 lumens (`LumenTuning.CameraStep`, 0.195.0), not with each 0.2 step of her size.
    It never does so in a fight (0.224.0): it holds its distance until 3 s after her last shot, hit or hurt, then drifts
    there gently; in a level's first 1.5 s it settles on her size at once (`TopDownMain.TrackCamera`). (Dormant with
    her size since 0.225.0.)
- **From the cubes branch (0.79.0):**
  - **The POI emblems** (`EdgeArrows`, the cubes branch's): each place is a dark disc ringed in its colour with its sign
    inked in the middle. It waits at the screen's edge on the line toward its place, a pointer on its ring, and slides
    onto the place once that is on the screen, fading as she arrives. Signs: "$" a shop, "*" a treasure cave, "o" a
    shell cache, "%" a crab's deal, "^" a shrine, "+" a light spring, "X" the boss's arena while its boss waits.
  - **Its sounds** (`Sfx`, `audio/sfx/CREDITS.md`): a squish as her light strikes, a bloop as a murkling emerges
    (fainter the farther off), a swish as she dashes, a big bubble as a vault pops, and a boom for every explosion (0.267.0: `rocket.wav`, `Sfx.PlayRocket`):
    each event `Blast` counts as one (an ink bomb, a creature of ink bursting, a Blightroot, a Thumpsquirt, a boss's
    ink sac, a geyser, the Pistol Shrimp's bang) at −8 dB + 8 dB × its size, and a light bomb at −2 dB, fainter the
    farther off (`Heard`), at most one every 80 ms. The Starburst Gland's burst, which comes with nearly every shot,
    stays silent. A crystal (a charge stone) shattering breaks like glass (0.267.0: `glass_shatter.mp3`,
    `Sfx.PlayShatter`, −4 dB, in place of a high synth "merge"). A lumen gathered shines (0.267.0: `lumen_shine.mp3`,
    `Sfx.PlayShine`, −8 dB, at most one every 120 ms, in place of a soft synth chime). A mob waking cries out, muffled
    by the water (0.267.0: `mob_wake.ogg`, an elephant's scream pitched down, low-passed, warbled and echoed;
    `Sfx.PlayWake`, −4 dB, fainter the farther off, at most one every 400 ms): a murkling as it wakes
    (`MurklingWoke`, raised when its light lock or a hit first activates it) and any other mob noticing her
    (`MobNoticed`).
    Since 0.86.0 her shots are heard one by one (`Sfx.PlayShots`): for each projectile of a volley (0.392.0) the one
    shot `audio/sfx/shot.wav` (0.2 s) played whole (a 0.32 s slice of `shots.mp3` until 0.391.0), 25 ms apart, a touch
    apart in pitch, at +4 dB, as loud as a shell picked up (+3 dB with shots.mp3, −8 dB before 0.373.0, −15 before 0.135.0)
    (−3 dB more each time the count doubles); it replaces the recorded pops. A creature her light hits splats
    (`wet_splat.wav` since 0.267.0, `kick-hit.mp3` before; `Sfx.PlayKick`, −4 dB, in place of the squish, which bosses and vases keep), and one she defeats
    goes down (`mob-down.mp3`, `Sfx.PlayMobDown`, −6 dB); each at most once a step (0.87.0). The going-down is pitched
    by the creature's full health (0.88.0, `Sfx.DownPitch`, from the defeat event's `Health`): a basic murkling's at its
    own pitch, three semitones lower each time the health doubles and higher for smaller ones (×0.5 to ×1.6); the
    biggest defeated that step sets it.
    **The sea's own sounds** (0.109.0), mastered to one loudness so each plays at 0 dB (events at −21 LUFS, like the
    recorded hits once their own volume is taken; her beam's switch −24; the danger loop −24 at full; her swimming −28;
    the background −30, its swells evened out): the **background** (`bg_ambient.ogg`) loops always, from the title on, at −9 dB since 0.135.0
    (`MusicManager.AmbientDb`, on the master bus, outside the water's muffle); **her swimming** (`moving_ambient.ogg`,
    `Sfx.Moving`) loops while she swims (over 0.6 m/s), from a random place in it each time she sets off, swelling in
    over a quarter second and dying away over 0.4 s; **the danger** (`danger_increase.ogg`, `Sfx.Danger`) loops from
    the first exclamation mark, louder with each (a quarter at the first, full at the most), following them over a few
    seconds and fading out once the danger clears (and while paused, dying or diving); a clam opening on its pearl
    (`pearl_nearby.ogg`, `Sfx.PlayPearl`, with its knock of shell); her end (`fail_trumpet.ogg`, `Sfx.PlayFail`, as
    she begins to die); her beam switched on and off (`light_on.ogg`, `light_off.ogg`, `Sfx.PlayLight`, in place of the
    pull-chain, which her glow keeps); and `spooky.ogg` (`Sfx.PlaySpooky`) ready for spooky moments, not played yet.
  - **Its title menu** (`TitleMain`): it opens out of the whitening gonad loader onto Clementine in open water with
    fish. Her beam lights the edges of the words. Her shot wakes the chosen word in gold rings before it dissolves,
    her push wave clears the rest, and Play dives to her jellies.
    - Its water is the first depth's here, not the cube reef's.
    - The title launches only a jelly's dive (`RunLaunch.Pending`): no seeded, saved or new run of its own, and the
      save, seed and shots pieces are gone.
  - The dive clock's ring stood right of the bars (gone with the clock in 0.95.0), and the danger marks right of the shells.
- **The dive loads the level below whole (0.79.1):** she holds at the lip until the level below is made, its
  corruption laid and its sun's shade cast. That shade is drawn on the level below as the iris opens, so she never
  lands on a level that shows lit and is then covered in shade (DIVE.md §3).
- **The reef rounded (0.80.0, after the cube branch's smooth reef):** on template levels the rock is raised from a
  signed distance to the water's edge (between the samples), blurred over about 1.8 m (`RoundedEdge`), not from the
  1 m grid's yes or no. Where the rock meets the swim line follows that smooth edge, so its corners round off and its
  1 m steps are gone (a jutting corner stands lower). The rise to the rock's top is eased into it by a smooth minimum
  (`SmoothMin`, `RoundLip` 3 m), a rounded lip rather than a corner. The water is exactly the cave's, so where she
  swims is unchanged, and corridors and marks keep their depth. Arch placement reads the heights, so a level's arches
  may differ from before.
- **The lit world, phase 3 (0.81.0): plants that answer light, fluorescence, light rooms.** The rules are in
  LIGHT-AND-GRAPH.md §19.
  - Six plants:
    - sun anemones open in light and give what they hid;
    - shy anemones shut in light and open in the dark;
    - giant kelp grows a stalk while light is held on it (green the fastest) and hides what lies behind it;
    - sunflower sponges store light and become lamps the murklings go to;
    - night lilies open and glow only in the dark;
    - fluorescent corals drink blue light and glow green.
  - Each level has 1 or 2 light rooms: a ring of the biome's plant round a prize (shells; light specks too until 0.263.0) that opens
    when they are all awake at once.
- **The lit world, phase 4 (0.82.0): local water, sun-stone and shadow-stone** (LIGHT-AND-GRAPH.md §20):
  - **Stones:** sun-stone stands across a passage only while lit; shadow-stone only in the dark (light it to pass).
  - **Haloclines:** her light bends crossing them, and is thrown back from their dense side at a grazing angle.
  - **Brine pools:** nothing is seen across them.
  - **Silt:** it lies in the Shipwreck and the Ruins, and her dash kicks it up there; while thick it hides what lies
    across it.
  - **Vent shimmer:** it wobbles her shots.
  - **Plankton blooms:** they glow when lit, a decoy for the murklings.
- **The lit world, phase 5 (0.83.0): animals that answer light, corrupted traits, the light pearls** (LIGHT-AND-GRAPH.md §21):
  - **Animals:** glass shrimp flee light; cuttlefish glow back the colour
    lighting them; mantis shrimp strike what comes close while lit; firefly squid lead her to a secret when her light
    pulses at their beat.
  - **Traits:** some murklings are chitin-mirrors (hit their soft side), refractors (hit their edge), band-wards (hurt
    only by her other colours) or light-eaters (fed by weak light: focus them).
  - **Pearls:** Abyssal Blue, Ember Coal and Lens of the Deep are offered; Polariser Lens and Siltwalker are built but
    dormant (they don't change her shots).
- **The lit world, phase 6 (0.90.0): the spectral survey, the keystones, the orrery** (LIGHT-AND-GRAPH.md §22):
  Atlantis's light rooms are orreries: a ring of corals round a quartz heart, with two turnable mirror plates; it opens
  when the corals glow and her beam is thrown off its mirrors onto the heart.

