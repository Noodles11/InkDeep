# Elites instead of bosses (depths 1–10)

Approved 2026-12-18 ("Usuń areny i rób tak jak zaproponowałeś").

## Intent

Depths 1–10 lose their optional boss fights. In their place, any Murkling may come out as an **elite**: rarer and
lighter near the top, more common and with more modifiers deeper and later in the run. The game keeps the threat
rising without separate set-piece fights. The Hollow Moon (depth 11) stays the one boss.

## Goals

- **Arenas.** There is no boss arena on depths 1–10. The finite reef carves no clearing there, so no boss spawns. The
  boss code (roster, folk bosses, Drippus, the generator) is kept in the code but switched off.
- **Who can be elite.** Every Murkling is rolled once as it is made. Primes, Drippus brood, a prime's pieces, the
  pieces of a splitting elite, turned fish (lesser) and division daughters are never elite. Neither is anything on the
  final depth.
- **Chance of an elite** (`EliteTuning.Chance`):
  - depth 1: 3%;
  - depth 2: 12%, then +3.5% a depth, to 40% at depth 10;
  - × (1 + 0.25 × danger step), at most 60%.
- **Tiers.** An elite has 1 modifier. It gains a second with `NextTier` = (25% at depth 1 → 45% at depth 10) ×
  (1 + 0.25 × danger), at most 70%. Each further modifier is half as likely as the one before. At most 4 modifiers.
- **Modifiers.** Drawn without repeats from a pool of 10:
  1. **Armoured:** its meter × 3.
  2. **Cruel:** its hits × 3.
  3. **Swift:** moves × 1.6; its wind-ups and throw timer ÷ 1.6.
  4. **Tiny:** body × 0.6, harder to hit; its meter and hit are unchanged.
  5. **Vengeful:** each discrete hit of hers makes it throw a ring of 6 ink drops, at most once every 0.6 s.
  6. **Regrowing:** after 2 s without being hit it regains 8% of its meter a second, lit or not.
  7. **Leech:** each hit it lands on her heals it by 15% of its meter; clinging, it heals 15% a second.
  8. **Splitting:** as it breaks, two lesser Murklings (never elite) come out of it.
  9. **Shaded:** her beam's burn on it × 0.5.
  10. **Spiteful:** as it breaks, it throws a ring of 10 ink drops.
- **Threat rating.** The modifiers are applied before the rating, so the rating counts them.
- **Look** (revised by the user). Each modifier adds one violet outline of the shell itself, like the battle-cry
  ripple when it wakes but held still: each 0.13 m farther out than the last. The outlines show whenever its shell
  is seen, and they are drawn in 2D like the ripple.
- **Rewards.** With n modifiers:
  - lumens × (1 + n);
  - n × (2–4) shells, as a pot's;
  - a pearl with chance min(20%, 3% × n × (1 + 0.15 × luck)). It comes from the "boss" pool while any of it is left,
    so boss pearls stay in the game; otherwise from the general offer.
  - Luck's double-shell chance applies to the shells as usual.
- **Rolls.** Elite rolls use their own random stream, so a run's levels are the same with or without them.

## Non-goals

- No elite-only visuals besides the rings: no new body art and no faces.
- No elite kinds other than Murklings, since they are the only active mobs.
- No change to the Hollow Moon, the danger clock or luck.

## Rulings (my calls)

- **Spiteful is a ring of drops, not a puddle.** A lasting puddle hazard needs a new sim object and its own view; a
  ring of drops reuses the Murkling's own throw.
- **The size grade "Elite" is renamed "Big".** This is `MurkGrade.Big`, the big Murkling that pulls her, so it does
  not mix up with the new elites.
- **Leech is defined in her terms.** Her light is her health, so its hit already drains her lumen. Leech is that hit
  healing it.

## Approaches considered

- **Chosen: a flag set on the Murkling as it is made.** Modifiers are read where each behaviour already lives (meter,
  damage scale, body radius, beam burn, hit, burst), plus a small `StepElites` for Swift and Regrowing.
- **A wrapper creature kind.** Rejected: it would duplicate the Murkling paths.
- **Elites only in former arenas.** Rejected by the user: the arenas are removed.
