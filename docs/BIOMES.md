# Biomes

The dive seed selects Sunlit Reef and four other habitats from [data/biomes.json](../data/biomes.json). Their
boundaries run through the same continuous terrain that Clementine swims through. A habitat can run sideways
across a depth and carry on through several depths. The Bedrock Leviathan's arena blends into its own lighting
as she descends to Depth 11.

## What Clementine finds

| Habitat | What it looks and feels like | Landmark |
|---|---|---|
| Sunlit Reef | Blue-green water, coral fans and glass shrimp near the familiar entrance. | The ordinary reef's places and light features. |
| Kelp Forest | Layered green fronds, giant kelp and cuttlefish. | Green light opens the Canopy Nursery. |
| Shipwreck Graveyard | Silt, rusted barrels, broken ship ribs, mantis shrimp and occasional cannons. | Blue light releases the Salvage Hold. |
| Lost Atlantis | Pale ruins, fallen arches, turquoise water and lantern shoals. | Green light charges the Drowned Orrery. Reflected light charges it faster. |
| Abyss | Sparse life, cold dark water, chimneys and firefly squid. | Red light wakes the Beacon Well, which stays lit on that depth. |
| Treasure Shoals | Amber water, banks of shells and sponges. | The Sunken Treasury opens after light reaches its three receivers in sequence. |
| Spore Grottos | Violet haze, caps on the cave floor, night lilies and squid. | Bright blue light first stirs the Spore Nursery, then releases a cloud that slows Clementine while she is in it. |

Her beam's strength and spectrum determine what reaches a fixture. Rock and other bodies can block the beam.
The standard lamp contains energy in all three bands. Changing its spectrum through the existing light options
can make a reaction faster or help avoid the spores. Landmarks sit in sheltered passages with room to approach,
away from start points, shafts and other major sites. They are optional. Discovered landmarks appear on the dive
chart and retain their state as the simulation window moves.

## Editing the catalog

Add entries to `definitions` using stable lowercase IDs. `defaultBiome` is the starting entry. List each permitted
contact in both entries' `neighbors` arrays. `weight` biases selection, and `preferredDepth` biases placement.
`minShare` and `maxShare` bound a habitat's share of sampled swim water across Depths 1–10. At least one connected
group of five entries must fit those limits and have enough room around the start. Where authored rules fail to
fit a seed, the game logs the problem and starts that dive with the built-in catalog.

`look` sets the water and rock colors, accent, haze and silt. `legacyProfile` supplies the existing water and rock
physics and other shared features. The weighted `mobs`, `fauna`, `plants` and `decoration` lists use the game's
existing kinds. `rules` controls ambient fish activity and tile cannon chance. Each optional `landmarks` entry sets
a landmark kind, display name, light band, sensitivity, charge time, radius and shell reward. Adding an entry
that uses the existing kinds requires only a catalog edit. A new mechanic or decoration kind requires code.

The layout measures the terrain's open water once and fits the five regions to the authored size and contact rules.
The blend is sampled in world coordinates, so changing a streamed tile leaves its local habitat intact. A worker
bakes two small palette volumes for the renderer. Tile decoration uses seeded Poisson spacing and the local
blend, and simulation checks fixtures only in the loaded window. The save records the chosen definitions and
order so catalog edits apply to later dives.

To preview a landmark in the game, start seed `KELP7Q2Z` at Depth 7 with
`--run-depth=7 --at=biome-site`. Add `--fire` to aim the lamp at the Spore Nursery.
