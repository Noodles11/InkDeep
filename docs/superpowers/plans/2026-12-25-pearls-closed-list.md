# Pearls: the closed list, build plan

**Goal:** 32 pearls in four families, each with a price, and a card that shows both before she takes one.

**Spec:** `docs/superpowers/specs/2026-12-25-pearls-closed-list-design.md` (approved 2026-12-25: "Buduj do samego końca
zgodnie z projektem"). Every number is there.

**Architecture:** Pearls stay data (`data/items.json`) with a flag each; numbers live in tuning classes, modifiers in the
`Boost` enum. Three pure sheets are read by both the game and the card, so they cannot disagree: `Lamp` (her beam),
`Body` (dash, magnet, carry, hits, swimming, fade) and `GunSheet` (a volley). Her beam reads only `Lamp`, never
`Loadout.Shot`.

**Ruling: the order.** The spec deletes the unused pearls last. It is done first here: the end is the same, and every
later stage then changes less code. Cost if wrong: none for the player, a harder revert.

## Global constraints

- `dotnet build InkDeep.csproj` and the whole of `src/Core.Tests` before each commit; one version per stage from 0.436.0.
- GAME.md §8 and §14, PEARLS.md (generated tables) and the system pages follow each stage.
- Creatures look real; her light is warm gold to white, corruption black ink; nothing out-glows her but a cleansing.
- Canvas shaders only; no save compatibility; no push.

## Stages

- [ ] **1. The rest goes, the families part (0.436.0).** Delete the pearls that are not in play and do not become one of
  the 32, ten constellations, five transformations, and the code, tests and pages only they use. Her beam no longer reads
  the shot pearls. The minimap is hers. Luck tops at 5. Tests: `Shot_pearls_leave_her_beam_alone`, `The_minimap_is_hers`.
- [ ] **2. Prices and the card (0.437.0).** `ItemDef.Family`, `ItemDef.Price`; the six new shot prices; Ricochet and Heavy
  Rounds held once; `GunSheet`; the card; 0.6 s at a pearl. Tests: one per price, `The_card_says_what_the_gun_does` for all 12.
- [ ] **3. Optics (0.438.0).** `Lamp.Of(Loadout)`; eight pearls and their 40 modifiers; a weaker beam wakes slower.
- [ ] **4. Biology (0.439.0).** `Body.Of(Loadout)`; six pearls and their 30 modifiers.
- [ ] **5. Active (0.440.0).** A price per pearl; Bubble Shield, Daybreak, Prism Pearl, Sounding and their 20 modifiers.
- [ ] **6. Builds and supply (0.441.0).** Four synergies, twice the odds for a begun one, relic places half pearls, a count over
  simulated dives, and the test that closes the list at 12, 8, 6 and 6.

## Review focus

- A pearl taken by brushing past it, or never taken because she drifts: the ring empties slowly, not at once.
- The last spark: a price she cannot pay leaves her at 0.05 lumens and the pearl weak, never dead by her own hand.
- Two pearls that both slow or both fade: prices add, and swimming never falls under half speed.
- A pearl of a higher class replacing hers: the card compares with the one she holds, not with none.
- A dive saved in the middle of a whirl, a double or a shield comes back the same.
