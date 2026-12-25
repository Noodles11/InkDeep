# Art looks

The game has one look: **the minimal reef on paper** (once "look 8", 0.268.0), drawn on 2D canvases from an overhead,
orthographic camera. Since 0.353.0 it is the only one: the painted look (0), the studies (1–5), felt tip and highlighter
(6), watercolour (7), the "original" visual style, the `reef_art` global and every `--look=`, `--spatial-*`,
`--canvas-*`, `--paper-mesh`, `--paper-spatial` and `--cpu-reef-lights` comparison flag were removed, with the hand
tilt of the camera (the view is always overhead). Git history before 0.353.0 keeps them. `ArtLook` (src/Game/Fx) now
holds only the stamp roughness and the environment globals.

## The minimal reef

The paper branch renders streamed reef tiles from horizontal sections of the same volume used for the chart and swimming. Each sheet draws rectangular patches covering rock and its margins. Open water submits no terrain geometry. Cached 2D masks classify the interior and exterior of each sheet conservatively. Edge cells use the rounded field directly, and tiles covering secrets always use the live field. The cap and contour follow the swimming plane continuously during a dive. Since 0.276.0 the sections are cut by the field read smooth across (Catmull-Rom through the lattice, `reef_section_density_smooth`), as the shoreline her beam stops at (`ReefLightContour`), so the rock's edge lies on that rounded line, not on the lattice's straight facets.

0.268.0. The painted game with its reef drawn as plainly as it can be; the reef's
generation, its boundaries, the crystals, the places (clams, shops, wells, ways down), the creatures, Clementine, her
light and the darkness all work and look as in the painted game.

- **Drawn on watercolour paper (0.270.0, `topdown_post.gdshader`'s `paper_tint`, `paper_tooth`, `paper_paint`):** the
  open water is the bare sheet, a soft sea-green in the shallows drained to grey as the menace rises (`reef_menace`),
  with a cold-pressed tooth (rounded bumps, finer ones on them) over everything, all fixed to the world.
- **The rock one pigment on it,** a deep blue-green drained to near-black with the menace, laid on as granulated dots:
  set closer where it is denser and settling in the paper's hollows, so a shape reads as a smooth gradient of dots inside
  its outline (as a stamp's ink does). How dense: full over her plane (its flat tops a little thinner, so a mass is
  darker toward its rims); thinning with its depth under her plane, evenly to a sixth 16 m down, and every 3.5 m (two sheets) a clear step darker in five tones of even perceived steps, the deepest (14 m on) in the full pigment (0.281.0; they paled and were gone by 8 m), its walls a shade denser than its
  tops. No blur and no haze sheets: the depth is in the dots. No wash, streaks, grit, fans or textures of the stone.
- **Crisp at her plane, thinning below it:** the density is read per pixel (`paper_density`), so the rock at her plane
  of motion ends on a sharp outline against the bare sheet. Thinning pigment (sparser and paler dots) is kept as the
  graphic device for what lies under that plane, fading out with its depth, never to blur an outline.
- **Plants and fish as stamps** (`ArtLook.Stamp`: in look 8 `reef_fish`, `anemone`, `FloraView` and `FaunaView`
  write roughness 0.42, which the post reads back): each its own crisp outline, inside it its own hue deepened to a
  pigment in granulated dots, densest at its rims where it turns away, thinnest where it faces up. Creatures of the
  corruption keep their ink. (Godot 4.7 keeps a material's roughness in the normal buffer's alpha as is, 1 minus it for
  what moves: `paper_tagged` reads it back so.)
- **One line only, the contour:** the reef's smooth outline at her plane (`reef_plane_line`) stays, with the wavy glow
  her beam throws where it meets the wall. No hatching on the cut through the rock, and no shoreline
  (`passage_shoreline` discards for look 8: cut from the voxel mesh, its flat faces drew straight, right-angled
  strokes in her light that read as construction lines).
- **Light pales the pigment:** wherever any light falls (her beam, a lumen, a lamp), the sheet's pigment, rock and open
  deep alike, washes up to 60% toward the bare paper (never darker), so a lit wall reads paler as well as uncovered.
  Stamps and creatures' ink keep their own colour.
- (0.268.0's flat slate with a depth gradient, `visual_study.gdshaderinc`'s `minimal_stone` and `paint_minimal`, is what
  the reef's own surface shaders still draw where the post does not repaint it.)
- **No decoration:** no habitat things, coral, kelp canopies or fans (`LevelView.GrowSeaDecor`, `BiomePropView.Show`;
  0.321.0 took back the fronds, which read as black weed all over the reef). The biome landmarks and light-reactive
  plants still draw.
- **The paper:** the ink look's grain over the whole picture (`fisheye.gdshader`'s `grain`, `Fisheye.InkGrain`: a
  fine tooth, fibres and a sheet's unevenness).
- **A dark mask over it all, the lights smooth cutouts in it:** dark as the painted game, less so where nothing
  lights it (`reveal_paint` keeps half of the unlit reef instead of 3.5%; 8% before 0.297.0), so the reef's contours
  are still seen, with a little difficulty, in the darkest places.
- **The rock a little desaturated out of her beam** (0.297.0, `reveal_paint`): only the rock (not the water, not a
  creature), its brightness kept; her beam gives the rock its full colour where it falls (0.349.0: and her glow,
  `reef_paint_lit`; before, the beam alone; a lumen's light did too from 0.349.0 to 0.360.0). Where a light reaches, the sheet shows as it is, tinted by it, with only a breath of the light's own
  glow (half of her beam's, a fifth of the others'), so her light stays the warm one.
- The reef's own surface shaders (`topdown_ground`, `reef_rock`: `art_minimal`) draw it the same way where the post does
  not repaint it.

Since 0.281.0 the minimal reef is painted in flat colour by its depth under her plane (no flecks, no paper tooth). It has two palettes: warm (her plane's rock an ochre, a step lighter a sheet up, to sand; the layers under it rust through rose to a plum at 18 m) and cool (a muted green at her plane, sea green through teal to a deep blue). Since 0.349.0 the light chooses between them (`reef_paint_lit`, `reef_warm`): where her light falls (her glow, her beam) the reef is warm, out of it cool, the change soft at the lights' edges; a crystal's or a spring's light does not warm it. Since 0.361.0 a lumen's light is plain: it brightens the reef 2.6 m round it (× up to 1.6, `reef_plain_lit`, `ReefWarmLights` listing it with a negative strength) and keeps its colours (from 0.349.0 it warmed it). The F1 menu (`reef_palette`) can hold either palette instead (0.339.0 to 0.348.0 the warm one was the default everywhere). The open deep is the same run carried on 5 m past the deepest layer (23 m: plum, or navy) and follows the light the same way; the corruption drains it toward grey. Her beam (white by default) brightens what it lights and tints it with its colour, the layers seen through it.
Over her plane as many sheets rise as lie under it, each only a faint dark veil (0.285.0; `paper_sea_layer_above`, laid
in `passage_frame` over everything drawn, her too): denser deeper in the rock, its edge softer and the veil fainter the
higher the sheet lies, so the whole stack darkens by at most about a third and only the rock overhead's soft shape
shows. Each also draws its shoreline (0.338.0): a line about 1.5 px wide at half strength, lightening what is under it,
fading out toward the top of the stack; a sheet just risen past her plane eases in over its first 1.75 m, and the
deepest sheets sink into the open deep's colour over their last 3.6 m, so a dive moves the stack without pops. Since
0.341.0 the sheets under her plane draw the same shoreline (`paper_sea_layer`, carried in the sheet canvas's alpha over
1 and laid on the rock after its defocus: `reef_shore_over`; since 0.342.0 its stroke darkens with the depth, lighter
than the rock near her plane, a shade darker than it from 10 m), easing in over the first 1.75 m under her plane and fading
with the fog; that fog thickens with the depth (`reef_layer_fog`: 0.9·t^1.5 of the open deep's colour, all of it at
18 m). The sheets under her plane are out of focus the deeper they lie, from her plane's crisp rock to the deepest
drawn (18 m) blurred 16% of the screen's height wide (`study_deep_blur`), along a curve (`reef_deep_focus`: t^1.5,
0.345.0) so the first sheets stay near crisp and those under the fourth (7 m) blur wide (24 taps, each counted only
as far as its own layer blurs, so every rim softens both ways by its own depth's width). (0.345.0 to 0.362.0 a growing
share of a sheet's rock was dithered out to the open deep's colour before the blur; on the paper canvas the fog's grain
below replaces it, the old 3D pass kept it until 0.389.0: no specks on rock anywhere now.)

**Cool water, gold light** (0.368.0, `reef_palette.gdshaderinc`; design:
docs/superpowers/specs/2026-12-19-cool-water-gold-light-palette-design.md): the view's palette in one file every pass
reads. Value is the hierarchy: the water a sea navy, darkest; her plane's rock a slate sage, mid-value, the strongest
contrast against it; each sheet under her a clear step nearer the water (`reef_layer_fog` t^1.1); the sheets over her a
pale cool sage. Hue is an analogous cool run; the one warm colour is her light: where it falls the rock turns gold
(the warm ramp), its rims catch a gold rim light (`REEF_RIM_GOLD`, her plane's line and the sheets' strokes), the water
only a lighter navy (never warm) and her beam's light on the world is warmed toward her gold (`REEF_LIGHT_WARMTH`, any
LightHue). Saturation in three tiers, the world's only greying (paper_water, before the lights are laid on): 60% out of
her light, 82% in her bubble, all in her beam (0.297.0's extra greying of unlit rock is gone); the beam's upgrade colour
tints the rock it lights at 0.3 (was 0.9). The extras take roles: shadow and veil of the sheets over her a deep navy
(`REEF_SHADOW`), their grain a pale cool haze (`REEF_HAZE`), a cave's mouth a cool white (`REEF_CAVE_MOUTH`: an
opening, not a light); the final pass's shadow tint a cool sea grey (was an indigo push that turned the water violet)
and its vignette darkening into the water's navy (`REEF_VIGNETTE`), not black. (0.419.0: the darkness of all these colours moved to the light
map, "The bright board" below; in her light the open water is as bright, only warmer.) The beam's own cone (her_beam_volume) is
the light system's: its spectrum and the water's absorption, untouched.
(0.377.0) **By the dive's depth** (`reef_depth_tone`, set in `TopDownMain.ApplyLook`: 0 at Depth 1, 1 at Depth 11):
the cool run is three keys, mixed by it. In the first depths her plane's rock is a pale, sea-lit underwater sand (the
sheets over her a paler sand), the sheets under her sinking through turquoise, the water a clear deep turquoise; at the
middle the slate sage and sea navy above; at the bottom a darker indigo (rock a dusk violet-blue, water near-black
indigo). The warm (lit) colours are the same at every depth. `reef_drained` greys the palette by 0.6 × the level's
menace (1.2 × before), so the deep keeps its indigo.
(0.378.0) **The sheets at the run's pace**: a sheet `under` metres below her plane is the rock of the depth that many
metres deeper (`reef_cool_rock(tone + under × REEF_TONE_PER_METRE)`, a depth's step of 1/10 over the 8 m LevelDrop
between depths), over her the same pace upward toward a paler sand; so the sheets differ only as much as the levels
darken going down, and under her they fade into the water by `reef_layer_fog`. In her light every sheet turns the same
gold. The tone is eased from one depth to the next through a dive or a slide (`SetDepthToneBetween`), so the colours
change smoothly as she sinks. **Rough, porous rock** (`rock_texture.gdshaderinc`): every sheet's rock is shaded 75% to
112% by a texture fixed to its own sheet (a broad mottle, a grit, soft pits 5-15 cm across, each a value noise): under
her plane in paper_water (by its parallax, fading with its fog), over it in paper_sea_layer_above (carried in the
canvas's green, 0.02 + 0.98 × it, for passage_frame's fill; the green is no longer drawn as a veil).
(0.379.0) **Depth of field both ways.** Under her plane a sheet's shoreline is drawn into its colour before the blur
(paper_water's paper_layer), so it blurs with its sheet, and the blur grows as `reef_deep_focus(t) = t^1.3` (was
t^1.5); the open deep takes the deepest blur, so a sheet's edge spreads out over the water. Over her plane
passage_frame blurs the sheets' canvas (`sheet_soft`: 16 taps) by the highest sheet within reach, `ABOVE_BLUR` 0.9 m
across at the top of the stack × height^1.1: fill, texture and shoreline alike; a cave mouth's crisp widening stays
only on the low sheets. The plankton specks stay crisp. The sheets over her plane are no longer hatched.
(0.380.0) **Her beam by its reach** (`beam_reach.gdshaderinc`): the light her beam lays on anything is scaled by how
far it has gone, `beam_reach_power(reach) = mix(0.42, 1.7, exp(-3.2 × reach))` (reach: distance over the beam's range;
about today's at a quarter of it, 1.7 × at her bell, 0.45 × at its end), and spread the further it goes: its edge
softens toward the middle (`beam_reach_spread`, up to 80%). In `reef_beam_sample`, so the water, the rock, the sheets,
the walls it meets and a ruby's contacts all take it; and in her_burn's `hb_beam` for the creatures' bodies (their
reveal, `hb_cone`, is unchanged). The title's beams keep their even light (`BEAM_NO_REACH`).
(0.381.0) **A crystal lights its corner** (ReefDarkness `CrystalLight` 1.6, was 1/3; its colour paled 45% toward white,
`CrystalPale`): round a glowing crystal the dark is lifted almost as in her glow, the water round it lit in a soft halo
of its colour, so shattering it for its shells darkens that corner. Its reach (7 m) and the sim's light are unchanged.

**The rock's hatching** (0.366.0, `rock_hatch.gdshaderinc`; (0.379.0) her plane only, no longer the sheets over it): her plane's rock and every sheet over it carry the
minimap's hatching just inside their outline (bundles of short parallel strokes, each ~10 px bundle at its own angle, a
ragged band about 12 px deep, fixed to the rock), stroked in that sheet's own outline colour and shown as its outline
is. They never overlap: a higher sheet covers the hatching and outline of every sheet under it wherever it has rock
(paper_sea_layer_above writes its hatching in the red below 0; passage_frame strokes it like the line, never as a cave
mouth), and her plane's hatching (reef_shoreline `hatched`, paper_shoreline) gives way wherever a sheet over her is
seen there.
(0.406.0) Where no light falls, her plane's line and hatching are drawn thin and violet round her (3/4 of the screen's
height across), under the unseen sheets over her too (`reef_shoreline` `dark_*`).
(0.367.0) A sheet's outline and hatching are in the colour of the sheet under it (`reef_layer_colour` one
`REEF_SHEET_STEP`, 1.75 m, deeper, warmed by her light there as the rock is): her plane's in the first sheet under her
plane's colour (paper_shoreline's `layer_tint`, her light's white still taking it over near her), a sheet over her in the
colour of the sheet under it, her plane's for the first (paper_sea_layer_above writes that sheet's height in the blue
where it strokes, where it has no grain; passage_frame strokes in it; a cave's mouth keeps its bright stroke).

**Out of her light, less colour** (0.366.0, paper_water): out of her bubble of light and her beam the world (the water
and the reef's sheets) keeps only 60% of its colour, mixed toward its own grey; creatures, lights and lines keep theirs.

**The fog's grain** (0.363.0, retuned 0.364.0): every sheet but her plane's rock wears fine specks, laid over all the
sheet shows, crisp over its blur, and fixed to the sheet so they move with its parallax. It is there to cover the
sheets under her; over her it is only a touch. Under her plane they are the open deep's colour, their share of the
sheet's cells 0.9 × √(depth / 18 m) (20% a metre down, 45% at 4.5 m, 90% at the deepest drawn) and each 25-45%
opaque just under her to 55-80% at 18 m (`reef_fog_speck`, 0.05 m cells, in paper_water after the blur, placed on the
sheet by `eye_at` and `paper_sheet_parallax`). Over her plane they are a pale sea blue, 3% of the cells just over it to
1% at the top, each 15-30% seen (paper_sea_layer_above writes them in the blue, passage_frame lays them).
(0.365.0) They cover the whole screen, not only her bubble of light: the open deep's pixels take the deepest sheet's
grain, and out of her bubble every pixel does (blending to it as the bubble fades), so the grain never draws the sheets
she cannot see; under her plane each speck is the water's colour a shade lighter (× 1.3) so it shows on the water.
(0.376.0) **No specks under her plane any more**: a sheet there simply fades into the open deep the lower it lies
(`reef_layer_fog` = 0.99 × (depth / 18 m)^0.85: about 86% seen a step down, 45% at 9 m, 1% at 18 m and under), so the
deepest are still felt rather than seen. The pale specks over her plane stay, as plankton that shows the parallax.
(0.389.0) **No specks on rock at all**: the overhang's grain is gone too, and the water's motes (ParallaxMotes,
`water_motes.gdshader`) are half as strong and drawn only over the water: none over her plane's rock, a sheet under
her as far as its fog lets it show, or the overhang where it is drawn.

**Her bubble of light** (0.350.0, `light_bubble.gdshaderinc`): the sheets under her plane and over it show only round
her. Out to 2.5 m from her they are whole; beyond, they fade softly (an eased curve on an eased curve) to nothing at
9 m, their shorelines more slowly, to 12 m. Under her plane a faded sheet sinks into the open deep's colour
(`reef_under_bubble`); over it the veil and its lines go. Her plane's own rock is always drawn. (0.369.0, the paper
canvas) The sheets under her plane are drawn whole everywhere, with their shorelines (`reef_under_sheet`); out of her
bubble the highest sheet over her at each point (its height in the above canvas's blue; the canvas's grain moved to the
red under -0.8) is filled with its own flat colour, lighter the higher it lies (`reef_layer_colour`, greyed to 60% like
the world out of her light), fading in as the bubble fades out; it moves with its parallax, and her plane and the
sheets under her show only where no sheet over her covers them. (0.370.0) Under an overhang the fill is only 40% seen,
so her plane's edges show through it: she counts as under it as she nears it, eased from 3 m off its edge
(`UNDER_BUFFER`: the sheets' veil looked for on rings 0.75-3 m round her, the nearer the stronger), and the same eased
measure now drives the fade of the sheets round her under the rock. (0.371.0) **The bubble is gone from the paper
canvas** (the 3D pass keeps it): the sheets over her are drawn everywhere with their lines, hatching and shadow, the
highest one at each point filled 70% seen (`OVERHANG_FILL`, 0.375.0; 90% in 0.371.0), 5% (50%) when
she is under it or within 5.5 m (4.5 m) of its edge (`UNDER_FILL`, `UNDER_BUFFER`); her plane's hatching is covered wherever a
sheet over her has rock; the world keeps 82% of its colour in her glow and the lumens' (`reef_warm_lit`), not in a
bubble round her. (0.388.0) **Under the overhang it is dark:** the same eased measure is taken on the CPU
(`ReefStreamer.Overhead`, the sheets' density over her plane on the same rings out to 5.5 m) and set as
`reef_overhang` (0..1). The overhang's fill, shadow and lines fade out whole (`UNDER_FILL` 0); the water and rock take
the deepest depth's colours (`reef_tone`); no light falls from above and what no light reaches keeps 15% of its usual
half (`OVERHANG_DARK`, `reveal_paint`), so only what her beam, her glow and the lights reach shows; and the sheets under
her fade and blur from the bottom up, the fog's end lifted from 18 m to the third sheet (5.25 m, `reef_fog_end`, also
`reef_deep_focus`), so two sheets show and the third is as faint as the deepest otherwise.
(0.390.0) **Twelve sheets under her, three over her:** under her plane the reef's own sheets to 21 m (`ViewBelow`,
`REEF_FOG_END`), the first crisp and the rest blurring to the twelfth wholly (`reef_deep_focus` from REEF_SHEET_STEP to
the fog's end), the fog 0.75 × (depth / 21 m)^0.85 so the deepest stays a quarter seen as a backdrop (0.99 under the
overhang). Over it only `ReefStreamer.OverSheets` (3) sheets `OverStep` (2.92 m, 5/3 of a sheet step) apart, fixed to
her height: a whole-tile quad each, cut to its rock by `paper_sea_layer_above` at the sheet's own height
(`free_sheet`); the first crisp, the second blurred 0.35 × `ABOVE_BLUR`, the third whole. Only they make the overhang
(`ReefStreamer.Overhead` and passage_frame alike). (0.391.0) **Only over water, no buffer:** no rings or `UNDER_BUFFER`; passage_frame fades the overhang's fill by the
same `reef_overhang`. (0.393.0) **Deeper the further under:** the measure is the share of her plane's water within
2.5 m of her (48 points spread evenly over the disc; her plane's rock left out) that one of those sheets covers, so a
half at the overhang's edge and whole 2.5 m in (`OverhangReach`), eased over 0.15 s (`OverhangEase`).
(0.398.0) **The dark by place, as in nature:** the dark under the overhang (`reveal_paint`'s sky and `OVERHANG_DARK`)
no longer follows how far she is under it but where each point lies: `reef_overhang_at`, a 72 × 56 grid of 0.75 m cells
round her (`reef_overhang_map`, TopDownMain.StepOverhangShade, 14 rows a frame, built again every 1.5 m she swims or
0.5 s), each the share of her plane's water within about 3.5 m that the sheets over her cover
(`ReefStreamer.OverheadRows`/`OverheadShade`: a box blur twice over; rock with rock over it takes the shade of the water
beside it, rock open above stays lit). So the dark deepens the further in under the overhang, the water past its mouth
and under a hole in it is softly lighter seen from under it, and from outside the water under it is as dark as from
inside. Only the overhang's fill fading (`reef_overhang`) still follows her.
(0.416.0) **The water past the overhang shines in:** the deepest depth's colours and the lifted fog no longer take the whole
screen when she is under it (0.388.0's `reef_tone` and `reef_fog_end` are gone); from under it the open water, its rock
and its sheets look as they do from outside, and only the overhang's own shade is dark. The shade is blurred once more
after its spread over the rock, so no square steps show.
(0.394.0) **Solid and dotted, six sheets under her:** `OVERHANG_FILL` 1 (was 0.7), so only the highest sheet over her
shows; its rock texture is taken from the crisp canvas wherever the sheet has rock (the blurred one only past its
edge), so the dots stay sharp over the blur; the stack's top fade in `paper_sea_layer_above` is gone. Under her
`ViewBelow` and `REEF_FOG_END` are 10.5 m: six sheets, the sixth wholly blurred and a quarter seen.
(0.395.0) **Only the highest:** the above canvas holds only the highest sheet at each pixel; passage_frame's blur
(`sheet_soft`) now takes the pixel's own sheet in place of any lower one it samples, so a lower sheet never blurs into
a higher one (the higher one's blur still spreads over the lower).
(0.396.0) **Blotches as a mask, dithered:** `rock_blotch` (rock_texture.gdshaderinc: warped value noise at 0.14 /m,
about 7 m blotches, seeded per sheet: band × 12 + sheet under her, 1000 + k over her, 0.5 her plane) replaces
`rock_texture`'s shading. `rock_blotch_cover` makes a dark blotch 35% filled, a light one whole, and every cover is
drawn by a 4 × 4 ordered dither (`paper_dither`): the sheets under her discard their uncovered pixels in the canvas
(`paper_sea_layer`, their lines kept), so the next sheet shows in the holes and the deep ones blur it smooth; her plane's
rock takes the colour of the sheet under it there (paper_water); the overhang's cover (its blurred edge × `OVERHANG_FILL`
0.75, 0 under it × the blotches) is dithered over what lies under it (passage_frame).
Further:
- **Under the rock:** when a sheet's veil covers her, what lies over her fades to 15% within 2.5 m of her, coming back
  by 5.5 m (`passage_frame`), so only the rock over her clears, not each sheet whole.
- **Its shadow:** an unfaded sheet over her casts a soft shadow down the screen (its cover 0.45 m up, blurred 0.5 m,
  13% dark) on what lies under it, so the eye reads "over me" before anything fades.
- **Cave mouths:** a shoreline over her plane's open water (no rock at her plane within 4 px) is drawn thicker (widened
  1.5 px) and brighter, so the eye finds the opening without seeing the cave.
- **Line widths:** the higher a sheet, the thinner its shoreline (half as wide at the top of the stack over her plane;
  half again as wide at the bottom under it).
- **The highest covers (0.355.0):** the sheets over her plane draw on a canvas of their own
  (`PaperSeaCanvas._aboveCanvas`, `paper_sheet_above_canvas`), each replacing those under it wherever it has rock
  (`paper_sea_layer_above`: veil in green, shoreline in red, fading in over its first step and out near the top of
  the stack). Under a massif only its outer outline shows; a lower sheet's rock and shoreline only where it sticks out
  past the sheets over it. The veil is the top sheet's alone (0.1, no longer summed).

Her plane's own rock is cut by the same smooth
contour as the sheets, the shoreline and her beam (0.285.0: the lattice's tetrahedra had drawn it in straight and 45°
edges). The overhead camera draws the exact swim-plane cut and parallax sheets on a depth-ordered 2D canvas. The cut stays registered to the beam and collision during a dive. A depth pass feeds the resulting heights into the existing water, lighting and occlusion passes. Secret-cover tiles use live volume sampling. Every patch is cut by the reef's smooth contour at its own sheet's depth (none drawn as a whole square), and the sheets lag behind her plane as the view moves (parallax as if seen from 70 m over them), so several layers read below her (0.281.0). Entering a portal switches back to the spatial sheets.

## Actor rendering

The overhead paper view rasterizes Clementine's animated bell in a small HDR canvas. A sprite takes the original bell's place in the lighting and post-processing order. Her ribbons use planar vertices with a height channel. The overhead shell is a flat circle for round Murklings, a rounded triangle for rammers, a rounded bar or horseshoe for magnets, and a thick hooked strip for suckers. The strip pinches into two comma silhouettes during division. A Backwake stretches its circle into a dithered tear behind its motion, and its ink trail follows the same planar course on retreat and return. The draw, beam contact, shadows and shatter read the same posed silhouettes.
Use `--dbg-sucker` or `--dbg-backwake` to spawn and illuminate that Murkling near Clementine for captures.
An elite Murkling (0.358.0) wears one violet outline of its own shell for each modifier: the battle cry's ripple
(`paper_murkling_ripple`, coloured by its `rating`) held still at full strength, each 0.13 m farther out than the last,
drawn on the actors' paper canvas like the ripple, and only while the shell shows. Use `--elite` for four round her.

A collectible shell (`nautilus.gdshader`, 0.372.0) keeps its silver unlit, 70% as bright as in her light (only its
sheen and glint need light). When her beam (any of her rays) first finds it, it flashes once as a lumen does now and
then (`LumenClouds.Spark`, the same X of light in pale silver); again only after it has been out of the beam.
Use `--dbg-shells` for four round her.

The overhead effects use 2D mesh vertices. Projectiles and dash afterimages keep their original light
shaders and use the world depth pass. Shatter cuts the face seen from above and carries height with each
vertex so the pieces still shade and disappear behind reef walls; (0.398.0) they no longer fly: the freed core burns
the shell out where it fell, dithered from its middle to its edge behind a white-hot front.

**The water's paper grain** (0.398.0): every pixel of the water is a little lighter or darker by turns (±10% of its
colour plus ±0.011, so the dark deep shows it too; `paper_water`'s `paper_grain`, `paper_grain_floor`), laid again
over the blur toward the screen's edges (`passage_frame`), so the whole sea reads as one sheet of paper.

Loose and dropped lumens are clouds of glyphs, each with its own faint, big additive halo pulsing on its own phase (0.348.0); a gathered one blinks out on its own. One her magnet draws to her leaves a short near-white neon line behind it, her shots' afterimage (0.386.0, `LightTrails.Follow`). Murkling cores keep their own light and pulse. Vaults, their bursts, the shop's light orbs, and Bubble Shield use a planar cap with the original film shader.

Dive funnels and crystals use planar geometry in the overhead view. Depth follows the funnel's slope
and the crystal facets so the reef still occludes them. Crystal clusters submit their facets together
and cast the same shadows. The title's tilted camera uses the spatial surfaces.

**The window in a funnel (0.434.0, `FunnelWindowView`, `canvas_funnel_window`):** one quad a funnel on the actors' canvas,
under her. The rock of the depth below is a 72 × 72 map of its contour (`FiniteReef.RockBelow`, read off the main thread),
drawn as an outline and a faint fill in the biome's tint; the pictures over it are grey captures (`assets/funnel`), tinted
here, each colour channel read a little further out than the last toward the rim. All of it is bent by the same spiral as
the water (`funnel_spiral`) and wound toward the throat. Her beam going down it lights it all (`into`), her light on the
spot more. 0.1–0.3 ms on the GPU (RTX 3090, 2560 × 1440). To make the pictures again after a change of look, build the game and run
`tools/funnel-pictures.ps1` (its captures: `--picture=name,metres`, TopDownMain.Pictures.cs); `--at=side0n` (s, e, w)
captures a funnel lit from a side.

Boss rigs and their arena effects use planar vertices in the overhead view while keeping the animated surfaces' depth.
The Hollow Moon shares vertices between adjacent ribbon segments and batches its attack warnings. The boss materials
still use the same poses, light and reef depth.
For a repeatable fight capture, use `--depth=11 --at=boss-near --fire --dbg-moon-phase=4`. With `--dbg-perf`,
each timing sample reports how many of its frames were spent in active boss combat.

Since 0.401.0 the reef fish, their anemones and the plankton blooms are drawn on the paper canvas itself
(`canvas_reef_fish`, `canvas_reef_fish_blur`, `canvas_anemone`, `canvas_plankton_bloom`), each on a reef layer
(`PaperLayers`, `paper_layer.gdshaderinc`): the sheets' parallax on its transform, rock over it hiding it, the fog, her
light and the blur of the sheets at that depth (under her the deep focus curve, over her the over-sheets' blur). A fish
off the layers in focus is a soft oval of its colours spread by the blur; a bloom averages its cloud over a disc of
the blur. Their 3D drawing is kept for the tilted camera. Pufferlings use planar vertices with a depth channel for the
original fin strokes, banking and puffer inflation. Paper fish schools upload each group's poses together. Look 8 streams kelp canopies and coral fans as
instanced planar ribbons. They move with the reef's parallax, including the foliage in the band below a dive.
Giant kelp and fluorescent coral use the same planar format with depth while reacting to light. The Kelp Forest's
groves (0.385.0) are 2D ribbons on the actor canvas: dark olive blades with a midrib, gold where her light or the
reef's warm light falls on them, fogging and draining with depth like the reef, cut away under rock above them. Abyss kelp keeps
its shader-driven sway.
Use `--dbg-pufferling --dbg-follow=mob` to frame a pufferling near the start.

Look 8 stores interactive scenery on planar meshes with height for its existing light and depth passes. Clam valves,
pearl outlines, crab claws, tumbling pot shards and relics use the same poses. Mirror plates and lightglass use their
original optical rules, reflectivity and translucency. Seals keep their carvings on the moving walls.
Use `--at=mirror` or `--at=lightglass` to frame the beam
meeting one, and `--dbg-vases --at=vase --fire --pearls=ink_sac,hammerhead` to capture a breaking pot.
Enclosed floors, cut surfaces, roofs and doorway pieces use the same planar vertex format with their original
heights and normals. The camera's depth and lighting passes still draw these solid surfaces, including their
shadow casters, roof fades and portal cuts.

## The 2D canvases

Every canvas below is the only path the game draws with (0.353.0: the comparison flags are gone); each needs a
RenderingDevice, so a headless run draws none of them.

- **Reef sheets** (`PaperSeaCanvas`): the streamed reef's parallax sheets, swim-plane cut, shallow lip and lit
  shoreline as canvas items. The cut and lip write their own channels of the sheet texture, which the depth bridge
  hands to the 3D scene so actors and shadows share one depth test.
- **Water** (`PaperWaterCanvas`, `paper_water.gdshader`): the underwater backdrop on an HDR canvas, from the sheet
  heights, the overhead world transform and the same beam, sky, point-light and water-motion fields as the 3D pass.
  `PaperWaterResolve` composites it into the HDR scene before the transparent draw; bloom and exposure still run on
  that scene.
- **Lights** (`PaperLightField`): point lights and crystals mixed on the GPU, from the simulation's shadow rays.
- **The light map** (0.417.0, `LightMap`, `light_map.gdshader`): the light at every point of her plane in view, from every
  source at once: 0 pitch dark, 1 the paint as it is, in the light's colour (RGB), and her own light there (alpha), which warms the reef's colours. `light_level.gdshaderinc`
  (`reef_light_at`) is the one rule: the light from above less the roof's and the overhang's shade (`reef_from_above`),
  `PaperLightField`'s lights, her beam; a new source is added there. Half the screen's resolution, half-float, 16% wider
  than the screen (what the sheets' parallax draws in from past its edge), drawn every frame (about 0.1 ms).
  - *What reads it* (0.418.0, `light_map.gdshaderinc`: `light_map_at`, `light_shade`): fish on every layer,
    kelp, the colour of the reef's lines and of the sheets' edges over her, thrown orbs and corrupted lumens. In the
    dark (under a roof or an overhang) fish and kelp are as dark as the water round them.
  - *What reads the same rule, not the map*: the water and the rock (`reveal_paint`, at full resolution for the beam's
    edges), and through it all solid scenery and creatures drawn in 3D.
  - *What still reads her rays themselves*, for the side the light comes from, which a map cannot tell: a Murkling's lit
    rim, the reef's edge where the beam meets it, the Hollow Moon and older corrupted bodies (`her_reveal`).
  - *What it never darkens*, shining by itself: Clementine, lumens, cores, plankton blooms, shots, the HUD.
  - The title screen has no map (`light_map_on` false): the day's light, her own measured in place. The simulation keeps its own light on the CPU (exact and repeatable).
    F4 or the F1 menu shows the map.
  - *The bright board* (0.419.0): `reef_palette` paints rock and water evenly bright at every depth; the dark is the
    light's alone. From above comes `reef_daylight` (0.72 at Depth 1, 0.50 halfway, 0.32 at the deepest), halved down to
    the fog's end on the sheets under her (`REEF_DAY_SHEETS`) and 0.2 of it in the open deep (`REEF_DAY_OPEN`). Her beam
    and glow lift it to 1; any other light (`POINT_LIFT`) and a lumen (`LUMEN_LIFT`) to about half, tinting what they
    light, so nothing out-glows her. (0.420.0: what she has banked, falling through the light spring's hole, is her own
    light: to 0.8, `WELL_LIFT`.) To make a depth lighter or darker, change these numbers, not the paint. Objects the
    3D pass draws and corrupted orbs carry their depth's dark in their own paint and are only shaded by roofs and
    overhangs (`day` 1, `light_shade`).
- **E-ink** (0.430.0, `eink.gdshaderinc`): the reef where none of her light falls (`eink_share` of her own light, the light
  map's alpha). One rule for the water and rock (`paper_water`), her plane's edge and hatching (`paper_shoreline`), the
  sheets over her (`passage_frame`), fish (`paper_layer`) and kelp (`canvas_kelp`).
  - *The page*: `EINK_STEPS` (8) greys from `EINK_INK` to `EINK_PAPER`, dim enough that nothing out-glows her, the steps
    dotted by the blue-noise map (`eink_threshold`). The dots lie on their own sheet and slide with it in whole pixels.
    What swims or sways is smooth grey: dots would crawl over it.
  - *Depth*: a tone for each sheet (`eink_sheet`, `EINK_NEAR` to `EINK_FAR`, the open deep `EINK_OPEN`), and
    `eink_relief`, from the sheets' heights alone: the light comes low from the top left, a sheet a metre higher throws
    `EINK_THROW` metres of shadow, the foot of a wall is darker (`EINK_FOOT`), a rim that faces the light paler
    (`EINK_RIM`). Seven steps, two reads each.
  - *Light*: `eink_light` turns the light there into tone by the eye's curve and never to nothing, so the reef stays
    legible in the dark. Another source's colour reaches the paper at `EINK_TINT` (0.35) of its strength.
  - *Solid things* (0.435.0, `eink_solid`, laid in `topdown_post_shared`): a clam, a crab, a wreck's hold, a receiver is
    never darker than a tone of paper by the way it faces: grey out of her light, its own colour in it. Before, they were
    black holes in the page.
  - *What it leaves alone*: Clementine, lumens, cores, shots, blooms, crystals and corals themselves, the corruption, the HUD.
- **Enclosed terrain** (`PaperLevelSheet`): ground, hatched cuts, cave lids, tunnel roofs, sealed walls, the rock
  beside their gates, cave-mouth roofs and draining sand covers as height and normal buffers, clipped to the
  visible footprint. The surface receiver writes the scene depth with the reef lighting, ink and portal cut.
- **Actors** (`PaperActorCanvas`): Clementine, Murkling shells and cores, their wake and feeding tube, shots,
  afterlight, dash and arm afterimages, particles, fragments, lumen clouds, glyphs, light bombs, bubble films, boss
  telegraphs, ink blooms, corruption projectiles, floor washes and unlit transparent scenery, each tested against
  the scene's depth. The Hollow Moon's bell, ribbons and telegraphs too.
- **Opaque solids** (`PaperOpaqueCanvas`): boss skins, clam valves, relics, crab bodies and untextured plants in a
  shared screen-space raster that keeps the nearest part per pixel.
- **Frame** (`passage_frame.gdshader`): radial focus, the sheets over her plane, her bubble of light, colour grade
  and the ink flood under the HUD.

**Still drawn through 3D** (the work left for the port):
- the water backdrop and post (`topdown_painted_post`) in enclosed levels and wherever the sheets are inactive;
- a passage portal's view (the streamed reef switches back to its spatial sheets while one is open);
- special materials, transparent boss surfaces and the shared lighting and shadow receiver;
- the shadow maps, still cast by the old terrain meshes and the actors' original poses;
- the title screen, whose sea keeps a tilted perspective camera (its bell and shots are projected through it).
