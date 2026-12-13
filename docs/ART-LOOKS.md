# Art looks

The game is **painted** (look 0) in the Blue Hollow's palettes (docs/VISUAL-SHOWCASE.md); **look 7** is a study of it in watercolour from straight overhead. Before that it was drawn in
**look 6, felt tip and highlighter** (`--showcase=0` brings it back): a minimal illustration, after a reference of ink lines and
flat washes of blue. Looks 1–5 are earlier studies, and 0 the old painted-photographic look; each repaints the reef in
its own surface shading (`reef_art.gdshaderinc`, used by the ground and the free rock) and changes how the depth pass
states distance (`topdown_post.gdshader`). Looks 4 and 5 draw only round dots: the picture plane is the view along the
camera's middle, and off it, on rock seen nearly edge-on (a wall's face low on the screen, a drop's lip), a dot would show
drawn out into a dash or a line; where its stretch on screen passes 1.25 it fades, gone by 1.6 (`art_round`).

## Look 6: felt tip and highlighter (the game's look)

- **The reef held back, so the creatures carry the picture.** Each material one flat marker tone, a whisper of its own
  colour left, held toward the depth's water; shading evenly with height, no bands or lines up the walls (the deeper,
  the more of the water's blue); the marker's faint parallel streaks for its only texture. Light in two tones.
- **No felt tip on the reef's own surface:** no line where the walls meet her plane, nothing up the walls.
- **The drawing over everything drawn before the water pass** (the reef, the creatures, the bosses, the kelp): filled
  in four flat marker tones (stepped in perceived brightness, the steps soft) at her plane, where the creatures are;
  the floor below it and the walls above keep their even shading (stepped, their gradients would show as stripes).
  The colour is lifted at her plane (×1.25) and held back on the floor and the walls (×0.85); and a felt tip's line round every
  silhouette at her plane, where the depth breaks by a third of a metre or more between a pixel and its neighbours
  and the break's nearer side stands within about a metre and a half of her plane (so a wall's lip over the floor, the
  reef's own silhouette, draws nothing), along both sides of the break, its width wavering. The line is boldest at her plane and light on the floor's own things. On a cave's
  dark it is a fluorescent teal instead of navy, as a highlighter on black paper. Laid on before the water's veil, so
  what lies deep is softened with it.
- **Depth** by flat layers of water (2.2 m steps), each hazier, barely blurred: no lens blur below her plane.
- **Lights like a highlighter:** her glow on the floor a small flat wash with a slightly ragged edge, in her light's own
  colour paled toward white (not her warm orange tint), faint; her glow in the water and on the reef round her fainter
  and nearer white too; her bubbles' halos stronger; the environment's glow stronger and wider (`ArtLook.Apply`), no
  ambient occlusion, a little more saturation, the vignette heavier for contrast.
- **No caustics** (the `sun_caustic` global, 0 in this look, `ArtLook.ApplyGlobals`): the sea surface's moving
  filaments of light fall on nothing, reef, flora, kelp or creature. The god rays stay.
- **The paper:** a fine tooth and the faint unevenness of a dried wash over the whole sheet.
- **Kept as they are**, drawn after the water pass over the drawing: Clementine, her light's shots, the magic and
  corruption particles, and the shimmer of hot water over a leak.
- **Code:** `ArtLook` (src/Game/Fx) holds the look in use (project.godot's `reef_art` global, 6); `--look=N` picks
  another for verification, and `--dbg-inkview` shows the felt tip's lines alone (tinted red in look 6).

## Look 7: watercolour paper, from overhead (a study)

`--look=7`. The painted game drawn another way: it stays on over the painted look (her light still shows the reef and
the leaks still wake it), and changes only the camera and how the reef and the water are drawn. Creatures, Clementine,
her light and the HUD are as they are.

- **The camera** looks straight down (`CameraRig.Tilt`, 90° in this look), north up, from the same distance.
- **Water up to the line:** all that lies under the line where the reef rises through her plane is the water's
  dark wash, right up to it (`art_water`, `art_wash` in `reef_art.gdshaderinc`, painted by the
  reef's own surface, so the creatures in it are untouched): uneven in broad soft clouds, no floor showing. What lies
  deep under her plane still runs soft (`topdown_post.gdshader`'s `paper_blur`).
- **The reef simple** (`art_paint`): each material one flat wash, a breath of its own colour left; no fine relief, no
  caustics, next to no shading (`art_light`).
- **A few stains for depth:** broad pools where the pigment dried darker, each with a finer dark rim where the wash
  stopped; here and there a paler backrun; and the pigment gathered darker where a wall drops away to the water.
- **Low contrast until she lights it** (`topdown_ground`, `reef_rock`): out of her light the reef is held near the
  water's tone, a shade paler, so they part only faintly. Where her light falls (and as the sealed leaks
  wake the reef) its wash comes out whole, pale against the dark water.
- **No decorations:** corals, plants, kelp and the woven reef's pieces are not drawn (`flora.gdshader`,
  `kelp.gdshaderinc`, `woven_reef.gdshaderinc`). The Tide Fan and the reef fish's anemones stay.
- **The paper** (`art_paper`): a cold-pressed sheet's tooth and mottling with the pigment settled darker in its hollows,
  laid on the world (so it lies flat on the screen and moves with the reef), on the reef's washes and on the water.

## Look 8: the minimal reef (an alternative)

`--look=8` (`ArtLook.Minimal`, 0.268.0). The painted game with its reef drawn as plainly as it can be; the reef's
generation, its boundaries, the crystals, the places (clams, shops, wells, ways down), the creatures, Clementine, her
light and the darkness all work and look as in the painted game.

- **One colour for all the rock** (`visual_study.gdshaderinc`'s `minimal_stone` and `paint_minimal`, which
  `topdown_post.gdshader` paints the reef volume with in place of `paint_reef`): a cool slate that drains to ash as
  the depth's menace rises (`reef_menace`). No wash, streaks, grit, fans or textures of the stone.
- **Depth by a gradient only:** the deeper the rock under her plane, the nearer the open deep's own colour, smoothly,
  reached a band (7 m) down: no stepped layers. Her light lifts it as it lifts the painted reef.
- **Hatched edges:** the cut through the rock at her plane (the volume's cap, `reef_view.y` over her plane, and
  `reef_plane_cap`) drawn as the old cutout's cap was (0.115.0-0.133.0): the rock's colour dark, with a fine-liner along
  its edge and bundles of hatching strokes in a band inside it, both in the rock's colour lit. Rock over the cut
  near-black.
- **No decoration:** no habitat things, coral, plants or kelp (`LevelView.GrowSeaDecor`, `flora.gdshader`,
  `kelp.gdshaderinc`). The biome landmarks stay.
- **The paper:** the ink look's grain over the whole picture (`fisheye.gdshader`'s `grain`, `Fisheye.InkGrain`: a
  fine tooth, fibres and a sheet's unevenness).
- **Dark as the painted game,** a little less so where nothing lights it (`reveal_paint` keeps 8% of the unlit reef
  instead of 3.5%), so the rock's contours are almost seen in the darkest depths.
- The reef's own surface shaders (`topdown_ground`, `reef_rock`: `art_minimal`) draw it the same way where the post does
  not repaint it.

## The studies

Choose one with `--look=N` (the `reef_art` shader global).

| Look | The reef's surfaces | Light | Depth (`topdown_post.gdshader`) | Ink |
|---|---|---|---|---|
| **1 Gouache layers** | The palette held back (toward its own grey and the depth's water). The height cut into flat painted layers 1.8 m apart, their edges soft and ragged; higher layers a touch richer, deeper ones hazed and cooled. Broad, long brush strokes laid along the slopes instead of the fine photographic grain. The sand's ripples smoothed away. | Three soft-edged bands. The caustics become a few soft dapples. | The water under her plane is stated as flat layers (2.2 m steps), each hazier, barely blurred: no lens blur below her plane. | None. |
| **2 Felt tip and wash** | As 1, paler and greyer: a wash. | As 1. | As 1. | The minimap's hand: a bold wavering felt-tip line along every wall where it meets her plane, with a finer second pass beside it; faint, broken contour strokes up the walls every 1.5 m; bundles of short hatching strokes in the walls' shade near her plane, each bundle at its own angle. |
| **3 Flat concept** | The fewest, biggest shapes: rock and sand as flat tones with only a whisper of their own colour, layered 3.5 m apart, almost no texture. A pale rim catches the light along the walls' tops. | Two tones. No caustics. | As 1. | A single thin line along the walls at her plane. |
| **4 Flat and felt tip** | Drawn flat: rock and sand each one flat tone with a whisper of their own colour, no layers, no texture. | None: one flat light, no shading, no caustics. The stippling does all of it. | No blur below her plane at all, and the water a lighter veil (about half), so the stippling under it reads; the tall tops still blur. | Felt-tip stippling states the depth and the shade: small dots, at most one to each 0.13 m cell of a grid on the picture plane (so they keep one spacing on screen and never swim over the reef), each a little off its cell's middle and its own share of the tone: the darker the tone, the more of them are drawn and the fatter they are (never under a pixel across). Sparse just under her plane, crowding down to about 18 m; faces turned from the sun and the walls' cast shadows the same, the darker the shade. Sunlit tops stay clean. The walls are pocked like a sponge: holes and craters of two sizes (up to about 1 m and 0.45 m across their balls, about half the cells holding one), each a round shaft straight into the wall, its mouth where the wall cuts a ball hidden in the rock, with a fine lip on the side toward the sun (open on the lit side). Inside, what the eye sees down it from the camera's angle: half are shallow dishes (their side, then a pale bottom); a third deep pits (their side stippled darker the further down, going solid black where the eye loses it); one in six go right through the wall (their side, then the pale lit water beyond). |
| **5 Felt tip over the reef's colours** | The game's own: its textures and colours, untouched. | As 4: one flat light, no shading, no caustics. | The game's own: below her plane the reef blurs and sinks into the depth's water (so the stippling down there softens away with it). | As 4: the stippling and the sponge's holes. |

Creatures, kelp, Clementine and the HUD keep the old look in every study: only the reef and the water are repainted.
