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
  creature), its brightness kept; her beam gives the rock its full colour where it falls (0.349.0: and her glow and a
  lumen's light, `reef_paint_lit`; before, the beam alone). Where a light reaches, the sheet shows as it is, tinted by it, with only a breath of the light's own
  glow (half of her beam's, a fifth of the others'), so her light stays the warm one.
- The reef's own surface shaders (`topdown_ground`, `reef_rock`: `art_minimal`) draw it the same way where the post does
  not repaint it.

Since 0.281.0 the minimal reef is painted in flat colour by its depth under her plane (no flecks, no paper tooth). It has two palettes: warm (her plane's rock an ochre, a step lighter a sheet up, to sand; the layers under it rust through rose to a plum at 18 m) and cool (a muted green at her plane, sea green through teal to a deep blue). Since 0.349.0 the light chooses between them (`reef_paint_lit`, `reef_warm`): where her light falls (her glow, her beam) or a lumen's (2.6 m round it, `ReefWarmLights`) the reef is warm, out of it cool, the change soft at the lights' edges; a crystal's or a spring's light does not warm it. The F1 menu (`reef_palette`) can hold either palette instead (0.339.0 to 0.348.0 the warm one was the default everywhere). The open deep is the same run carried on 5 m past the deepest layer (23 m: plum, or navy) and follows the light the same way; the corruption drains it toward grey. Her beam (white by default) brightens what it lights and tints it with its colour, the layers seen through it.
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
0.345.0) so the first sheets stay near crisp and those under the fourth (7 m) blur wide. Before the blur a growing
share of a sheet's rock is dithered out to the open deep's colour (`reef_layer_dithered`: none at her plane, 60% at
18 m, in cells fixed to the rock), so the deep sheets blur into a grainy haze (24 taps, each counted only
as far as its own layer blurs, so every rim softens both ways by its own depth's width).

**Her bubble of light** (0.350.0, `light_bubble.gdshaderinc`): the sheets under her plane and over it show only round
her. Out to 2.5 m from her they are whole; beyond, they fade softly (an eased curve on an eased curve) to nothing at
9 m, their shorelines more slowly, to 12 m. Under her plane a faded sheet sinks into the open deep's colour
(`reef_under_bubble`); over it the veil and its lines go. Her plane's own rock is always drawn. Further:
- **Under the rock:** when a sheet's veil covers her, what lies over her fades to 15% within 2.5 m of her, coming back
  by 5.5 m (`passage_frame`), so only the rock over her clears, not each sheet whole.
- **Its shadow:** an unfaded sheet over her casts a soft shadow down the screen (its cover 0.45 m up, blurred 0.5 m,
  13% dark) on what lies under it, so the eye reads "over me" before anything fades.
- **Cave mouths:** a shoreline over her plane's open water (no rock at her plane within 4 px) is drawn thicker (widened
  1.5 px) and brighter, so the eye finds the opening without seeing the cave.
- **Line widths:** the higher a sheet, the thinner its shoreline (half as wide at the top of the stack over her plane;
  half again as wide at the bottom under it).

Her plane's own rock is cut by the same smooth
contour as the sheets, the shoreline and her beam (0.285.0: the lattice's tetrahedra had drawn it in straight and 45°
edges). The overhead camera draws the exact swim-plane cut and parallax sheets on a depth-ordered 2D canvas. The cut stays registered to the beam and collision during a dive. A depth pass feeds the resulting heights into the existing water, lighting and occlusion passes. Secret-cover tiles use live volume sampling. Every patch is cut by the reef's smooth contour at its own sheet's depth (none drawn as a whole square), and the sheets lag behind her plane as the view moves (parallax as if seen from 70 m over them), so several layers read below her (0.281.0). Entering a portal switches back to the spatial sheets.

## Actor rendering

The overhead paper view rasterizes Clementine's animated bell in a small HDR canvas. A sprite takes the original bell's place in the lighting and post-processing order. Her ribbons use planar vertices with a height channel. The overhead shell is a flat circle for round Murklings, a rounded triangle for rammers, a rounded bar or horseshoe for magnets, and a thick hooked strip for suckers. The strip pinches into two comma silhouettes during division. A Backwake stretches its circle into a dithered tear behind its motion, and its ink trail follows the same planar course on retreat and return. The draw, beam contact, shadows and shatter read the same posed silhouettes.
Use `--dbg-sucker` or `--dbg-backwake` to spawn and illuminate that Murkling near Clementine for captures.

The overhead effects use 2D mesh vertices. Projectiles and dash afterimages keep their original light
shaders and use the world depth pass. Shatter cuts the face seen from above and carries height with each
vertex so the tumbling fragments still shade and disappear behind reef walls.

Loose and dropped lumens are clouds of glyphs, each with its own faint, big additive halo pulsing on its own phase (0.348.0); a gathered one blinks out on its own. Murkling cores keep their own light and pulse. Vaults, their bursts, the shop's light orbs, and Bubble Shield use a planar cap with the original film shader.

Dive funnels, light springs and crystals use planar geometry in the overhead view. Depth follows the funnel's slope,
the spring's ray and the crystal facets so the reef still occludes them. Crystal clusters submit their facets together
and cast the same shadows. The title's tilted camera uses the spatial surfaces.

Boss rigs and their arena effects use planar vertices in the overhead view while keeping the animated surfaces' depth.
The Hollow Moon shares vertices between adjacent ribbon segments and batches its attack warnings. The boss materials
still use the same poses, light and reef depth.
For a repeatable fight capture, use `--depth=11 --at=boss-near --fire --dbg-moon-phase=4`. With `--dbg-perf`,
each timing sample reports how many of its frames were spent in active boss combat.

Reef fish and pufferlings use planar vertices with a depth channel for the original fin strokes, banking and puffer
inflation. Paper fish schools upload each group's poses together. Look 8 streams kelp canopies and coral fans as
instanced planar ribbons. They move with the reef's parallax, including the foliage in the band below a dive.
Giant kelp and fluorescent coral use the same planar format with depth while reacting to light. Abyss kelp keeps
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
