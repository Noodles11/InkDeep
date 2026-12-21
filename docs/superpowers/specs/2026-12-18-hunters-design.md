# Fading light, hunters and dormant lumen clouds

Approved 2026-12-18 ("Rozpisz i wykonaj").

## Intent

The Murklings are not dangerous enough, and first runs should end fast while the player learns. Gathering lumens
should be a fight to survive. Three changes start this; the rest of the earlier proposals (fewer lumens on the floor,
lumens as bait, packs, throwers keeping their distance) waits.

## Design

- **Fading light** (`PlaneOptions.LightFades`, on in the game).
  - Her light fades at a steady rate, whether or not she shines her beam.
  - On Depth 1, her starting half-lumen is gone in 300 s. Each depth fades 10% faster:
    `LumenTuning.FadeAt(depth) = Start / 300 × (1 + 0.1 × (depth − 1))` lumens a second.
  - The rate does not depend on how many lumens she holds, so more lumens means more time.
  - The old glow drink is dropped while the fade is on. The beam's and shots' costs stay.
  - Barren levels (the Hollow Moon's approach and arena) do not fade. (Builder's call: the reef has no haven flag to read.)
- **Hunters** (`PlaneOptions.Hunters`, on in the game).
  - A woken Murkling no longer goes back to sleep when her light leaves it.
  - It sleeps again only once she is more than 2 × its Sense away for 5 s.
  - While her beam shines, it does not swim straight at her. It circles at the edge of her glow, at 0.75 × its swim speed (her aura's reach
    + 0.8 m) toward the side her beam is not facing.
  - Once it is out of her beam's front half (cos > −0.17 from her back), or her beam is off, it commits for 2 s and
    attacks the way its kind does.
  - Backwakes, Teleporters, primes and clinging ones keep their own ways.
- **Dormant Murkling as a lumen cloud** (view only, 2D).
  - A sleeping Murkling is drawn as a small cloud of lumen glyphs (12 of them, white and ecru, as a loose lumen's),
    in place of its core.
  - When her light falls on it, or it wakes, the glyphs converge into its core over 0.5 s; the core fades in as they
    arrive. They scatter again when it sleeps.
  - Her magnet never draws them: that is the tell.

## Approaches

- **Hunters as a step before each kind's own attack** (chosen): a stalking step decides only *where* it waits, and
  each kind's existing attack does the rest.
- **A new state machine per kind.** Rejected: it would duplicate the ram, magnet and strike code.
- **The disguise drawn by the lumen clouds' own glyph batch** (chosen), with the gather state shared with the core.
  It is already 2D. A new sprite system was rejected.
