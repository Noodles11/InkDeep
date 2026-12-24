# The corruption war

The adventure (`PlaneOptions.Adventure`, the game's default) replaces most of this: its ink is dots in the water poured
by vents, its creatures are the reef's fish turned, and most of the war's creatures are switched off. See
[ADVENTURE.md](ADVENTURE.md). What follows is the war as it runs with the adventure off (and the parts the adventure
keeps: corruption meters, her light's holes, Inkwardens, lesser murklings' cling).

How Ink Deep's corruption, its enemies and the boss arena are built. The design brief is "Corruption & Combat:
Implementation Instruction". The simulation is in `src/Core/Plane/PlaneCorruption.cs` (the field, its tuning and
`PlaneOptions`) and `src/Core/Plane/PlaneBlight.cs` (Blightroots, murklings, the arena). The
presentation is in `src/Game/TopDown/BlightView.cs`, `CorruptionView.cs` (the field's
texture) and `CleanseMeter.cs`, and in the shaders
named below. The pufferling enemies are retracted (`PlaneOptions.Pufferlings = false`): none are placed. The healthy fish still swim the reef, and a prime's throws turn those they burst among (see Lesser
murklings; 0.152.0: no murkling hunts them).

## The field

- A density grid of 0..1 for every half-metre cell (250 × 250), laid at level start from the map alone
  (`CorruptionField.ForMap`). **Half the open floor** starts corrupted (`Cover` 50% + 10% per Menace, at most 85%).
  Each cell's score is patchy noise lifted toward the level's deep end (its boss arena, else its exit;
  `Condense` 0.18). The top share is corrupted, thin (0.5) at its edges and thick (1) well inside. In practice about
  60% of the floor near the deep end is corrupt against about 12% at the far side.
- **Spreading:** Blotters smear corruption over clean floor (`CorruptionField.Spread`). Spread ink counts toward the
  level's total to cleanse, and Blightroots regrow it. It never reaches safe places (`Guard`).
- **Safe places** (the start, shops and clam rooms) are clean out to their radius + 3 m, feathered over 4 m.
  Blightroots never stand within 18 m of their edge.
- The **boss arena** is the condensation zone: density 1 everywhere inside.
- **Her light** cleanses a 2.4 m disc under her at 3.2 density/s. Lantern Pearl's glow widens it. The corruption
  never harms her.
- **A popping bubble** cleanses a burst of 1.4 m + 0.22 m per merged bubble (at most 4.2 m), scaled by the bubble's
  remaining light.
- **The ink is the matter the corrupted are made of.** Every creature born during the level (a budding murkling or
  prime, a Blotter's guard, a Blotter born from corruption) drinks a fixed amount of ink (`CorruptionField.Plan`,
  `Drink`) from anywhere on the level: the nearest corrupted cells first, then further and further out until its
  cost is paid, however far that is. So its draught is small on thick ink and reaches far where the ink is thin or
  gone. Only when the whole level holds less than its cost is it not born. **Its birth shows only in light:** the ink
  streaming into it and the blob it swells into are seen only while her glow, a beam of hers or a lit charge stone
  falls on where it is born (`PlaneWorld.CoreLit`); in the dark it gathers unseen. Born, it rises with a ripple of the
  water over it, wavering as the air over a hot road does, lit or not (`MurklingEmerged`). The ground it drank is left
  dark and empty, with no gold since she did not cleanse it (`CorruptionField.Drunk`). A
  living Blightroot regrows that ground like any other. The creature holds the ink (`CorruptionField.Held`) until she
  frees it; then it is cleansed (`Release`). Costs are in density × m² (1 is a square metre of the thickest ink):
  a murkling 3.6 (about a 1.2 m disc of thick ink), a prime 43.2 (twelve murklings), a Blotter born 21.6 (six
  murklings).
- **The look of a birth** (`BlightView.Gathers.cs`): the ink is sucked in as if by a vacuum. Dots of ink leave the
  very cells it drinks (as many from each as its share), are lifted off the floor, creep, then whoosh in, stretching
  along their flight and arcing over any rock in the way, into a blob of darkness swelling low over the floor as they
  arrive. Once all the ink is in, the blob rises to her plane as the creature. The dots are drawn after the water
  pass, like the ink, so they stay sharp. The creatures that wake with the level and lesser murklings
  (turned fish) drink nothing.
- Totals are kept as cells change, so the level's cleanse share (`PlaneWorld.Cleansed`) costs nothing to read. It
  counts the ink on the ground and the ink the living creatures hold, so a birth never makes the level cleaner: only
  her light and freeing them do.
- **Tipping points:** at 50% cleansed murkling budding slows (×2 interval everywhere); at 75% regrowth stops.

## Blightroot (`Blightroot`)

An octopus the corruption has drawn up into a pole of ink (`BlightView.Octopus.cs`), draining its ink into the
ground round it, which is why that ground is the level's main source of ink. Freed, it becomes itself again and swims
away.

- **Its look** (all of it painted as the murklings are, its ink brushed in flowing strokes with ragged dry-brushed
  rims in its blue; no eyes):
  - A pole of ink (`ink_stalk.gdshader`) standing from a splay of rootlets on the sand up to its head, swaying, knotted
    here and there, its strokes running up it.
  - Its head, raised high on the pole (1.9 m over her plane: it stands tall, as kelp does): the target her light drains.
    Standing between her and the camera, its head and pole are drawn over her where they cover her, by kelp's rule
    (`over_her.gdshaderinc`, `murkling_over`, `ink_stalk_over`), and she wears her outline meanwhile. A liquid body (as a murkling's,
    `murkling.gdshader`): it breathes, swells on the pulse, sways on its pole, and shrinks as her light drains it. Her
    hits dent it as they dent a murkling (a deep dent that rings back) and push it back on its pole. Ink runs down its
    pole into the sand.
  - It wears the Blightroot's blue under the ink, and its light's outline like every corrupted creature.
- **Freed** (smoothly, over 1.1 s, then away): its ink bursts off its head; the pole runs away from the top down into
  drips and the rootlets draw back into the sand; its head takes its own healthy coral, rounds out whole and draws out
  into a mantle while eight arms grow out under it, hanging, then curling. Then it swims **up** off the seabed toward
  the light, quickly, drifting a little away from her, in strokes of its arms every half second (each a contraction,
  arms closing back and the mantle squeezed, that drives it on, then a glide as they flare), its mantle pointing up its
  way and its arms trailing under it, a trail of clean bubbles behind it. It fades out 3.4 s after it was freed.
- **Its guardians:** while it has been struck by her light within the last 3 s, its area's murklings wake to guard
  it. Its area buds every 5 s ÷ (1 + 1.5 × Menace) (5 s in the early depths, 2 s by the Tank), each bud 4–7 m round
  it (at least 5 m from her, drinking its ink as any bud does). Its cap rises by 1 + round(2 × Menace), and it buds
  even when its area has been cleansed out of budding. As they wake a dark blue ripple runs out over the floor and a
  low call sounds (`GuardiansWoke`).
- Placed on plazas and canyon points, reachable from the start, 22 m apart, never in the arena or the shaft. There
  are 3 + 1.5 × Menace of them, at most 6. A level's template (DESIGN-TOPDOWN §4.8) may cast them otherwise: so many,
  at its anchors (by a place it guards, in dead ends…), or none; and every corrupted kind below likewise.
- **Regrowth:** it restores its 9 m reach toward the starting density at 0.1/s, strongest at the octopus.
- **Shot down:** its corruption meter (see "Corruption meters" below) is 125 × (1 + 1.2 × Menace), so it takes 13
  default shots on its 0.9 m mantle in the Shallows, more deeper down. Nothing regrows it (only a leak heals). Emptied, it is freed (above; its ink pops, see evaporation below), its cleansing
  running through its whole reach in 0.7 s. Cleansing the ground round it no longer harms it.
- **A boxing pole** (`BlightView.Octopus`): its foot held fast in the sand, its pole leans on a spring and rings back
  upright. Her hits push it back, away from the shot, each as hard as it struck (a push of 1.4 + 6 × the hit's share
  of its meter); a run of them pushes it further, never past 0.45 rad.
- **Its hammer** (`PlaneBlight.StepHammer`, `BlightView.Octopus`): when she comes within 4.2 m it rears back away from
  her for 0.5 s, its pole drawing up to 1.3 times its height, its aim following her; then its head comes down at her
  in 0.14 s, ever faster as a hammer falls, its pole drawn out as far as it needs to reach. If she is still within
  4.6 m and in front of it as it lands, it lands on top of her (drawn over her, as above), corrupts her
  for 10 (harder with Menace, as all that hurts her) and knocks her away at 9 m/s; else it strikes the sand as far as it reaches her way. Where it
  lands: its liquid head flattens on the blow and rings back, 16–22 drops of it are torn off and flung out round it
  (slowed hard by the water, sinking a little), 3–5 chunks of it are ripped away, and the water is shoved out in two
  rings of refraction (the swells' distortion, `WaterSwells.AddRing`: a quick wide one and a closer one); a thud and
  a jolt of the screen. It rests on what it struck for 0.1 s, then rises back slowly through the water over 0.55 s
  and waits 1.2 s before it may swing again. A dash as it comes down takes nothing. It never swings while it gathers
  a pulse.
- **The pulse:** every 4 s it gathers for 0.8 s (the telegraph): its head swells, a swell of ink climbing its pole into
  it, and it stretches up a little; then it squashes all the way down to the sand in 0.07 s as a ring of ink runs out
  at 10 m/s, and springs back up. The ring
  stains cleansed ground back to 0.35 and snuffs out each of her shots it crosses. Passing over her, it corrupts her
  for 6 (harder with Menace) (once per ring). Dashing through it takes nothing.

## Blotters (`Blotter`)

Hermit crabs the corruption took over: a small crab under a huge shell of ink, spreading the corruption
(`PlaneBlotters.cs`).

- **Waking:** 2 + 1 per Menace (at most 6 alive) wake with the level. They start on thick ground (≥ 0.6), at least
  25 m from her start and 15 m apart, out of the arena and the shaft.
- **Born from corruption:** every 20 s there is a 5% chance (+3% per Menace) that one rises out of thick ground at
  least 18 m from her, while the level holds ink enough for it. It takes 1.5 s, with a dark ripple, and drinks six
  murklings' worth of ink (21.6) as it rises, sucked into it from the nearest ink. Freed, that ink is cleansed.
- **Creeping:** 1.2 m/s (+0.2 per Menace), surging and easing under its load. It turns slowly (1.6 rad/s) toward clean floor
  in sight 4–20 m off, the nearer the better, avoiding safe places and the arena. It re-picks a target on arrival,
  after 10 s, when stuck for 2.5 s, or once its target has been corrupted.
- **Spreading:** it smears ink over a 2.6 m disc beneath it, toward density 0.9.
- **Tough:** its corruption meter is 100 (+120% per Menace), about ten default shots in the Shallows. Nothing regrows it (only a leak heals). Each shot bursts on it. Emptied, its shell pops (see evaporation below) and it
  cleanses a 5 m disc.
- **Body:** one round shell, 1.9 m in radius (`BlotterTuning.ShellRadius`, `Blotter.Touches`), takes her hits and hurts
  on contact; the crab under it is too small to matter. Against rock its footprint is 1.4 m.
- **Contact:** 8 corruption, with the usual hit grace, and a 7 m/s shove away.
- **Corruption bombs:** every 3.5 s its shell pushes an ink ball out of its top. The ball arcs for 1.1 s and lands 3–7 m
  away at random. If her light struck it in the last 3 s, it lands where she stood when it was thrown, if she is
  within 13 m. A dark ring on the ground marks the landing spot and tightens as the ball falls. The splash spreads
  corruption over 2.2 m. If she is in it, she takes 10 corruption and is thrown back at 9 m/s. A dash slips it.
- **Guards:** every ~6 s (less with Menace) there is a 70% chance a murkling buds 2.5–4.5 m from it, up to 2 + Menace
  guards alive (`Murkling.Guarding`).
- **Looks** (`BlightView.Blotters.cs`):
  - **The shell:** a round bun of matte orange-rimmed ink like a bao (or a Bulbasaur's bulb), flat underneath, from
    just off the floor up past her plane. Its soft pleats swirl up into a pinched knot on top. It bobs and rocks on the
    crab's steps, and ink beads off it.
  - **The crab:** lobster red, far too small for its shell. It pokes out of the shell's front with amber-tipped eye
    stalks, one big claw and one small one, and four legs scuttling.
  - **Its bombs:** over the last 0.6 s before one, the shell squashes, swells and twists its knot. Then it springs up
    and pushes the ball out of the knot with a spurt of ink, while the crab keeps walking.
  - **Freed:** the shell pops. The bare crab, its soft pink tail showing, does a double take (a hop, its eyes shooting
    up, a look one way and the other). Then it scuttles off sideways, away from her and round rock, until it is off the
    screen, where it is gone.

## Thumpsquirts (`Thumpsquirt`, `PlaneThumpsquirts.cs`)

A corrupted sea squirt: an upright tube of matte ink (1.6 m tall, 0.84 m across) with two siphons glowing a dim
stolen ember. It stands on the floor where the floor comes near her plane and hangs just under it over deep water.

- **Where:** from Depth 2 (the Sunken Galleon) on: one a level there, 1–2 in Depth 3, 2 from Depth 4, never more than 3.
  Never within 20 m of her start, 18 m apart, never in the arena. It wakes when she is within 16 m and goes back to
  rest past 26 m.
- **Its cycle:** three leaps, a rest, a roll, a rest, and leaps again.
- **A leap:** it contracts into a squat drum, trembling, for 0.6 s (the telegraph), then locks onto where she is (at
  most 12 m off, onto open floor) and springs up stretched thin, flying 0.9 s in a high arc; a dark ring tightens on the
  ground where it will land. In the air it cannot be harmed: her light passes it by. It lands squashed and rebounds
  (0.35 s).
  - **Landing on her:** 14 and a hard shove (12 m/s).
  - **Every landing:** a ring of ink runs out to 4 m at 12 m/s: passing over her it corrupts her for 6 (harder with Menace)
    and shoves her off (8 m/s), a dash slipping through it; it stains cleansed ground it crosses back to 0.35, as a
    Blightroot's pulse does.
  - **Landing on uncorrupted ground** stains 2 m of it toward 0.7.
- **The roll:** it tips onto its rim (0.4 s) and runs on it like a coin after her for 4 s at 4.5 + 0.5 × Menace m/s
  (she cruises at 6), turning at most 2.2 rad/s, so she can sidestep it; it inks a 1 m trail behind it. Rolling into
  her: 10 and a shove. Then it rights itself (0.4 s).
- **The rest:** 2.5 s upright, heaving: the best moment to strike it.
- **Freeing it:** its corruption meter is 90 × (1 + 1.2 × Menace) (about 9 default shots), regrowing 20/s after 1 s
  without a hit; anything but the leap can be struck (her shots, pops, surges, bursts; homing bubbles seek it). Freed,
  its ink pops off it (see evaporation below), cleansing 4 m (no shells since 0.167.0), and a pale, translucent sea squirt is left settled on the
  floor where it was.

## Inkwardens (`Inkwarden`, `PlaneInkwardens.cs`)

A corrupted sea anemone that shelters its kin as an anemone shelters clownfish: a squat column of matte ink crowned
with ten slowly writhing tentacles tipped violet. A faint, thin tether of ink wavers out of its crown to every creature
it guards, always (nothing marks its reach itself).

- **Where:** from Depth 2 (the Sunken Galleon) one sits beside each Blightroot (3–5 m from it). From Depth 3 on, 1 +
  Menace more roam the level (far from her start, 12 m apart, never in the arena), at most 6 in all. A roamer drifts
  at 0.6 m/s toward where most of its kin gather within 25 m (looked for every 2 s) and settles beside them.
- **The ward:** every corrupted creature within 8 m of an Inkwarden — murklings (lesser ones and primes too), Blotters,
  Blightroots, Thumpsquirts, Lashjaws, Hearthguards — and every open leak (docs/ADVENTURE.md §1) takes no harm from anything: her shots, pops, bursts, the Firefly Squid's surge, a dash's
  burst (a clinging murkling is still thrown off). Each hit turned aside swells the tether from every warden guarding the
  creature bold and dark, held while the hits come and settling back over 0.6 s; the creature shimmers
  violet, the hit counts 0 and a dull knock sounds. Inkwardens never guard each other and bosses are never guarded, so
  the wardens are always the way in. The ground round them can still be cleansed.
- **Passive:** it never attacks and does not hurt to touch.
- **Freeing it:** its corruption meter is 60 × (1 + 1.2 × Menace) (about 6 default shots), regrowing 10/s after 1 s
  without a hit. Freed, its tethers snap and its ink pops off it (see evaporation below); it cleanses 3 m and leaves
  1–2 shells, and a healthy
  pale-pink anemone is left on the floor.

## Lashjaws (`Lashjaw`, `PlaneLashjaws.cs`)

A corrupted moray lodged in a hole in the reef wall, its tongue a lash of ink: a matte ink head with one ember eye
poking out of the rock at her height; it never moves.

- **Where:** from Depth 3 (the Coral Carnival) on: 1–2 a level there, 2–3 deeper, at most 3. On a true wall (rock
  rising over her plane behind it) facing the camera or sideways (never a north face the camera cannot see past), never
  under an arch or overhang, with open water before it; 25 m from her start, 20 m apart, 10 m clear of places, never by
  the arena.
- **What it watches:** a 140° fan before it, 10 m deep, wherever it has line of sight.
- **The lash:** its jaws gape and its eye flares for 0.6 s (the telegraph), then the tongue flies straight at where she
  (or a fish) was, at 25 m/s as far as 10 m: it can be dodged, and a dash slips it. A miss draws back in 0.5 s, and it
  waits 2 s before the next.
- **Caught:** it reels her toward its jaws at 3.5 m/s. Swimming against the pull slows it (by 0.45 per m/s of her pace
  against it, never below 1 m/s) and a dash against it holds it a moment, but nothing she does breaks the hold; she
  swims freely across it and may shoot. Only one Lashjaw holds her at a time.
- **The bite:** reeled all the way in (within a metre of its jaws), she is bitten for 25 and thrown clear; it chews for
  4 s and cannot lash.
- **Breaking free:** only her light on its head counts (the tongue cannot be harmed). Its meter is 50 × (1 + 0.2 ×
  Menace) (about 5 default shots). Emptied the first time, it lets go of her
  (or its fish) and is stunned for 3 s (jaw slack, eye dim), its meter full again; emptied the second time, it is
  freed. Until then it hunts on. An Inkwarden can ward it like any kin.
- **Fish:** with her out of its fan (or held by another), it lashes the nearest reef fish in it, reels it in and
  swallows it, chewing 4 s: her chance to strike.
- **Freed:** it pops (see evaporation below), cleansing 3 m (no shells since 0.167.0); every fish it swallowed swims back out alive (and off away from her, gone as any freed fish), and the
  healthy moray draws back into its hole.

## Dens (`Den`, `PlaneDens.cs`)

Every nave (a chamber off the main route) that holds no place holds a den: a knot of the corruption to clear
(DESIGN-TOPDOWN §4.9 has the rules). Its ground lies thick with ink. A murkling or more waits in it (1 plus 1 per
Menace, drifting back into the nave while she is away), and most dens have a heart: a Blightroot (its guardians bud
round it as ever), a Thumpsquirt, or an Inkwarden warding the murklings (free the warden first). When every creature
of it is freed and no murkling is left in the nave, the battle is over: it pays out shells (4 plus 2 per Menace; until 0.263.0 also, 40% of the time, an orb's worth of lumens) (`DenCleared`, a bell),
and an unseen cleansing wave runs out from its middle over the whole nave at 14 m/s (out to 3 m past its rim,
`Den.Wave`), clearing all it passes: its work is seen only as the corruption going up in magic particles, ring by ring,
as her light clears it. No ring of light is drawn.

## Loot

With the corruption on there are no pots (`PlaneOptions.Vases` is off), and nothing lies buried under the ink: loot
comes from what she frees, the places and the shop.

Since 0.167.0 a freed creature leaves only lumens: its specks (`StepSpecks` on `MobDefeated`) and a murkling's core,
never shells. There are no light (healing) orbs any more: wherever one could be left (a prime, a den's payout, a pot, a
bubble vault) it is an orb's worth of lumens, `SpeckTuning.OrbWorth` = 0.12, spilled as specks.

## Murklings (`Murkling`)

- **Threat rating and the Menace** (0.259.0, `PlaneMurkThreat.cs`, GAME.md §6 "Threat ratings"): rated once as it buds,
  T = (H / I) × (M / D) / L, easy (under 0.225), normal (under 0.675; × 1.5 in 0.354.0 with the hits) or hard. No colour tells the band since
  0.413.0 (`BlightView.MurkRed` on every core and outline). Wake time 2 / 1.2 / 0.5 s
  (`MurkThreatTuning.WakeSeconds`), specks × 1 / φ / φ² (`PlaneEvent.Worth`). Hits and meters take
  `MenaceScale` = φ^(2.5 × Menace) in place of the drawn growth; counts take its square root.
- **Kinds** (`MurkKind`, `BlightTuning.VariantShare`; docs/LIGHT-AND-GRAPH.md §3): a murkling buds
  **basic**, or as a variant: a **thrower** (goes for her, below). The variants' share grows with depth: none in
  Depth 1, 20 % in Depth 2, 35 % in 3, 45 % in 4, 55 % deeper. The kind comes from the murkling's own seed. (0.152.0:
  no **hunters**; no murkling goes after the reef's fish. Only a prime's throw, bursting among them, turns them.)
- **A basic murkling seeks light** (`PlaneWorld.StepSeeker`; `SeekerTests`). It has four states (`MurkState`):
  - *Searching*: it holds still (a den's drifts back into its nave) and scans the light emitters every 0.2 s: those
    within 20 m, at least 0.04 bright where it is, in sight. Her aura alone reaches it within about 4.8 m; her beam
    much farther.
  - *Approaching*: it swims to the brightest it found (round the rock to her, straight to another light), rescanning
    as it goes, so a brighter light that comes on turns it.
  - *Attached*: on touch it takes hold, with no hit: on her it clings (at most 3 at once; not through her shield or
    her dash), on another light (a shot, a plant, a decoy) it feeds. Either way it drinks 2.5 a second (on her, × the
    depth's hurt scale) and does not scan. A light it drinks dry it lets go of, and scans at once.
  - *Released*: a dash shakes it off where it held (it is not flung); dazed 0.7 s, it then scans at once and goes for
    whatever is brightest, not back to her as such.

  It throws nothing, hunts no fish and keeps to itself. In her Ink Cloud it does not see her light.
- **Seen only in her light** (`murkling.gdshaderinc` `hidden`, `her_reveal` in `her_burn.gdshaderinc`): a murkling
  of any kind gives off no light of its own and is drawn only where her light falls on it: within her aura (5.5 m),
  along her beam's lines to what stops them, within a burning shot's light. A murkling half in it shows its lit part,
  the edge ragged; but once light falls on its **core** (its middle: `PlaneWorld.CoreLit`), all of it shows (eased in
  quickly, out more slowly: `core_seen`). This holds at every depth, the sunlit shallows too. (0.403.0) A woken
  (Activated) ruby murkling is the exception: it stays drawn out of her light too (`BlightView.RubyVisible`).
- **Freed, it leaves its core** (`PlaneCores.cs`, `CoreTuning`; `CoreView`, `light_core.gdshader`; `CoreTests`):
  the light it had drunk hangs where it was, a soft ball of her light swelling and thinning out over 1 s. Touching it
  (within 0.9 m) gives her 4 HP (a prime's 20, a turned fish's 2), never past her max. Her Remora Sucker draws cores
  to her as it draws shells. Drippus Prime's brood leaves none.
- **The rest of this section is the variants and primes**, which sense her within 14 m, lit or not, and go for another
  light only when that is the brightest they see.
- **After her, round the rock, never into it** (`PlaneNav.cs`, `WayToHer`; murklings and primes, lesser murklings and
  their swarms, the adventure's tadpole, spiked and shoal murklings, rolling Thumpsquirts): with open water straight
  to her (a body's width either side of the line, 0.45 m) it swims straight at her; with rock between, it follows the
  way round. The open water is a 1 m grid (cells kept 0.5 m off the rock and the sealed walls standing), each cell
  knowing its steps to her cell, counted outward from her (8 ways round, never cutting a rock's corner) — found again
  as she moves (at most every 6 ticks; at once when she jumps) and when a sealed wall opens or shuts. Its open cells
  are found again whenever the map's rock changes (the open sea's window moves on, a tile comes in: 0.397.0). It heads for the
  farthest cell up to 14 steps along the way that it can reach in a straight line, so it rounds corners rather than
  hugging every step. (A pufferling only goes after her while it sees her.)
- *(Gone since 0.156.0: the game draws every murkling ruby, below; the liquid body and its black-hole lens survive only
  as a Blightroot's head, `murkling.gdshader`. What follows is its history.)*
- **Its body is liquid** (`BlightView.Murklings`, `murkling.gdshader`; every kind, lesser ones and primes and Drippus
  Prime's brood alike): a drop of ink adrift like mercury in no gravity. Twelve points round it each stand out of round
  or in on a spring back to round (its surface tension), lightly damped so it rings, pulled toward their neighbours (a
  dent spreads and smooths), its volume kept (what one takes in, the rest push out). The ink lags it: speeding up, its
  trailing side bulges and its front flattens; stopping, it sloshes on; fast, it draws out along its way; still, the
  water stirs it gently.
- **It is a small black hole** (`murkling.gdshaderinc`'s `hole`; `murk_hole.gdshader`):
  - *Its body* is lightless black: her light never lights its near side, nor leaves her outline on it (its size shows
    its meter).
  - *Its photon ring*: while her light is on it, a thin wavering line of light hugs its silhouette, brightest on the
    side her light comes from, in her light's colour.
  - *The water round it*, while her light is on it: bent in toward its edge (strongest just outside it, gone by 2.6
    times its radius), shimmering as air over a hot road, two or three broken rings of ink whirling round it in her
    plane, the nearer the faster.
  - *Its core*: a dim ember; while her light burns it, a small hot heart in her light's exact colour (her pearls' hue),
    as bright as her beam is drawn (`BeamView.BrightOf`), fading over about 0.4 s once she stops.
  - *Its colour* (0.413.0): red, its core, smoke and outline all round, whenever its shell shows, waking or awake. The
    outline is barely there; where her light falls on it it shows, in the same red and a little wider (0.415.0,
    `murkling_ruby` `rim_faint`, `rim_lit`).
  - *Woken* (0.398.0): a dark lid
    closes down over its core's top, cut on a slant. While her light is on it, a faint smoke of its colour streams
    from it away from her light, the shadowed side: sparse specks, wavering and fading out as they go (0.414.0) (`murk_smoke`, 3.4 m long).
  - *Burnt, it sheds its ink*: flecks of black peel off the side her light comes from (10 a second, and 120 more for each
    whole meter she takes a second, at most 60), drift toward her light at about 1 m/s and burn away within about half
    a second, flaring to embers of her light's colour. They hurt nothing.
  - *Regrowing*, lit or unseen: rings of the water's shimmer are drawn in from 3 m to where it is, one every 0.6 s, each
    over 0.9 s, for as long as it regrows.
  - *Freed, its core burns it out* (0.398.0; it burst into flying shards with ruby and gold streaks before): the shell
    stays where it fell and is dithered away from its middle out to its edge in 0.9 s behind a white-hot front, the
    core's light swelling and pouring out into the lumen cloud it leaves (ShatterView, `shatter.gdshader`). A clear
    pressure wave expands from its outline and pushes nearby swimmers and loose objects. The core
    keeps its position and shape as a lumen until Clementine collects it.
    Clementine takes only what fits in her carry, with any remaining light still in the core.
- **Her hits dent it** (`BlightView.Struck`): the struck side dents deep (the deeper, the more of its meter the hit
  took) and rebounds past round.
- **Budding:** each living Blightroot's area buds one from dense ground (≥ 0.6), at least 5 m from her, every
  15 s / (1 + 0.6 × Menace), while the level holds ink enough for it. The bud takes 0.8 s. **It is made of ink:**
  over the bud it drinks 3.6 (about a 1.2 m disc of thick ink, the nearest first and further out where it is thin),
  leaving that floor dark and empty, and holds it until freed (see the field above). The ink is sucked into it and it
  rises as the murkling (see the look of a birth above). Guard buds drink the same way.
- **Cap:** 2 + 1.5 × Menace per area. An area cleansed past 80% stops budding for good.
- **The arena** never buds: its only murklings are Drippus Prime's brood (below).
- **Movement:** 7.8 + 0.4 × Menace m/s (she cruises at 6), toward the brightest light within 14 m, her or one of her hanging bubbles (a merged one
  shines brighter than her). This makes bait and herding possible.
- **A prime's attack** (0.152.0: only a prime throws; a big murkling is no prime and never throws): a black orb, a piece of itself, thrown when she is within 9 m and in sight, for 7 damage (its radius
  0.1 m). **The telegraph is a slingshot** (0.78 s ÷ (1 + 0.3 × Menace) for a prime): it bends back away from its aim into a
  C, its middle hauled back and its tips left reaching toward her, trembling and shivering with the effort, its
  liquid body sloshing back away from its aim with the strain, its aim following her as it draws; it crawls at a quarter of its pace meanwhile. For the last 0.12 s its aim is locked and it
  snaps forward through the opposite arc, the piece swelling out of its front on a narrowing neck. The drop parts
  from it like a drop leaving a surface (its back drawn into a neck that thins and snaps, then a wobble into its
  flying drop, which keeps a slow wobble as it flies) and the murkling, its front flung out at the snap, recoils and
  rings back to round. (0.254.0) In flight it is drawn as a **corrupted lumen**: a red lumen as big as the throw
  (every creature's throw; the Hollow Moon's stay ink), drawn over her beam, where its heart shows the beam's colour
  negated so it reads through the light (`light_mote`'s cut). When it goes, it bursts as her shot does, in its red and
  sized to it: a flash, a spray thrown back and sparks where it struck; a few sparks where it fell to the sand
  (`CombatView.CorruptImpact`). It flies at 10 + 1.5 × Menace m/s
  and is thrown every ~2.4 s / (1 + 0.25 × Menace). A throw that flies 9 m without hitting anything falls: it sinks
  to the sand over 0.45 s (harmless now, under her plane) and lands with a small splat, staining 0.9 m of the floor
  toward 0.7 density (never in safe places). Struck in the air by her light (a shot or Firefly Squid's surge), it
  bursts like a water balloon: a quick spray of ink droplets and a puff of violet mist, staining nothing and
  cleansing nothing.
- **A variant's contact:** 6 damage, then it clings (at most 3 at once), draining 2.5 HP/s each and dimming her bell. Feeding shows
  as one corruption number a second, summed over it. A dash bursts her light: each clinging murkling is thrown off
  (9 m/s), losing one default shot's worth (10) of its meter, and is dazed for 0.7 s. Then it chases her again. One
  already worn down bursts. The dash shows as a small light burst, not an ink cloud.
- **A murkling's size and corruption** (0.178.0, `PlaneMurkSize.cs`). Each one budded from the ink has a native
  radius from 0.5 to 1.5 m, skewed small. Its shell grows 65% of its native size per point of Menace.
  Corruption capacity and damage scale with its size relative to Clementine's (her size is 1 while her growth is
  dormant, since 0.225.0). When her size changes, the
  corruption meter keeps its remaining percentage, preserving the growth of the core. The collision
  and shell radius stay full while the core grows with damage. The murkling is freed when the core fills the shell
  and the corruption meter is empty. After one second unlit and unhit, corruption recovers at 12% of its meter a second
  and the core recedes.
- **Its grade follows its native size:** a **lesser** one (under 0.69 m), a **regular** one, an **elite** (over 1.25 m).
  It leaves its stored specks and a core whose lumen value grows with shell size. Over cleansed ground it also
  drops its ember, which blooms a 2.6 m patch of colour. The core adds lumens even above her refill limit.

- **Its grade is how it goes for her** (0.151.0, `PlaneMurkStrike.cs`, `MurkStrikeTuning`; `MurkSizeTests`): a sized
  murkling never throws and no school rings her. Once it sees her (sensed as its kind senses her, or woken by her light
  and locked on her) it rushes her. In sight and within 6 m, a lesser or regular one starts its first wind-up as soon
  as it wakes. Afterwards it winds up every 2.2 s (÷ 1 + 0.25 × Menace). It bends back into a slingshot for 0.42 s ÷
  (1 + 0.3 × Menace), then flings its whole body along its locked aim. A **lesser** one charges at 23 m/s for
  0.29 s. It strikes her and bounces off (0.399.0; before, it stuck to her and drank her light as a clinging seeker
  does, kept behind `PlaneOptions.Leeches`, off in the game). A **regular** one strikes her and
  knocks her away at 11 m/s for each metre of its radius, bouncing back off her. An **elite** stops and draws her in
  once she is in sight and in range. Its pull starts at 5 m beyond its body for the smallest elite (12 m before 0.399.0). Larger elites
  pull harder and reach farther, with the wave matching the pull radius. The pull (4 m/s, 85% of that at its edge) slows her normal swim but never beats it (0.399.0); her dash
  breaks free at once. Damage from charges and elite contact, and the light drained while clinging, scale with shell
  size relative to Clementine. Touching an elite hurts and shoves her back out, and
  she is never drawn inside it.
- **Solid bodies** (0.231.0, `PlaneBodies.cs`, `BodyTuning`; `BodyTests`): a murkling's body is its visible shell (a
  faceted shell's 0.8 of its reach). Neither she nor another murkling can pass into it: after each step, overlapping
  bodies are pushed apart along the line between them, each by its share of their areas (the smaller moves more),
  never into rock, and their closing speed is taken off. Murklings that meet only bump: no damage either way. A
  budding, dividing or clinging one has no body. It touches her (clings, rams, hurts) where its shell meets her, or
  when it was pressed against her the step before; a clinging one circles just outside her. (0.404.0) Against her
  it is its whole shell (a faceted one's corners too) and her bell as drawn (`BodyTuning.Bell`, 0.55 m × her body's
  scale, not her 0.35 m body against rock), kept apart once more after the murklings push each other, so no shell
  ever lies over her bell; an elite's pull and a backwake's return meet her there too. The same body stops her
  light (0.234.0): her beam ends at its edge and lights the rim facing her, the far side in its shadow.
- **Regular murkling movement** (0.177.0, `MurkStrikeTuning`): once awake, it releases one hop at a time,
  traveling 1.65 shell edges in 0.46 s and pausing for 0.13 s. It rolls around its path, accelerating and
  decelerating on each hop. For a dash it aims one corner at Clementine and flashes that tip in the final 0.12 s
  of the wind-up. The dash covers 5.6 edges in 0.25 s, accelerating through the end with the shell held steady.
  A collision can cut the motion short.
- **Sucker growth and division** (0.221.0, `MurkDivisionTuning`): a lesser Murkling absorbs the lumens it drains
  from Clementine. The black shell expands to twice its original radius after 0.04 lumens. Its core keeps its
  size while feeding. Once there is room to divide, it lets go and a second core forms as the shell narrows
  between them. The shell can be struck throughout the 1.5 s division. The two original-size Murklings share
  the remaining health and attack as soon as they separate.
- **Silhouettes** (0.172.0, `MurklingShell`): a lesser murkling is a thick comma with a full end and a short,
  blunt hook that turns toward Clementine as it clings. Since 0.177.0, a regular one is a beveled tetrahedron
  with four corners and four visible facets as it rolls. An elite rests as a rounded
  cylinder. As it pulls, it turns its opening toward Clementine and curls into a horseshoe with a rounded back,
  long parallel arms and flat poles (0.173.0). Its one core sits in one of its ends, straight or curled (0.415.0; one at
  each pole, one indigo, until 0.414.0). Clear inward waves bend the
  water and its lighting on the open side of the horseshoe (0.220.0), and the shoreline at her plane with them
  (0.285.0: `reef_plane_line` reads the pulls as the `water_pull_*` globals).
- **Magnet locomotion** (0.179.0, `PlaneMagnet.cs`): while straight, one end makes a power stroke every
  half-second as the other feathers and recovers. The stroke length is chosen from the thrust needed for the
  current swim, up to what the fin can reach. Quadratic drag from each end's motion through water drives the
  body and applies yaw through the fin's lever arm. The body adds drag and has inertia, both scaled with size.
  The fins tuck when the shell starts to fold. Folding and straightening each take one second with a small
  overshoot before settling. The horseshoe holds station and the fins resume only once the tube is straight.
- **Overhead paper silhouettes** (0.293.0). The rammer tumbles as a rounded triangle on each slingshot hop and points a blinking corner along the dash. Round Murklings read as flat discs. A magnet bends from a rounded bar into a horseshoe, with its core in one end and an open gap between its ends. The beam, shadows, wake ripples and shatter use the visible shell's geometry.
- **Shell lighting**:
  A ruby murkling's outline is its core's red all round its silhouette, barely there (`murkling_ruby.gdshaderinc`,
  `rim_faint`, 0.415.0). Where one of her traced rays (`ReefBeamField`) lands just outside the shell it shows
  (`rim_lit`), in the same red and 1.2 px wider (`lit_rim_px`): a big shell's flanks past where her beam stopped catch
  none of it (0.278.0). As it wakes it throws out three red copies of the outline (`murkling_ripple.gdshader`, 0.242.0),
  each growing to 1.5× shell size over 0.5 s, 0.18 s apart. A round murkling (`murkling.gdshaderinc`) keeps a faint line
  in the reef boundary's hue, and gains a thin one of its own rim colour in her light (0.201.0).
  Elites show their directional pull during an attack. Every shell is drawn and hittable at 1.5× its original
  radius. Attacks, health, and movement use the original size scale.
- **Clinging, it circles her** (0.155.0, `MurkStrikeTuning.ClingGap`, `ClingSpin`): a murkling stuck to her draining
  her (a lesser one's dash, a seeker's cling, a turned fish) circles her 0.9 m off her body at 2 m/s, its way round
  from its seed. Drawn (`murk_tube.gdshader`): a tube from it to her, flat on her plane, under its shell and under her:
  a ray of black specks of ink streaming to her, and down its middle a thinner line of specks of her light streaming
  back into it, both ordered-dithered; its core wiggles inside its shell as it drinks.
- **Its core as an eye** (0.310.0, view only, `BlightView.Eye`): aware of her, the core eases toward her side of the
  shell (0.35 of its radius); lit, it shrinks by up to 0.3; struck by a shot, it is knocked along the shot's way to
  0.55 of the radius in 0.22 s, eased out, then back to the middle in 0.45 s with the same ease; a shot meanwhile pushes
  it on from where it is along the new way. The shell is never moved.
  From 0.170.0, her shots can strike it during the orbit. A shot that empties its corruption frees it and ends the drain.
- **Struck** (0.155.0): her light's fill (`hit_flash`) takes only a ruby murkling's shell (`hit` in
  `murkling_ruby.gdshaderinc`, its bend and tear kept). The hit briefly brightens its core.
- **Its core is caught inside its shell**: the glowing core expands within the silhouette as the murkling takes damage.
  It follows the comma's thicker end or the magnet's end as the shell moves. A full-size flash marks defeat.
- **Dormant** (0.203.0): it drifts like a lumen and contact alone is harmless. Since 0.359.0 it *is* drawn as a
  small lumen cloud (twelve white and ecru lumen particles, `LumenClouds.DrawDisguises`) and its core is hidden; when
  any light finds it (or it wakes) the particles gather into its core over 0.5 s and the core fades in as they arrive,
  and they scatter again when it sleeps. Her magnet never draws them: the one tell. Only her light (glow, beam, shots, blasts' flashes) reveals the shell and gathers
  the cloud (0.361.0); a lumen's, a plant's or a crystal's light does not.
- **Aware**: Clementine's beam or shot light makes it hold still. While aware its outline runs red all round its
  visible silhouette (gold until 0.413.0; a faceted shell's traced on the screen from its tips, so no edge is missed:
  `BlightView.DrawWakeLines`, 0.229.0). It throws out three red rings of its outline only as it turns alert (0.242.0;
  gold rings pulsed while it was aware before). When her light leaves, the exposure timer resets
  and it returns to dormancy.
- **Triggered**: two continuous seconds in Clementine's light (`MurklingWakeTicks`), taking a hit, or (0.289.0) her
  touching it, lit or not (her body within 0.1 m of its shell, `MurklingTouch`), triggers the attack.
  Its core turns red and its shell still needs light to show. A Murkling that has taken no hits settles back into
  dormancy after three seconds away from her light (`MurklingCalmTicks`). In the seeded reef, an attacker targets Clementine.
- **Hunting** (0.359.0, `PlaneOptions.Hunters`, `PlaneHunters.cs`, on in the game; since 0.400.0 only half of the budded
  Murklings hunt, `HunterTuning.Share`, the rest calm as before): a triggered Murkling no longer
  settles when her light leaves it, hit or not. It sleeps again only once she has been more than 2 × its Sense
  (28 m) away for 5 s (`HunterTuning.LoseAt`, `LoseSeconds`). While her beam shines and it is in the beam's front half,
  it does not come straight at her: it circles at the edge of her glow (her aura's reach, at least 3 m, + 0.8 m) at
  0.75 × its swim speed, the short way round toward her back. Once it is at her side or back (cosine from her beam
  −0.17 or less), or her beam is off, it strikes the way its kind does and stays committed for 2 s. Backwakes,
  Teleporters, primes, schooling fish and clinging ones keep their own ways.
- Regular enemies have twice their previous health. Murkling health still scales with size relative to Clementine.

### Habitats (`PlaneMurkHabitats.cs`, 0.251.0)

On a level whose murklings come out of the dark, none is placed at random: each kind lives in its own place, so where
she is tells her what she is about to meet. First guesses (`MurkHabitatTuning`), tuned in play.

- **Clear water**: 16 m round the level's light spring, or round where she comes in if it has none. No murkling is
  placed or buds there, and a woken one chasing her turns back at its edge (one clinging to her lets go there).
- **The brood**: 12 + 6 × Menace regular ones packed within 7 m of one roomy spot, as far as the level allows from both
  the clear water and where she comes in (never by a shop). In the dark it reads as a field of lumens. When one wakes,
  every dormant brood one within 6 m wakes with it, and so on through the brood: careless light sets the whole of it
  off. New murklings bud only here, out of her sight (at least 9 m from her), at the danger clock's pace, while the
  brood holds fewer than 12 + the clock's cap; nowhere else on the level grows them.
- **Lumen beds**: one lesser one beside each bed of lumens (outside the clear water). Dormant, it lies against a lumen
  and drinks it (0.004 lumens a second), so the lumen dims; once it has drunk enough it splits as a sucker does, and
  both stay asleep, so a bed left alone breeds more of them as it empties.
- **Chambers**: a big one in the middle of up to two wide chambers (5 m of open water round it, 25 m apart). Dormant,
  it does not drift: it holds its place and draws the lumens within 10 m slowly to its edge, the tell before she swims in.
- **Channels** (from Depth 2): 1 + Depth ÷ 4 Backwakes where a 14 m open run leaves their wake room.
- **The dark**: one Teleporter in the darkest place (under a roof, else the farthest from where she comes in). It
  comes back only in the dark: never where her beam or any other light (only her glow aside) is, nor in clear water.
- Primes keep guarding their caves and dens. `--at=brood` starts her just outside the brood.

### Backwake (`MurkKind.Backwake`)

- From Depth 2, Backwakes rest in long open channels (Habitats). Dormant, they pass for lumens like the rest.
- Woken by light, a Backwake gets within 5.5 m of its source and flees along a curve. Its wake reaches four times as far as
  before, spanning 17.6 m between its ends in open water. It chooses shorter curves around rock. The ribbon draws tight
  from its far end while the Backwake holds still, then it rushes back along the curve and shoves Clementine if she is in
  its path. Her glow burns it as it returns, and her beam or shots can dazzle it. The shell is round at rest and stretches
  smoothly into a drop with speed. Both legs accelerate and ease to a stop.
- Run `--dbg-backwake --calm` to light one near the start and see its first retreat and return.

### Teleporter (`MurkKind.Teleporter`)

- Teleporters use a spherical shell at every size and live in the darkest place of any ordinary reef from Depth 1, in
  every biome (Habitats, 0.251.0), and blink back in only where it is dark.
- When one wakes, it vanishes in an implosion with an inward distortion ripple that overshoots and settles.
  It spends 0.34 s out of reach, forms over 0.55 s near Clementine's current position, and waits 1.5 s after
  it is fully formed (0.221.0). It then winds up and blinks on the side facing its target just before the dash.
  If no clear landing near her exists, it resurfaces where it left and pursues after the pause.
- It takes damage through materialization and the pause. Once the pause ends, each discrete nonlethal hit has a 50%
  chance to trigger another teleport. The vanish preserves accumulated damage and drops lumens only on defeat.
- Run `--dbg-teleporter` to see the opener in a clear lane near the start.

## Murkling primes (`Murkling.Prime`)

- **Only placed, never a chance bud** (0.152.0): a prime is a guard, a leak cave's (short of its leak) or a level
  template's, at least 10 m from her start. No murkling buds as one, however big: an exceptionally big murkling is an
  elite, which never throws. A prime alone throws and rams.
- **Its bud** takes 2 s and drinks twelve murklings' worth of ink (43.2), about a 3.7 m disc of thick ink and further
  out where it is thin: a great stream of ink sucked in from all round into it.
- **Size:** five times a murkling's: a 2.25 m radius (4.5 m across, against her 0.84 m) to see and to hit; it moves as
  a 1.4 m body, so it squeezes through the passes.
- **Every stat scaled:** its corruption meter is ten times a murkling's (360 × (1 + 1.2 × Menace)); its sense and
  throw range 1.5 times (21 m and 13.5 m); its throws 2.5 times as big and as hard (17.5 damage, radius 0.25 m,
  splashing 2 m on fish, staining 2.25 m where they fall), after a 1 s slingshot wind-up (shorter with Menace). It
  moves at 0.85 times a murkling's pace. It goes after her alone, never the fish.
- **It rams instead of clinging:** touching her deals 15 and shoves her off at 9 m/s.
- **Freed:** it pops in a great shower of its ink, glowing magenta, felt (a deep chime, a shake); its ember blooms a
  6 m patch of colour
  wherever it bursts, and 30% of the time leaves an orb's worth of lumens as specks (4–6 shells and a light orb
  before 0.167.0). It breaks apart as it bursts (0.274.0): three murklings in a triangle inside its outline, each
  surfacing out of where it burst 0.3-0.9 s later (staggered, never all at once: `PieceDelay`, `PieceSpread`) out of a
  ripple in the water, growing to its size over 0.55 s, eased out (`Murkling.Surfacing`; unseen and untouchable while
  it waits and grows), and they fight on. They are made of its ink, a murkling's worth each; the rest of its ink is cleansed.

## Lesser murklings (`PlaneMurkFish.cs`)

The reef's fish (DESIGN-TOPDOWN, Reef fish) are what a prime's throws corrupt (0.152.0: no murkling hunts them).

- **Struck:** fish never dodge a throw (a prime's, the only one). One that meets a fish bursts there (the airborne splatter) and rolls for every
  healthy fish within 0.8 m of it: in a school that is about 4–6 fish, a lone tang or clownfish only itself. Each turns
  with a chance of 35% + 60% × Menace, at most 90% (35% in Depths 0 and 1, 47% in Depth 2, 83% in Depth 5). One that
  does not turn bolts: a chromis darts off, a tang veers away, a clownfish tucks in.
- **Fear:** fish veer off from any murkling (lesser ones too) within 4 m, as they make room for her; clownfish tuck
  into their anemone while one is within 3 m of it.
- **Turning:** over 0.6 s the fish falters and ink creeps over it from the tail as it shrinks; then it is a lesser
  murkling, with a puff of violet mist.
- **The lesser murkling:** a small matte ink bead in the murklings' look, carrying a dim ember in its fish's old colour
  (teal for a chromis, orange for a clownfish, blue for a tang), so it shows what it was. By the fish it was:

  | Fish | Radius | Corruption meter | Drain while clinging |
  |---|---|---|---|
  | Chromis | 0.16 m | 8 | 0.8 HP/s |
  | Clownfish | 0.24 m | 14 | 1.2 HP/s |
  | Blue tang | 0.32 m | 20 | 1.6 HP/s |

  Its meter grows with Menace and regrows as a murkling's does. It never throws. It chases her once she is within
  14 m, at 1.25 × a murkling's speed (about 3.3 m/s, against her 6). Touching her is no hit: it clings and drains, at
  most 8 lesser ones at once (besides the murklings' 3), each dimming her bell a little. Her light, pops, the Firefly
  Squid's surge and a dash's burst work on it as on a murkling, so one default shot or a dash frees a chromis.
- **Swarms:** chromis turned from one school stay one swarm. They flock round their shared middle, about 0.45 m apart,
  and the swarm chases her once she is within 14 m of its middle; otherwise it hangs together where it is. With every
  place on her taken, the rest of the swarm mills round her about 1.4 m out, waiting for one. What is left of the
  healthy school swims on, fleeing them.
- **Freed:** emptied, its ink cracks off in flakes with a little burst of its own colour and a chime, and it is its fish
  again, where it was, and it swims off away from her at an easy pace and is gone (once 22 m from her, or after 40 s
  wherever it is), never to be turned again. It leaves no shell (since 0.167.0).

## Corruption meters (`CorruptionMeter`)

Fighting the corrupted is a matter of thresholds and illuminance. Every murkling and Blightroot has a corruption
meter that starts full. Each shot of her light takes its damage (illuminance) off. After a pause without hits the
meter regrows, at a rate set by the creature's kind and the Menace. Emptied, the creature is cleansed: one strong
enough shot does it at once, or keep shooting until the meter runs out.

**Corruption rings** (`HealthBars`): a thin ring round each corrupted creature (Blightroots, Blotters, Thumpsquirts,
Inkwardens, Lashjaws and corrupted flounders; never a murkling, of any kind: a budded one's size shows its
meter) shows how much of its meter is left, in the language of her own
meter on the minimap's bezel: dark glossy ink over a faint gold track, filling clockwise from 12 o'clock, a violet
sheen on its lip. As the creature is cleansed the ink draws back and thins, down to a fine sliver near empty. No green
or red. It is drawn only while the creature can be seen: a murkling only while her glow, her beam, a lit charge stone or
a sealed leak's wave shows it; the others while they are on the screen. An emptied creature has none.

**Sensing the unseen** (`BlightView.SenseUnseen`; the Bible's Unseen Test): she is never harmed by something she had
no way to sense. A murkling that no light shows, within 13 m of her (`SenseReach`), gives itself away without being
seen:
- **its wake**: moving, it leaves the wake every swimmer leaves (VISUAL-SHOWCASE's wakes), lit or not, so its coming
  shows in the water; it gives off no ripple of its own;
- **it is heard** once as it comes within her sensing, from where it is (a low gurgle, placed in the world), and again
  only after it has been out of her sensing for 4 s;
- **drinking her unseen** (her glow out), it draws motes of her light off her toward it, so the thief is plain.
Her light on it shows the creature itself, as ever. `--dbg-sense` holds two murklings past her glow with her beam dark.

**Her light's outline** (a warm-white line round the silhouette; never on a murkling) **stays** round the
creature for as long as its corruption is not full (`corruption_orb`'s `worn`, `BlightView.SyncOutlines`): thin after
the first hit, thicker the less corruption it has left, up to about a fifth of its radius near empty, and a little
brighter. A hit does not flash it (the shader's `hit` is left at 0 for now). Regrowing to full, it is gone; emptied,
the creature bursts. A freed octopus swims off without it.

**Knockback** (`PlaneKnock.cs`): each shot of her light shoves the creature it strikes a little along the shot, the
smaller the further: 4 m/s for a 0.5 m body, scaled by 0.5 m over its radius (0.25–1.4 times that), easing off
quickly (about 0.4 m for a murkling, a few centimetres for a Blotter), quick hits adding up to at most 1.5 shoves'
worth, and times her knockback stat. Since 0.222.0 a harder hit shoves further: times the square root of the shot's
light over a plain shot's (0.6–2.2 times). Since 0.321.0 no shot or run of shots throws it faster than 16 m/s (about
1.8 m all told; `KnockTuning.Fastest`), however charged or boosted: blasts keep their own shove. Rock stops it dead. A clinging, budding or leaping creature is not moved, nor
the rooted ones (Blightroots, Lashjaws).

## Drippus Prime (switched off since 0.358.0: depths 1–10 have elites, not bosses)

A murkling prime that never stopped drinking: it has gathered most of a level's ink into one body, a mother of
murklings that spends herself, for every child she sends out is a piece of her (`PlaneDrippus.cs`, `DrippusTuning`;
its spec `BossGenerator.DrippusPrime`, authored, never rolled; its body `DrippusRig`). Every depth's boss level holds it
(`BossRoster`), in the adventure too; it bars its arena as Queen Clam did. Its health and damage grow with Menace as
every boss's do (DESIGN-TOPDOWN §12.2). Tests: `DrippusTests`.

- **Its body** is a murkling's (`murkling.gdshader`; the twelve points on springs, ringing when struck, sloshing when
  it stops), 7 m across at full mass, a little flattened, with a prime's magenta ember dim deep in it and its glow on
  the reef round it. Its corrupted pearl sits at its heart, unseen until it is freed. Its drip lifts off round its top.
  It is solid to her at its skin (95% of its radius, where it meets her plane).
- **It rises out of the ink:** once the battle begins it does not drop in. Over 2.5 s the arena's ink streams in from
  all round to one point (a prime's bud writ large: it drinks 30 murklings' worth, the nearest first, leaving the floor
  empty and dark; in the adventure, whose floor holds no ink, it streams in out of the water 7 m round), and from a
  third of the way in it swells up there, solid to her as it grows. It meets her at full health (the explorer's easing
  does not apply in the adventure, whose ink is in the water).
- **Mass:** it holds 30 murklings' worth of ink. **Each murkling it births costs it one murkling's worth and 25 of its
  meter** (2.3% of its starting meter, about 2.5 default shots), so each brood is a clear step toward freeing it. Its
  area follows its mass (its radius is √(mass ÷ 30) of full): it eases to its new size with a slosh after each birth.
  At 12 murklings' worth (63% of its radius, about 4.4 m across) it births no more: at most 18 births, 450 of its
  meter. Only births take mass; her hits tear it but never shrink it.
- **Its pace:** it creeps after her at 1.2 m/s at full size, up to 1.5 times that at its floor (smaller is quicker),
  stopping 4 m off its skin, and keeps inside its arena; it crawls at a quarter of that while it warns or acts.
- **Its fight:** rest (1.6 s) → a warning, its attack's own → the attack → rest. Every other act is a brood while it
  can (ink above its floor, room in its brood, and meter enough that a birth never frees it); between them the others
  in turn. Warnings shorten with Menace (÷ 1 + 0.3 × Menace, never under 0.45 s).

  | Attack | The warning | What it does |
  |---|---|---|
  | **Brood** | 0.9 s: 2–4 bulges of its ink swell out of its rim, glowing magenta, drawn out on necks at the end; its whole body draws in. | Each bulge snaps off as a murkling (`Murkling.Brood`), out at once (no bud) and swimming off it at 5 m/s, and fights on as any murkling. It births 2, then 3, then 4 a brood by phase, never past its brood cap: 3 + 2 × Menace alive at once. |
  | **Spray ring** | 0.7 s: it pulls in round and trembles. | 18 drops flung out all round, with a gap 3 drops wide; it springs back out round. |
  | **Slingshot fan** | 0.9 s: the murklings' slingshot, writ large: it bends back into a C away from her, its aim following her, locked for the last 0.15 s. | A fan of 5 big drops across 50° along its aim (a prime's throw: 17.5 damage, 0.25 m), a little faster than its others; it snaps forward and rings back to round. |
  | **Spiral** (from phase 2) | 0.6 s: ripples start running round it. | Three arms of drops spiralling out as it turns for 2.5 s. |
  | **Bomb burst** | 0.8 s: its top swells. | It heaves 3, then 5, then 7 ink bombs by phase (the bosses' arc bombs), the first at where she will be 0.6 s on, the rest about it; each shows its landing and bursts in a ring of ink. |

  Its drops are pieces of its ink (`corruption_orb` with its magenta ember), 12 damage at 7 m/s; her light cannot
  clear them, and a bubble that meets one pops it.
- **Phases** count everything it has lost from its starting meter, her light and its own births alike, so brooding
  pushes it on: at 35% the spiral joins it, at 70% its rests shorten to three quarters. Each change staggers it 1.5 s.
- **The bounce:** when she comes within 1.2 m of its skin, the side facing her dimples inward for 0.3 s like a drum
  skin drawn back (a dash gets her out: out of reach by then, she is spared); then it springs out and flings her off at
  12 m/s for 10 damage (its drops' × 10/12, so it grows with Menace), and she tumbles out of her own control (no
  steering, no dash) for 0.35 s: squashed flat against it for a moment, then stretched along her flight, flipping
  once. Touching it springs at once, with no warning. It rests 1.5 s before it can bounce again. Its skin rings
  after each. It replaces the bosses' contact damage. A low rubbery creak on the warning; on the spring a deep boing,
  a thump in the controller and a small shake.
- **Her light:** its whole body takes it, as a murkling's does: every shot that reaches its skin counts against its
  meter (less the crust's share, as for every boss) and tears it there (`BossTear`): a hole torn into it, its lip
  glowing, a dent ringing back. **A shot through a tear still open reaches the pearl, for twice its light.** A tear
  closes over 1.5 s; at most six are open. Its meter never grows back. Its meter is 1100 at Depth 1. A light blast
  (Starburst, a cavitation) and Firefly Squid's surge strike it anywhere on its body.
- **Freed:** its drops in the water burst, its brood still alive pop with it (they were its ink), and its body bursts
  at once in the greatest shower of ink in the game, glowing magenta (the prime's burst, its size). Its pearl bursts
  into white light where it sat, the arena's corruption is cleared, and out of the burst swim the reef fish it took
  into itself, 14 chromis and 6 blue tangs in their own colours: they scatter, then swim slowly off, away from her,
  sliding along the rock, never hunted, and are gone once 22 m from her (or after 40 s). The sword walls sink, and its
  cleansed pearl waits where it sat. The way down opens as it does for every boss (in the adventure, once every leak
  is sealed too).
- **The intro** (DESIGN-TOPDOWN §6.4): it jiggles in like a water balloon; a drop plips off its flank and wriggles
  into a tiny murkling, which it pats proudly with a little arm of ink.

## Queen Clam (the generator's reference)

Redesigned to fit the game (art rules in `CLAUDE.md`): a real giant clam, no face. No depth meets her now (Drippus
Prime is every depth's boss); her fight stays in the code as the boss generator's reference roll
(`BossGenerator.QueenClam`, `--boss=queen`).

- **Look** (`BossView`, `clam_shell.gdshader`): two heavy valves with radial ribs, growth lines and a scalloped lip.
  The corruption drains their colour to ash and settles ink into every groove. The mantle inside is dark. In her
  middle lies a **black pearl** (`corruption_orb`) with a cold glint that stirs while she is open.
- **She does not see Clementine.** She lies with her opening toward the screen (south, the camera's side, so the
  black pearl shows) and never turns. She opens and
  closes her lid and throws pearls from her opening: rings, walls thrown in a random spread around her facing, the
  helix, and in phase 2 the homing royal pearl. The snap still comes if Clementine is close while she is open.
- **Her pearls are corruption:** matte ink orbs. Clementine's light passes through them and cannot clear them.
- **Weak spot:** only the black pearl (0.9 m, `CoreRadius`) can be hurt, and only while she is open (the light flies
  over the raised lid). Shut, or on the shell, shots break harmlessly.
- **Every boss's rule** (`CLAUDE.md`): a boss holds a corrupted pearl (`PlaneBoss.PearlAt`), the source of its
  malice and its only weak spot; defeated, the cleansed pearl is the reward, left exactly where it was attached.
- **Defeat:** the pearl bursts into bright light and stays white. The whole arena is wiped clean of corruption
  (`CorruptionField.Clear`), so the Crack opens as soon as she is freed. Her colour floods back. After a short
  shudder she leaps 6.5 m aside in one arc (0.7 s) and lies there wide open. Her cleansed pearl is the reward: it
  stays exactly where it sat in her (over the Crack's middle) as she leaps away from under it, ready to take.
- **The arena is open during the fight** (DESIGN-TOPDOWN §6.4): murklings and Blotters already in it stay, others may
  come in, and their throws and bombs cross the rim like hers. When her sword walls rise behind Clementine they keep
  out whatever is beyond them.

## The arena: condensation

- **Crust:** the boss carries 5 crust layers, one stripped per 20% of the arena cleansed. Each layer absorbs 17% of a
  bubble's damage. Her ring and wall volleys grow thinner with each layer gone (60% of the full count with no crust).
  Her pearls' reach grows shorter (65% of full life with no crust). Her crust is drawn as matte ink lumps that break
  off as layers fall.
- **Easing:** at the fight's start, her health and pattern density fall by up to 30% with the level cleansed (an
  explorer meets an easier boss).
- **The Crack** opens only when she is freed **and** the arena is ≥ 60% cleansed. The HUD tracks both. Until then it
  lies sealed under sand, flush with the arena floor, with no glow. When it opens, the sand drains into it over 3 s
  (the middle sags first and the sand turns as it goes, grains pour off its rim, the ground rumbles), and then its
  orange glow, light and bubbles come up from below.

## Her corruption meter (replaces HP)

Clementine has no health bar. Everything that hurts her corrupts her instead, and her meter fills. When it is full the
corruption takes her and the run is lost. Inside, the sim still keeps `Hp`: corruption = 1 − Hp / MaxHp, and Hp 0
means a full meter. All damage, healing and items work unchanged.

| Part | Where | What |
|---|---|---|
| Meter | `MinimapView` frame | Replaces the red bezel round the minimap. Dark ink fills it clockwise from 12 o'clock over a pale gold track. A violet sheen sits on the ink's lip and pulses above 75 %. An ink bead with a glint marks the tip. |
| Hits on her | `BellView.Splatter` | No floating number. A hit on her splatters the corruption it drove into her off her bell on the side it struck, like blood: dark ink drops flung back out toward what hit her and fanning wide, sinking a little as they slow, a few violet-edged motes among them and a puff of ink mist. As many drops as the hit took of her max health (250 for all of it, 3–120), each with a smaller one streaking behind it. A murkling clinging to her oozes drops off her where it clings, as fast as it drains her. |
| Damage numbers | `DamageNumbers` | (0.207.0) The damage her light deals to creatures and bosses floats up as a number where it landed: each shot, burst or snap at once (hits on one spot within 0.3 s, a spread's pellets, added up in one number that pops again as each lands, 0.246.0), and her light's steady burn (`LightBurned`) gathered into one number a creature every 0.4 s. Drawn on the screen under the HUD, the same size in pixels however the camera zooms or tilts (scaled only with the window): pale warm gold in a slim face (Nunito Regular), a dark warm outline and soft shadow so it reads over gold props and pale reef alike. A creature in the dark (an unlit murkling) shows none. `--dbg-numbers` drops sample hits round her for captures. |
| Words | pause menu, save card, resume stats, death splash | "X% corrupted". The death splash reads "The corruption took Clementine". |

## Light springs (`LightSpring`)

The gonad well, where she banks her lumens (0.256.0; before, she healed there): a 3 m circle under a round hole in the
overhang. (0.420.0) Each of Depths 1–10 of the reef has one, in a cave of its own (`FiniteReef.Well`): a round chamber
5–6 m in radius at the dead end of a tunnel, about 38 m from her landing, its rock roofed all over but for the hole. The
hole goes up only as far as the sheets drawn over her, not to the open sea, so nothing but the spring lights the cave;
the level's scattered life, crystals and lumens keep out of it and its tunnel (`LevelMap.Reserved`). Where no rock has
room for the chamber (about one depth in 200), the holed overhang alone hangs over open water. (A template level, off
the reef, still places it on open floor by `LightSprings.Of`.) Its 3 m radius is a safe place: the field never seeds
there.

- **It heals no more (0.256.0): it is where she banks her lumens** (GAME.md §8 "The lumen bank", `StepBank`). While
  she is inside and holds the action button, 0.35 lumens a second pour out of her into her jelly's bank, down to half a
  lumen, which she always keeps. It is never spent and never fades. (Before 0.256.0 it gave her a quarter lumen a
  second out of a half-lumen store, and faded once the store ran dry.) (0.420.0: no
  number and no bar over it any more, the circle of light tells how far she is.)
- **Too bright for the creatures of ink:** while it shines, no murkling, Inkwarden or pufferling may enter it. One that
  swims in is put back at its edge, and one clinging to her is thrown off as she enters (`WardSprings`). Their throws and spikes still fly through it.
- **Found by swimming over it** (0.91.0, `LightSpring.Found`, `SpringFound`): the first time she is inside it, a burst of
  sparkles, and the maps mark it. (0.420.0: its light shows from the start.)
- She hears a soft stream while she banks lumens. When she lets go, leaves the spring or reaches the reserve,
  `LumensBanked` reports the amount deposited and a single chime confirms the transfer (0.429.0).
- Visuals (`SpringView`, 0.420.0; before, a slanting god ray, a ringed emblem, a count and a bar):
  - **The circle of light** is the way to her next upgrade: an eclipse the other way round. A disc of light as wide as the
    spring slides in over it from the north-west, and only where it stands over the spring is lit; the lit share of the
    circle is the share of the threshold. It is a light like any other (`light_level.gdshaderinc`'s `reef_well_light`):
    warm, her own, it uncovers the bright paint of the floor to 0.8 of what her beam does. Whole for half a second, the
    upgrade popup opens; the upgrade taken, the circle calmly goes out over 2.6 s, and what passed the threshold comes in
    afresh. With every stat at its top there is no disc.
  - Through the hole a little cool daylight always falls (0.4 of the depth's), and a soft glow spills round it under the
    overhang, warmer and stronger the more she has banked (`ReefDarkness.SpringLight`).
  - Seen from over the overhang, or from in the spring, the hole has a clean round rim (`passage_frame.gdshader`).
    (0.421.0) Its rim is soft, over a metre (`WELL_SOFT`).
  - **The emblem** is her four gonads alone, open toward the middle as on her bell. (0.421.0) They are openings cut out of
    the disc of light (`reef_well_gonads`) and come in with it, so with nothing banked there are none to see. They are
    dark, but where her beam falls they glow a little over it (`canvas_well_emblem.gdshader`; 0.422.0: no rainbow in them
    while she is in the spring).
  - **The runner** (0.421.0, `SpringView.Run`): a streak of light always runs round the spring's rim, a shot's tail behind
    it (`LightTrails.Follow`) and three lumens flickering at its head, to look at, not to gather. Once round a second,
    twice while she banks. It lights the reef a little as it passes. It is what shows the spring from afar.
  - **While she banks** (`LightSpring.Banking`), sparkles stream up from the floor, and her light leaves her bell as a
    swarm of moths: gold and white motes flitting up and away, fading as they go. The screen trembles softly and the
    controller hums, swelling and easing like a slow breath.
- On both maps, once seen: an aqua dot with a gold heart.

## Evaporation: corruption clearing

Cleared corruption never just vanishes. It goes in a twinkle of **magic particles**: tiny fine-tip star drawings, "+" and "*" in white and
ecru (`MagicParticles`, magic_particle.gdshader), thin strokes tapering to their tips with a hair of dark edge, as a painted
comic marks a sparkle. Each pops in with a little overshoot, twirls (spinning down), drifts and rises a touch, and
pops out in a quick swell, a third to two thirds of a second after it appeared.

| Where | What |
|---|---|
| The floor (`InkVapour.FromField`) | Each texture upload lists the cells whose density fell (`CorruptionTexture.Drops`). Magic particles pop up off them, so the corruption goes quickly in a twinkle: up to two or three per cell cleansed (the chance grows with how much it lost), at most 120 a frame. |
| Her (`InkVapour.FromHer`) | When her meter drains (a light spring or any healing), the same magic particles twinkle off her body. It is thicker the faster she clears. |
| Her meter (`MinimapView` frame) | Wisps of ink steam off the arc's receding tip. They drift outward and up, curling, and turn violet, then gold, as they fade. |
| A creature freed | Blightroots, Blotters, Thumpsquirts, Inkwardens and Lashjaws shed ink droplets that slow and evaporate. Murklings burst into ruby and gold streaks with an outward pressure wave. |

## Presentation

- **One texture** (`CorruptionTexture`) holds ink density in R and the gold of cleansing in G. The gold depends on
  how fast each cell clears and fades over about 0.17 s. The floor and map views read the texture, which uploads at
  most 30 times a second while the field changes. The level below shows its own corruption through the shaft.
- **Corrupted bodies** (`corruption_orb.gdshader`: throws, the crust, the other kinds; murklings and the Blightroot are
  `murkling.gdshader`, painted, the same matte ink) are matte, rubbery ink,
  tacky to look at: rough, with a weak broad sheen and a finely dimpled skin, never polished; a soft rim. And
  **each kind has its own base colour** (its skin under the ink and its glowing rim), shared by its projectiles and its
  rings: murklings stay ink-black with a violet rim, each with its core's colour (a murkling's amber, a prime's
  magenta, a lesser one's its fish's); Blightroots blue (its pole and head under the ink, its rings too); Blotters orange (their
  bombs and landing marks too); Thumpsquirts acid green (their landing rings and marks too); Inkwardens violet (their
  tethers too); Lashjaws crimson (their tongues too).
- **Their light** (`BlightView.Lights.cs`): each casts a little light in its core's or base colour (murklings and
  their throws their core's), so the creatures show in the dark depths: a pool of 24 small shadowless lights goes to
  the ones nearest her, stronger the darker the depth (× Lantern^0.8, §5.1 of DESIGN-TOPDOWN), always well under her
  own lantern.
- Other shaders:
  - `ink_ring.gdshader`: pulses, buds, bursts.
- **HUD** (`CleanseMeter`): a slim bar under the minimap, the level cleansed, its 50% and 75% tipping points notched;
  captioned only while it moves. Inside the boss's arena a second bar, the arena's, notched at the Crack's 60%. The
  crust's pips are on the boss's own bar.
- **Maps:** they show neither the corruption nor any corrupted creature; only the light springs, of its works.

## Not yet

- The arena's crust lumps have no sounds of their own; the war's sounds reuse the existing set.
- Murklings stay out of the Sea-pedia, which lists pearls and creatures from `SeaPediaCard.Creatures` only.
