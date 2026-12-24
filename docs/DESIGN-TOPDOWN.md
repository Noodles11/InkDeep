# Ink Deep — the plane: rules and numbers

> The detailed rules and numbers of the top-down game: movement, camera, the level generator, lighting, bosses,
> progression and UI. **[GAME.md](GAME.md) comes first:** where this page disagrees with it or with a system document
> it lists, they win. Parts of this page predate the beam and the dive and are out of date (GAME.md §13): bubbles as
> her attack (§2.3), the old pickups and economy (§7), the depth count (§8). Where it says "inherited", the rule is in
> `archive/` (DESIGN-3D, DESIGN-2D) and holds only where nothing current replaces it.
>
> **The theme guideline is [`THEME-BIBLE.md`](THEME-BIBLE.md)**, with the theme tests (§12) every new feature must
> pass.

---

## 0. Decisions

| Topic | Decision |
|---|---|
| View | **Top-down, tilted camera ~60°** (Below-style), perspective (not orthographic) for flora/parallax. |
| Depth handling | **Plane-locked**: the whole sim runs at one depth band per level; no free vertical movement. |
| Player | **Clementine**, a one-of-her-kind **absorbent jellyfish** — she absorbs the skills locked inside pearls (§2). |
| Pearls | **Consumed by the bell** — each pearl adds a permanent glowing pattern to the bell (§2.4, §7). |
| Shooting | **Bubbles**, mouse-aim (twin-stick optional), ammo visible as orbs under the bell. |
| Levels | **Seeded caves of 2,700 m² of water (±22%) in a 110×110 m square**, reef-ringed; free swimming inside; one way down — a blue hole, or on a depth's boss level the Crack in the boss arena; caves as special rooms (§4). |
| Level gen | **Plan → POIs → 3–4 intersecting paths → topographic reef**; the rock around the start and the hole shared with the levels above and below; mountains never on paths; arches over paths; caves & passes in ridges (§4.1, §4.6). |
| Occlusion | Canopy layer (arch bodies, cave roofs, tunnel roofs, overhangs) **fades** while it stands over Clementine or between her and the camera: she is always seen (§3, §4.5). |
| Lighting | **The core visual pillar.** Atmospheric, volumetric, per-depth darkening (§5). |
| Engine | **Godot 4 / C# retained** — plane-locked rework of the existing stack (§11). |
| Adventure | **Leaks, ink, fish that turn** (the game's default): the reef is poisoned from leaks floating in its chambers; the ink spreads as dots through the water and turns the fish; sealing every leak opens the way down; no seabed outside caves (docs/ADVENTURE.md). |
| Story | **"Ink Deep" lore inherited** (DESIGN-2D §1): the Leak, the Crack, corrupted-not-killed creatures, the Tank, The Hand. Clementine, the one-of-her-kind absorbent jellyfish, dives after her bloom (§1). |

---

## 1. Pitch & Lore — adapted

(0.428.0: the Tank, the pipe and The Hand, here and below, are no longer the story. The Hollow Moon is the ending:
THEME-BIBLE §4, GAME.md §2.)

The premise is inherited unchanged: the Crack opened, the Leak bleeds tank-water
into the reef, corrupted creatures are **freed, not killed** (they burst back to
true colours), and every dive ends at the pipe into the **Tank** and **The Hand**.

What changes is the protagonist's skin:

- You are **Clementine**, a juvenile **absorbent jellyfish** — the only one of
  her kind, and for good reason: her bell is the reef's perfect counter-adaptation.
  Where the Leak rewrites creatures from the outside, Clementine takes things *in* —
  swallow a pearl and the **skill locked inside it is absorbed**, worn as living
  light on her bell. Her entire **bloom** — the drifting cloud of siblings she has
  never been apart from — was pulled down into the Crack in a single current.
  She follows, because she is the only one left who glows the family colour.
- **Why a jellyfish matters thematically:** a jellyfish drifts; she cannot grab,
  hold, or anchor. Everything she carries, she carries *inside* — and the absorbent
  gift makes that literal. Her family used to say a jellyfish's bell is her heart
  wearing a lantern.
- **The Tank twist lands harder:** a jellyfish in a fish tank is a decorative
  object. The horror of the reveal is not "I was watched" but "**I was kept**."
  The Hand fight is a pet reaching into the bowl.
- **Name:** Clementine — reclaimed from the octopus era; she kept the name and
  changed species.
- Foreshadowing, Menace curve, freed-creature poofs, comic-panel endings:
  all inherited (DESIGN-2D §1, §5.3).

---

## 2. The Player — Clementine the Absorbent Jellyfish

### 2.1 Body
- **Bell**: a dome of living glass, ~1.1 m across, with a scalloped margin of
  sixteen lappets — nearly clear: only a faint warm light at its heart and its
  edge catching the light. What glows is hers: the four gonad horseshoes
  (bioluminescent lines, clear inside, set well apart, a soft halo round each),
  the rim (a bright line round the margin, eight rim organs in its notches) and
  a scatter of tiny twinkling specks — static, never a gauge in the adventure
  (§2.5).
  She casts her light from inside her bell, out of its opening (§5.3). It always beats a little (a slow pulse at rest,
  quicker and deeper with speed), a light wave running base→rim on every
  contraction. Swimming, she tips almost onto her side, apex first (about 70°
  at her cruise), on a critically damped spring.
- **Strands**, as a moon jelly's (no fringe of fine hairs since 0.281.0: too small to see): three **oral arms** from
  round her mouth — long ribbons of thin cloth
  (their lengths about her arm's: 3.2 m, 0.2 m more for every skill point she
  spends, at most 6 m — always longer than the fibres), twisting freely, nearly see-through, their ruffled
  margins glowing steadily, a faint line down their middles; and eight long **fibre tentacles** (1.8–2.6 m) from the margin,
  hair-thin like optical fibres, each glowing steadily to a tip of its own colour, as an optical fibre's. All on **verlet chains** with a fixed 120 Hz step:
  they stream behind her in travelling S-waves while she swims, swing through
  turns, are pushed back by each stroke, and float out around her in a slow
  current when she stops. Drawn as camera-facing ribbons, always over the
  scene (never cut away); under her bell they show faintly, through its glass.
  Presentation only: they touch nothing (docs/ADVENTURE.md §6).
- **Bioluminescence**: a lamp in her bell, shining all round her as a bulb's (§5.3; docs/ADVENTURE.md §8), and a
  faint glow round the bell itself; the player's light is the primary light source in dark
  depths (inherited rule: *Clementine is
  always the warm light in the scene*).
- **The Absorbent:** one of her kind. A pearl swallowed is a skill absorbed —
  the bell dissolves it into light and keeps the pattern forever (§2.4).
- **No eyes on the UI — eyes on the body**: the bell's rim organs pulse when
  hurt (magenta flash), when an active item is ready (gold pulse), when a pearl
  is consumed (chromatic ripple running base→rim).

### 2.2 Movement
- Free 8-direction swimming on the locked plane. **Pulse propulsion** (inherited
  jellyfish feel, DESIGN-2D §11.2): movement plays a contraction pulse; a
  direction change applies recoil on the contraction beat, so motion always has
  that signature jellyfish *lurch-then-glide*. Responsive first: input overrides
  pulse timing within 0.1 s.
- **Idle drift**: with no input, Clementine slows, bell relaxes, tentacles float
  up around her. The old "slow sink" rule becomes a gentle ~1 m bob on the depth
  plane (no floor settling — there is no floor contact at her depth band).
- **Jet start** inherited (DESIGN-2D §20): first stroke from rest is a 1.8×
  burst over 0.38 s; sharp turns (>110°) re-trigger it.
- **Ink dash** inherited (DESIGN-2D §30): Space, ~3.4× speed, 0.32 s
  untouchable, 0.85 s cooldown, leaves a slowing ink cloud. (Yes, a jellyfish
  inks — the Leak changed her. The Sea-pedia entry says so.)
- **No fast swim** (0.360.0): holding the dash key past its burst does nothing more.
- Base swim speed 4.5 m/s equivalent, scaled by the `speed` stat.

### 2.3 Combat — bubbles
- **LMB** releases a bubble; hold for auto-fire at the fire-rate stat; hold-long
  for charge items (Pearl Diver, Sunbeam).
- **Bubbles are ammunition**: each bubble rests as a **glowing orb beneath the
  bell**, orbiting slowly round her oral arms — visible diegetic ammo. Base
  8; they **regrow** one per 0.35 s starting 0.6 s after the last shot (inherited
  timings, DESIGN-3D §4.1). Items modify capacity/regrowth/multithrow exactly as
  in the 3D doc (Bubble Gland, Anemone Pump).
- Bubbles are slow, physical, iridescent-rimmed orbs; they pop at end of range
  (9.75 m base); they inherit 30% of Clementine's velocity (inherited Isaac rule).
- **Mouse aim with aim assist** inherited (DESIGN-3D §4.2 tiers: Off/Low/Medium/
  High — magnetism cone, bullet bend, sensitivity slow).
- Shot modifiers in 2D: spiral → flat spiral; wave → counter-phase pair; bounce
  → reflects off reef/rock normals; split → ±25° in the aim plane; multishot →
  fan; orbit → ring around Clementine; boomerang → returns to her; rear fin →
  opposite the aim; Kraken Form → 8-way volley. Homing/pierce/spectral/status
  effects unchanged.

### 2.4 Pearls — absorbed by the bell (the signature system)
- Pearls are **not held in inventory — they are absorbed.** Clementine swims
  over a pearl in its clam; the bell draws it in with a soft suction, the pearl
  dissolves into light, and its glow spreads through her translucent tissue and
  **stabilizes as a permanent glowing pattern** on the bell. Each absorption is
  a visible gulp of light — the one animation the whole item economy hangs on.
- **The bell is the build sheet.** Every pearl adds one motif; motifs stack and
  layer. A player glancing at Clementine reads her build the way an Isaac player
  reads a character sprite covered in items. Streamers get body-readable runs
  for free.
- **Motif language** (pattern per item family, color per item pool):

| Family (effect class) | Motif | Example |
|---|---|---|
| Stat up | concentric ring added to bell | Coral Crown → one clean gold ring |
| Bubble modifier | radial ray from bell center | Mitosis → forking twin ray |
| Defensive | scalloped edge band | Barnacle Armor → crusted rim band |
| Economy/luck | scattered dots | Lucky Sea Glass → drifting sparkles |
| Mobility | spiral | Drift Pearl-style → slow swirl |
| Status (burn/poison/freeze) | wavy band | Fire Coral → flickering wave band |
| Active item | central halo glyph | one slot only — halo sits dead center |

  Color = pool of origin (treasure teal, boss gold, siren crimson, curse violet,
  secret white). A Motif × Color grid gives every item a unique bell signature
  with only 6×5 combinations.
- **Synergies and transformations rewrite the pattern.** Named synergies add a
  linking filament between their motifs (two rays joined by a glowing thread);
  **transformations re-theme the whole bell** — Kraken Form turns motifs into
  dark veins, Neon Rave makes all motifs cycle hue, Coral Reef makes them pulse
  softly like breathing coral. (Inherited synergy/transformation tables,
  DESIGN-2D §9.4, §28 tags.)
- **Capacity**: 16 motifs visible on the bell (inherited "8 pairs" spirit);
  pearls beyond 16 apply their effect but show as faint interior glow only.
- Absorption is permanent for the run (Isaac rule: no un-absorbing). Pearls are never dropped or transferred.

### 2.5 Stats & health
- Full Isaac-style stat block inherited (DESIGN-2D §4 table) with the 3D doc's
  bubble-economy mapping. **Numeric health (100 HP)** and the entire damage
  table inherited (DESIGN-2D §23), scaling ×(1 + 0.75·menace).
- Active item: one slot, **recharges over time** (inherited DESIGN-3D §4.4 — no
  rooms to clear; Glow Burst 10 s … Kraken Call 60 s; Brain Coral ×1.35; glow
  jelly +30%).

#### Diegetic vitals — the gonad rings and the bell rim
In the adventure (docs/ADVENTURE.md §6) these gauges are on the HUD's gonad gauge instead, and her gonads and rim are
only hers — always whole and lit, never a gauge. Since 0.228.0 that holds everywhere, the title and the loading screens
included (`BellView.SyncVitals`); what follows is history. Without it:
Clementine's body carries her two most important gauges; there is no HP bar and
no active-item slot on the HUD (only a quiet echo of her health on the minimap's
bezel, §9). Each uses a different part of her anatomy and a
different visual channel, so they can never be confused.

- **The gonad rings — health.** The four glowing cloverleaf rings at the centre
  of the bell are her heart, and her health: each holds one quarter of her max
  HP (25 HP each at the base 100).
  - *Intact:* a full ring glows a steady warm gold, breathing gently with her
    pulse.
  - *Damaged:* the rings never change colour; as quarters are lost they fade
    out one by one, ever more transparent (a ring holding part of its quarter is
    as opaque as that part), until an empty ring is gone into the bell. Healing
    brings them back in order. The rings follow her HP smoothly (draining at
    most 0.8 of her max a second, returning at 1.5), so a lost quarter visibly
    fades rather than blinking off.
- **The first ring leads — her aim.** She turns about her axis to face where she aims (the mouse, or the right
  stick), easing round quickly (rate 14 a second), and the first ring — a little larger and hotter than the others,
  and the last to go — keeps toward it. Playing with the mouse, the pointer is a small orange crosshair of her four
  gonads (32 px: horseshoes at the quarters, open toward the middle as on her bell, a dark edge, a dot at its heart);
  under menus the system's arrow. With the controller the system's pointer is hidden and the same crosshair is drawn
  the way she aims, out from her as far as the right stick is tilted (from 30% of the circle below at the lightest
  tilt to all of it; let go, it holds its distance while her aim follows the way she swims). Either way **the
  crosshair stays within 45% of the screen's height of her** (`TopDownMain.SyncCrosshair`, `CrossReach`): the mouse
  pointer, strayed past that circle, is drawn back onto it. Where on the circle it stands only sets her aim's way —
  her light always flies her full range.
- **Key hints follow the device in use** (`InputSetup.UsingPad`, `InputSetup.Hint`): the last input decides (the
  title's carries into the run). Every hint names the action's own binding on that device, as set in Settings: the
  dive cap over the shaft (SHIFT, or the controller's dive button: LB, RB, X…), the splash's prompt (Enter or click,
  else the menu's confirm and back buttons), Resume in the pause menu (Esc, else the pause and back buttons), the
  pause menu's tab buttons (LB and RB, shown only on a controller), and the title cards' Close (Esc, else the back button).
  - *Critical:* at a quarter or less, the last ring's light pulses slowly in and
    out — a dying light at the centre of her body, readable in peripheral
    vision without looking away from the fight.
  - *No low-health veil* (since 0.196.0): the screen's edges no longer darken with her health (the violet
    `LowHealthVeil` of earlier versions is gone); her health reads on her body alone.
  - *Taking a hit* (`DamageEdgeGlow`): a red glow bursts at the edge facing the attack and fades within 0.4 seconds.
    Stronger hits reach farther toward the centre. The glow sits under the HUD.
  - The centre of the bell is where the eye rests on a jellyfish, which is why
    health — the thing she must always know — lives there.
- **The bell rim — active-pearl charge.** The glowing marginal band at the
  outer edge of the bell is her readiness gauge, a fuse of light drawn on her
  body. With no active pearl it is plain margin.
  - *Charging:* a light sweeps clockwise round the rim from the top of the
    screen (her slow turn is undone, so the top stays the top), filling the
    circle in proportion to the recharge, a bright head at its front; the unlit
    part is a dim track. Fast pearls race round; slow ones creep.
  - *Ready:* the full ring settles into a slow gold breathing pulse — the bell
    itself says *now*.
  - *On use:* the gold whips off the rim counter-clockwise in one snuffed-fuse
    flash (0.35 s), and the sweep begins again.
  - The rim is a continuous circle at the silhouette's edge: visible from any
    camera angle, drawn over the silhouette's dark edge, and far from the
    gonad rings.

| | Gonad rings (health) | Bell rim (charge) |
|---|---|---|
| Position | Centre of bell | Outer edge |
| Structure | Four discrete circles | One continuous ring |
| Channel | Opacity (lit / faded) | Motion (sweeping fill) |
| Tempo | Changes only on hit or heal | Always moving |

The only overlap is the magenta hurt flash, which washes the whole bell for a
moment — on purpose: being hurt is an interrupt and should override everything
for a fraction of a second.

### 2.6 Experience & skill points

Clementine grows through the run by what she sets right, not by what she frees
of the corrupted (`PlaneExperience.cs`, `PlaneRun`).
- **Experience** comes from three things only:
  - **Cleansing the ground**, in steps, never continuously: 10 every time the
    level's cleansed share reaches a new tenth (10%, 20%, …). It counts the
    highest mark reached, so ground that regrows and is cleansed again pays
    nothing twice.
  - **Freeing a fish** (a lesser murkling turned back): 6.
  - **Freeing a boss**: 120.
- **Levels:** from level 1 to 2 takes 240, and every level after it 1.35 times the
  one before (324, 437, 590, 797, 1076, …). Each level is one **skill point**. Her
  first level-up never comes on a run's first level: there her experience stops just
  short of it, and the rest of what she earned there is lost.
- **Skill points** go to one modifier of her choice, each point adding a fixed
  step (before any pearl's multiplier, so pearls scale it too): max HP +10
  (and the new HP comes filled), damage +6%, fire rate +5%, shot speed +6%,
  range +5%, shot size +6%, swim speed +4%, dash cooldown −5%, glow +8% (her
  light's reach). Experience, level, points and the spent points are saved
  with the run.
- **The level-up** never interrupts play. A level reached says so ("Level 3! A skill point waits in the pause menu"),
  and while a point waits her four gonads pulse, swelling and flaring gold, on her bell and on the HUD's bell. She spends
  it in the pause menu (§9) whenever she likes, in a fight too: the menu opens on its **Level up** tab while a point
  waits, listing every modifier: her value now (as the Stats tab shows it), what a point adds, and dots for the points it
  holds. She clicks one or picks it with a controller; the list and her stats follow at once, the focus staying on that
  row. With no point waiting the tab still shows the modifiers, greyed.
- **On the minimap** (§9): a thin gold ring outside the bezel fills with her
  experience; when it is full (a point waits) it pulses slowly and glows
  outward.

---

## 3. Camera & Presentation

- **Tilted top-down, ~55–65°** (`CameraRig.Tilt` 60°), perspective projection
  (a 50° lens at 37.2 m since 0.118.0, framing her plane as the old 35° at 55 m did, so the reef's layers draw
  apart by their parallax as she swims: tall flora, arches and reef walls slide over the floor below); keeps
  Below's "map feeling" without flatness.
- Gentle scroll smoothing; **no camera rotation** (north is always up; the
  minimap and world agree).
- **A shove leans the view** (0.239.0, `CameraRig.Lurch`): her recoil and a hit's knock (`PlaneWorld.Push`, noted in
  `PlaneBody.Pushed` each step) kick a critically damped spring (7/s) the way she went, by 4 × speed^0.6, at most
  1.2 m, scaled with her body. Off with camera shake or reduced motion.
- Screen-space dressing: plankton drifting *between camera and level* (parallax speed reference; `MarineSnow`,
  `marine_snow.gdshader`): tiny plain dots, one dull grey at every depth, with no glow, glitter or twinkle, sinking
  slowly and swaying. It moves aside as she passes, and her dash and Tide Pulse shove it outward. Also a faint refraction wobble, a vignette that deepens
  with depth, subtle chromatic aberration on hurt.
- **A slight fisheye** (`Fisheye`, `fisheye.gdshader`): over the finished 3D view (Clementine and her light included),
  under the HUD, the picture bends toward the screen's edges as through a dome port — barely in the middle, more toward
  the rim (quartic), its corners staying the corners. Aiming with the mouse and the HUD's markers over the world go
  through the same sums (`Fisheye.Source`, `Fisheye.Shown`).
- **Overhead occlusion rule: she is always seen.** Arch bodies, cave roofs,
  tunnel roofs and overhang ledges render on a **canopy layer** above the
  gameplay plane. Any canopy over Clementine, or between her and the camera (it looks
  down at a slant, so rock a few metres to the camera's side of her hides her too),
  **dissolves** (a quick noise-dithered fade, gone whole: no ghost of it is left over her) and stays
  gone while it does, restoring after: her line of sight to the camera is followed
  up through each canopy's height, and a canopy within 1 m of it (her bell and the
  strands under it) fades. One she only swims beside stays whole. Overlapping
  canopies all fade; a cave's roof, and a tunnel's, fade whole. It clears quickly (in about 0.13 s) and returns gently (about 0.3 s)
  (`LevelView.UpdateCanopy`). This is what makes the reef read as
  layered and physical rather than painted flat (§4.5, §11). What may pass over
  her is what really stands tall between her and the camera: the Kelp Forest's kelp (Stage 5) and
  a Blightroot's pole and head (CORRUPTION.md), drawn over her by one rule
  (`over_her.gdshaderinc`) — only those, only near her. While one
  does, a thin warm-white outline (the light of the line her hits draw round a
  corrupted creature) shows round her bell over everything, so she is never
  lost in it; it comes in quickly and lingers a moment after
  (`clementine_outline`, `KelpView.Covers`, `BlightView.Covers`; on the paper canvas the line is drawn just outside her
  bell's sprite, `canvas_bell_outline`, over the kelp).
- **Camera breaks (only two, ever):** boss-awakening dips (2 s low-angle swell
  toward the boss) and the **Tank transition** — the Crack sucks Clementine down
  through a vertical shaft in a short cutscene (the one time true verticality is
  shown), then the camera settles back to tilted top-down inside the tank.

---

## 4. The Level — one seeded square, generated from paths

### 4.0 The contract
- **The playable area rule: every level holds 2,700 m² of water she can reach,
  within 22% (2,100–3,300 m²)**, on every level of every depth. The 110×110 m
  square (1 m grid) is only its container. (Its places keep apart by the scaled rules of `PlaceRules`: 22 m from the
  start and the way down, 12 m apart, 13 m for rooms, 16 m between holes; a reef has at most three holes, a row of the
  dive at most three reefs.) Difficulty comes from content,
  menace and light — never from map size.
- The square is **ringed by an impassable reef wall** — cliffs and coral
  ramparts; the rim is scenery and collision, never a soft boundary.
- **A depth is 5 rows of a graph of reefs** (§8; docs/LIGHT-AND-GRAPH.md
  §6). **A level's ways out are its holes:** one for each reef below it it leads
  to (2–4), a blue hole each — on the depth's boss level the Crack in the boss
  arena is one, all of them opening when the boss is freed. Each hole's rim shows
  the kind of reef below it. She dives down one (§4.6), or perishes. No return to
  shallower levels within a run.
- **Something in every side chamber** (§4.9): each nave holds a place or a den
  to clear, so every detour pays.
- **Pacing contract (the master knobs):** rushing start→exit takes **~45–60
  s**; clearing every nave takes **~4–5 min**; a depth takes ~25 min.
  Every number in §4.5 exists to hit that, and the generation pipeline below is
  built around it.

### 4.1 Generation pipeline (one run seed; independent sub-stream per stage)

**The feel:** swimming through a cave of chambers and tunnels — but under
water. Heights are measured from the **swim level (0)**: Clementine floats on
it. Anything above 0 is an obstacle; anything at or below 0 is open water she
floats over, however deep the floor lies beneath.

**The feel has changed with the cave generator (docs/archive/CAVEGEN.md):** a level
is one organic cave in the manner of Watabou's Cave Generator — craggy
chambers joined by winding tunnels — rather than a labyrinth of canyons.

**Stage 0 — The plan.** A level's plan is rolled from the run seed before
anything is shaped (`LevelPlan`): whether its boss stands here, its
**template** (§4.8), which places it holds, and its Menace. Levels no longer share rock with the level above or
below (the old stamps are gone): she lands in the start chamber of a cave of
its own.

**Stage 1 — The cave (`CaveLayout`).**
- **The main chain — the level is built on its route:** the start chamber
  (9–11 m across its radius; 16 m when she arrives from a boss arena) 38 m in
  from one side, then up to nine chambers (6–10 m), 16–22 m apart, zig-zagging
  toward the far side: each step bends 0.55–0.9 rad off the way to the goal,
  the other way from the last (four times in five), joined by main tunnels
  6–9 m wide (gentle Bézier curves); last the way down's chamber, 38 m in from
  the far side. Start and way down lie ≥ 56 m apart in a straight line. The
  square's water she never reaches becomes mountains.
- **The special rooms** (shop, secret, clam room, curse den) are laid next,
  while the rock is whole: each a dead-end branch off the chain, its chamber
  left as rock with rock kept round it (6 m; 9 m for the curse den's
  tunnel), its tunnel — the room's spur —
  stopping at the room's mouth, 14–21 m out. Stage 4 hollows the cave out
  behind it.
- **Shortcuts** are bored once the rock stands: the passes of Stage 4, tunnels
  through the rock. The way down still lies **≥ 55 m along the water**,
  shortcuts taken (the route itself runs ~70–80 m).
- **Side chambers stay round the route, as quick detours:** chambers (5–9 m),
  11–16 m out, their middles within 24 m of the route; two in three straight
  off a route chamber, the rest off one of those (never deeper than two), on
  side tunnels 5–7 m wide. A quarter of them close a loop back into the cave
  with a second tunnel (4.5–6 m), the route's chambers first, so a loop is a
  way on too. They keep 3 m of rock from every other chamber and tunnel. They grow until the water covers the area rule (first
  by estimate, then measured, never past its top); where branches no longer
  fit, the chambers swell instead.
- **Rasterised craggy:** the chambers as blobs whose radius wavers (four low
  harmonics), the tunnels as tubes whose width breathes along them, all
  roughened by two octaves of noise (±2 m), the tunnels' middles always kept
  open; two majority-vote passes smooth it, and only water joined to the
  start is kept.
- **The places** keep apart (`CaveLayout.Spacing` and the rest): ≥ 17 m apart
  (rooms ≥ 20 m), ≥ 30 m from the way down and ≥ 30 m from the start; exactly
  one sits "early", 30–38 m from the start — the shop if the level has one (usually;
  to teach the economy), else a clam room, else another place. Open places
  (the shell cache) take a chamber or a tunnel wide enough, a nave
  first (§4.9); the
  shell cache keeps to the middle of the way (30–70% along start → way down),
  off the main tunnels, and never sits early.

  | Place | Level 1 of a depth | Level 2+ |
  |---|---|---|
  | Clam room | always 1 | at most 2 per depth: a 2nd at 50%, on one level from 2 to the boss level |
  | Secret room | 40% | 40% |
  | Curse den | 30% | 30% |
  | Shop | never | 45% |
  | Shell cache | never | 60% |
  | Boss arena | — | level 4 at 50%, else level 5 |

  At most **5** places besides the start and the exit (the boss arena counts);
  over the cap they are dropped in the order curse den, secret,
  shell cache (clam rooms stay). The tutorial (Depth 0, §8) sets its places
  rather than rolling them.
- **The way down:** on most levels a **blue hole**: its whole 10.5 m chamber
  sinks, the floor sloping down from every wall round it (the further from the
  rock, the deeper, so the hollow follows the chamber's own craggy outline, not
  a circle; its tunnels ease into the slope) to just over the level below's
  seabed in its middle, where the chamber is widest. She can dive only there,
  within 3 m of the middle; on the depth's boss level the **boss arena**, a round level
  chamber ~34 m across with **the Crack** across its middle, a fissure
  14–18 m long. Nothing on the screen points the way: the hole rims and their emblems show it.
- The cave's records: its tunnels are the level's corridors (main, side, and
  each room's spur), its chambers the plazas.

**Stage 2 — The rock.**
- Open water lies on the seabed at level −1 to −1.6 (the boss arena level at
  −1); the rock climbs from the water's edge (0.4 m, then 1.6 m a metre) to a
  top 4–14 m high, taken from the reef prototype's terrain
  (`reef_generator.html`, reproduced exactly for the seed text). The terrain is
  read through a **domain warp** (a second, low-frequency noise moving each
  sample ±3–6 m, rolled per level), so wall outlines wander like real reef
  edges. The impassable rim rises out of it.
- **The walls are layered** (`WallStrata`): each level's rock rises in 2–4
  strata. Every boundary is a ledge height (the first 2.6–4.2 m up, the rest
  spread to 9–11 m) drifting ±0.9 m with a slow noise. At each boundary the
  rock pauses: the next stretch of its rise (2.4 m with two layers, 1.8 m with
  three, 1.4 m with four) is laid flat into a ledge, each corner eased over
  ±0.4 m, and then it climbs on. On a face that is a bench between two cliffs;
  over rolling tops, a plateau at the ledge's height. Each stratum above the
  first finds its edge by testing the rock at its own shift of the warp (moving
  it by at most ±0.8 m of height), so every stratum's edge is differently
  irregular.
- **Most walls slope** (`SoftenSlopes`): the rock above the swim level is held
  under the strata's profile rising from the water's edge. The lowest stratum is
  a cliff of 50–60°, its steepness varying slowly over the level; each layer
  above leans back to 0.55–0.75 (rolled per level) of the one below, as a real
  reef's profile does. A share of the walls, 8–25% rolled per level, stays
  sheer. Only rock above the swim level is lowered, so the water she swims stays
  the same. The rock under and beside a roof (arches, caves, overhangs) keeps
  its height.
- **Hard rule: nothing above 0 on a tunnel's middle** — floors are flattened
  to −1.2; the rift's arena and the shaft alone lie deeper.
- **The shaft is the only deep water:** in the exit's floor the floor gives way
  to the next level's seabed, **9 m under the swim level** (the next level's
  swim plane lies 8 m below this one), over a rounded lip. No trenches.

**Stage 4 — Arches, caves, passes:**
- **Arches ×2–5 (where flanks allow, at most 6; none near the start or the way down):** pairs of footings
  flanking a main or side tunnel (the first ground at least 5 m high, else 4, 3 or 2.5 m), 15 m or more apart along
  the water, get arch spans (10–24 m) across the path. Swimming under one triggers the canopy fade (§3). Where
  no flank stands high enough, a pair of short rock ridges is raised either
  side of a corridor to carry one. Drawn (`LevelView.ArchMesh`), an arch is a slab of the reef's own rock in the
  reef's skin: its top runs level with the rock at its footings (a 0.3 m crown over the span), so the walls' tops
  carry straight across it; it is 1.5 m thick over the span and nearly twice that at its feet, flat on top with
  rounded shoulders and rounded beneath, its ends diving into the walls. Over the corridor its underside is never
  lower than 1.6 m above her plane.
- **Caves:** small dead-end pockets (×1–2) and larger multi-chamber caves
  (×1–2) carved into ridge flanks; mouths face a corridor or open water;
  ≥ 25 m apart. Cave interiors host the special rooms (§4.2); where the ridge
  behind is too thin for more chambers, a room settles for a single pocket.
- A cave is hollowed out *inside* a mountain: where the rock over it is too
  low, a peak (8–11 m) rises first as a cosine dome
  and kept off the spur to its mouth. The mountain's surface is kept as the
  cave's roof and drawn as intact rock until Clementine swims inside (canopy
  fade); the chambers beneath have a floor 3.5 m under the swim level — the
  only flat ground in a level. Drawn (`LevelView.LidSurface`), the roof is the mountain as recorded, raised wherever
  the rock round it stands higher (a surface spanned smoothly between the heights at its edge), so it never sinks into
  a basin that shows a hollow under it. The roof casts no sun shadow of its own (a single sheet over the hollow, it
  would shade itself into a dark pit that gives the chamber away); a copy of it 6 m under it, seen only by the sun,
  keeps the chamber in shade. Its way in stays open: no roof over the passage past the chamber's rim (a shop's runs on
  to its doorway: see the shop under §12.2's shells). **A secret cave stays hidden until its wall opens:** its roof runs on over its way in to
  the middle of its sealed wall (as wide as the passage and 4 m more each side), meeting the wall's top, so the whole
  of it reads as solid reef; it never fades and, with its wall, is never carved away round her (`LevelView`'s
  kept-whole materials). As its wall slides down, the roof over its way in goes with it: the passage lies open, plain to
  see, up to the chamber's roof, as any cave's, and that roof fades and carves as they do.
- **Passes — the shortcuts, every one a tunnel (2–4 sought, about one a level
  where the rock is thick enough):** tunnels (3–5 m) worn through the rock
  between two parts of the cave 10–36 m apart as the fish swims — tunnels and
  chambers' rims — where the way round by water is at least 1.6 times as long,
  their middles 15 m or more apart. Their middle stretch runs through rock: rock
  under the line at least 2 m high (its saddle 2.5 m or more), and either side of
  it past what is bored, clear of the caves and the places. They are bored as
  water wears rock: a gentle curve, the width breathing (±25%), the walls rough,
  the floor that of the passes (2.5 m under the swim level). **Their roof** is
  laid once the walls are final: over each metre of the tunnel's water, the rock
  on either side carried across (its height a little out from the walls, met
  where the water meets the rock, with a gentle arch between, never under 3 m),
  as wide as the tunnel was bored and a metre over; wider water (a chamber, a
  lake) is open to the sky — its mouths. The mouths are worn back from the open
  water (1 m, 2.5 m more in the middle so the mouth is an arch, and up to 3 m
  more, wavering along its edge), scraps of roof are dropped, and the slopes
  under a roof are never softened away. A pass that ends up with no roof over
  its middle is filled back in: **no shortcut is an open channel**. The roof is
  drawn as the rock it is and fades whole as a canopy (§3).

**Stage 5 — Reef & decoration from the map:**
- **The Kelp Forest's groves** (0.385.0; `KelpForest.Grow`, drawn and moved by `KelpView`): wherever a level's biome is
  the Kelp Forest, strands stand 1.4 m apart in groves (two octaves of noise over the sea, 21 m across, about half the
  forest) with clearings between. Each is rooted on the rock under its column as deep as it reaches (at most 54.5 m),
  rises 14 m over the forest's highest open plane (or to the rock over it) and stops short of the plane of the first
  level under the forest, so a level over a forest sees its tips below and a level under one sees none of it. Seen
  from above each strand is a ribbon from its tip to out of sight, narrowing with depth by the reef's parallax; the
  part under her plane draws with the reef (`canvas_kelp_under`, fading out by 18 m), the part over her over the actors
  (`canvas_kelp_over`, fading 5–10 m over her). Near her (14 m) the strands sway as verlet chains (32 nodes) that she,
  the Murklings, mobs and fish push aside; far ones only sway. A blade over her rings her bell (§ the outline above).
  Cosmetic: the sim never reads it (blocking dash or the beam is a later step).
- **Kelp beds** (`LevelMap.Kelp`; drawn and moved by `KelpView`; not built since 0.233.0, for the frame rate): 2–4 a level
  (5–7 in the Kelp depth), each a blob 3–5.5 m across with a wavering edge, its
  strands rooted about 0.55 m apart on the open floor (thinning to the edge),
  each 3.2–4.6 m long, so standing they reach well past her plane: she swims
  among them, some pass over her, and they hide what swims in them. On open
  water, off the start, the way down and the places, 10 m apart. The sim never
  reads them (they neither block nor slow). Every strand is a thick blade — a
  thin stipe, widest two thirds up, a rounded tip, ruffled margins, a pale
  midrib — on a verlet chain of 10 points: buoyant (the tip most), held to its
  length, too stiff to fold on itself, dragged by the water round it, pushed
  aside by bodies swimming through it, kept out of the floor. The water is the
  reef's slow swell (a steady drift the beds lean into, swelling along and
  across it, each strand out of step and more at its tip, so it wobbles), what
  every swimmer stirs (she, the creatures, the fish, her shots: they drag the
  water along behind them and push it out to their sides, the faster the
  wider), her swells (a push out from where she set off, turned or dashed) and
  the currents passing over it (§4.7). Only beds within 24 m of her move.
- **The seabed is flat:** once the reef is raised, every floor deeper than
  **−1.2** is lifted to it, so no hollows or rolling
  floor draw the eye; only the walls' feet slope. The shaft and the rift's
  arena keep their depth. On it, sparse on purpose so play stays readable:
  seagrass meadows and lone sponge-like coral heads (bommies), nothing else.
- The reef wall where it breaks the swim level (0 < h < 6 m): flora zonation
  by height + noise — sea rods, fans broadside to the current, tube sponges.
- **Ledge lips** (rock at a stratum's height, nearly level, with a drop of a
  metre or more just beyond): fans and sea rods below 6 m, cliff and
  encrusting coral above, three in ten spots, so the reef looks grown along its
  ledges. A ledge overhang (canopy) juts from a ledge where the wall has one
  within 2 m of 5.5 m (at least 4.5 m up), else at 5.5 m.
- Steep ground (h ≥ 6 m): reef-rock cliffs, encrusting corals, ledge
  overhangs (canopy); peaks get crown gardens of fans and glowing anemones.
- The shaft: open water all the way down; nothing grows in it. Buried-coin X
  marks and sealed pockets in the seabed under the paths (§4.2).

**Mountains (after the checks):** once a level is valid, every stretch of open floor she can never swim to —
pockets sealed off by rock, or behind gaps too narrow for her, and the dead floor outside the reef walls — is raised
into rock (`Mountains.Fill`). It meets the walls round it at their own height, climbs from her plane at open water's
edge, and rises toward ridged peaks in its middle (0.9 m per metre in, up to 7 m over the rock round it, ridges up to
2.2 m), so the reef reads as one mountain range, not walls with flat holes between them. Open floor within 2 m of
water she can reach stays open (the walls' foot), and secret rooms count as reachable (their seal opens).
Running after the checks, it never changes what she can reach.

**Stage 6 — Mob spawn rules:**
- **Dens:** caves and ridge pockets hold themed groups from the depth pool
  (inherited den system).
- **Ambush:** burrowers/clingers seeded 8–12 m off corridor edges, biased to
  plazas and arch landings — where players naturally slow down.
- **Patrols:** 1–2 swimmer packs per level loop along corridor segments
  between intersections; the paths feel watched.
- **Guardians:** POI guards scale with reward — shop lightly guarded,
  treasure medium, shell cache heavy, secrets trap-heavy (mimics).
- **Light bias:** ambient spawns avoid landmark-light radii (beacons are
  breathing room) — except curse dens.
- **Budget:** creature count follows the menace budget (×1.0→1.8 over the
  depths, and on with every loop; §6.2); dormant beyond notice range;
  champions by depth (all inherited).

### 4.2 Special places (caves, inherited from DESIGN-3D §6.4)
- Clam room, **Barnaby's shop** (safe water, inherited §24), curse den,
  **secret cave** (sealed, see below), Mermaid's Grotto portal after bosses.
- **Sealed walls** (`WeakRock`, `PlaneSeals.cs`, `SealView`, `seal_emblem.gdshader`): a stretch of reef wall across a
  passage, a slab 3.2 m either side of its middle along the passage and across all of it, its faces ragged. It is the
  wall itself: the generator raises the walls once more as if that slab of passage were rock and lays only what that
  adds on the finished terrain (`LevelMap.Sealed`), so it is as steep and terraced as the walls round it and meets them
  without a seam; drawn in the reef's own ground. Nothing else tells it apart but **its carving**, on the face it is met
  from — cut into the wall's own surface (laid out as seen from above, so the steep face does not squash it, and only
  on the rock, never on the seabed at its foot), part of the wall, so it goes wherever the wall goes:
  - **an X**, faint (a shallow shade in the stone, easy to miss), on a **secret room's way in** and on **side tunnels**
    a level's template seals (its `pathSeals` rule);
  - **a sword**, on **every way into the boss's arena** (each opening in its rim found by rays out from its middle, a
    wall across it from the rock on one side to the rock on the other), its crimson smouldering faintly in the groove.
    On a reef it takes her light whatever the leaks (they hold only its other holes); a great cave's takes none till
    its leak is sealed (`SealRefused`): her shots knock dully on it. No leak lies behind it.
  Each of her shots that strikes the wall within 2.2 m of its carving fills it with her light (a sixth of an X, an
  eighth of the sword; damage does not matter, a merged or bouncing bubble counts once), from its heart outward (the
  X's crossing, the sword's guard), with a flash and a chime rising as it fills. **The hits must come one after
  another:** 1.4 s after the last, the light drains, a hit's worth every 0.3 s. Filled, **the wall slides down into the
  sand** over 2.2 s: a jolt as it gives, a moment's strain, then down, slow to start, easing as it beds in, shuddering
  as it grinds; the carving sinks and glows out with it; silt is pushed up and rolls out all along its feet where it
  meets the seabed, chips of rock are flicked out, and the screen shakes as long as it goes. The way is open. **A long
  wall** (over 4.7 m either side of its middle) opens only **a gate** in its middle, 3.2 m either side, its sides
  ragged; the rest of it stays standing, as wall and to her, the terrain it leaves raised the same seamless way
  (`LevelMap.SealedOpen`). Until a
  secret's wall is opened the minimap and the Tab map draw the whole secret cave (its chamber, its way in and the wall)
  as wall, so the charts give it away no more than the reef does.
  - **A barred boss arena** (its boss's `Blockade`, §6.4): as the battle begins, every sword wall into the arena is
    shut for the fight. One she opened **rises back up out of the sand behind her** — the slide played backwards: up
    from under the sand slow to start, steady, easing into place with a last jolt, silt pushed up along its feet and
    the screen shaking as long as it goes — whole again, gate and all; whatever stood in it is pushed out to the
    nearer side. Each carries **the sword on its inner face** too, seen from inside the arena, burning crimson while
    the fight holds it shut; none can be lit meanwhile. Once the boss is freed, the walls it raised **slide back down
    by themselves** (as an opened wall does, both carvings sinking with it); the ones she never opened can be lit again.
- **Curse den** (`PlaneCurse.cs`, `CurseDarkness`, `CurseDenView`): a long, narrow, winding **dead-end tunnel** bored
  into the ridge behind its spur, 16–32 m long (about 2.8 m wide, in bending legs of 5–10 m), ending in a small end
  chamber. Black fog seeps out of its mouth into the canyon: the sign of what is inside.
  - **Going in is safe:** no dark, no curse, all the way to the end.
  - **The walls in front are cut away** (the cutout, §12.2's rule for walls): wherever the rock in front hides her in
    the tunnel, it is cut open round her, so a leg running across the screen never hides the way her light shows.
  - **The end always rewards her** (rolled per level): **20%** a **pearl** (from any pool), else the **shell fountain**,
    a small leak of rock with a pale glow in its throat, spouting a shell a second whenever the last one has been
    taken, for as long as she stays in the den's dark.
  - **Reaching the end springs the curse:** a hollow laugh with no one behind it echoes down the tunnel, and the dark
    closes over the whole way back. A dense black fog round her: only the water within about 1.35–3.9 m of Clementine
    stays readable — wide enough that both of the tunnel's walls show beside her — with a quarter of the dark still
    over her, and her own light is faded to about half, so she feels her way back along the walls. It is full past
    the tunnel's first 6 m, thinning over them toward the mouth. The minimap fades to black (its corruption bezel
    stays) and the fog of war learns nothing while it lasts. While it lies over the tunnel the curse corrupts her at
    a flat **1.5 HP a second**, like any drain (her dash and a Bubble Shield hold it off; it can take her). Getting
    straight back out costs about 15–25 HP; every second she stays for the fountain costs more.
  - **Out of it, the den is done:** the dark lifts slowly (about 1.5 s), with a soft bell. Going in again is safe
    and dark-free, and it gives nothing more (the fountain is dry; a pearl left behind still lies there).
  - No creatures live in it. Nothing teleports her.
- **Landmark light language** inherited: gold (clam rooms), green (shop),
  red (curse), violet (secret, **no beacon** — found, not advertised),
  the Crack in the next depth's own water colour; and white (the start), teal (the shell cache). In dark depths these lights are the level's signage —
  Below's campfire principle.
- **Sealed pockets** (2–4/level) and **buried coins** (4–7/level, scratched
  X marks) inherited (DESIGN-2D §26, DESIGN-3D §6.3) — bomb the floor, loot
  below.
- **Destructible reef** inherited: ink bombs dig craters through the floor
  into pockets; beams burn rock; plain bubbles never dig.

### 4.3 The floor
- The floor Clementine swims over is **solid seabed**: nothing of the levels
  below shows through it. The only view down is the shaft (§4.6), through
  which she sees the level below in plain water.
- **The reef is one colour at every height** (`topdown_post.gdshader`): it is all underwater, so rock over her plane and
  floor under it are seen through the same even water (`reef_water`, 3 m of it, in each depth's own water colour). Height
  is told by focus alone: what lies under her plane blurs gradually, gaining a little at first and its full blur by
  14 m down, and rock over it blurs too. Only what lies past 28 m under her plane, which is no reef of this level (the
  level below, down the shaft), sinks into the water.
- **Balance:** a plain shot is 10, about 45 a second if every shot lands.
  - **A volley shares her light** (`PlaneCombatTuning.VolleyPower`): the whole volley's power is its count to the power
    0.3 (2 shots ×1.23, 3 ×1.39, 5 ×1.62, 7 ×1.79), however many pearls gave the shots, so a spread is wider and surer,
    never several times stronger. Each shot carries its share.
  - **Vents and seals count light, not hits:** a shot adds its share of a plain shot's light, so a small shot is only
    part of a hit.
  - **The creatures keep up:** every corrupted creature's meter is its own × (1 + 1.2 × Menace), a boss's × (1 + 1.5 ×
    Menace), and all that hurts her is × (1 + 0.75 × Menace), but the curse den's dark. Menace is 0 at Depth 1, 1 at Depth 6.
- **Fish far below** (`DeepShoals`, `topdown_post.gdshader`), **off for now** (`DeepShoals.Enabled`): vague shadows of fish swim under her plane, on the title
  screen too: two great loners (5–8 m long, 11–16 m down), two middling ones (2–4 m) and two small schools (of 5 and 7,
  about 1 m each, 4–8 m down), all one soft shape, a long body bending as it swims and a fanned tail beating behind it,
  softer the deeper it is. Each keeps its own slow course round her and comes back from out of sight once it is 20 m off.
  They darken only what lies below her plane (by up to about 60% at their heart), never the rock over it, and only for the eye:
  nothing in the game knows of them.
- Depth is told by the light, the palette and the murk of each depth (§5.1),
  and by the dive itself.

### 4.4 Flow on a level (the open-floor pacing contract)
1. Arrive by diving in: she sinks down the shaft from the level above and
   settles at the start, among the same rock that ringed the hole (§4.6).
2. Orient by landmarks: cave beacons, the boss glow.
3. Engage den encounters (waking groups, inherited §19), raid caves, spend at
   the shop, hunt secrets.
4. Find the way down and dive: the blue hole, or on the boss level the arena →
   currents seal it (inherited) → boss → the Crack opens → rewards drop →
   **dive, or die trying.** The inherited Surface Bubble early-exit is **cut**:
   a level offers exactly two endings (§4.0). Progressive depth unlocks
   retained — the Crack stays sealed with a glowing "?" rune until the next
   depth is unlocked (inherited §5.1), and diving into a sealed Crack ends the
   run as a win.

### 4.5 Sizes & timing budget (the master knobs)

| Knob | Value | Why |
|---|---|---|
| Playable area | **2,700 m² of reachable water ±22%**, in a 110×110 m square | a 4–5-minute clear per level, five to a depth |
| View on screen | ~30×22 m | a corridor reads at a glance |
| Tunnels | main 6–9 m, side 4.5–7 m, craggy | rush speed; nothing blocks |
| Chambers | 5–10 m radius | natural fight arenas |
| Peaks | up to 14 m | occlude and cast shade, never block |
| The way down | blue hole: the exit chamber sloping to −8.2 m, dive within 3 m of its middle; the Crack 14–18 m, floor −9 m | the way down |
| Level drop | **8 m** swim plane to swim plane | a real dive that still reads through the fog (§4.6) |
| Arches | ×2–5 (at most 6), span 10–24 m | canopy-fade showcase |
| Passes | 3–5 m tunnels, roofed | the shortcuts |
| Boss arena | ~30 m disc | room for 2D bullet rings |
| Cruise speed | **6 m/s** (jet 1.8× for 0.38 s; dash 3.4×, 0.85 s cd) | brisk — dash crosses a corridor in ~0.4 s |
| Rush time | **~45–60 s** | ~65–90 m route + partial fights |
| Full clear | **~4–5 min** | ≤ 5 places + every nave's den + caves/shop/secrets |

Rush math: exit ≥ 55 m away by swimming (shortcuts taken) → 12–16 s pure swim at cruise (less
with jet bursts), plus partial fights and maybe one cave. A depth is 5
levels: ~4–5 min rushed, ~25 min explored.

### 4.6 The way down — holes and the dive
- **One way down per level:** a blue hole, or the Crack on the boss level
  (Stage 1). A blue hole is its sunken chamber's deep middle; the Crack a shaft
  in the arena floor. As she dives, the level opens there onto the level below,
  through plain water (nothing marks what lies there).
- **The level below lies 8 m down** (swim plane to swim plane), moved so its
  start sits right under the hole. Map coordinates need not match, and the rock
  does not either (the old shared stamps are dropped): she lands in the start
  chamber of the level's own cave. Under the hole the level below has a floor
  (its hole is ≥ 55 m from its start, never in view down the shaft), so she can
  never cross two levels at once.
- **Each level depends only on seeds** (the run seed and its id): any level
  can be generated on its own. Two levels live at once — the
  current one and the one below its hole. The one below is made off the main
  thread as soon as she arrives (on one thread, so the game keeps its frame
  rate), shown under the hole, and drawn only within a 14 m ring through
  the shaft; the level she leaves is freed when she has dived. Continue
  regenerates only the saved level and the one below.
- **No draw toward the way down (0.281.0).** The water does not carry her or anything else to the nearest funnel
  (the exit current and its shimmer are removed); the swirl over a shaft stays.
- **Local flow (0.232.0).** Wakes spread sideways and entrain water behind swimmers, and pressure waves carry it inward
  or outward. The refraction pass reads these same disturbances from the simulation. Bodies respond with drag that
  depends on size, and reef obstacles interrupt the flow.
- **The dive: Shift** over the shaft. Not in an active battle — while a
  creature that has noticed her is within 12 m or a boss battle runs, the prompt reads "Not while fighting"; the Crack opens
  only when the boss is freed ("The Crack is sealed").
- **The animation (1.6 s, input locked):** she gathers (a flare, a small rise);
  a hard stroke turns her head-first and she sinks the 8 m down the shaft in
  three pulses, tentacles streaming up, then rights herself and settles. The
  camera falls with her and pulls in (to about two-thirds of its distance at
  the middle of the dive), easing in and back out so it is still at the end;
  the level above opens like an iris from the hole outward — from nothing, to
  the shaft's width as she gathers, then sweeping out — revealing the level
  below inside the same ring; the depth focus and the sea surface sink
  with her; through the Crack, the next depth's look blends
  in. The level's life stays behind: its creatures, pickups, shots, damage
  numbers and currents (and Queen Clam) fade out as the iris's dissolving edge
  passes over them, the rest with the descent, casting no shadow once fading;
  the Crack's water, light and rising bubbles fade as she sinks through it.
  The minimap zooms in on her and fades to dark over the first 0.9 s; once she
  is down, the new level's map fades in over 0.8 s, settling from a little
  closer. Nothing is switched off in one frame. If the level below is not made yet,
  she holds at the lip of the shaft until it is.
- **Arrival — seamless, no cut:** the level below becomes the level and the
  whole world moves back to the origin in one frame — camera, marine snow, her
  bell and tentacles, her glow on the floor and her halo in the water, all
  moved and drawn at their new places in that same frame — so nothing on screen
  moves. Each level draws its patterns (sand, rock, caustics, flora sway, god
  rays, the specks' glitter) from a fixed absolute origin,
  and its sunlight from its true height under the sea surface (which sank with
  her), so they do not move either (`level_frame.gdshaderinc`). The run
  autosaves.

---

### 4.8 Level templates — what a level is about

Every level outside the tutorial rolls one **template** (`data/level_templates.json`, embedded in Core;
`LevelTemplates`, `LevelPlan.DepthTemplates`): a named recipe that gives the level a character instead of a little of
everything scattered. A template:
- **places:** requires some, allows others with a chance, forbids the rest; kinds it does not name keep the general
  roll;
- **layout:** shapes the cave, as multipliers on CaveLayout's chamber radii, tunnel widths and lengths, and loop
  chance (the cave still grows to its area);
- **cast:** says which corrupted kinds appear, how many (a range, plus so many per Menace) and where each stands, by
  anchor. Kinds it does not name keep their general rule. The anchors:
  - `place:<kind>`: 4–14 m from that place;
  - `path`: on the main chain from the start to the way down;
  - `tunnels`: in a tunnel, not a chamber;
  - `chambers`: in an open chamber;
  - `deadEnds`: in a branch chamber with one tunnel;
  - `walls`: by the rock;
  - `spread`: anywhere.

  A kind's anchors are used in turn, one per creature.
- **rules**, on top of the general ones:
  - `prime: <place>`: a murkling prime waits there from the start.
  - `guardians: <place>`: the nearest Blightroot's guardians bud round that place.
  - `budRate`, `budCap`: murkling budding faster or slower, its cap higher.
  - `ink`: more corruption.
  - `springs`: so many light springs.
  - `fish`: more reef fish.
  - `wardenFor`: Inkwardens stand by that kind.
  - `quiet`: no Blotter is born.

**Rolling.** A depth's templates are rolled together from their own stream, so any level's is known on its own:
- Each level draws by weight among the templates that fit its shown depth and its slot: the first level, a middle
  one, the one before the boss, or the boss's.
- Never the same template as the level before (but for the default, the fallback).
- No more of one than its `maxPerDepth`.
- At least three different ones in a depth.

**The general rules win:**
- The validator.
- The 5-place cap: a template's optional places go before its required ones.
- A depth's first level has a clam room and no shop or shell cache.
- At most two clam rooms per depth: a template that requires one takes the depth's second, and none takes a level
  that must hold one if it forbids it.
- The creature kinds' depth gates.
- Menace scaling.

**The templates:**

| Template | Slots, depths | Places | Cast | Rules |
|---|---|---|---|---|
| The Hoard | first, middle; 1–6 | clam room, secret, curse den required; cache 30%; no shop | 2 Blightroots by the clam room and the secret; 1–2 Inkwardens by the clam room | a prime by the clam room, which the guardians bud round; cap +2 |
| The Long Haul | middle, before boss; 2–6 | shop required; cache 40%, secret 20%; no curse den | 2–3 Thumpsquirts in the tunnels, 2–3 Blotters on the path, 1 Blightroot in a dead end | small chambers (×0.6), narrow long tunnels (×0.8, ×1.4), no loops; budding ×0.6 |
| The Open Grotto | first, middle; 3–6 | cache 60%, secret 30% | 2–3 (+1 per Menace) Lashjaws in the walls, 2–3 Blightroots and 0–1 Blotter in the chambers | wide chambers (×1.4), loops ×1.5 |
| The Ink Fields | middle; 1–6 | cache 50%, curse den 30%, shop 30%, secret 20% | 4–5 Blightroots, 3–4 Blotters, 0–1 Inkwarden | ink +0.15; 2 light springs |
| The Warden Garden | middle, before boss; 2–6 | secret 50%, cache 40% | 3–4 Inkwardens, 2 Thumpsquirts, 2 Blightroots in the chambers | the wardens stand by the Thumpsquirts |
| The Cache Run | middle; 3–6 | a cache required; secret 30%; no shop or curse den | 1–2 Lashjaws, 1–2 Blightroots on the path | tunnels ×0.9 |
| The Quiet Reach | middle, before boss (×4); 1–6; once a depth | shop required; clam room 30%, cache 50%; no curse den | 1 Blightroot in a dead end | quiet; 1 light spring; fish ×2; budding ×0.5 |
| The Approach | boss; 1–6 | shop 50%, cache 30%; nothing else | 1–2 Blightroots and 0–1 Blotter on the path | quiet (not reached in the crossover since the open levels' boss arenas, GAME.md §5: its level is an open level; `--dbg-closed` only) |
| Default | every slot | the general rolls | the general rules | — |

Kinds a template names as absent are absent; the others outside its cast keep their general rules. Its name shows
as the level's title when she arrives (§9; the default has none).

### 4.9 Naves — something in every side chamber

Every chamber off the main route (a side branch or a dead end; `LevelMap.Naves`) holds something, so clearing it
pays (the main route's chambers are the way through):
- **A place** in it or opening off it: an open place (the shell cache) whose clearing lies in it (open
  places take a nave first), or a room whose tunnel leaves from it (the rooms — shop, clam room, secret, curse den —
  are themselves dead-end chambers of their own). One place to a nave.
- **Else a den** (`PlaneDens.cs`, docs/CORRUPTION.md), a knot of the corruption:
  - Its ground lies thick with ink (0.8) out past its rim.
  - 1 murkling, plus 1 per Menace, waits in it, drifting back home while she is away.
  - Most dens have a heart (rolled 40% / 30% / 30%): a Blightroot (never near a safe place), a Thumpsquirt (from
    Depth 2), or an Inkwarden warding the murklings (from Depth 2).
  - A heart never comes from a kind the level's template leaves out, nor past the most of it the template casts or
    the kind's own limit (else the den holds murklings only).
  - A small nave (under 6 m) and a quiet level's naves hold a single murkling.
  - A nave in the boss arena or in a safe place's clean water (round the start, a shop or a clam room) holds no den.
- **Its battle over:** once every creature of the den is freed and no murkling is left in the nave, an unseen
  cleansing wave runs out from its middle over the whole nave (out to 3 m past its rim, 14 m/s), the corruption going
  up in magic particles as it passes, and it pays out: 4 shells, plus 2 per Menace, give or take one, and a
  light orb 40% of the time. Gold light washes out over the nave and rises off it, with a bell.

### 4.7 The reef director — the world acts without her
A level is not a stage that waits for the actor. A seeded **reef director**
(`ReefDirector`, Core/Plane) fires world events on its own timers, whether
Clementine is near or not. At level build it draws a schedule from the run's
`events/{cycle}/{depth}/{level}` stream into a priority queue of (time, event),
20 minutes ahead; the sim pops events as the level's clock reaches them.
Deterministic and cheap: the same level always schedules the same events.

- **Bubble geysers** (`PlaneGeysers.cs`, `GeyserView`) are **off in the game** (`PlaneOptions.Geysers`, on only in
  their own tests): no vents are placed and none spray. As built, each level has 2–4 small vents in the seabed (on open floor,
  18 m from the start, clear of the way down, the places and the light spring, 14 m apart), seeded. Each sprays on its
  own clock (from its own `geysers` stream): the first spray 6–25 s into the
  level, each next 14–35 s after the vent's last. A fixed ring warns for **1.5 s** before the spray and
  spreads over the floor as the push begins. The spray lasts **5–10 s**.
  - **The push:** while it sprays, the water within 5 m is pushed straight out from the vent like a wave — 4 m/s at
    the vent, plus a burst of 10 m/s at the start that dies away (to a third in half a second), fading to nothing at
    the edge — so it moves her, the creatures, the fish, her shots, shells and
    loose pearls alike, and may topple a pot. A deep bubbling pop marks it, with a jolt when she is near.

**The currents** (`PlaneCurrents.cs`, `CurrentView`) are the level's own water, not events; none is on a timer.

- **A reef has no current of its own:** sealing its leaks wakes none (the main current that once carried her to the way
  down is gone).
- **A leak cave's way out** is held by a current pouring in through it while its leak is open (docs/DIVE.md §6), when a
  cave keeps her in.
- **A secret labyrinth's way home** (docs/DIVE.md §6.1): once its reward is taken, a current runs from its heart down the
  middle of its passages, out through its way out, at 8 m/s in a band 1.8 m either side: it carries her home without a
  stroke. It pulls toward a point 1.2 m ahead of how far she has come along its middle line (`PlaneCurrent.Middle`, kept
  as far off the rock as the maze allows), so it steers her round every turn; pressed against a nub of rock, it turns its
  push aside for a quarter of a second so she slides round it.
- **What it carries:** Clementine (sliding along rock), every shot and ink clouds. The creatures live in this water and
  hold their ground in it, and shells, hearts and pearls stay where they lie: a current that never stops would sweep
  them all to the way down.
- **Seen** as the moving water shimmering like the air over a hot road seen from afar, with no
  colour and no change to the water's brightness: `CurrentView` bakes the level's currents into a map over her plane and
  the post pass bends the finished picture by it, so one soft band lies along the course, spilling 5 m past the channel
  (only seen there, not felt, and fainter), eddies rolling down it with the flow and boiling as they go, fine shivers
  riding slow swirls, patchy, with no lines or edges, fading out at its sides and ends. Kelp leans with it.

## 5. Lighting & Atmosphere — the core pillar

The Below principle: **small warm pools of light in overwhelming dark**, except
our "campfires" are bioluminescent and the dark is the ocean itself.

**Her glow lands on the floor.** In daylight bioluminescence does not read as
brightness; it reads as a warm tint on nearby surfaces and as shadow contrast.
So whatever lies below Clementine carries two marks, from the first minute:
- a broad **warm pool** (about 3 m; ×√glow, so Lantern Pearl widens it),
  tinting the floor toward her tangerine — a hue, not a glare, so it shows on
  pale sand too and the reef itself advertises her;
- a small soft **contact shadow** straight under the bell (about 1.2× its
  radius), the dark anchor her bright body needs to pop.

Both are laid on in the water pass (`topdown_post.gdshader`, from the
`her_glow` globals that BellView sets each frame) after the floor's haze and
blur, so neither is washed out; only on what lies below her (never rock over
her head) and only where her light reaches (§5.3), fading as the gap below her
grows and as she turns head-down into a dive. She is drawn after that pass, so
the shadow never darkens her. Her light itself is a real, shadowed light and
glows in the water round her (§5.3).

### 5.1 Per-depth light budget (drives palette, mood, and difficulty readability)

| Depth | Ambient | God rays | Player glow radius | Primary scenery light |
|---|---|---|---|---|
| 0 Shallows | High — sunlit turquoise | Strong, broad | Small (supplemental) | Sun + caustics |
| 1 Kelp | Dappled green | Broken by canopy | Small | Light shafts |
| 2 Galleon | Amber, dusty | Only through wreck holes | Medium | Lanternfish, loot glints |
| 3 Carnival | Neon but flickering | None — "stage lights" | Medium | Corrupted neon, bounce pads |
| 4 Trench | Dim cold blue, about as light as the Carnival | None | **Large — she is the lantern** | Bioluminescent flora specks |
| 5 Abyss | Dim indigo, the darkest — a shade darker than the Carnival | None | **Large, bloom-heavy** | Neon outlines + distant glowing eyes |
| 6 Tank | Flat fluorescent LED | None — *wrong* | Irrelevant — everything is lit | Harsh, shadowless, artificial |

The darkest depth is only a little darker than the Coral Carnival: the descent darkens, but every level stays
readable (`ReefLook`: the Trench's sun 0.32 and ambient 0.44, the Abyss's 0.26 and 0.4, against the Carnival's 0.35
and 0.45; their look's Menace at most 0.6).

- A depth's look Menace (0 in the Shallows, at most 0.6) drives fog density, saturation falloff, the shade under
  overhead rock and how far the player glow carries (inherited "glow items feel precious" presentation rule). It is
  the look's own; the difficulty's Menace (§6.2) rises on regardless.
- **Volumetric god rays** rake the floor at the sun's angle in lit depths;
  inherited raymarch water pass, re-aimed: rays now cross the view instead of
  the lens. Caustics play over upward faces and fade with depth (inherited).
- **Fog is also a fairness tool:** creature shots glow in their own color with
  short trails; telegraphs add rim-light flares — readability never drowns in
  mood (inherited §7.2 philosophy).

### 5.2 Living water (cosmetic, inherited §11.4 rules)
Low-res 2D velocity field on the plane; drives bubbles, marine snow, kelp/fan
sway, ink clouds, the currents' shimmer. Bosses and dashes inject swirls. Cosmetic
stream only — never touches gameplay physics. Quality presets inherited.

### 5.3 Light transport (`light_field.gdshaderinc`, `HorizonMap`, `SunMap`)

Every light that matters reaches only where it can: the reef is a heightfield, so visibility is worked out on it
exactly and cheaply, and the water glows where light passes through it.

- **Her lantern** (BellView): a **bulb**: one smooth soft sphere of light from her bell's heart, all round her, with no
  streaks and no filaments, its soft shadows from a light the size of her heart (her own bell and strands cast none).
  It burns nothing: her shots' light does (docs/ADVENTURE.md §8). A faint short glow round the bell (3 m) keeps what swims right beside her from going black. Its strength follows the
  depth's **Lantern** (`ReefLook.Lantern`, §5.1): 1 in the Shallows, 1.1 Kelp, 1.35 Galleon, 1.5 Carnival, 1.85 Trench, 2
  Abyss, 0.6 Tank; it is 0.45 × Lantern^1.8 strong (`BellView.BulbEnergy`), reaches 9 m × √(Lantern × Lantern Pearl's glow; the pearl makes it no stronger)
  and falls off as a lamp's does, bright round her and dimming steadily with distance (`OmniAttenuation` 1.7 in the
  Shallows easing to 1.15 in the deepest dark, `BellView.Falloff`), never an even disc: a soft, picturesque pool of
  light, what lies farther or deeper darker, so the reef keeps its depth in it. Her glow in the water is even all round
  her and nothing cuts it, and the warm pool it leaves on the floor below is centred on her as the eye sees her, not
  straight under her.
- **Where her light reaches — the horizon map** (`HorizonMap.cs`): round her light, for 256 directions × 32 distances
  (out to its reach), the running steepest slope of the terrain (its height over the light ÷ the distance). A point is
  lit exactly when its own slope from the light clears that; one texture lookup (`her_vis`), soft at the edge. Close
  round her the map's first rows hold rock beyond the point itself, so the test fades in from one row's width to two
  (0.8 m plus 1/32 to 2/32 of her reach) and nearer than that her light simply reaches: no hard edge, so no ring of
  false shadow round her. Redone when she moves (a quarter of a millisecond).
- **The water she pushes** (`WaterSwells`, the post pass's swells): when she sets off from near still, turns
  sharply at speed (over about 57° from the way she was holding; long curves never count) or dashes, the water
  shifts for a moment — a small underwater ripple, no surface ripple: a ring of moving water at her plane spreading about 2.6 m from where she pushed off over 0.7 s, the picture under
  it wavering with eddies of denser water and shoved outward along its crest (a sharp leading edge, a softer wake),
  strongest behind her, the water a shade thicker where it passes. A dash pushes hardest (1), setting off less (0.5), a
  turn least (0.4). Heavy blows add even rings of their own (a Blightroot's head coming down; Tide Pulse's three
  waves, running out sharply to their reach; her light's hits and bangs). At most sixteen at once, one of hers every 0.28 s; off with reduced
  motion.
- **A flinch and a jolt on every hit** (`BlightView.Flinch`, `CameraRig.Shake`): a corrupted creature her light
  strikes contracts for a moment (by 10–30%, more for a harder hit) and rebounds past its size as it settles, within
  0.3 s; the screen shakes a little with each hit (more for a harder one, never much; off with the camera-shake
  setting).
- **A creature's hit flashes it** (0.117.0, `BlightView.Flash`, hit_flash.gdshader): a creature her light strikes is
  filled whole, flat and matte, with red (since 0.334.0; her light's colour before), fading over 0.2 s, at most once every 0.3 s (a
  beam held on it blinks). No magic particles and no flares come off a creature's hit (the steam stays); the hit burst
  below is the boss's alone.
- **The hit burst** (`CombatView.HitBurst`): wherever her light strikes the boss (a creature until 0.117.0), the
  light bounces back — magic particles (white and ecru stars and crosses) burst from the struck side of its outline,
  fanned wide, back toward her — and its corruption is shot through: violet brackets burst out of the far side, a
  narrower splatter carrying on the light's way, away from her, sinking as they slow. The way is the shot's own (from
  her to the creature for a hit without one, such as the surge's). How much of each scales with the share of the
  creature's whole health that one hit took (the boss's: its health): 6 of each for a graze, up to 40 for a hit that
  takes it all (6 + 34 × √share), thrown harder the bigger the share. No ink drops, no torn holes, and for now no
  flash on the struck creature (no hit outline, no white flash on a pufferling, no brightening of the boss), and no white flash where the shot lands: a burst of steam shows the hit (`CombatView.Steam`). A
  murkling's or a Blightroot's liquid body still dents where it struck (`BlightView.Struck`).
- **Her glow in the water**: the water her light passes through scatters it toward the eye, integrated along every
  pixel's view ray. For a point light that integral has a closed form, (I / h)·(θb − θa) with h the ray's closest
  approach and θ the angle seen from the light; 10 samples spaced evenly in that angle (equiangular sampling, jittered
  per pixel) carry equal weight, so the unshadowed glow is exact and only the shadows are sampled: walls, boulders and
  rises cut dark shafts into her glow. Forward-scattering (Henyey-Greenstein, g 0.25), stronger in murkier water. What
  she lights keeps its warmth: the water pass's red loss and its cool shadow grade ease off in proportion to how
  strongly her light falls on a point, and its veil over the deeps thins (by at most 45%), never clears, so what lies
  deeper still sinks into the water in her light. Where her light falls on the reef it lifts what is there in its own
  colour (multiplied, warmed, fading with her light's falloff), with only a trace laid over it, so it never reads as a
  bright haze or a mask.
- **Where the sun reaches — the sun map** (`SunMap.cs`, sunlight.gdshaderinc `sun_lit`): for every point of the sea
  surface, the height where its ray of sunlight first meets the reef (terrain, a cave's roof, an arch or overhang),
  cast once per level on a worker thread (a 200 × 200 map). The god rays are summed only where the sun reaches, so
  light falls in beams past the walls and through the holes in arches; creatures, flora and marine snow lose their
  caustics in the reef's shade. Off during the dive (the sea surface moves), back when the next level's map is ready.
- **Refraction**: her bell is a lens, gathering her light into bright caustic filaments that play over the floor below
  her (wider and softer the farther the floor). Her shots throw nothing on the floor below them: no spot, no shadow,
  only their own lamps' light. The sea surface's own caustics are §5.1's.
- **Glints**: wet rock and sand catch her light and the reef's other lights in soft specular glints.
- **The reef's other lights** cast shadows too: a clam room's inner light and
  the Crack's (dual-paraboloid, cheaper than hers). Her bubbles' small lights do not.
- **What throws a shadow** (from the sun and from every shadowed light): every solid body — all the creatures (murklings
  and their chunks, the Blightroot's pole, head and rootlets and its octopus arms, blotters, inkwardens, lashjaws,
  thumpsquirts, pufferlings, the reef fish, the bosses' pearl and crust, thrown ink), the reef's boulders, kelp, flora,
  vases and their shards, and the shells she collects. What is light or water casts none: her own bell and strands,
  glows, rings and halos, particles and trails, decals and the jellies' see-through
  bodies; nor do the copies drawn over her, so nothing is shadowed twice. Under the steep sun a creature's shadow
  lies close beneath it; round her lantern in the deep, shadows stretch away from her across the floor.
- **Cost** (RTX 3090, 1600×900): about 0.4 ms of GPU per frame over the old look, and a quarter of a millisecond of CPU
  for the horizon map. The **Light shadows** option (Settings) turns the light shadows off on weaker GPUs; her glow in
  the water still stops at the reef, since that comes from the horizon map, not the GPU's shadows.

---

## 6. Enemies & Bosses

### 6.1 Classes (2D-native, inherited DESIGN-2D §12.1)
- **Swimmers** — free 2D pursuit on the flow field.
- **Walkers** — floor-bound (crabs, clams, urchin beds).
- **Clingers** — stuck to reef walls/rocks, shoot in patterns.
- **Burrowers** — hide in sand, burst up under Clementine.

### 6.2 Menace (inherited wholesale — DESIGN-2D §5.3)
Same archetypes, same parameter ramp: aggression 40→100%, speed ×1.0→1.5,
projectile speed/count up, telegraph 0.8→0.35 s (never lower), tactics
none→flanking, champion 0→25%, budget ×1.0→1.8. **Visual menace** in 2D:
round eyes → glowing slit eyes, smile → teeth, smooth → jagged silhouette,
desaturation + rim light. A Depth-1 gumdrop is a Depth-6 toothy shadow.
**Menace** is 0 in the tutorial (Depth 0) and at Depth 1, 1 at Depth 6, and
keeps rising by the same step (0.2) through every loop (`LevelPlan.MenaceOf`); it
changes only on a dive through the Crack. In the sim (current pass, the corrupted pufferlings, capped at 3):
creatures ×(1 + 0.4·menace) per level, their speed ×(1 + 0.5·menace), their
needles ×(1 + 0.4·menace) faster, their cooldown ÷(1 + 0.6·menace), and the
telegraph up to 0.35 s shorter (never under 0.45 s); the spawn budget
×(1 + 0.8·menace).

### 6.3 Senses, aggro, fairness (inherited DESIGN-3D §7.2/§7.6)
Notice ranges halve while slow (<0.6 m/s), double for 2 s after shooting/dashing;
ink clouds hide completely; 0.6 s startle + call; leashing back to dens;
**no more than 3 attackers from off-screen** — enforced as "beyond the screen
edge" in top-down. The **clownfish ninja** spec carries over intact (headband
glow telegraph, decoy schoolmates, nest respawn) — it reads *better* top-down,
where hiding among identical fish is visual, not camera-based.

### 6.4 Bosses
- A depth's boss stands on its last level (level 4, or 5). Arenas: wide grottoes with the Crack across the floor —
  the level's only way down. The battle begins when she is wholly inside; **the arena stays open** — she may swim out
  mid-fight and back, and a boss that chases her (a creeper, `BossSpec.Chaser`) may follow her out, while the others
  keep to it; mobs, their shots and hers come and go across its rim. Nothing resets while she is out: the boss keeps
  its health and goes on with its fight. **Its author may bar it** (`BossSpec.Blockade`): then the sword walls into it
  close behind her for the fight and open once the boss is freed (§4.2). Queen Clam bars hers.
- Patterns translate from "rings, spheres, sweeping planes" to 2D: rings, fans,
  sweeping lines, rotating beams, spawning adds. Every boss keeps 2–3 phases,
  and **freed-not-killed** poofs.
- **No boss intro.** A boss is met in its arena alone: the battle begins as she comes in, and the boss rises or drops
  into it (no cut-in, no VS screen; creatures and bosses never wear cartoon faces).
- Roster inherited: Gus, Queen Clam, Kelpie, Sir Urchin, Rusty Admiral, Treasure
  Mimic, Ringmaster Octo, Jester Jellies, Mama Otter, Captain Sawtooth, Punchy,
  Mother Angler, Giant Squid, Siphonophore, Frilled Shark, Sea Spider, Hollow Maw.

### 6.5 The Hand — restaged for top-down
The FP staging ("look up through the surface") is replaced:

- The arena is the tank floor seen from above: neon gravel, plastic plants that
  **don't sway** (inherited uncanny rule), ornaments as cover that breaks.
- **The Hand enters as weather, not a sprite at first:** a slow-moving
  **shadow** glides across the gravel (telegraph), then the hand **descends
  from the top of the screen** — slap (radial shockwave), poke (fast jab with
  ripple ring telegraph), grab (closing circle — dash out), glass tap
  (expanding ring walls), fish-food flakes (sink, heal if touched, grab-bait),
  net sweep (curved wall), gravel vacuum (pull zone), phase-3 prop chaos
  (pencil lines, ice cubes that slide, castle tip-over as a crushing rectangle).
- Vulnerability inherited: glowing fingertips/wrist windows after whiffed
  attacks; "OW! It stings!" ending inherited, comic-panel epilogue inherited.
- The beat of the fight: Clementine is a bug on a countertop. Everything the
  hand does is huge, slow, and telegraphed by shadow.

---

## 7. Items, Loot & Economy

- **Pearls** (items): clam-resident, gradient + pattern identity inherited
  (DESIGN-3D §6.6); on touch, Clementine absorbs them (§2.4). Item system
  architecture inherited — data + modifiers + triggers + transform tags
  (DESIGN-2D §9.1); the full item list, pools, qualities, synergies and
  transformations inherited unmodified.
- **Clams** inherited (Tridacna shells, breathing seam-light giveaway); shop
  clams gilded; shop stock/pricing inherited.
- **Pickups**: sand dollars, hearts/half hearts, foam hearts, ink bombs, glow
  jellies, sea snacks (per-seed identities), treasure chests (burst open when
  shot), loose seabed pickups, creature drop table — all inherited.
- **Economy**: sand dollars only; shops, no keys (inherited §27), beggars
  post-v1.
- **Sea-pedia, stats, achievements, Tide Pool hub**: inherited meta shell.
  The hub's rescued-octopus NPCs become rescued **jellyfish of the bloom**,
  each restored to its family colour.

---

## 8. World Structure & Progression (inherited, restated)

- **7 depths** (Shallows → Kelp → Galleon → Carnival → Trench → Abyss → Tank),
  numbered from **Depth 0**: the Sunlit Shallows are Depth 0, the tutorial, and
  the run proper is Depths 1–6. Each real depth is **5 rows of reefs** (a graph,
  `DiveGraph`): rows 1–4 two to four reefs across, the boss alone on row 5. HUD
  `Depth x · Level y` (the row). After
  the Tank's boss **the run loops** endlessly: Depth 1 again (never the
  tutorial), with Menace still rising (the cycle shows in the HUD from the second
  pass). Menace rises only through the Crack (§6.2). (In code and saves a depth
  keeps its 1-based index, the tutorial `LevelPlan.Tutorial` = 1; only its name
  is one less, `LevelId.ShownDepth`.)
- **The tutorial (Depth 0, the Sunlit Shallows):** where new players learn the
  ropes, alone — the game says nothing to guide them (it has no hint messages
  anywhere). Two levels, set rather than rolled, holding every kind of place
  between them: level 1 a clam room, a secret and a shell cache;
  level 2 a shop, a curse den and the **open rift** — the arena round
  the Crack with no boss in it, the Crack standing open from the start and the
  arena not condensed. Menace 0. Diving the rift passes the tutorial (saved on
  the profile, `TutorialPassed`) and starts the run proper in Depth 1: the run's
  clock and totals start from zero and it counts as a run from there, but
  everything she gathered (pearls, shells, HP, the active pearl's charge) is
  still hers. Until she has passed it, every run starts in the tutorial; after
  that, runs start in Depth 1, unless the settings' **Start in the Shallows**
  (shown only once it is passed) asks for the tutorial again.
- **Progressive dives** inherited (§5.1 spirit adapted to open floors): early
  runs end at Depth 1; each first boss kill deepens the Crack's reach. Admiral's
  Chart / unlock table inherited.
- **The Crack**: a rift in the boss arena floor; boss guards it; on her freeing it
  opens, its water tinted the next depth's colour, with updraft bubbles + light (inherited §5.2).
  Diving into it (§4.6) leads to the next depth's first level, which starts on
  the arena's level floor.
- **Endings:** per level, exactly two — dive down the way out, or perish
  (§4.0; the old Surface Bubble early-exit is cut). True ending at The Hand
  (with the endless loop, when it ends a run is to be revisited); Debug Dive
  inherited (`DEBUG` seed, item picker, no unlocks).
- **Menace** (§5.3) and the **sadness curve** (fewer healthy creatures, more
  empty dens, quieter reef) are systemic and inherited unchanged.
- **Achievements unlock pearls** (`data/achievements.json`, `PlaneAchievements`;
  the design is docs/archive/ACHIEVEMENTS-PROPOSAL.md). A run starts with the **basic
  set**: every ported pearl without an `unlock` (DESIGN docs/PEARLS.md). Each of
  the five achievements unlocks one pearl, which clam rooms, shops and
  Queen Clam offer from the moment it is earned — the rest of that run included
  — and in every run after. Earned once per profile and saved at once; **a run
  on a custom seed never earns one** (unlocks already earned still apply).

  | Achievement | Earned when | Unlocks |
  |---|---|---|
  | **Big Bubble Energy** | one hit from a full bubble (15 merged: Bubble Coral) frees a foe that was at full health | Starfish Arm |
  | **Bubble Bath** | 10 or more bubbles in one volley (Triple Tentacle + Hammerhead + Plankton Swarm + Double Helix) | Mitosis |
  | **Shucked in Fifteen** | a boss freed within 15 s of landing | Giant Squid Eye |
  | **Untouchable** | she dives on from a level without having taken damage on it | Lucky Sea Glass |
  | **Hermit Hoarder** | 100 shells collected on one level | Pirate's Doubloon |

  The unlocked pearls on the plane: **Mitosis** — a bubble that pops on a foe,
  rock or a pot splits into two half-damage bubbles 40° either side of its way
  on (they fly 4 m and never split again; the foe it popped on is spared);
  **Giant Squid Eye** — 10% of hits deal ×3 (seeded); **Lucky Sea Glass** — +2
  luck: every freed foe leaves 2 more shells; **Pirate's Doubloon** — +15 shells
  when taken, and shell caches hold 50% more. **Plankton Swarm** (basic) adds
  two smaller, half-damage bubbles to every volley. A pearl newly unlocked wears
  a mint **NEW** chip the first time a clam room or shop offers it.

---

## 9. UI

- **HUD** (`HudView`, `MinimapView`, `CleanseMeter`): minimal, in three zones — top right where she is and how she
  is doing (the minimap, its bezel and experience ring, the cleanse bar under it), bottom left what she owns (the
  shell counter), and the top centre empty at rest, for what comes and goes. Health and the active pearl's charge are
  diegetic on the bell (§2.5: gonad rings and rim), bubble orbs under it; no numbers for any of them on the HUD. One
  text style throughout: light text with a soft dark outline, no boxes, readable on bright sand and in the deeps.
  Laid out on a 1080-line screen and scaled with the window, gently (its height's share to the 0.6 power: 0.9 at
  900 lines, 1.5 at 2160), so it keeps readable on a small window and does not grow huge on a big one.
  - **The level's title** shows for a moment as she arrives (0.4 s in, 2.6 s, 0.7 s out), top centre: what it is
    about large (its template's name, else the depth's on its first level, else "Level 3"), where it is small above
    it ("Depth 1 · Level 2"; a depth's first level names the depth too: "Sunlit Shallows · Depth 0 · Level 1").
  - **The run's clock** is off the HUD unless the **Run clock** setting is on (then small and faint at the top left);
    it shows in the pause menu's summary.
  - **The boss's bar** shows at the top centre while its fight runs (§12.2), its crust's pips inside its right end.
  - **Messages** drop in a short way to the top centre (under the title or the boss's bar when one shows).
- **The minimap's bezel is a quiet health bar**: four warm-gold segments just
  inside its rim, parted at north, east, south and west — one for each gonad
  ring — each as opaque as its quarter of her HP is full, over a faint track
  (subtle, but there). They empty clockwise from the top-left and the last one
  left pulses when she is critical, eased like the rings.
- **Achievement banner** (`AchievementBanner`, ACHIEVEMENTS-PROPOSAL §4): a
  ticket at the bottom centre, above the HUD and below the pause menu — the main
  card (a coral ACHIEVEMENT eyebrow with a mint diamond, the title, the
  achievement's line, on pearl white with a coral rim and confetti) joined by a
  perforated seam to a stub holding the pearl it unlocked, live in a white
  socket with pastel rays turning behind it, a mint NEW PEARL chip, its name,
  tagline and effects. A bubble rises and pops into it (a ring and sparkles);
  the card springs in, the eyebrow slides in unskewing, the title drops in
  letter by letter, the line fades up, the stub flips in and the pearl drops
  into its socket with a squash; it holds about 3.75 s while a timer line
  drains, then leaves in a puff of pastel smoke as the pearl rises out in a
  bubble and pops. A pop and a rising four-note chime on the way in, a whoosh
  and a small pop on the way out. Banners queue (300 ms apart; with three or
  more waiting each holds 3 s), run on game time (they wait while paused and
  under the death splash) and, with reduced motion, simply cross-fade.
- **Experience ring** (§2.6, `MinimapView.XpRing`): a thin ring just outside
  the minimap's bezel fills clockwise from 12 o'clock in gold over a dark track
  as she earns experience. Full (a skill point waiting), it pulses slowly and
  glows outward in soft gold rings. Her level sits on it in a small gold badge at
  about half past seven; there are no other numbers round the map.
- **The minimap** is 220 (of 1080) across, top right, ringed in her light's gold 2 px clear of the map (0.281.0). The place she enters is named on its lower rim for a moment
  (2.4 s, in the place's colour), then the name fades.
- **The cleanse bar** (`CleanseMeter`, docs/CORRUPTION.md) runs under the minimap, as wide as it: slim, gold over
  ink, its tipping points notched. No caption at rest; while it moves, "Reef 34%" shows beside it and fades 1.6 s
  after it settles. Inside a boss's arena a second bar under it, the arena's, captioned the same way.
- **Pause menu** (`PauseMenu`; Esc or Start): the sea slows to a stop under the ink overlay (GAME.md §8, 0.283.0: blur
  and dark flood in from the edges in 0.6 s, the HUD sharp over it, the level's name shown); the menu's contents fade in
  in the middle with no panel, on a soft radial shadow; closing, the overlay draws back (0.4 s) and play goes on (no
  drawer or camera close-in since 0.283.0). Its top gives
  the seed, where she is, her corruption and her pearls. Four tabs, changed with LB and RB (`MenuTabLeft`, `MenuTabRight`,
  rebindable) or the mouse: **Level up** (§2.6), **Stats**, **Pearls** (those she has absorbed, in their colours and
  engravings) and **Achievements** (earned ones with their line and the pearl they unlocked; unearned ones as a dark
  pearl silhouette, the title and how to earn it). It opens on Level up while a point waits, else on Stats. Under the
  tabs: resume, restart, save & quit. On a controller something always holds the focus (the first modifier
  on Level up with a point to spend, else Resume), the D-pad and left stick move it, A presses, B resumes, and the right
  stick scrolls the list.
- **Minimap**: circular, top-right, rotates so forward is up (inherited); fog of
  war; landmark icons (inherited §27); the map shows your floor only.
- **Tab map** (back in 0.322.0, after 0.231.0 had removed it): holding Tab / Select spreads the minimap's own map
  over the whole screen (0.323.0), the unseen left clear; the minimap carries no key hint under it. Places are
  TopoMap's badges (`PlaceEmblem`); found places out of the minimap's reach wait at its rim with an arrow their way.
- **Item captions**: name, tagline, one line per effect with numbers (inherited
  §29). No comic onomatopoeia (retired with the comic look); neon event
  language inherited (§11.3 glow events as light, not text).
- Accessibility: shake toggle, reduced-flash, reduced ambient motion,
  colorblind-safe shot outlines, FOV/mist options (inherited).

---

## 10. Audio

- Synth-style SFX + **positional audio as darkness telegraph** inherited
  (DESIGN-3D §7.2); in Trench/Abyss, sound *is* the off-screen warning system.
- SFX pitch lowers with depth (inherited presentation shift); muffled glass
  thumps from Depth 4+; filter-intake hum in the Tank.
- Music: post-v1 (inherited decision). The soundtrack is off for now (`MusicManager.SoundtrackOn`): no track is loaded or played, only the sound effects.
- **Heard through water** (`Sfx`): every game sound goes through the Sfx bus, whose low-pass filter takes the treble off
  as water does — 7 kHz in the Shallows, falling off to 1.5 kHz at the deepest (`SetDepth`, by the depth shown).
- **Her shots are heard one by one** (`Sfx.PlayShots`, 0.429.0). Each projectile plays one of four
  `light_shot` sounds. The shots of a volley are 25 ms apart and softer the more fly together.
- **Hits** (`Sfx.PlayHit`). A creature hit plays one of four `ink_hit` sounds. A boss or vase gives a higher crack.
  Each plays at most once per step. A creature freed keeps its own sound. A blow to Clementine rings her bell low
  (`bell_hurt`). Shots and hits avoid repeating the same take twice in a row.
- **A waking Murkling** gives one of three `murkling_roar` calls. They fade with distance out to 26 m and a group
  can give one call every 0.85 s. Other creatures keep their own cry.
- **Banking** fades in `lumen_flow` during the transfer and fades it out when play pauses or the flow stops.
  `LumensBanked` plays `lumen_banked` once at the end of the deposit.
- **Every explosion is felt** (`TopDownMain.Explode`): hers (a Starburst burst — only a subtle tremor, since it comes
  with nearly every shot; a Pistol Shrimp's bang),
  the creatures' (a Blotter's bomb, a creature of ink bursting — a prime far more than a murkling — a Blightroot bursting
  or slamming down, a Thumpsquirt bursting, a boss's ink sac, a burst throw) and the reef's (a geyser): the screen
  shakes and the controller kicks by its size, fully within 5 m of her and fading out by 24 m.

---

## 11. Technical Approach (rework, not rewrite)

Same `Core` (pure C#, fixed-step, seeded, engine-free) / `Game` (Godot) split.
The pivot is mostly **deletion and constraint**:

| Area | Action |
|---|---|
| Core sim | **Keep.** Constrain to a depth band: positions become 2D + fixed z; buoyancy, rise/descend, slow-sink, surface rules deleted. Collision: circle-vs-SDF-slice (inherit sphere-vs-SDF, z clamped). |
| Terrain | **Drive the inherited SDF toolkit from the topographic map** (§4.1): corridors kept under the swim level, ridges raised, the shaft cut, arches/caves/passes booleaned in. Mesh floors, walls, reef rim and the canopy layer only — ceilings are never meshed. Craters/pockets inherit (dig through the floor plane into the beneath-volume). |
| Canopy fade | New: arch bodies, cave roofs and overhangs render on a separate canopy layer; a blur+fade shader keyed by a player-under-volume test dissolves it while Clementine is underneath and restores it on exit. Cosmetic, camera-locked. |
| Navigation | 3D flow field → 2D grid flow field (strict simplification). Walkers: floor contour following. |
| Camera | New rig: tilted perspective, scroll smoothing, the two sanctioned breaks. |
| Player presentation | New: bell soft-body (reuse verlet tooling), pulse propulsion, beneath-bell ammo orbs, pearl-consumption animation, bell pattern composer (motif×color instancing on the bell shader). |
| Lighting | Re-aim inherited work: god rays cross-view, caustics on floor, pooled point lights (glows), fog by depth. Sun shadow map optional at top depths only. |
| Water field | 2D version of inherited grid. |
| Enemies/bosses | Behaviors/AI inherited; **presentation and bullet patterns reworked** to 2D. Hand fight rebuilt per §6.5. |
| FP systems | Viewmodel arm, aim-assist lens logic, FP comfort options: **cut** (aim assist re-implemented as 2D magnetism). |
| Data | items.json / creatures.json / pools.json **unchanged** — full content port. |
| Tests/CI | xUnit determinism suite inherited; add plane-lock invariants. |

**Performance target**: 60 FPS @1080p on GTX 1660 class with 300 projectiles,
40 active creatures, full water field. No-ceiling meshing keeps the
frame budget; the light budget per §5.1 is the real constraint — flora fades
at mist distance (inherited fade rule).

### 11.1 Delivery plan (rework order)
1. **Plane-lock spike (1 week):** Depth-1 basin, tilted camera, pulse swim,
   dash, bubble shooting with beneath-bell orbs. Fun gate — go/no-go.
2. **Core constraint pass:** 2D positions, flow field, walker nav, save schema.
3. **Look pass:** light budget per depth, god rays re-aim, caustics, marine
   snow, fog ramp, player glow. *This is the trailer milestone.*
4. **Bell system:** consumption animation, motif×color composer, synergy
   filaments, transformation re-themes.
5. **Enemies:** four classes + ninja ported; 2D patterns.
6. **Content:** three Depth-1 reefs, Gus/Queen Clam/Kelpie bosses, shop,
   caves, secrets, pockets, coins.
7. **Meta:** hub, unlocks, Sea-pedia, seeds, debug dive.
9. **Depths 2–6 + Tank + The Hand.**
10. **Polish:** presets, accessibility, balance, exports.

---

## 12. Open questions
- Hub format: the title screen is a menu over the live sea for now; whether a free-swim Tide Pool replaces it
  later is still open.

### 12.1 Conflicts found while implementing (unresolved — need a decision)
1. **Cruise speed:** §2.2 says base swim speed "4.5 m/s equivalent"; §4.5 says cruise **6 m/s**. Built with 6 m/s
   (`Tuning.PlaneCruiseSpeed`); the first-person `SwimSpeed` stays 4.5.
2. **Minimap orientation:** §3 says north is always up and "the minimap and world agree"; §9 says the minimap
   "rotates so forward is up (inherited)". Built north-up, matching the fixed camera. The minimap (90 m across, a thin
   outline) shows only the wall edges (the swim-level coastline) under fog of war, the unseen filled in the reef's own
   stone tone as solid rock: Clementine reveals the water within
   15 m of her (a third of its radius, with a soft 10 m gradient centred on that edge), and it stays revealed for the
   level. A place shows on the maps (minimap and Tab) only once she has been there, always as its emblem (never a
   bare dot): a badge in its landmark colour with its sign — the start a pennant, the shop a "$", a clam room a
   pearl in an open clam, the shell cache the HUD's shell, the curse den a spider, a secret a "?" —
   and the way down the evacuation sign (a white figure running out of a door, on a green plate). The Tab map's
   legend shows the same emblems (the Tab map draws them half again as large). There are no hints for places not yet found. The maps never show enemies: no creatures, nor the corruption. With the **Brass Compass** every place shows from the start, except secret rooms. Her arrow is large and warm-coloured. The Tab map keeps the full chart, without fog. Entering a place
   names it for a moment on the minimap's lower rim (all but the start); there are no beacons.
3. **Ninja respawn:** §6.3 carries the ninja over "intact (… nest respawn)"; the inherited Ink Deep rules
   (DESIGN-2D §1, DEPTH1-BESTIARY §8) free a defeated ninja into its school for good, and the current Core does that.
4. **Cave count vs special rooms:** Stage 4 asks for 1–2 pockets and 1–2 multi-chamber caves (2–4 caves), while
   §4.2 puts every special room in a cave: shop, clam room, 1–2 secrets and 0–1 curse den (3–5 rooms). Built: each
   special room gets its own cave (the curse den a tunnel; the shop, the secrets and the clam room each a single
   chamber, the dead end of its spur), so a
   level can have 3 pockets and 5 caves.
5. **Secret cave vs reachability:** the secret cave is sealed, but every POI must be flood-fill reachable. Built:
   the heightfield reaches it; the seal is a separate `WeakRock` (a slab) that blocks swimming and shots until her light on its
   emblem opens it (tested separately).
6. **Arches on "peaks":** an arch stands on "peak pairs", but peaks are 10–16 m and rise well beyond 5–10 m from a
   corridor's centre line. Built: footings at the first ground ≥ 5 m high (falling back to 4, 3 and 2.5 m, the
   walls' terraces), with steeper ridge walls (k = 0.9, a value the doc leaves open). Levels get about 3 arches.
7. **Secret guards "trap-heavy (mimics)":** no mimic exists below Depth 3 (Treasure Mimic is a boss). Spawn rows
    are marked as traps with urchin and moray placeholders.
8. **Ambushers "8–12 m off corridor edges":** at that distance the ground is a ridge wall. Clingers fit, but
    burrowers are meant to hide in sand.
9. **CI:** the brief asks to keep the existing GitHub Actions (tests + headless export), but the repository has no
    workflow and no export presets.

### 12.2 Implementation assumptions (where the doc is silent)
- The bell is drawn floating **0.7 m** above the swim level; collision is against terrain above 0.
- Every open place keeps its floor **1.5 m** past its edge before the canyon wall starts to rise.
- Crossings closer than **16 m** merge into one plaza (plazas are ~14 m across).
- Routes are relaxed together: away from where they meet, each is pushed sideways from any route running alongside
  it until their centre lines are **22 m** apart, never into a place it bends around and only gently near the places
  it serves (so spurs stay short).
- A layout that fails validation retries with the next seeded attempt, up to **100** attempts.
- **Passes** are chosen through the highest rock first (the thickest roof).
- Boulders and bommies are decoration only, never collision.
- **The cutout** (a presentation rule for walls, as Baldur's Gate 3's; brought back from inkdeep-cubes in 0.115.0; the
  canopy layer has its own fade): on an open level it is always on; in a sub-level (a cave, a haven, a labyrinth) it is
  on while rock (the reef, a tunnel's roof, a cave's lid) stands between the camera and any part of her (her middle and
  0.8 m round it; `LevelView.Hides`), at once, and stays 0.8 s after the last moment anything did, then is gone at once.
  Whatever stands on the camera's side of her is cut away (`LevelView.SeeThrough`, level_frame's `lf_see_cut`):
  - **Its shape:** a flat, horizontal slice 0.5 m over her plane. **No wall is drawn but one that may be**
    (`LevelView.SeeCut`, level_frame's `see_cut`, a metre a texel round her, made again as she swims a quarter metre or
    her level changes): all rock on the camera's side of her line (0.5 m behind her on an open level, 1.5 m in a
    sub-level) is cut. Behind her line the rock (a roof or a lid over the water counted as rock) is told apart into
    bodies, joined through rock behind her line only, and a body is drawn whole unless it is **rooted in front of her**
    (it meets rock on the camera's side of her line), comes within 2.5 m of her, or is a crumb under 40 m². The cut
    reaches 3 m out over the water at cut rock's feet (only what stands over the cut's height). Whatever lies within
    1.2 m of the camera's sight line to her, short of her, is cut too (`lf_see_covers`).
  - **The cap, always there:** every rock of the level carries a cap inside it at the cut's height
    (`LevelView.Cap`; an open level's with each chunk), its outline on the rock's own line there, inked as the old cave
    chart was: near-black, a grey fine-liner along its edge, and bundles of short hatching strokes in a band inside it
    along the edge (each bundle at its own angle, stopping at its own depth; the odd pebble past the band). Whole rock
    hides it; wherever the cut takes the rock over it, it shows, steady. The rock's inside is never drawn. The cut's
    edge on the stumps is outlined in the same ink. The cap keeps its own dark ink in the Lantern look (its post pass
    leaves it as drawn).
  - **What it cuts:** the rock and the coral and flora on it; the floor she swims over stays whole. The shadows stay as
    they are (the cut is not made from the sun's eye).
  - **Verification:** `--at=hidden` starts her where rock hides her (`--dbg-hidden2`: another such spot);
    `--dbg-nocarve` keeps every wall whole.
- **Leaving a level fades all of it** (`TopDownMain.FadeLevelLife`): down a hole, or up and out of a sub-level, the
  old level's rock and flora are cut by the iris, and everything else of it — its creatures and their ink, leaks,
  charge stones, prism stones, springs, seals, mouths, kelp, places and its lights and decals — fades out as the iris's edge passes over
  it and with the descent; what a shader of its own keeps opaque is hidden as the edge passes. Nothing is switched off
  in one frame as the level is let go; the next level's life is drawn whole again on arrival.
- **Combat** (`PlaneCombat.cs`; the Depth-1 bestiary is being ported onto the plane, the Pufferling first): Clementine has
  100 HP (shown by the gonad rings on her bell, §2.5; the run's play time, stopped while paused, §9) and shoots toward the mouse (held) or the
  arrow keys — 10 damage, 4–5 volleys a second. Her shots are light (docs/archive/LIGHT-BUBBLES.md), and a shot never stops
  dead: thrown at 20 m/s, it slows steadily at first, as if to stop at the end of her range, then — once the water's
  drag (6 × its speed, per second) is the gentler — eases off exponentially. Slower than 0.9 m/s it floats, still
  drifting and slowing, each shot for its own time (0.12–0.22 s, rolled as it is thrown, times her **bubble hover**
  stat, which pearls can change; with Bubble Coral 0.8–1.2 s × 1.5); then it pops near the end of her range, 8.3 m
  (about a third of the screen's height at the 100% camera zoom), however near her the pointer is (only its way from her
  counts; what is in the way is struck anyway). Where it pops it clears a little of the ground's corruption. It only ever comes to rest by popping. They always pop on a mob (piercing and boomerang bubbles fly on through mobs). A bubble that bumps into rock
  pops 40% of the time and otherwise bounces off (Mirror Scale's bounces are sure). Two of her bubbles that touch
  (bubbles of one volley never do) bounce off each other: pushed apart, the bigger moving less, and turned off each
  other like two balls (80% of the meeting speed kept; each keeps its own easing-out speed, so a bounce turns it, and
  a bubble at rest is only nudged aside); each pops 40% of the time on the bump. A bubble is a film, not an orb: its
  surface wobbles in a few slow modes, livelier as it moves, and it weaves a hair off its line as it goes (drawn
  only). It pops like a real one, slowed so it reads: the film tears open where it was struck (at a random spot
  when it simply gives out) and the hole's bright rim sweeps across it in 0.09 s, the film breaking off the rim in
  droplets that fling on outward, one after another from the struck side to the far side, and fade in 0.26 s.
  **With Bubble Coral** (a pearl) they merge into one instead: it keeps the
  faster one's speed and heading (the two momenta added), the longer life, and the summed damage, and its radius
  grows by half the base per bubble merged in, so three bubbles make one twice the size and three times the damage.
  Growth stops at 15 bubbles: a full bubble still merges (taking the faster speed and heading and the longer life)
  but grows no bigger or stronger, and shines with a rainbow sheen. A mob flashes for 0.12 s on each hit. **The mobs are corrupted Pufferlings**
  (docs/archive/PUFFERLING-PROPOSAL.md, DEPTH1-BESTIARY): 60 HP; they wander about a home spot; one that sees her within 10 m
  turns to face her and drifts closer; within 8 m it blows up (0.8 s), fires 8 needles in a ring turned at random (big
  hot-pink spikes, 20 m/s, 14 m, 8 damage; a needle pops any of her bubbles it meets and flies on), stays round 0.5 s (its spines sting
  for 4 on touch), then for 3 s backs away, shrinks and regrows its spines; past 16 m (or 2 s out of sight) it lets
  her go. Up to 16 per level (more with Menace, §6.2), 10 m apart and 30 m clear of the start: the spawn table's
  spots first, then canyon water she can reach (seeded order). Freed (THEME-BIBLE §6.5), a pufferling shudders as the
  tank colours wash out, bubbles burst round it, its price tag sinks, and it swims off as a healthy one, gone once it
  is out of sight; it never comes back as a mob. **8–12 healthy pufferlings** live on each level, in ones, twos and
  threes by the plazas and dens: never targets, unbothered by her (dormant since 0.287.0: placed only with
  `PlaneOptions.DormantLife`, so none in the game, nor the adventure's pufferfish Inkwardens they would turn into). Running out of HP ends the run (see the death
  splash below).
- **Reef fish** (`PlaneReefFish.cs`, `ReefFishView`, `reef_fish.gdshader`; docs/archive/REEF-FISH-PROPOSAL.md; the game
  places none since 0.233.0, `PlaneOptions.ReefFish` off, for the frame rate): reef life,
  in the sim (seeded per level), never her targets, never in her way, off the minimap. The murklings hunt them and may
  turn them into lesser murklings, which she frees back into fish (docs/CORRUPTION.md, Lesser murklings); fish flee
  murklings. **Clownfish**, a pair or
  trio to each anemone on the seabed by the rock, dart out at most 1.6 m and back, and tuck in while she is within
  2.5 m. **Blue tangs**, alone or in pairs, hop 6–14 m about home and graze at each spot, and veer off when she comes
  within 1.5 m. **Blue-green chromis** school round a centre that roams the channels, parting round her and closing
  behind. **A school is a guide** (0.93.0): lit by her (`ReefFishTuning.GuideLight` of her light on its centre, held
  down to `GuideKeep`), it holds still and gathers into an arrow (a short chevron head, a long two-lane shaft, sized to
  the school but never under `ArrowLeast`) pointing at the nearest place she has neither been to nor been shown and
  that is not done (`PlaneWorld.GuideTarget`; a secret's way in, its seal; never the shop or the way out), every fish
  facing along it, drawn larger and shining pale (`reef_fish.gdshader`'s instance green) in a pale haze, with a soft
  chime. Lit `RevealSeconds` (10 s) on end, it shows her the place for good (`PlaneWorld.Revealed`: its emblem, as if
  she had been there; a brighter chime) and turns to the next. Out of her light it loosens back into a school. Schools are few but big, so they visibly split and join: a school spreads over about 0.33 m × √(its fish).
  Her dash startles all of them from 4 m. None within 20 m of the start. Per level by depth: Depth 0 (the Shallows) has
  4–6 anemones, 4–7 tangs and 1–2 schools of 45–90; Depth 1 fewer (2–3, 2–4, one school of 30–60); Depth 2 at most
  one anemone, 1–2 tangs and at most one school of 30–45; Depth 3 the same with a school of 25–40; Depth 4 at most one
  anemone, up to 2 tangs and at most one school of 20–35; Depth 5 at most one tang and one school of 20–30; Depth 6
  none.
- **Clams** (0.93.0, `PlaneClams.cs`, `ClamRoomView`): the clam rooms are gone; each is a giant clam (the look below)
  lying **shut** on the path, its place a POI mark like a shell cache's (`Poi.IsCaveHosted` no longer holds it). Any
  light on it (`ClamTuning.Touch` of `LightAt`) opens it, once: its upper valve swings back over 0.9 s with an ease-out
  overshoot, its mouth toward the camera. It holds a pearl (90%; its light then comes out as below, and it cannot be
  taken while the clam is shut, `PlaneWorld.Shut`) or a murkling (`ClamTuning.MurkShare` 10%), born out of it at once.
  Every loose pearl (a boss's, a crab's, an altar's) lays its light all round it (`pearl_floor_light`'s cone opened
  to a full circle, 6 m) with the magic particles. What follows is the clam rooms' look as it was, kept for the clam.
- **Clam rooms (look, until 0.92.0)** (`ClamRoomView`): a chamber like any other, the dead end of its spur, and in its middle a giant
  clam lying open on the sand — three times the pearl's width, bone-cream, ribbed — its mouth turned to the chamber's
  entrance, the hinge behind, its soft flesh inside and the pearl lying on its lower valve. **The pearl's light comes out
  of the clam's mouth only:** in the pearl's own colours, softly mottled (`pearl_glow.gdshaderinc`), laid over the chamber's floor and the foot of its walls in a cone of 120°
  toward the entrance, softly edged (`pearl_floor_light.gdshader`), with a shadowed spotlight of its colour the same way
  and the pearl's own light shadowed by the shell — nothing of it falls behind the clam. Its light pours out of the
  chamber's mouth over the path: a spill 7 m out from the mouth reaching 17 m, and the water pass's haze in three pools
  (a faint one over the room, one 3 m out over the mouth, the widest 7 m out along the canyon), in its colour, so the
  room is plain to see from the path. The spill and the haze are brighter the deeper she is (0.6 at Depth 0, +0.3 per
  depth, at most 2.2); the pattern stops growing at 1.2, so it never burns out. **Magic particles** (`MagicParticles`:
  tiny fine-tip "+" and "*" in white and ecru, popping in, twirling, popping out — the game's sparkle wherever magic
  is) float up round the clam, about seven a second. **When the pearl is taken** they stop, the clam closes over 0.6 s
  and its light fades out over 1.2 s. **The pearl's absorbing ends** (it shatters into her) **in a burst of magic
  particles** flung out from her all round.
- **Pearls (first pass):** each clam room holds one pearl she does not have yet, from the 19 ported to the
  plane (`PlaneRun.PortedPearls`; docs/PEARLS.md marks them). They stack through the item loadout (items.json). The
  pearls she has absorbed circle her bell (`PearlOrbitView`): one small pearl each (non-unique ones as often as she took
  them), in its own colours with its engraving, evenly spaced on a ring 0.8 m out from her middle that turns slowly; a new one
  slots in and the ring respaces itself. The HUD shows no list of them. Taking one shows its name and tagline.
  - **Shots:** Triple Tentacle (3-shot fan), Hammerhead (5-shot cone), Anglerfish Lure (homing: each shot locks onto the one creature nearest it, ahead and within 12 m, and keeps it until it is freed, passed or out of reach; since 0.223.0 it bends 20° a metre, never more than 60° off the heading it was fired on, locks only onto what lies within that arc, and a volley's shots share the creatures out, a creature another shot of the volley holds counting 4 m further), Swordfish Bill
    (pierce), Mirror Scale (2 bounces off rock), Boomerang Shrimp (returns to her), Double Helix (2 weaving shots).
  - **Pearl Diver:** holding fire charges the next throw instead of firing (full in 1 s); letting go throws it as a
    pearl, up to ×3 damage and ×2.2 size at full charge (a tap throws a plain bubble). A pearl swells in front of her
    while she charges. With **Sardine Run** (the synergy *String of Pearls*) there is no holding: the stream fires as
    Sardine Run's does, spinning up to ×4 the rate, and every shot is a pearl charged as far as the stream has spun up
    (to 98% at full spin), its charge multiplying Sardine Run's own damage and size (×0.35, ×0.7). The full-charge
    pearl's tricks (Pearl Necklace, Depth Charge) stay with the held throw.
  - **Starfish Arm:** a bubble grows as it flies, to ×2 its size and damage at the end of its range.
  - **Ink Sac:** her bubbles are dark with ink; wherever one pops (on a mob, on rock, at rest, or popped by a needle)
    it bursts into a violet ink cloud that hurts everything within 1.8 m of its edge for 60% of its damage, on top of
    the hit itself (Queen Clam too, while her shell is open). It does not hurt her.
  - **Stats:** her damage stat scales every bubble (Shark Tooth +0.5, Coral Crown +0.3, on a base of 3.5). Coral Crown
    and Moon Jelly Heart add 20 max HP and heal 20 when taken (a pearl that raises max HP heals only what it says).
  - **Captain's Hook:** every hit shoves a mob along the shot (1.5 m/s, easing off at 6/s, so about 0.25 m); the hook
    makes it ×2.5. Queen Clam is never shoved.
  - **Remora Sucker:** shells drift to her from 7.5 m instead of 2.5 m.
  - **Bubble Coral:** her light lingers. Instead of going out at full speed at the end of its range, it slows (steady
    slowing while fast, then the water's drag) to a hover about 6 m out — well inside the view — and hangs there for its own
    hover time (0.8–1.2 s, ×1.5 with the pearl) before going out — so the shots that follow catch up with it, and
    shots that touch merge into one, bigger and stronger, instead of bouncing apart (see Combat above).
  - **Firefly Squid** (`PlaneSurge.cs`, `SurgeView`): fire pours out one continuous, narrow surge of her light instead
    of shots. It reaches her full range the way she aims and
    stops on rock, a pot, Queen Clam's shut shell or the first creature it meets. It strikes everything it touches every
    step, smoothly, for 90% of her shots' damage per second (her damage, fire rate and Sardine Run's spin all count),
    so a creature's meter drains steadily for as long as it is held in the light; its hit numbers and flashes come
    summed four times a second (a creature it frees shows at once). A pot breaks once 18 of it has landed. Held on rock
    it counts as one of her shots every shot's time, on a leak's mouth or a sealed wall's carving. It has no
    knockback and sends no surge back to her. Its tip and every impact steadily clear the ground's corruption round
    them (1 m plus its width, 2.25 density a second); the rest of its line does not. A ribbon of
    white-hot light in her glow, pulses racing outward along it, laid like paint (its edge wandering and tearing,
    bristle streaks flowing outward along it; a cone a dry-brushed sheet), two strands of lightning crackling round it
    (thrown out to its sides and back, re-struck 12 times a second, painted as her strikes are), a glow at her mouth
    and every impact; it lights the swim layer along its way. Where it strikes nothing, its last 1.6 m bend down to the seabed and the water there
    boils: bubbles well up over 1 m plus its width and rise to the surface (as a geyser's do), with a fizz of froth at
    the touch; a cone's whole far edge comes down and bubbles along it. Her other pearls shape it:
    - shot size widens it (×0.11 m half-width, times her size stat and the pearls' size); **Starfish Arm** widens it
      toward its tip (×2 at her range) and makes it hit harder there;
    - every extra shot of a volley opens it into a **cone** with no gaps, as wide as the volley's fan (Hammerhead's cone
      ×1.6 wider), drawn as one sheet of light soft at its sides; each foe in it takes +25% per extra shot;
    - **Double Helix** twists it into two strands spiralling round its line (the helix's second strand is its second
      shot), brighter on the near side of each turn;
    - **Swordfish Bill:** it runs through every creature in its path; **Mirror Scale:** it reflects off rock (twice);
      **Anglerfish Lure:** it locks onto the one creature nearest it ahead and bends for it (up to 28° a metre);
    - **Boomerang Shrimp:** each ray runs out in a leaf-shaped loop to its usual reach (its widest 22% of that either
      side) and curls back to her; its bubbles well up at the loop's far end;
    - **Mitosis:** where it first strikes something it forks into two half-strength branches 40° either side, 4 m long;
    - **Starburst Gland:** it bursts into light at its tip (a cone's at its middle) and wherever it strikes, every 0.4 s (at most 6 bursts at
      once, not on top of each other), each 60% of a shot's damage over 1.8 m plus its width;
    - **Pearl Diver:** held, it focuses over 1 s, to 55% of its width and ×2 damage; **Sardine Run:** it spins up over
      1.2 s to strike up to ×4 as fast.
    Bubble Coral and Pistol Shrimp Claw do nothing to it.
  - **Lantern Pearl:** her glow (its light) reaches ×1.8 as far and shines brighter, and she reveals the minimap's fog
    ×1.4 as far around her.
  - **Active pearls (F):** she holds one at a time (the last taken; a new one comes charged). Used, it empties and
    recharges over its listed time; its charge is the rim of her bell (§2.5). The charge carries down the shaft and
    into a saved run. **Bubble Shield** (20 s): a big iridescent bubble round her for 3 s; nothing hurts her inside it (needles
    and spines are turned away; it wobbles when struck and flickers before it goes). **Whale Song** (40 s): heals 35 HP,
    three rings of sound swelling out from her; not usable at full HP ("Already at full health"). **Tide Pulse**
    (60 s; every run starts with it): three waves of water push everything loose away from her, leaving the water
    clear 6.6 m round her bell (docs/PEARLS.md, `PlanePushWave.cs`). A new active pearl takes the old one's place.
- **Sunken amphorae (`PlaneVases.cs`, `VaseView`):** not placed since 0.288.0 (only `PlaneOptions.Vases`, off in
  the game, places them; the Sunken Ruins no longer have their own). Breakable pots on the seabed. Each level has 5–7 groups of
  1–3, seeded, by the walls where the seabed lies 0.3–1.6 m under her swim plane (so they stand up into it), clear of
  the start (20 m), the way down and the places: a tall two-handled amphora, a round jar or a squat pot, terracotta
  with dark glaze bands and a painted cream shoulder band, algae creeping up the foot, each leaning a little. They are
  solid: she and the creatures swim round them, and needles and Queen Clam's pearls stop on them.
  - **A plain bubble is not enough:** it rocks the pot on its foot, and pops on the bump (40%) or bounces off, as on
    rock. **What breaks one:** a bubble with an impact of 18 or more (merged, grown by Starfish Arm, or with the
    damage stats), a Pearl Diver throw charged half way or more, any bubble with Captain's Hook's knockback, an Ink
    Sac blast that reaches it, her ink dash into it — and, if she is lucky, a geyser: beside a spraying one a standing
    pot may topple and break (4% a second at 4.5 m/s of push, less in a gentler one).
  - **Broken,** it shatters: shards burst out along the blow, tumble down through the water and lie on the sand a
    while before fading, and a puff of silt rises. It leaves **2–3 shells** (50%), **a heart** (20%) or nothing.
- **Shells (the currency, first pass, `PlaneEconomy.cs`):** small shells lie in caches at the shell cache (6–9),
  and secret rooms (8–12; one secret room in ten holds a pearl in its middle instead, one she lacks or another copy
  of a non-unique one, from its own roll); they drift to her from 2.5 m. A freed mob (and every freed murkling, lesser or
  not) leaves **one shell**, and 6% of the time a **heart** beside it (it heals 20 HP; she takes it only when hurt,
  otherwise it waits where it fell, a small red heart). The shop
  has three stand slots: a pearl she does not have on half the visits (100 shells), always her gonad emblem in gold (a health top-up:
  +25 HP, 15 shells, only when hurt), and a third slot of light bombs (2 for 12 shells, 0.247.0; GAME.md §3). The
  goods float on their own (pearls as in a clam room, the top-up as a red heart), each with a price tag (twice its first
  size since 0.119.0, the price read at a glance) on a
  string (the price and a shell), shown only while she is inside the shop; she buys by touching one. **The shop's way
  in shows** (`LevelView.AddShopGates`): its roof runs on over its passage as solid rock (`LidSurface`, as a secret's
  does to its wall), level with the walls beside it and at least 1.2 m over the doorway, out to a face 1.8 m out from
  the chamber. In that face is its doorway, a round arch of pale stone on two posts from the passage floor (springing
  0.9 m over her plane, 1.4 m deep, 0.75 m thick), fading like an arch while she swims through it. Over the arch, on
  the face, hangs its sign: three golden nautilus shells side by side (1.05 m apart, the middle one a little higher and
  larger), their coils turned out of the face and up toward the camera, a warm glow about them; it goes with the cave's
  roof when she is inside. **A shell** is a
  round nautilus coated in silver (`NautilusShell`, nautilus.gdshader), 0.62 m across: a plump planispiral coil, its
  aperture open, fine wavy growth lines across its whorls, polished so it mirrors a bright sky, a dark horizon band and
  warm sand (its own surround, so it reads as silver in every depth); each lies as it fell, turned at random in every
  axis, turning slowly about its tilt and bobbing a little. Lying in the reef it shimmers so it catches the eye: a
  band of light sweeps across it about every 2 s and a pearly sheen breathes over it, inside a soft warm-white glow
  (0.75 m, breathing with it); the HUD's shell does not. The HUD counter sits bottom left: the same silver nautilus
  (in 3D, still, its coil to the eye) and the number. Each shell she picks up flies there itself, so a pickup
  is never missed: the very shell — as big as it lay on screen, turned as it lay — first floats up a little (26 px in
  0.22 s), swelling by a third, hangs there 0.14 s turning slowly, then flies in 0.55 s, shrinking to the counter's
  size and righting itself to the counter's turn with a tumble on the way, on a slight arc and with nothing trailing
  behind it (several at once bow alternately to either side); the counter counts it only
  as it lands, its shell swelling and a ring of light spreading from it. Shells carry down with her pearls and HP.
- **Bosses are hardcoded, one per depth** (`BossRoster`, the fight in `PlaneBoss.cs`, the bodies in
  `src/Game/TopDown/Bosses`): the boss generator (docs/BOSS-GENERATOR.md) is parked until the hand-made roster grows.
  For now **every depth's boss is Drippus Prime** (docs/CORRUPTION.md, "Drippus Prime": a murkling prime grown huge
  whose every birth costs it some of its own body), in the adventure too, tougher the deeper it is met and on later
  loops: its health ×(1 + 1.5 × Menace), and its blows harder as all that hurts her (Menace 0 at Depth 1, 1 at Depth 6 of the
  first loop). The arena is the exit's flat 15 m disc, and it bars it (§6.4, §4.2). Queen Clam (below, her numbers at
  Depth 1) stays in the code as the boss generator's reference roll; no depth meets her.
  - **Entering.** The first time Clementine is wholly inside the disc, the battle begins: the sword walls rise behind
    her (§4.2). Drippus Prime
    then rises out of the arena's ink (docs/CORRUPTION.md); Queen Clam drops in:
  - **The drop.** 0.5 s later her shadow grows on the Crack for 0.8 s and she drops onto it, facing Clementine. The
    thump shakes the camera, puffs sand, and sends a wave out to the rim in 0.5 s that nudges Clementine outward.
  - **Her body.** A giant ribbed clam 5 m across with a pearl crown and grumpy eyes, her colours drained. Her shell
    is solid; touching it while she fights costs 18 and bounces Clementine off. She turns toward Clementine at 30°/s.
    She has 800 HP and is hurt only while open; closed, bubbles pop harmlessly on her shell. Her pearls (12 damage,
    7 m/s) can be shot: a bubble that meets one pops, like on a mob, and pops the pearl.
  - **Phase 1.** She opens (a 0.9 s telegraph: the shell creaks and the heart-pearl glows), then fires four volleys
    1.2 s apart, alternating between a ring of 18 pearls with a 3-pearl gap at a random angle, and a 120° wall of 15
    pearls aimed at Clementine with a 2-pearl hole. Then she shuts for 3 s.
  - **Stagger.** At half HP she slams shut and rattles for 1.5 s, unhurt.
  - **Phase 2.** The second volley of each opening is a helix instead: three arms spiralling out for 2.5 s. The
    first comes with a royal pearl: big, slow (3.5 m/s) and homing for 6 s. It takes two bubbles (or one bubble
    merged from two), and if it hits her it costs 14 and slows her to 60% for 2 s. While open, she snaps once per
    opening if Clementine comes within 7 m: a 0.7 s warning (a red rim at her reach), then 18 damage within it.
    The pause shut is 2.2 s.
  - **Freed.** At 0 HP her pearls in the water burst, and she shudders for 0.3 s. Then the sword walls slide back
    down, her colours come back, and she shuffles 6.5 m off the Crack as a harmless clam. One pearl (a
    ported one she does not have, from the boss pool when one is) floats down beside the Crack, and the Crack opens.
    Her HP bar sits at the top centre while the fight runs.
- **Death:** at 0 HP the run is over. The world stops, and a splash of the same kind fades in with how far the run
  got (the level reached, time, foes defeated, shells collected, pearls absorbed, seed). Enter or a click starts a
  clean new run: a new random seed, the first level, no pearls or shells, full HP. Esc goes back to the title
  screen. (The same kind of splash covers the first level's making when a run starts or resumes; between levels
  there is none — she dives.)
- **Pause (Esc):** the sea stands still under a dimmed screen. The menu:
  - resumes;
  - restarts the run (a new random seed, the first level, no pearls, full HP; the run left behind counts as
    abandoned);
  - **saves and quits to the title** (she resumes at the start of the level);
  - lists every absorbed pearl, newest first, with its name, tagline and effects.
- **Levels:** each level is generated from the run seed and its id (cycle, depth, level); diving down its shaft
  leads to the next (§4.6). She keeps her pearls, shells and HP through it; a new seed starts a fresh run. A new run
  starts on a random seed unless she types one on the title screen.
- **Title screen** (docs/TITLE-MENU.md has the full layout and motion):
  - **One crosshair.** With the controller the left stick's crosshair is the mouse's own, at its own size whatever the
    window (not scaled with the menu), and the mouse pointer hides until the mouse is used again.
  - **The backdrop.** The game boots into a menu over the live sea. Clementine swims slowly back and forth along the
    west end of the longest straight channel of a fixed seed's reef (KELP 7Q2Z), the camera keeping her in the middle
    of the screen; the sea is dimmed a little, more toward the edges. The logo sits at the top left.
  - **The menu** stands in a ring round her (an oval 860 × 600 on the 1600 × 900 page), evenly spaced from the top,
    clockwise: Continue (only with a saved run), New run, Seeded run, Sea-pedia, Statistics, Save & load, Settings,
    Quit. Each item is its word with its detail line under it; the one in focus swells a little and turns coral. W/S
    and A/D (and the D-pad) go round the ring.
  - **She aims as in the game:** the pointer is her crosshair (four orange gonads, as in play), and she turns to face
    it, her first gonad toward it; with the controller or the keys she faces the item in focus. **Choosing an item,
    she shoots at it:** a bolt of her light, a hot white heart with a short tail, flies from her to the item on a
    slight arc (0.22 s) and bursts on it in a ring and a spray of sparks, the item jolting; what it does happens then.
  - **Seeded run** opens a seed box under the item. Typing is forgiving and paste works; there is a random dice and
    the last five seeds as chips. Seeded runs never earn achievements.
  - **Sea-pedia:**
    - **Pearls:** each ported pearl is absorbed, seen (offered but never taken) or unknown. Its record: times
      absorbed, runs it was in, runs lost holding it, levels cleared with it.
    - **Creatures:** the Pufferling and Queen Clam. Each record: defeated (bosses: freed), defeated you,
      encounters, and best time for bosses.
  - **Statistics:**
    - four headline numbers (runs, best reach, foes defeated, time in the sea);
    - runs, combat, treasure and feats rows, records marked "best";
    - a bar per cause of death.
    - Seeded runs are counted, and also counted on their own.
  - **Save & load:**
    - the saved run (continue or abandon);
    - a backup save code to copy, or to import after a preview;
    - erasing everything (type ERASE).
  - **Settings:** frame-rate cap, sunlight, camera shake, reduced motion; the controls, read-only.
  - **Keeping the GPU cool on big screens:** the 3D scene renders with at most a 1080p screen's worth of pixels
    (view option MaxRenderHeight, 0 = native) and FSR upscales it to the window; the HUD draws at full size. The
    reef's skin works out only the looks a pixel shows (sand or rock), not both. Measured on a
    3840-wide window: about 12–25 ms of GPU a frame before, 3–5 ms after.
  - **Motion.** Sub-screens are pearl cards that surface from the bottom right and dive away.
  - **Starting a run** (New run, a seed, Continue): the menu, the logo and the footer fade (0.4 s) and she swims off to
    the right along the channel, facing where she goes, the camera easing ahead of her until she sits 30% across the
    screen. The loading page ("The new dive", or "Back into the sea" for a saved run, with its seed and level, "Shaping
    the reef" and the loader) fades up over that shot while the first level is shaped: the one loading screen a run
    starts with. Once the level is ready and at least 2.4 s have passed, the game takes over, holding the shot's last
    frame up while it is put together, and fades from it to the level (0.35 s). With reduced motion she keeps her slow
    swim, the camera stays and the page shows for at least 0.5 s.
  - **The loader** (`GonadLoader`): on every loading screen (this one, the title's while its sea is made, and the
    splash between rooms while a room is made), her crosshair turning at the bottom right, once in 1.4 s, 32 px in
    from the corner, at its own 32 px whatever the window.
  - **The interface** is laid out on a 1600×900 page and scaled to the window.
- **Saves:**
  - **One profile and one run** (the save file, version 2, written atomically).
  - **The run is saved at the start of every room, and the room exactly as it stands when she leaves it** (Save &
    quit, or closing the window; not while she is dying, diving or between rooms). Continuing regenerates the room
    from its seed — with the luck it was made with — and puts it back at that very moment (`Snapshot`,
    `PlaneSave.cs`): her, every creature, shot, cloud and current, the corruption, the broken rock and opened seals,
    the random streams mid-sequence, the map's fog and visited places, the room's clock. The room's start is kept
    beside it: a moment that cannot be restored (a save from another build that no longer fits) falls back to it,
    with what she carried in: pearls, HP, shells, the run clock and totals. Death clears the saved run.
  - **The profile records:**
    - the statistics;
    - each pearl's and creature's record;
    - what dealt the killing blow (every hit on her names its source).
  - **Runs started straight from the game scene** with verification flags record and save nothing.
- **The look of a depth** (THEME-BIBLE §6.2–6.3, §6.9). One look per depth (`ReefLook`) sets every reef shader at once:
  - its water, sand, rock, coral, algae and sponge colours;
  - its sun (pale gold, never Clementine's tangerine) and ambient light;
  - its caustic and god-ray strength, and its saturation, vignette and murk;
  - its Menace (0 in the Shallows and the Kelp Jungle → 1 at the Tank, 0.2 a depth).
  Depth 0 (Sunlit Shallows) is tuned; the other six carry the bible's palettes, ready to be tuned as they are built.
- **The reef's skin** (one shader for the ground, arches, cave roofs, boulders and secret rooms' seals, worked out in world
  space, so separate pieces meet seamlessly):
  - **Seabed:** rippled sand in patchy fields with flat sand between, sinuous crests, shell grit, soft algae drifts,
    and a shaded apron at the feet of walls.
  - **Walls:** limestone with strata and dark crevices, crusted with lilac and pink coralline algae, with turf on
    ledges.
  - **Tops and shelves:** the same rock as the walls, all the way up (no coral mosaic).
  - **Depth:** water steals red as the floor deepens; the rim wall darkens toward the edge of the world.
  - **Caustics:** on everything facing up, sharp near the surface, fading with depth. They are sunlight, so they
    fall only where the sun reaches; walls throw real shade across them.
- **Canopy rock.** Arches are stone bridges springing from the ground, overhangs are lumpy shelves, and a tunnel's
  roof is the rock either side carried over it, in the reef's own skin. Canopy pieces
  (arches, overhangs, cave roofs, tunnel roofs) dissolve with a fine noise dither while she is underneath, staying opaque, so the
  depth focus still blurs them.
- **Life.** Kept sparse, so the stage never pulls focus from the creatures, pickups and places: the generator's
  grass meadows and bommies, and cosmetic ground cover of seagrass meadows, a few sponge-like coral heads at the
  feet of walls and lone ones out on the floor; no rubble, boulders or glowing anemones. It is deterministic from
  the seed and touches no play. Flora is repainted in the depth's palette, and soft things sway. Since 0.233.0 none of
  this ground cover is drawn under her plane (for the frame rate); each habitat's signature things (`BiomePropView`)
  stay.
- **The Crack**, open, is a soft rift in the arena floor, the water in it tinted the next depth's colour
  (`crack_rift.gdshader`, on the same sheet as the sand that sealed it); that water's light spills over the floor and
  bubbles rise from it. The ground round it is kept down to the arena's floor (`AbyssReef.LevelRound`), so no rim stands round it.
- **Depth focus** (the look, after Below):
  - **The focal plane** is the swim level. Within about 0.6 m below and 1.6 m above stays sharp.
  - **Below** that, the world blurs and sinks into the depth's water: clear turquoise in the Shallows, murk further
    down. The deeper, the softer: a few metres down only a little (a shallow seabed's dunes still read), the full
    blur by about 14 m.
  - **Above** it, rock blurs into soft foreground silhouettes tinted by the water. Their edges are softened, so the
    mesh's steps never show.
  - **The tall tops** (above 4 m over her plane, fully by 10 m): softer still and faded toward the water's own
    colour (the depth's shallow water toward its deep: turquoise in the Shallows, green in the Kelp Jungle), so the
    mountains read as distant and calm and the floor she plays on stays the sharpest thing on screen.
- **The water over everything:**
  - Everything is seen through water: red fades and turquoise is scattered in with the water column.
  - God rays rake across the view, marched along each view ray parallel to the sun and drifting with the swell.
  - Marine snow drifts between the camera and the reef, glittering in the beams.
  - A faint refraction wobble (off with reduced motion).
  - Clementine's warm halo.
  - A grade: the depth's saturation, shadows cooled toward the water's hue.
  - A vignette tinted by the deep water, heavier as Menace rises.
- **Drawn after the pass, always sharp:** Clementine, the gateway, pearls, shells and ink. Places are not marked on
  the level itself (no rings or beacons); a shop's price tags show only while she is inside it.

