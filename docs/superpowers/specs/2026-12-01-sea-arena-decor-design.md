# Sea arenas and a decorated reef: no boss sublevel

Status: approved by the user ("Go", 2026-12-01). Follows the reef volume (2026-12-01-reef-volume-design.md).

## Intent

The user: "no sublevels like 'the approach' where the boss is / all reef should have the flora and decorations of 'the
approach' and not be plain / the boss poi should be spawned like any other poi on the map - just allocate broader area
for it and close it behind the seal wall". Answers: the boss is **optional** (she may skip it and dive on; the fight is a
challenge, its cleansed pearl the reward) and there is an arena on **every open level**.

Why: the boss level is a separate, hand-made level reached through the lair hole; it breaks the endless volume, and it
is the only richly decorated place (343 decorations in its log, 0 on an open level).

## Goals

1. **No boss levels.** Every crossover level that was a boss level (`LevelPlan.HasBoss`, template "approach") is an
   ordinary open level. The lair (`ReefPlaces.Lair`, its hole in `OpenSea.Fill`, `DestinationOf`'s lair branch, its
   arrow) is removed. Diving goes on as from any open level.
2. **An arena on every open level**, chosen like a place but taking a broader area:
   - one per slice, about 90 m from the slice's origin (as the lair was), in a seeded direction, seeded by the reef
     seed and the slice (so the level above can know the arena of the slice it lands on);
   - its footprint: a clear disc of `CaveLayout.ArenaRadius` (15 m), a rock ring round it, one door in the ring
     `CaveLayout.ArenaDoor` wide, and a water corridor from the door to reachable diveable water outside; all made by
     the field's nudges, so the drawn reef and the sim agree;
   - no other place within `ReefPlaces.Apart` (36 m) of its ring;
   - the door closed by a `SealKind.Boss` sealed wall (`SealTuning.BossHits`), opened by her light as today;
   - inside, today's boss fight: the boss is the depth's roster (`BossRoster`), varied per level; on defeat its pearl is
     cleansed and left where it sat (CLAUDE.md boss rules); no other creature inside the arena;
   - optional: she can dive from anywhere at any time, fight or not; nothing gates the level on it.
3. **A decorated reef.** Open levels grow the approach's decoration (its flora scatter, coral gardens, meadows, brain
   corals, the biome's props) on the reef's visible surfaces: the rock below her plane down to the view's floor and the
   walls at her plane, at about the approach's amount per area, grown per tile on the worker.

## Non-goals

- Changing the boss fights themselves, the hand-made levels that are not boss levels (haven, tutorial, dive caves), or
  the volume's streaming. `--dbg-closed` (template levels) keeps working as it does.

## Anti-goals

- She is never trapped: no start, landing or place inside or cut off by the arena's ring.
- Decoration floating in water or buried in rock; decoration that out-glows her.
- A hitch when the arena or a tile's decoration comes in.

## Constraints

CLAUDE.md: realistic creatures, ink vs light, every boss holds a corrupted pearl that is cleansed into the reward and
left in place, the boss's shots are ink, no other creature in the arena during the fight; build + tests before commit;
bump `GameVersion`; GAME.md and the system documents (DIVE.md, STREAMING.md, the boss / places docs that describe the
boss level or the lair) kept in step. Core stays deterministic and Godot-free.

## Approaches

- **A. The arena as a place of the volume (chosen).** `ReefPlaces` holds one arena per slice; its shape comes from
  nudges; the sim gains a sea arena (boss placed when it comes into the window, moved with the window). One reef, one
  way of making places.
- B. Keep a boss sublevel but reach it by a door instead of a hole. Rejected by the user ("no sublevels").
- C. Stamp a hand-made arena template into the window. Two sources of rock that would disagree with the drawn volume.

## Designer's calls (correctable)

- The tutorial's open rift level has no arena (it is the tutorial).
- The arena's seed is the reef's and the slice's, not the level's, so a dive's landing can avoid the arena below.
- The boss's state is kept per level while the level lasts: a freed boss never comes back; leaving the window mid-fight
  resets the fight when it comes back.
- Decoration reads the 3D surface of her band's tile (the highest rock below her plane in each column, the walls where
  her plane is rock), not the band above.

## Left to the builder

Ring width and corridor length; the nudge layout of the ring; how the boss's view appears mid-level; decoration
thresholds on the volume's heights, so long as the amount per area matches the approach's.
