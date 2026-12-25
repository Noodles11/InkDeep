# Light as life, and the dive as a graph (proposal)

The plan for Ink Deep's next shape, fitted to the game as it is (docs/DIVE.md: a dive of seeded levels, havens, leak
caves, folk bosses). Light comes first: it is what the murklings hunt, what she lives on and what frees the corrupted.
The dive turns from a line into a graph after that. Values marked *(tune)* are starting points.

Decided:

- The dive becomes a graph of reefs (§6).
- The murklings' extra behaviour (throws, fish hunting, primes) is kept, but only on variants; the basic murkling does
  none of it (§3). Requests and chains that count primes keep working.
- The corrupted are invisible outside her light, at every depth, the sunlit shallows included (§4).
- The beam strikes seals, clears ink and ash, and opens bosses, as her shots do. Leaks are sealed as they are now: by
  her own light, staying close to them (§2.3).

## 1. Light emitters

Everything that shines in the sim is a **light emitter**: her aura and her beam, her shots while they last, a lure
pearl's decoy, and later glowing plants and objects. One registry holds them all (`PlaneWorld.Lights`), and every
rule that asks "what is lit here, and how brightly" asks it, not the owners one by one.

An emitter has:

| Field | Meaning |
|---|---|
| Id, Owner | a stable number, and what it belongs to (her, a shot, a plant) |
| Shape | a point (shines all round) or a cone (Direction, HalfAngle) |
| Position, Direction | where it is and, for a cone, where it points |
| Intensity, Range | how bright at the source, and how far it reaches |
| Colour | warm gold for hers; others by owner |
| Active | an inactive emitter is in the registry but lights nothing |
| Drinkable | whether a murkling can feed on it |

What a murkling drinks from an emitter is taken from its **owner** (`ILightOwner.Absorb`): her aura and her beam
belong to her, so both drain her one pool of HP; a plant withers; a decoy goes out. When the owner is spent it says
so, and the drinker lets go.

**Brightness at a point.** For a point emitter: `Intensity × (1 − d / Range)^1.6` (0 past Range). A cone multiplies
that by its angle falloff: 1 within 70 % of HalfAngle, easing to 0 at its edge, 0 outside it. Rock between the
emitter and the point blocks it (the sim's `LineOfSight`).

Starting values *(tune)*: aura reach 5.5 m, intensity 1; beam reach 16 m, half-angle 22°, intensity 1.2; a plain
shot of hers 3.4 m (as now), intensity 0.4 to 1.3 by its bubbles (as now).

**A blast's flash** (0.240.0, `PlaneBlast.cs`): her grenades and her cavitation (Pistol Shrimp, the beam's snap) add
a point emitter, warm white, reaching 1.5 × the blast's radius at intensity 1.3, for as long as its bubble lasts
(0.26 s): full while it swells and holds, shrinking with it as the water crushes it (from 0.2 s), then gone. It lights
the reef and reveals creatures as any light does; it is not hers (it burns nothing) and nothing drinks it. At most 4 at
once: a blast near a young one's (within 0.75 × the larger radius, in its first 0.09 s) widens that one; past the cap
it lights nothing of its own.

**Her light's tier** (0.227.0, `PlaneLightTiers.cs`, GAME.md §8): at tier n (0 to 6, from the lumens gathered this
dive) her aura reaches × (1 + 0.08 n), her beam × (1 + 0.06 n), and the beam's half-angle gains 1.5° × n before its 35°
cap (`LightTuning.MaxHalfAngleDeg`), so a beam already at the cap gets no wider.

## 2. Clementine: aura, beam, HP

**Current crossover lamp (0.185.0).** The beam starts on and Ctrl or RB toggles it. Only this aimed lamp lights the
water around Clementine. The older aura mode below remains available to the simulation. The beam fades below
0.15 lumens and stops spending at 0.05 lumens. Its reserve shines at 12% of normal strength. The whole cone reveals
enemies above reserve (0.188.0). At reserve power, put the enemy's centre in the inner 36% of the half-angle.
Any light reveals a Murkling's shell. Clementine's beam and shot light make a dormant Murkling pause, its outline gold.
Two continuous seconds in her light or a hit turns its core red and triggers its attack, with three red rings of its
outline. Its shell shows only while illuminated, and for the flash of a shot of hers landing on it (0.242.0). An unhit Murkling settles back into dormancy after three seconds away from her light. Damage and enemy
drain can still spend her last light.
The beam reveals and wakes enemies without burning them (0.220.0). The burn rules farther down describe simulations
with beam damage enabled.

Under a roof (0.209.0), the beam cuts a cone through the darkness and casts shadows against rock and creatures.
The sky coverage mask feathers the shadow into open water. Shots, crystals and other glows lift the darkness in a
radius around them. Overlapping lights add in linear RGB, so the colour of the beam and local lights mix according
to the intensity reaching the water and reef. The cone's middle reaches farther up and down the rock face than its sides
(0.210.0). The wall's density above and below the swim plane gives the patch its shape, and a soft glow spreads from
the lit edge. Clementine and the glowing cores remain visible under a roof. Exposure to the sky keeps the usual reef brightness.
Loose lumens and dormant Murkling cores scatter warm light into a small pool in roofed and open water (0.214.0).
The point-light mask follows each dot and clips its light at obstacles. The paper renderer sends those ray stops to
the GPU, which blends the colours and intensities on the swim plane. The beam and crystals keep their existing
shadow and edge falloff.
Warm gold scattering shows the full cone and its soft shoulders in brighter water (0.212.0). The visible beam, the
darkness mask and the wall contact share ray stops traced along the rounded reef contour each simulation tick.
At a corner, the renderer blends the visibility of nearby rays so their shadows soften without a wedge of light
across the rock.
Her beam split into rays by her pearls is drawn as one fan (0.218.0): `ReefBeamField` merges her rays that touch or
nearly do (a gap narrower than the narrower ray's half-width) into a single row spanning them, its rays' colours
blended along it, and `reef_beam_light` lights overlapping rows as one beam (the shoulder band only at the union's
edge, the rays' cores summed to an even middle), so no seam or dark gap shows between them. The rays still cast
their own shadows.
Every continuous stretch of wall hit by a beam gets its own spindle (0.216.0). The width tapers toward both ends
along the shoreline. Short contacts have a smaller spindle or stay as a thin lit edge. Under a spindle the reef's
thin outline is not drawn (0.236.0); it returns where the contact tapers away.
In F1, **Beam and shot colour** sets their visual tint independently of the wavelength and power gauges (0.213.0).
The play session keeps the selected tint across depths. **Automatic** restores the spectrum and pearl colours.
A hidden chamber's slit takes a small fraction of the light that reaches the water side of its wall (0.211.0).
The glow traces the slit, while the rest of the roof stays solid until Clementine crosses it with a dash.
(0.288.0) The slit is a fracture (`reef_plane_line`'s `crack_light`, `crack_gap`): 0.18 m wide where it meets the rock's
edge, thinning to a hair 3 m into the rock; at the edge the rock's line has a small break as wide (seen with or without
light).

### 2.1 Light is her HP

Her HP (`Player.Hp`, `Run.MaxHp`) stays the number the game runs on; it is now *how much light she has*. Her bell
dims as it falls and goes out at 0, which is the end of the dive (her light leaving her: docs/DIVE.md §2). Nothing refills it on its own: only cores (§4.2),
the Coral Polyp pearl (slow), havens and a sealed leak cave (full, as now).

Her aura and beam cost nothing to shine. They are what the murklings drink: a murkling feeding on either takes from
her one pool.

### 2.2 Aura and beam

- **Aura**: a point emitter on her, always on.
- **Beam**: a cone from her bell along her aim, on while the beam button is held (the left mouse button, the arrow
  keys, RT). It points where she aims, not where she swims. Turning it off is a choice: the beam is the brightest
  thing she has, and a murkling goes for the brightest light.
- While pearls move from shots to the beam (§5), shots are on the right mouse button (RB).

### 2.3 What the beam does

The beam does what her shots' light did, continuously, and **by how much of its light reaches the thing**
(`PlaneWorld.BeamLight`): `NearLight` (2) shots' worth at her bell, falling to `FarLight` (0.25) at the end of its reach
(by (1 − d / reach)^1.4), a little less toward the cone's edge. **A creature's body in the way stops it** as rock does,
so the one nearest her shades those behind; Swordfish Bill (her shots pierce) lets it through them all. A murkling's
body for this is its shell as seen (`Murkling.Hull`, 0.234.0): the rays stop at its edge, and the rim facing the
beam takes the beam's tapered contact as a reef wall does (`ReefBeamField`, `murkling_ruby`).

- **Burns** the corrupted it reaches, at `Burn` per second × her damage stat × the light reaching them, freeing them
  when their meter is empty.
- **Dazzles** a creature once as it comes into the light, as shots do: it holds still for `Dazzle`, then is not
  dazzled again until it has been out of all her light for `Rearm`. A creature kept in the beam is not frozen for
  ever.
- **Strikes seals, clears ink dots and ash**: a sealed wall's carving its axis falls on gains `BeamShots` *(tune: 6)*
  plain shots' light a second × the light reaching it; the ink dots along its axis and the ash it falls on clear.
- **Seals leaks** as her inner light does: `LeakBeamShare` (half) of its burn on the leak's disc, the more the nearer
  her. Her inner light near a leak works on it too, at 1 a metre inside her reach rising to 1.8 right over it; the two
  add up.
- **Opens a boss** where a shot would (its pearl, while open). Each boss gains one light rule of its own in stage 5,
  for example a hold time, the beam's angle, or a lit object in its arena.

The aura burns nothing (as her lamp does now). It reveals what is near her (§4).

### 2.4 Her glow put out

She can put her glow out and light it again (Ctrl; RB on a controller; `PlaneInput.ToggleGlow`, `PlaneWorld.GlowOff`),
each time with a lamp's pull-chain click heard under water. Out, she has no aura: her bell is all but dark and the reef
round her with it. With her beam dark too she is **hidden** (`PlaneWorld.Hidden`): the Leak's creatures lose her, as in
her Ink Cloud (`Unseen`), and a murkling beside her never finds her. But she sees little more than they do (the
murklings show only in her light), and her inner light seals no leak while it is out. Her beam gives her away the
moment it shines.

### 2.5 Charge stones

Since 0.167.0, the crystal shards and the light they cast are steady at full strength from the first frame, including
when a reef is restored from a save. Clementine's light can lend them its hue.

Since 0.215.0, under a roof the reef a crystal lights takes the crystal's colour (or the hue lent to it): `ReefDarkness`
stamps a colour mask (`reef_tint_mask`) beside the reveal mask, and `topdown_post`'s `reveal_paint` tints the revealed
reef toward it with a faint glow of that colour on top, kept under her own light. Since 0.218.0 a crystal lights the
reef round it at a third of its former strength (`ReefDarkness.CrystalLight`, its omni light likewise); the pool keeps
the crystal's full colour.
Since 0.235.0, `ReefDarkness` clears and packs only each row's span of cells lit in this update or the last, not the
whole grid, so its texture costs ~0.3 ms instead of ~1.7 ms; the light it gives is the same.
Crystal shadows follow the beam's rounded shoreline. Their visibility blends across nearby rays, and the light fades
just over the rock face (0.216.0).

*(Since 0.159.0: every charge stone glows on its own from the start, for good, never fading and never drunk, and no
trio is placed; standing in one's light charges her lumens back up to her max, GAME.md §8 "Lumens". Her coloured light
still lends a stone its hue. What follows of charging, fading and murklings drinking one is history. Since 0.113.0: any
light of hers lit one, and once lit it stayed lit; 40 to a level.)*

*(Since 0.255.0: any harm shatters one: a shot (hers or a creature's) within 0.7 m of it, or any blast reaching it (a
light bomb's, a grenade's; walls shelter). Its light goes out, its shards tumble out in its colour, and it leaves 0 to
5 shells, each count as likely (`ShatterChargeStone`, `ChargeStoneTuning.MostShells`).)*

Small clusters of coloured crystal shards are set in the reef's walls at her plane (`PlaneChargeStones.cs`,
`ChargeStoneTuning`; drawn by `ChargeStoneView`): about sixteen a reef, 9 m apart at least, each in its own colour (cyan,
magenta, amber, lime, violet, ice blue). Dark, a faint glint shows where one is.

- **Her beam charges one**, the faster the more of its light reaches it (`PlaneWorld.BeamLight`): a second of beam at
  one shot's light gives 5 s of glow, up to 14 s.
- **Charged, it glows on its own**: full while it holds more than 5 s of glow, then dimming over those last 5 s, and
  out. Its light is round it, as hers is, fainter even at full (half her aura's), and reaches about 4.5 m over the reef.
- **It harms nothing**, but it is a light like any: a murkling may go to it instead of her (her glow out, or the
  stone brighter where it is) and drink it down. A lure, and a lamp for the reef.
- **It shows what is in its light**, as her glow does (`PlaneWorld.ChargeStoneSees`): a murkling within most of its
  drawn light is seen fully, thinning at its edge, and less as the stone dims; not round rock. So she can watch what a
  lure has drawn in.
- **A trio** (removed in 0.159.0; was `ChargeTrio`, 70% of levels; none in a labyrinth): three charge stones of one colour in the walls round
  an open nook, at most 6.5 m from its middle and far apart in angle. On the sand in the middle lie three shards of
  their colour in a triangle, each pointing to its stone and burning while that stone glows. With all three glowing at
  once (14 s of glow each gives her time to go round them), a secret cache of 12 shells bursts up from the sand there
  with a burst of light, once; the shards then lie spent and dark.

### 2.6 Prism stones (removed)

Gone since 0.121.0: no prism stones and no coloured seals. Every secret seal takes any of her light.



### 3.1 The basic murkling

A ball of ink that hunts light. It has four states:

| State | What it does | Leaves for |
|---|---|---|
| Searching | holds still; scans the emitters every 0.2 s | Approaching, when it finds one above the threshold |
| Approaching | swims toward the brightest emitter it found, rescanning every 0.2 s | Attached on contact; Searching when nothing is left |
| Attached | clings to the emitter's owner and drinks at its steady rate; does not scan | Released when shaken off (dash) or when the owner is spent |
| Released | tumbles where it was shaken off for `ShakeSeconds` | Searching (it scans at once) |

- The scan looks at emitters within 20 m *(tune)*. It measures each one's brightness at the murkling, drops those
  below 0.04 and those behind rock, and picks the brightest.
- It reaches its target by swimming (the sim's navigation), never through rock.
- It drinks 2.5 HP/s *(tune)* from any owner; there is no contact hit on top.
- It does not go back to her when released: it goes for whatever is brightest then.
- It acts on its own: no packs, no merging (merging is for a later variant).

### 3.2 Variants

The current murkling's extras move to variants, rolled by depth:

- **Thrower**: winds up and throws ink, as now.
- **Hunter**: hunts fish, as now (the corrupted-fish loop).
- **Prime**: as now: big, rams, breaks into murklings when freed.

Depth 1 has basic murklings only *(tune)*. Deeper, the share of variants grows. Requests and chains that count primes
keep their meaning.

## 4. Seeing them, and freeing them

### 4.1 Invisible in the dark

The corrupted give off no light of their own (their view lights go). Their bodies are drawn only where her light
reaches: the aura round her, the beam along it, a shot's glow. A murkling half in the beam shows its lit half. This
holds at every depth, the sunlit shallows included: there the ink reads as a shimmer where her light falls on it.

The view does this with the existing sear (`her_burn`): the body's visibility at each pixel is her light's brightness
there.

### 4.2 Freed light: the core

When its meter runs out, a murkling's ink shell splashes apart and its **core**, the light it had drunk, hangs where
it was:

- It fades over 1 s *(tune)*.
- Touching it gives her `CoreLight` HP *(tune: 4 for a murkling, 20 for a prime)*, never past her max.
- It looks like every other lumen (0.237.0): one dormant murkling's gold core, never red, whatever the murkling was.
- A ruby murkling's core settles and stays till taken, and is gathered as a loose lumen is (0.291.0): within 2.6 m it
  drifts to her while she has room to carry it, and taking it flashes and shines as a lumen does. In her beam it beats
  with the rest.

This is freeing, not killing: the light was hers or the reef's, and it comes back.

## 5. Pearls

Her pearls come in four families that do not overlap (0.436.0, [PEARLS.md](PEARLS.md)): Shots change her shots and
never her beam, Optics her beam (0.438.0, `BeamSheet`), Biology her body, and Active ones are used by hand.

### 5.2 One light rule per folk boss (built)

Each folk boss keeps its fight (docs/FOLK.md) and gains one rule that asks more of the beam than
holding it on the pearl:

| Boss | Its rule |
|---|---|
| Sleepy Old Tull (Depth 1) | **Hold it steady.** Her pearl burns only once the beam has stayed on it 0.5 s without leaving it: in her 2 s sigh, a sweep does nothing. She feels where the beam was last shone, as she feels shots and dashes. |
| Nine-Fin Kip (Depth 2) | **From the side.** Her pearl on her stripe burns only when the beam meets it within 45° of square-on to her flank, so the beam must come from beside her when she turns side-on. |
| Papa Fennel (Depth 3) | **Find him.** He is invisible among the kelp, as the corrupted are, until the beam falls on him; lit, he unfurls (his fight's opening), and stays lit for the round. |
| Many-Armed Ottilie (Depth 4) | **A brighter light.** Two lamp-shells in her hoard are light emitters. Lit by the beam, one glows brighter than Clementine for 3 s, and Ottilie turns to admire it, carrying the pearl round with her: her body no longer shields it. |
| The Pale Dragonet (Depth 5) | **The beam's heart.** Her ink sacs burst only under the middle of the beam (its inner half-angle), not its edge: the beam must be aimed, not swept. |

Drippus Prime and Queen Clam keep their rules (the whole body; the pearl while the shell is open).

## 6. The dive as a graph (built)

### 6.1 Shape

A dive is a layered graph of reefs, built from the dive's seed a depth at a time as it is reached (`DiveGraph`,
`DiveTuning`, in `src/Core/Run`; the same from the same seed):

- **Depths**: the five depths, as before. Each has 4 rows of reefs and ends in its folk boss's reef, one wide (row 5).
  The tutorial is two reefs, one wide; the very first row of the dive (where every dive begins) is one reef.
- **Lanes**: each row has 2 to 3 reefs. Each reef has 2 to 3 holes down to the nearest reefs of the row below (fewer
  only where that row is narrower, or is the boss's); the boss's reef leads to every reef of the next depth's first row.
  Now and then (15%) a reef has a **shortcut** past the row below to the one after (never to the boss's).
- **Menace** comes from a reef's depth alone, never from how many reefs she has crossed. A shortcut is a reef fewer
  for her pearls and shells, not a harder one.
- **Rules the generator keeps** (it retries the depth on its next sub-seed if one breaks):
  - every reef can be reached from the top, and leads on to its depth's boss;
  - no two holes of a reef lead to the same reef;
- Past the fifth depth the loop starts again below the tutorial, as before.

### 6.2 Kinds of reef

| Kind | What it is |
|---|---|
| Reef | an ordinary seeded level |
| Boss | the bottom of each depth, one reef wide |
| Treasure | a reef with a clam room (rows 1–4, 30%; at least one a depth) |
| Den | a reef with a curse den (rows 2–4, 20%) |

Treasure and Den follow one rule each (`ReefPlaces`): the rows they may stand in, how often, how many at least a depth,
and never straight after one of their kind. A reef's template is drawn to fit its kind (none forbidding the room it
holds, none requiring one it does not; a treasure reef may hold the curse den its template asks for too). The spots
inside a reef (a secret, a shop, a shell cache, a Crab Deal on one reef of a depth) are rolled by its plan.

### 6.3 Holes and choosing

*(On the crossover branch a template level's holes are its own: one to three openings in its floor, open from the start, GAME.md §5.)*

- **Opening the holes**: a reef has a hole for each of its exits: its Exit's chamber, and further chambers sunk the same
  way (`PoiKind.Hole`), far from the start and the exit and 28 m apart. Sealing the reef's leak (on a boss's reef,
  freeing the boss) opens them all at once.
- **Which leads where**: left to right across the map as the reefs they lead to lie left to right across the rows below.
- **Showing where each leads**: water spirals down through a funnel whose mouth is the shaft's use radius (6 m since
  0.246.0: the whole funnel is the way down; three times a 2 m use radius before), shaded so it shows over dark water.
  Refraction fades out toward the mouth; its rim takes the destination colour and it darkens to a black throat (`HoleView`,
  `ReefKinds`). The finite reef uses biome colours, and the older marked holes use reef-kind colours.
  The HUD shows the bound dive control over an open exit.
- **Its emblem** (`HoleEmblems`): in each older marked hole, lying flat in the middle, a faint see-through line
  drawing in the same colour, breathing with it: a fish for a plain reef, a lantern for a haven, the Leak's
  five-armed star for the boss, an open clam with its pearl for a clam room, a spiral for a curse den. A fissure,
  which has its own light, still has its emblem.
- **The level below**: each hole's reef is made off the main thread, the nearest first; the one under the hole she is
  nearest shows through it, and she dives into whichever she is over.
- **The chart**: the pause menu's Chart tab (`ChartView`) shows the depth she is in and the next depth's first row: the
  reefs she has been on, filled; the one she is on, ringed in gold; the reefs she can see (every hole's reef of a reef
  she has been on, and down to one row below her), in their kind's colour; the rest unknown.

### 6.4 In the code

- **LevelId** has a **Lane**; its Level is the row. A reef's streams come from (cycle, depth, row, lane).
- **The graph** (`DiveGraph.Of(seed)`): `Node`, `Row`, `ExitsOf`, `KindOf`, `Resolve`. `LevelPlan.For` takes a reef's
  kind and its exits from it (`LevelPlan.Exits`, `ExitKinds`, left to right). There is no line of levels any more: where a reef leads is its exits.
- **The map**: `LevelMap.Holes` (each its shaft, the reef it leads to and its kind), `InShaft`, `HoleAt`;
  `PlaneWorld.HoleUnder`.
- **The save**: the dive's save keeps the reef she is on (`SuspendedRun.Lane`) and the reefs she has been on
  (`Reefs`). The graph itself is rebuilt from the seed. An older save is resumed on lane 0 of its row.
- **Unchanged**: the Tide Fan's requests ("seal 3 leaks on the way down") and the chains ("dive to Depth N") count
  depths and kinds, so they keep working.
- **Verification**: `--lane=K` (with `--depth=`, `--level=`), `--at=holeK` (over the K-th hole from the left),
  `--at=rimK` (a few metres south of it), `--pause-tab=5` (the chart).

## 7. Places and sub-levels (built)

- **One rule for each kind of place** (`PlaceRules`): its sort, the first row of a depth it may stand in, how often a
  reef holds one, and how far it keeps from other places. `LevelPlan` rolls them, `CaveLayout` spaces them and
  `LevelValidator` holds a level to them.

  | Kind | Sort | From row | How often | Apart |
  |---|---|---|---|---|
  | Secret | sub-level | 1 | 40% | 17 m (20 m from another cave) |
  | Shop | spot | 2 | 45% | 17 m (20 m) |
  | Shell cache | spot | 2 | 60% | 17 m |
  | Crab Deal | spot | 2 | from depth 4, 50% per eligible depth, with a depth between deals | 17 m (20 m) |
  | Clam room | spot | 1 | the reef's kind (§6.2) | 17 m (20 m) |
  | Leak cave | sub-level | 2 | the reef's kind (§6.2), or the template's (a clam-room reef's, from row 2) | 17 m (20 m) |
  | Hole | spot | 1 | one for each exit past the first | 17 m (28 m from another hole) |

  Every place keeps 30 m from the start and from the exit; the early place lies within 38 m of the start. A clam room,
  and a shop are rooms in the reef's rock; a leak cave and a secret are ways into sub-levels (a leak cave; a labyrinth,
  docs/DIVE.md §6.1).
- **Sub-levels are made with their reef**, on the same thread right after it, each from its own sub-seed (its reef's
  cycle, depth, row and lane in it): `LevelShape.Caves`. A sub-level has no sub-levels of its own. A reef under a hole is
  made with its caves before she dives.
- **Coming back**:
  - The reef as it was made is kept while she is below, so nothing is made on the way back; she comes back out of the
    mouth she went in by, swimming out of it, the reef as she left it.
  - A cave she leaves unsealed keeps its state, should she go back in (till she leaves the reef). A sealed one's mouth
    closes behind her.
- **The ride in and out** is a short fade (under half a second of black), the loader showing only if the place is
  not made yet.

## 9. What stays from before

Each of the older systems was looked at once the graph and the light were in. What nothing used went: the line of
levels (`LevelPlan.NextOf`, `PreviousOf`, a plan's `Next`) and the shared stamps of rock round a hole and the start
below it (`Stamp`, the stamp seeds), which the levels no longer shared. The rest stays, each for a reason:

| System | Why it stays |
|---|---|
| Her shots, their reserve and its refill | Off in the game (§5): her beam is her one attack. The sim keeps them (`PlaneOptions.Shots`) till the shot pearls are carried over to the beam or let go. |
| Leaks and the ink's dots | Sealing a reef's leak opens its holes (§6.3): still the heart of a reef. |
| Blightroots and the creatures they raise | The dens' hearts and the templates' casts. |
| Murklings hunting fish, murklings throwing | The variants (§3.2): only they hunt and throw; the basic murkling does neither. |
| The other corrupted kinds' own lights | Until they too are seen only in her light (§8, stage 4). |

## 8. Order of work

| Stage | What | Plays differently? |
|---|---|---|
| 1 | The emitter registry, brightness at a point; her aura and her shots registered — built | no |
| 2 | The beam (held), the aura emitter, light as HP (her light dims with it) — built | yes |
| 3 | The basic murkling on the registry; variants by depth — built | yes |
| 4 | Invisible in the dark (built for murklings; the other corrupted kinds follow); cores and healing; the magnet — built | yes |
| 5 | Pearls sorted and moved; one light rule per boss — built | yes |
| 6 | The dive graph, the reef kinds and their place rules, the holes, the chart — built | yes |
| 7 | The rules for the places within a reef; sub-levels made with their reef; the return; short transitions — built | yes |
| 8 | The save for the graph (and older saves migrated); the death fade and the dive's summary — built (docs/DIVE.md §2) | yes |
| 9 | What nothing uses any more goes (the line of levels, the shared stamps); the rest reviewed (§9) — built | no |

Each stage ends with the build, the tests and a play check in the game, and is committed on its own.

## 10. Her light's colours

Her light is her own gold, tinted by the lumens she has gathered (GAME.md §8, "Lumen colours"). The pearls that gave her
beam colours, rhythms, echoes and fireflies, and the lantern forms (§10 and §12–§16 until 0.435.0), are gone since 0.436.0.

## 11. Her light's paths

A ray of hers may give birth to others where it lands (`PlanePaths.cs`, `PathTuning`): real rays of hers that light, wake
and open as her beam does, with a share of the light left where they were born. At most 24 at once.

## 17. Her light as physics (built: phase 1 of proposals/LIGHT-WORLD.md)

Her light is a real light with physical properties, and the crossover's biomes are matter it meets (`PlaneOptics.cs`;
`PlaneOptions.Optics`, on in the crossover; off, everything is as before).

- **Spectrum** (`Spectrum`): her energy in three bands (red 640 nm, green 530 nm, blue 465 nm), her plain light warm
  gold (1, 0.82, 0.45).
  - From it come her colour, her energy-weighted wavelength, her frequency (c / λ) and her photon energy (h·c / λ).
  - Each copy of a colour word (ember, bloom, frost) moves 0.6 of her power into its band. The total is kept: a colour
    is not more light (`PlaneWorld.SpectrumOf`).
- **Coherence:** 0.15 for a plain beam, 0.9 for the Lance; her focus rhythm adds up to 0.4. A coherent light loses
  less to the water's scattering.
- **Water** (`WaterMedium`, `BiomeOptics.Water`): absorption per band and scattering, both per metre; a refractive
  index; a density. What is left after d metres is `band × e^−(absorption + scattering × (1 − ½ coherence)) × d`.
- **Her reach:** how far she gets before 35% of her light is left, against her plain light in the reef's water,
  clamped to 0.55–1.5 (`Optics.ReachScale`). It scales her beam's length.
- **Her punch:** her potency (photon energy against her plain light's) × the share the water left at mid reach (8 m),
  against the reef's, clamped to 0.6–1.4 (`Optics.PunchAt`). It scales her beams' burn.
- **Her halo:** the water's scattering against the reef's.
- **Her shots** take her potency at the throw, and fly slower by 1 / √density. As they fly, the water takes its
  share of their power against the reef's water, never below a quarter (`ShotThroughWater`).
- **Rock** (`RockMaterial`, `BiomeOptics.Rock`): albedo per band; a mirror share; how much of what is not given back
  enters it; its index; the thickest wall light crosses; how much of what it drinks it stores.
- **A meeting** (`Optics.Meet`) shares light out four ways, adding to 1:
  - mirrored: albedo × mirror, more at a grazing angle (Schlick's Fresnel);
  - scattered back: the rest of the albedo;
  - entered: of the rest, the material's share;
  - drunk: the remainder.
- **Her gun's shots on rock** (`ShotMeetsRock`) roll the meeting's shares with the seeded bubble stream:
  - **mirrored:** the shot bounces, keeping 85% of its power (`ShotBounced`);
  - **entered**, where the material lets light through: it bends in by Snell's law. If the wall is no thicker than the
    material's Through depth and it can leave (no total internal reflection), it comes out of the far side bent back,
    the material drinking 15% a metre (`ShotRefracted`);
  - **otherwise:** it is drunk. The wall glows with what it stores (`WallGlow`): 3 s × the stored share, a light in the
    registry that murklings see and may drink, fading.
- Mirror Scale's sure bounces and the light bubbles keep their old ways.
- Tests: `OpticsTests`.

## 18. Her light divided at walls; mirror plates and lightglass (built: phase 2 of proposals/LIGHT-WORLD.md)

With optics on (`PlaneOptics.cs`, §17), every ray of hers takes part in the paths (PlanePaths' `SyncPaths`), path
pearls or none. Where it lands, `OpticLanding` (`PlaneOpticWalls.cs`) divides it:

- **On a mirror plate:** it goes on reflected about the plate's face with 95% of its light and the rest of its reach
  (`PathWord.Mirror`), as often as plates take it, up to the born rays' cap. Her own path words do not apply there.
- **On a lightglass pane:** its band's share of her spectrum (`PassShare`) goes on through, in the pane's colour (a
  red pane's light is ember, and acts as ember does) (`PathWord.Refract`). Her other words do not apply.
- **On the biome's rock** (not a seal's, not a pot), by `Optics.Meet`:
  - the mirrored share, once a line and if at least 12%, springs off as a ray with that share of its light and √share
    of its reach (`Mirror`);
  - where the rock lets light through, the entered share, once a line and if at least 12%, bends in by Snell's law. It
    comes out of a wall no thicker than the rock's Through depth as a ray bent back, losing 15% a metre inside
    (`Refract`);
  - the share it stores keeps a wall glow full there (`StoreBeamLight`, at most 16 glows).
- **Nothing is thrown back from a wall nearer than 1.5 m** (0.299.0, `OpticWallTuning.LeastMirrorReach`), rock or mirror
  plate: up against it, the thrown cone sprang from under her bell and shone out of her the other way, broken.
  - Her own path words still apply.
- **Mirror plates and lightglass** (`OpticWall`, `OpticWallTuning`; placed by `PlaceOpticWalls` from the level's seed,
  9 m from her start, 11 m apart, clear of the level's places):
  - **A mirror plate** is a slab 2.6 m by 0.4 m in open water. Her body and the creatures cannot pass it (`Clear`), and
    it stops light (`Stops`, `FirstBlocked`). Her shots crossing it (`OpticCrossed`, exact, so a fast shot cannot step
    over it) bounce off whole, keeping 95% of their power. She turns it by pushing it: the torque of her push about its
    centre, slowed by the water's drag, stopping where its end would cut into rock.
  - **A lightglass pane** is 0.44 m thick, set across the narrowest way of a passage 2.5–7 m wide, its ends in the rock.
    It is red, green or blue. A shot crossing it passes its band's share of the time (keeping at least half its power)
    or is stopped there. Her beam's band share rings it (3 × share × her light per second; a shot 0.3 × share), and it
    settles 0.1 a second unlit. At 1.2 it shatters (`GlassShattered`), leaving two shells. With her plain light a blue
    pane takes about 5 s, a red one about 2 s.
- **The view:** `OpticWallView` draws a polished steel slab with a faint silver sheen, and a pane tinted its colour
  that brightens as it is rung. A spark marks a bounce, a flash a pass, a chime and a burst a shatter. The pause menu's
  light card (`PauseMenu.LightCard`) shows her light in physical terms.
- Tests: `OpticWallTests`.

## 19. Plants that answer light, fluorescence, light rooms (built: phase 3 of proposals/LIGHT-WORLD.md)

`PlaneFlora.cs` (`PlaneOptions.Flora`, on in the crossover). **Dormant since 0.287.0:** only the sun anemone is
placed. The shy anemone, giant kelp, sunflower sponge, night lily and fluorescent coral stay in the code but are placed
only with `PlaneOptions.DormantLife` (off in the game, `FloraTuning.Dormant`), and so are the light rooms of a biome
whose room plant is one of them (every biome's but the Sunlit Reef's and the default). Every plant reads the light falling on it: every light in
the registry but the plants' own, in sight (`LightOnPlant`). Her colours are read through her light's spectrum (a
band's share against her plain light's, `BandShare`).

| Plant | Sense | Lit | Dark | Gives |
|---|---|---|---|---|
| Sun anemone | ≥ 0.3 | Opens (2/s); stays open 5 s after the light leaves | Closes over about 3 s | The 3 shells it hid, the first time it opens |
| Shy anemone | ≥ 0.5 | Snaps shut (6/s) | Opens slowly (0.4/s) | Its 3 shells, if she touches it while open |
| Giant kelp | ≥ 0.15 | Grows its stalk through open water, 1.6 m/s × light × her green share, to 7 m | Withers over 20 s | A grown stalk stands in the way of sight (`LineOfSight`): no creature sees a light through it |
| Sunflower sponge | Any | Stores light × seconds; at 3 it glows 30 s, a light of its own (0.8, 6 m reach) the murklings come to | Leaks its store slowly | A lamp |
| Night lily | ≤ 0.08 (darkness) | Shuts (3/s) | Opens (0.25/s), glowing faint violet | 0.6 energy, if she touches it while open |
| Fluorescent coral | Light × her blue share | Glows green (0.6 light, 4 m) by what it drinks past 0.2 (fluorescence: high frequency in, lower out) | The glow fades (0.25/s) | Light |

- **Same-kind spacing** (0.198.0): new landmarks of the same kind keep 24 m between centres, including the finite
  reef's shafts and the planned and streamed light springs. Each streamed spring or light room reserves its position
  while its tile is parked.
- **Light rooms** (`LightRoom`, 1 or 2 a level, in open water 4.6 m round, 16 m from her start, 24 m apart): a ring
  (3.2 m) of the biome's plant (`FloraTuning.For`):
  - Reef: 5 sun anemones; Kelp: 3 giant kelps; Shipwreck: 4 shy anemones; Ruins: 3 sponges;
  - Alien Wreckage and Atlantis: 4 fluorescent corals; Temple: 5 night lilies.

  Once all its plants are awake at once (`PlaneFlora.Awake`), it opens (`LightRoomOpened`): 6 shells and 3 energy of
  light specks. Six loose plants of the biome's kinds stand about the level too.
- **The view** (`FloraView`): each plant modelled on the real thing (an anemone's column and its crown of tentacles
  spreading and folding, a kelp's stipe and its stalk with blades lying out at her plane, a barrel sponge, a lily on
  its stem, a branching coral). A glow has a soft halo drawn after the ink look and lights the water round it. A
  shut room has a "~" emblem (its faint ring on the floor is gone since 0.276.0).
- `--at=room` starts her beside the first light room. Tests: `FloraTests`.

## 20. Local water, sun-stone and shadow-stone (built: phase 4 of proposals/LIGHT-WORLD.md)

**Stones and haloclines** are optic walls (`PlaneOpticWalls.cs`, `OpticKind`), placed with them (`OpticWallTuning.Stones`):

| | Biome (sun / shadow / halocline) | Rule |
|---|---|---|
| Sun-stone | Ruins 1, Temple 1, Atlantis 1 | Across a passage. Stands only while lit: the light on its faces ≥ 0.25 (`StepStone`), holding 1.5 s after, rising 3/s, fading 4/s. Stands, it blocks bodies and light, and drinks her shots |
| Shadow-stone | Ruins 2, Temple 1, Atlantis 1 | Across a passage. Stands only in the dark: the same light makes it fade, and it stands again 1.2 s after the light leaves. Neither stone ever stands over her |
| Halocline | Temple 2, Atlantis 2 | A layer of denser water (+0.12 index), 9 m long, lying in the open water. Bodies pass it; her light does not, unchanged. Her beam and shots crossing it bend by Snell's law (a ray born beyond it, 90% of the light). From its dense side at a grazing angle they are thrown back (total internal reflection) (`HaloWay`) |

**Local water** (`PlaneWaterPockets.cs`, `PlaneOptions.Pockets`, on in the crossover): discs of 2.5–4 m in the open
water (`PocketTuning.For`):

| Pocket | Biome | Rule |
|---|---|---|
| Brine pool | Temple 3, Atlantis 1 | No light is seen across it (`LineOfSight`): a creature cannot see her through it |
| Silt | Shipwreck 3, Ruins 2; and her dash there kicks one up where she is (2.6 m, settling over 6 s) | While thick (≥ 0.35), no light is seen across it |
| Vent shimmer | Alien Wreckage 3, Atlantis 2 | Her shots crossing it wobble off their way (±2.5 rad/s) |
| Plankton bloom | Reef 3, Kelp 3 | Lit ≥ 0.3, it glows cyan (a light of its own, 0.7: a decoy the murklings come to), fading 0.3/s after |

- **The view:** a sun-stone is warm sandstone and a shadow-stone dark slate, a faint ghost of either while it is
  gone; a halocline a pale shimmering sheet at her plane (`OpticWallView`). A brine pool is a dark, glossy pool on the
  floor; silt soft brown billows thinning as they settle; vent shimmer a pale trembling haze. A plankton bloom forms
  one fine-grained cloud whose cyan wisps drift and feather into the water when lit (`PocketView`, 0.213.0).
  Events include `StoneStood`, `StoneFaded`, `SiltRaised` and `BloomLit`.
- Tests: `LocalWaterTests`.

## 21. Animals that answer light, corrupted traits, the light pearls (built: phase 5 of proposals/LIGHT-WORLD.md)

**The reef's animals** (`PlaneFauna.cs`, `PlaneOptions.Fauna`, on in the crossover; `FaunaTuning.For`): never her
target. **Dormant since 0.287.0:** only the cuttlefish is placed; glass shrimp, mantis shrimp and firefly squid stay in
the code but are placed only with `PlaneOptions.DormantLife` (off in the game, `FaunaTuning.Dormant`). Each reads the light on it (every light but the animals' own; her share apart) and answers:

| Animal | Biome | Rule |
|---|---|---|
| Glass shrimp | Reef 2, Kelp 2 | Lit ≥ 0.2, the cluster flees the brightest light on it (2.8 m/s); in the dark it drifts home (0.7 m/s) |
| Cuttlefish | Reef 1, Ruins 2 | Grey and dark in the dark. Lit ≥ 0.2, its skin takes the colour of the light on it and glows it back (0.5, 4 m): a coloured light the murklings go to |
| Mantis shrimp | Reef 1, Temple 2 | In its burrow in the dark. Lit ≥ 0.25 it comes out and strikes what is within 2.4 m: her (10, if her light is what brought it out; never with the Polariser Lens) or a murkling (half its meter), resting 2 s after |
| Firefly squid | Kelp 1, Temple 1 | Glows blue in the dark, flashing at 1.5 Hz. Her light on it pulsing at its beat (±0.5 Hz): it leads her 12 s toward the secret she has not found (else the nearest shut light room), 3 m ahead, waiting if she falls behind |

**Corrupted traits** (`PlaneInkTraits.cs`, with Fauna and Optics): 35% of the murklings a level buds carry its biome's
trait (`InkTraitTuning.For`; none in the Sunlit Reef):

| Trait | Biome | Rule |
|---|---|---|
| Chitin-mirror | Shipwreck, Ruins | A glassy half-shell turns round it (0.8 rad/s). A shot meeting the shell glances off it harmless (85% kept); the shell turns half her beam away. Hit its soft side |
| Refractor | Temple, Atlantis | A shot through its middle half is bent 0.6 rad off past it, harmless; one at its edge burns ×1.3; her beam bends half away |
| Band-ward | Alien, Atlantis | One band (red, green or blue) passes it untouched: it takes (1 − that band's share of her light) × 1.5 − 0.5 (0.1 to 1) of her light, shots and beam |
| Light-eater | Kelp, Ruins | Her light on it under 0.45 (a far or wide beam) feeds it: half of the burn back on its meter. Focus it |

**The light pearls** (`items.json`, flags; `PearlOpticsTuning`):

| Pearl | Flag | Rule | Offered |
|---|---|---|---|
| Abyssal Blue | `nearUv` | Her light pushed toward blue (1.2 × her total into the band, the total kept), +25% punch; dusty water drinks it, coral wakes to it | Yes |
| Ember Coal | `infrared` | Her light pushed toward red; murklings cannot see her light (`SeekLight`); 70% reach, 75% punch | Yes |
| Lens of the Deep | `deepLens` | Her shots' damage grows 6% a metre they fly, up to ×1.6 | Yes |
| Polariser Lens | `polariser` | Mantis shrimp do not see her | No (ported, dormant: it does not change her shots) |
| Siltwalker | `siltwalker` | In water that scatters ≥ 0.015/m: 120% reach, half the halo | No (ported, dormant) |

- **The view** (`FaunaView`): glass shrimp a cluster of small clear bodies; a cuttlefish a flat mantle in its fin skirt, arms gathered ahead, its
  skin taking the light's colour; a mantis shrimp a dark burrow, its segmented body rising out of it and its claw
  snapping out at what it strikes; a firefly squid a slender mantle in a flashing blue halo. A trait shows where the
  murkling shows: a chitin-mirror's half-shell turning, a refractor's crystal skin, a band-ward's rim in its band, a
  light-eater's grey fringe. Events: `MantisStruck`, `SquidLeads`. `--at=fauna[=Kind]` starts her beside one.
- Not built from the proposal: the doc's other animals (moray, hermit crab, comb jelly, whale-fall worms, sea
  butterflies, deep angler), the silt-born trait, pressure plates for the shrimp, a squid's flash pattern beyond its
  beat. A leading squid swims straight (no path round rock).
- Tests: `FaunaTests`.

## 22. The spectral survey, the keystones, the orrery (built: phase 6 of proposals/LIGHT-WORLD.md)

**The spectral survey** (`Survey.cs`; found in `PlaneCodex.cs` with the codex's look round, every 6 steps; kept in
`Profile.Surveyed` by `PlaneProfileRecorder`). Each plant and animal that answers light (the six plants, the five
animals) has six facets, each lit once ever ("flora:NightLily/frost"), when she has it in sight within 9 m:

| Facet | When |
|---|---|
| Ember, bloom, frost | Her light on it ≥ 0.15, its colour leaning to red, green or blue (that band's share ≥ 1.15 × her plain light's: a colour word does it) |
| White | Her light on it ≥ 0.15 and leaning to no band |
| In the dark | The light on it (every light but its own kind's) ≤ 0.08, the night lily's dark |
| A pulse | Her light on it ≥ 0.15 while it pulses (`HerPulseHz` > 0) |

- In play each new facet says "Surveyed: Night lily 3/6"; the sixth says it is complete. A complete entry shows its
  **line of lore** in the Sea-pedia (`Survey.Lore`), under its facets.
- **The keystones**: four pieces, one to each depth above Atlantis, each raised when either of its biomes is surveyed
  whole (`Survey.Of`: its light room's plant, its loose plants, its animals): 1 the Sunlit Reef; 2 the Kelp Forest or
  the Shipwreck; 3 the Sunken Ruins; 4 the Alien Wreckage or the Drowned Temple. A raised piece is a codex entry
  ("keystone:1", the Sea-pedia's Keystones tab) and says "New in the Sea-pedia".
- **The orrery** (`LightRoom.Orrery`, `FloraTuning.Orrery`: Atlantis's light rooms): its ring of fluorescent coral round
  a quartz heart, and two orichalcum mirror plates 4.1 m out between the ring's plants, each turned its own way (she
  turns them by pushing an end, as any mirror plate). Its heart fills (1.2/s, fading 0.6/s) only while her rays born on
  its own mirrors (thrown off them) fall on it at ≥ 0.15; it opens when the heart is full and every coral glows at once
  (blue light), for 12 shells and the room's specks. The view: a clear quartz orb on a gilt plinth, glowing softly as
  it fills (never above her own light).
- Not built from the proposal: a complete entry's shells or hint pearl (its reward is its lore), what the four pieces
  open (Atlantis's sealed heart and the true ending, CROSSOVER.md §8), the orrery's quartz windows and prism (Atlantis's
  own lightglass and prism stones lie in its levels).
- Tests: `SurveyTests`.

## 23. A tidy level (built 0.91.0)

The lit world's features crowded every level with all of its biome's at once. A tidy level (`PlaneTidy.cs`,
`PlaneOptions.Tidy`, on in the crossover) holds fewer, in fewer places, with fewer small lights:

- **A budget**: of the features its biome has (mirror plates, lightglass panes, sun- and shadow-stones, haloclines,
  water pockets, light rooms, loose plants, animals: `LightFeature`), a level holds 2 or 3, chosen by its own seed
  (`PlaneWorld.Features`). One level is the mirrors' and the haloclines', the next the stones' and the light rooms'. The
  rest are not placed; a level of another feature brings them back.
- **Quiet water**: the level is split 5 × 5, and each cell is quiet by a 35% chance (`InQuietWater`): no light feature,
  light room or speck is placed in it, only the creatures and fish. A pane or a stone is kept out by where it ends up
  across its passage. Loose things (plants, animals, pockets, mirror plates) stand only in a chamber's open water, 3.5 m
  clear round them, not in a passage.
- **Fewer small lights**: 60% of the specks, each worth the more (her energy on a level about the same), none in the
  quiet water; a speck's light 70% as bright over 75% of its reach, and a richer speck drawn no bigger. A wall's stored
  glow lasts 60% as long. (The lantern shoal, whose light showed only while it answered her, is gone since 0.245.0.)
- Tests: `TidyTests`.
