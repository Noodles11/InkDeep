# Biomes

The dive seed selects Sunlit Reef and four other habitats from [data/biomes.json](../data/biomes.json). They follow each
other down, Sunlit Reef always first, about two depths each. Every border leans, so a depth holds one biome, or two with
the main one on at least 60% of it. The descent to Depth 11 takes Clementine into the Hollow Moon's unlit Bedrock arena.

## The shape of the water (0.431.0)

The biomes are planned first and the rock is cut to them (`BiomeLayout`, then `BiomeStructure` for each depth), so a biome
is known from its black-and-white map alone:

| Habitat | Shape on the map |
|---|---|
| Sunlit Reef | wide bays that run into each other round headlands, islets |
| Kelp Forest | long channels side by side, cross-cuts, clearings |
| Shipwreck Graveyard | one long straight keel, ribs off both sides, square holds |
| Lost Atlantis | courts, rings and avenues, mirrored both ways, smooth walls |
| Spore Grottos | round rooms joined by narrow necks |
| Treasure Shoals | many small caves in branching clusters |
| Abyss | one great void, lone pillars, clefts running out of it |

- No neck is narrower than 4.6 m: she fits through at her largest. (A shop's tunnel is meant to be narrower.)
- Water is never more than 16 m from rock, but in the Abyss.
- **Where two meet**, within 16 m of the border, the first's channels run on into the second, and the second's walls and
  pillars stand in the first's wide water: a wreck in kelp, courts broken off into the void.
- The rock over a depth is opened to the sky only as far as the depth above: that one's own shape stays whole.

## Where its places are (0.432.0)

`ReefTopology` reads each finished depth as rooms (stretches of water between necks) and what joins them: a dead end has
one way in, a junction three or more. Every place has a rule in those words, and something in the water that tells her it
is near (`FiniteReef.Clues`, `PlaceClueView`; within 14 m by water, thicker toward it, never through a wall):

| Place | Where | Its clue |
|---|---|---|
| Light spring | the end of a quiet branch beside a junction, in the reef's middle | bright plankton, no Murklings |
| Pearl clam | in one of the three dead ends farthest from her landing, in open view against its wall | flecks of nacre |
| Shell shop | a chamber in the rock off a junction | scattered shells |
| Secret chamber | rock between two or three rooms | a thin crack in her light |
| Elite's nest (depths 2–10) | a large room with three ways in at most | ink stains, water bending in slow rings |
| Crab Deal | a bay with two ways in at most, toward the rim | scratches, empty shells |
| Biome landmark | the biome's own feature: the keel's end, the central court, the largest grotto, a clearing in the kelp | its own piece of architecture |
| Dive shafts | rooms open on both depths; where two biomes lie below, a shaft leads to each | the funnel |

A depth is shaped anew, up to eight times, until all of them stand by their rules, and the best try is kept. A place that
still finds no room takes a looser rule, then any place that holds it (`ReefPlace.Loose`). `PlaceRuleTests` counts how
often on 32 seeds (`INKDEEP_SEEDS=5000` for the long run) and fails where a place is missing, cut off or overlaps another. On 5000 seeds (0.435.0) none is, and 97.4% (light springs)
to 100% (relics, shell caches) stand by their first rule.

## How each one plays (0.433.0)

Each biome but the first has one rule of its own (`PlaneBiomeRules`, `HabitatTuning`; what she sees of it: `BiomeRuleView`).
A line under the biome's name tells it as she first comes into the biome on a depth.

| Habitat | Its rule |
|---|---|
| Sunlit Reef | none: the reef as it is |
| Kelp Forest | Her light off among the kelp, whatever hunts her from more than 3 m loses her in 1.5 s. Murklings lie in the thick groves too, and wake when she comes within 4 m with her light on. |
| Shipwreck Graveyard | The hull's iron throws each of her shots back once. |
| Lost Atlantis | Mirrors stand all over it and turn her beam. The courts are mirrored: where one side has the shop or the spring, the hidden room is most often in its twin's place. |
| Spore Grottos | A cap held 0.6 s in her light opens. Its cloud (3.2 m, 5 s) slows whatever swims in it to 45%, her too. It fills again in 6 s. |
| Treasure Shoals | Shell caches hold half as much again. Up to four of the farthest side branches end in a hoard of shells, each with a Murkling on guard. |
| Abyss | A Murkling 9 to 36 m off, in open water and out of her light, sends a pale swell toward her: its bend tells where from. The lone pillars are on her chart from the start, as bearings. |

`BiomeRuleTests` holds each of them.

## What Clementine finds

| Habitat | What it looks and feels like | Its silhouette | Landmark |
|---|---|---|---|
| Sunlit Reef | Blue-green water and coral fans near the familiar entrance. | Coral fans on every shelf and wall top. | The ordinary reef's places and light features. |
| Kelp Forest | Layered green fronds, giant kelp and cuttlefish. | Kelp almost everywhere, rising from the floor to a canopy just under her plane. | Green light opens the Canopy Nursery. |
| Shipwreck Graveyard | Silt, rusted barrels, broken ship ribs, mantis shrimp and occasional cannons. | Whole wrecked hulls, their ribs open, as big as the water over them allows. | Blue light releases the Salvage Hold. |
| Lost Atlantis | Pale ruins, fallen arches, turquoise water. | Pale columns standing up out of the deep, some fallen on the shelves. | Green light charges the Drowned Orrery. Reflected light charges it faster. |
| Abyss | Sparse life, cold dark water, chimneys and firefly squid. | Black chimneys rising from the deep. | Red light wakes the Beacon Well, which stays lit on that depth. |
| Treasure Shoals | Amber water, banks of shells and sponges. | Heaps of gold coins along the reef's edges, a coin glinting now and then. | The Sunken Treasury opens after light reaches its three receivers in sequence. |
| Spore Grottos | Violet haze, caps on the cave floor, night lilies and squid. | Tall pale spore stalks from the deep, and caps on the shelves. | Bright blue light first stirs the Spore Nursery, then releases a cloud that slows Clementine while she is in it. |

The silhouettes are each entry's `decoration` (`BiomePropView`, 0.205.0). Things standing on the floor keep their
tops under her plane, so she swims over them and never through them. Kelp, columns, chimneys and spore stalks
stretch up from a floor of any depth. Small things lie only where the floor still shows, about 8 m down.

Her beam's strength and spectrum determine what reaches a fixture. Rock and other bodies can block the beam.
The standard lamp contains energy in all three bands. Changing its spectrum through the existing light options
can make a reaction faster or help avoid the spores. Landmarks sit in sheltered passages with room to approach,
away from start points, shafts and other major sites. They are optional. Discovered landmarks appear on the dive
chart and retain their state as the simulation window moves.

## Editing the catalog

Add entries to `definitions` using stable lowercase IDs. `defaultBiome` is the starting entry. List each permitted
contact in both entries' `neighbors` arrays. `weight` biases selection, and `preferredDepth` biases placement.
`minShare` and `maxShare` bound a habitat's share of Depths 1–10, every depth counting alike (0.2 is two depths). At
least one chain of five entries, each touching the next, must fit those limits. Where authored rules fail to fit a seed,
the game logs the problem and starts that dive with the built-in catalog.

`look` sets the water and rock colors, accent, haze and silt. `legacyProfile` supplies the existing water and rock
physics and other shared features. The weighted `mobs`, `fauna`, `plants` and `decoration` lists use the game's
existing kinds. `rules` controls ambient fish activity and tile cannon chance. Each optional `landmarks` entry sets
a landmark kind, display name, light band, sensitivity, charge time, radius and shell reward. Adding an entry
that uses the existing kinds needs a catalog edit and a shape of its own (`BiomeStructure.Shape`). A new mechanic or
decoration kind requires code.

The layout measures the reef's bare footprint and fits the five regions to the authored size and contact rules.
The blend is sampled in world coordinates, so changing a streamed tile leaves its local habitat intact. A worker
bakes two small palette volumes for the renderer. Tile decoration uses seeded Poisson spacing and the local
blend, and simulation checks fixtures only in the loaded window. The save records the chosen definitions and
order so catalog edits apply to later dives.

To preview a landmark in the game, start seed `KELP7Q2Z` at Depth 7 with
`--run-depth=7 --at=biome-site`. `--at=biome-site=SunkenTreasury` (any landmark kind) picks that habitat's
landmark at the depth. Add `--fire` to aim the lamp at the Spore Nursery.
