# Pearl classes and modifiers

Proposed and approved 2026-12-24; built in 0.423.0 (docs/PEARLS.md "Classes and modifiers" is the current text).

## Intent

A pearl is always the same today: a Scatter Shotgun found on Depth 1 equals one found on Depth 10, and luck never
touches what a pearl does. Each pearl found gets a **class** (Common, Rare, Legendary), rolled with her luck, and above
Common a **modifier** that raises one thing that very pearl does. Two dives with the same pearls then play differently,
and Luck becomes an upgrade worth choosing at a spring.

## Goals

- The higher her luck, the better the class; the pearl's own effect never changes, only grows.
- Every modifier fits its pearl and is felt in play (a Legendary at once, a Rare after a few shots).
- The class and the modifier can be read before she takes the pearl.

**Not goals:** no drawbacks, no second modifier on one pearl, no new pearls, no rerolling, no stronger beam (see
"Rules"), no change to where or how often pearls are found.

## Classes

| Class | What it has |
|---|---|
| **Common** | the pearl's own effect, as today |
| **Rare** | and one modifier, one number about 20–50% better |
| **Legendary** | and one modifier, one number about doubled, or a cost nearly gone |

### Odds

Luck comes from springs (+1 a level, five at most, kept between dives) and from the Pirate form (+2), so it runs 0–7.

| Luck | Common | Rare | Legendary | Legendaries in 10 pearls |
|---|---|---|---|---|
| 0 | 88% | 11% | 1% | 0.1 |
| 1 | 74% | 23% | 3% | 0.3 |
| 2 | 57% | 36% | 7% | 0.7 |
| 3 | 40% | 46% | 14% | 1.4 |
| 4 | 25% | 50% | 25% | 2.5 |
| 5 | 13% | 47% | 40% | 4 |
| 6 | 7% | 38% | 55% | 5.5 |
| 7 | 5% | 25% | 70% | 7 |

### Where a pearl comes from

| Source | Its odds |
|---|---|
| Clam, secret room, altar | the table |
| Shop | the table; price 100 shells Common (as now), 140 Rare, 200 Legendary |
| Elite Murkling | the table at her luck +1 for each of its modifiers past the first |
| Crab Deal | never Common: a roll of Common becomes Rare (she pays with part of her max health) |
| Tide Pulse, Sea Chart Nautilus (every dive's start) | always Common |

## Modifiers

Three Rare and two Legendary for each of the 13 pearls in play, equally likely within a class. "Now" is the pearl's
own number.

| Pearl | Rare | Legendary |
|---|---|---|
| **Scatter Shotgun** | **Tight Choke:** spread ±14° → ±9° · **Quick Pump:** 20% less wait between shots · **Long Barrel:** +30% range | **Double Load:** ×2 damage · **Feather Load:** costs 80% fewer lumens and +40% damage |
| **Charge Rifle** | **Quick Draw:** full charge in 1 → 0.8 s · **Heavy Slug:** +25% damage · **Fine Needle:** pierces from half charge, not only full | **Half a Breath:** full charge in 1 → 0.4 s · **Sea Splitter:** ×2 damage |
| **Spin-Up Machine Gun** | **Quick Start:** spins up in 1.2 → 0.8 s · **Steady Mount:** stray ±6° → ±3° · **Thrifty Belt:** 30% fewer lumens | **Overdrive:** top rate ×4 → ×6, for the same lumens a second · **Endless Belt:** 85% fewer lumens |
| **Tri-Shot** | **Closer Fan:** 8° → 5° between shots · **Bright Fan:** +25% damage · **Long Fan:** +30% range | **Three Suns:** +75% damage (each shot 46% → 81% of a plain one) · **Rapid Fan:** 40% less wait between shots |
| **Helix Shot** | **Wide Weave:** weaves 0.35 → 0.55 m to each side · **Swift Coil:** +30% shot speed · **Bright Strands:** +25% damage | **Twin Suns:** +80% damage · **Long Coil:** ×2 range (13 → 26 m) |
| **Grenade Launcher** | **Wide Flash:** blast 2.6 → 3.1 m · **Hard Core:** +25% damage · **Far Throw:** +30% range | **Great Bloom:** blast 2.6 → 4.2 m · **White Heart:** ×2 damage |
| **Ricochet Rounds** | **Extra Bounce:** 1 → 2 bounces · **Lively Bounce:** +25% damage after each bounce · **Second Wind:** +30% range once it has bounced | **Pinball:** 1 → 4 bounces · **Gathering Force:** +75% damage after each bounce |
| **Piercing Rounds** | **Sharp Point:** +20% damage · **Hot Passage:** +15% damage for each creature passed · **Weak Spot:** 10% chance of ×2 damage | **Gathering Lance:** +50% damage for each creature passed · **Heartseeker:** 25% chance of ×3 damage |
| **Split Rounds** | **Strong Halves:** each half 50 → 65% of the shot · **Long Splinters:** halves fly 4 → 6.5 m · **Narrow Split:** 40° → 25° off its way | **Four Shards:** 2 → 4 pieces, each still 50% · **Whole Halves:** each half 50 → 100% |
| **Concussion Rounds** | **Wide Bang:** 2.2 → 2.7 m · **Hard Bang:** 40 → 55% of the shot's damage · **Hard Shove:** +50% shove | **Collapse:** 40 → 100% of the shot's damage · **Great Bang:** 2.2 → 4 m |
| **Longshot Lens** | **Steep Lens:** 6 → 9% damage a metre · **Deep Lens:** at most ×1.6 → ×1.9 · **Near Lens:** starts at ×1.2, not ×1 | **Far Sight:** at most ×1.6 → ×2.6 · **Instant Focus:** the full ×1.6 from the start |
| **Heavy Rounds** | **Dense Core:** +20% damage · **Hard Landing:** +50% shove · **Wide Wave:** shove wave 1.7 → 2.4 m | **Leviathan's Weight:** +90% damage · **Tidal Impact:** shove wave 1.7 → 3.4 m, twice as hard |
| **Maelstrom** | **Long Turn:** full speed for 2 → 3 s · **Easy Turn:** costs 0.15 → 0.11 lumens · **Wide Water:** reach 6 → 7.5 m | **Weightless Turn:** costs 0.15 → 0.04 lumens · **Great Maelstrom:** reach 6 → 11 m |

**Why Feather Load has damage too.** A shotgun volley costs 0.0011 lumens, so the half lumen she starts with buys about
460 volleys: a saving alone would not be felt. Low cost is Legendary by itself only where it is: the machine gun (0.009
lumens a second, the half lumen in 55 s) and Maelstrom (0.15 a use, nearly a third of it).

## Rules

- **Shots only.** A modifier never changes her beam, light bombs or arms. (The damage and fire rate stats would raise
  the beam too, so modifiers use numbers of their own.)
- **A modifier's strength is free.** A shot costs lumens by its damage today, so Double Load would cost double. The
  cost is counted from the damage without modifiers.
- **Together.** Her pearls shape one weapon, so a modifier holds for every shot it can touch: a Double Load shotgun
  with a Charge Rifle fires charged pellets at double damage.
- **Adding up.** Modifiers of the same number add (+100% and +75% make +175%, not ×3.5). At most: damage +200%, wait
  −60%, cost −90%. Growth by bounces or by creatures passed stops at ×3, each on its own.
- **Named combinations** (Depth Charge, Pearl Necklace and the rest) work as now and need the pearl, of any class.
  Four Shards doubles Pearl Necklace's ring from 8 to 16 rounds.
- **Pearls that stack.** Each copy of Ricochet Rounds and Heavy Rounds has its own class and modifier; all count.
- **A better one of what she has.** A pearl taken once leaves the pools today, so an early Common would shut out its
  own Legendary for the dive. It may now come back, but only in a higher class than hers, at 35% of its weight (as a
  second copy of a stacking pearl does). It replaces hers.
- **Murklings do not answer.** Their threat is rated without modifiers: a lucky pearl makes her stronger, not them.
- **By hand.** Maelstrom's modifiers hold for the pearl's whirl, not for the one by hand.

## When it is rolled

- As the pearl is placed: with the level, or as an elite breaks; with her luck at that moment. A level of luck taken at
  a spring counts from the next pearls placed. It never changes after, so the card tells the truth.
- Order: the class, then which pearl, then its modifier.
- On a random stream of its own, from the seed and the place: levels stay as they are, and the same seed with more luck
  gives the same class or a better one, never a worse one.

## What she sees

```
 ┌──────────────────────────────────────────┐
 │ (●)  Scatter Shotgun           LEGENDARY │
 │      Wide-angle view                     │
 │      ◆ Double Load: ×2 damage            │
 │      • Fire 10–16 short-range pellets …  │
 └──────────────────────────────────────────┘
```

- **The card** (floating over a pearl, while absorbing, in the pause menu, the held active pearl) shows the class at
  the right and the modifier first, in the class's colour. A Common one looks as it does today.
- **The pearl** keeps its colours and engraving, which say what it does. Rare has a thin silver rim, Legendary a thin
  gold one with a slow glint across it. Its light is no stronger: nothing out-glows Clementine.
- **The call** at the screen's edge does not tell the class: she learns it as she comes near.
- **Sea-pedia** lists each pearl's modifiers with their numbers, and `docs/PEARLS.md`'s generated tables do too.

## Approaches

1. **A modifier is data on the pearl; what she holds is "pearl:modifier"** (chosen). `items.json` lists each pearl's
   Rare and Legendary modifiers as numbers; the catalogue resolves `hammerhead:double_load` to the pearl with the
   modifier merged in. Saves, stands and pearls lying about stay plain strings. What compares ids (copies held, named
   combinations, pools) must read the part before the colon: that is the main risk, held by tests.
2. **A pearl object with a class and a modifier.** Cleaner types, but it changes the save format and every place that
   passes an id, for the same play.
3. **Sixty-five more items.** No new code to hold them, but pools, "once a dive", combinations and the pearl count in
   Sea-pedia would all break.

## Checks

- Tests: the odds match the table over many seeds; more luck never lowers a class; every pearl in play has three Rare
  and two Legendary modifiers; each modifier changes its number and leaves the beam alone; Double Load costs what a
  plain volley does; the limits hold; a held pearl returns only in a higher class and replaces hers; combinations work
  with modified pearls; levels are the same as before.
- By eye: the card and both rims, and the two strongest pairs (Overdrive with Great Bang, Double Load with Half a
  Breath) for balance and frame time.
- Debug: `--pearls=hammerhead:double_load` gives a chosen modifier; `--luck=` exists already.

## My calls, to confirm or change

1. **Common has no modifier.** The request says both "only basic functions" and "a set for each class"; this follows
   the first. The other way: tiny ones (about +5%), which would be hard to notice and make every card longer.
2. **High luck is a chance, not a promise.** At luck 5 a Legendary is 40%, so it stays an event.
3. **A better copy may replace hers.** Without it, luck gained late in a dive is mostly wasted.
4. **All numbers are a first setting,** to tune once played.
