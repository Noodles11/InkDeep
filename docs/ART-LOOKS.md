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
- **Code:** `ArtLook` (src/Game/Fx) holds the look in use (project.godot's `reef_art` global, 8 on the paper branch); `--look=N` picks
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

## Look 8: the minimal reef (paper branch default)

The paper branch renders streamed reef tiles from horizontal sections of the same volume used for the chart and swimming. Each sheet draws rectangular patches covering rock and its margins. Open water submits no terrain geometry. Cached 2D masks classify the interior and exterior of each sheet conservatively. Edge cells use the rounded field directly, and tiles covering secrets always use the live field. The cap and contour follow the swimming plane continuously during a dive. Since 0.276.0 the sections are cut by the field read smooth across (Catmull-Rom through the lattice, `reef_section_density_smooth`), as the shoreline her beam stops at (`ReefLightContour`), so the rock's edge lies on that rounded line, not on the lattice's straight facets. Use `--paper-mesh` to compare original meshes under the same paper treatment, or `--look=0` for painted meshes.

`--look=8` (`ArtLook.Minimal`, 0.268.0). The painted game with its reef drawn as plainly as it can be; the reef's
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
  creature), its brightness kept; her beam alone gives the rock its full colour where it falls (her glow does not). Where a light reaches, the sheet shows as it is, tinted by it, with only a breath of the light's own
  glow (half of her beam's, a fifth of the others'), so her light stays the warm one.
- The reef's own surface shaders (`topdown_ground`, `reef_rock`: `art_minimal`) draw it the same way where the post does
  not repaint it.

Since 0.281.0 the minimal reef is painted in flat colour by its depth under her plane (no flecks, no paper tooth): her plane's rock a muted green, the layers under it a sea green through teal to a deep blue at 18 m, the open deep darker still; the corruption drains it toward grey. Her beam (white by default) brightens what it lights and tints it with its colour, the layers seen through it.
Over her plane as many sheets rise as lie under it, each only a faint dark veil (0.285.0; `paper_sea_layer_above`, laid
in `passage_frame` over everything drawn, her too): denser deeper in the rock, its edge softer and the veil fainter the
higher the sheet lies, so the whole stack darkens by at most about a third and only the rock overhead's soft shape
shows. The sheets under her plane are out of focus the deeper they lie, linearly from her plane's crisp rock to the deepest
drawn (18 m) blurred 7.5% of the screen's height wide, so it barely shows (`study_deep_blur`; 24 taps, each counted only
as far as its own layer blurs, so every rim softens both ways by its own depth's width). Her plane's own rock is cut by the same smooth
contour as the sheets, the shoreline and her beam (0.285.0: the lattice's tetrahedra had drawn it in straight and 45°
edges). The overhead camera draws the exact swim-plane cut and parallax sheets on a depth-ordered 2D canvas. The cut stays registered to the beam and collision during a dive. A depth pass feeds the resulting heights into the existing water, lighting and occlusion passes. Secret-cover tiles use live volume sampling. Every patch is cut by the reef's smooth contour at its own sheet's depth (none drawn as a whole square), and the sheets lag behind her plane as the view moves (parallax as if seen from 70 m over them), so several layers read below her (0.281.0). Tilting the camera or entering a portal switches back to the spatial sheets. `--paper-spatial` selects that path for comparison.

## Actor rendering

The overhead paper view rasterizes Clementine's animated bell in a small HDR canvas. A sprite takes the original bell's place in the lighting and post-processing order. Her ribbons use planar vertices with a height channel. The overhead shell is a flat circle for round Murklings, a rounded triangle for rammers, a rounded bar or horseshoe for magnets, and a thick hooked strip for suckers. The strip pinches into two comma silhouettes during division. A Backwake stretches its circle into a dithered tear behind its motion, and its ink trail follows the same planar course on retreat and return. The draw, beam contact, shadows and shatter read the same posed silhouettes. Use `--spatial-shells` to compare the shell renderer or `--spatial-actors` for the whole actor path.
Use `--dbg-sucker` or `--dbg-backwake` to spawn and illuminate that Murkling near Clementine for captures.

The overhead effects use 2D mesh vertices. Projectiles and dash afterimages keep their original light
shaders and use the world depth pass. Shatter cuts the face seen from above and carries height with each
vertex so the tumbling fragments still shade and disappear behind reef walls. Use `--spatial-effects` for comparison.

Loose and dropped lumens are clouds of steady glyphs. Murkling cores keep their own light and pulse. Vaults, their bursts, the shop's light orbs, and Bubble Shield use a planar cap with the original film shader. Use `--spatial-pickups` to compare those caps with the spherical versions.

Dive funnels, light springs and crystals use planar geometry in the overhead view. Depth follows the funnel's slope,
the spring's ray and the crystal facets so the reef still occludes them. Crystal clusters submit their facets together
and cast the same shadows. The tilted camera uses the spatial surfaces. `--spatial-landmarks` selects those surfaces for comparison.

Boss rigs and their arena effects use planar vertices in the overhead view while keeping the animated surfaces' depth.
The Hollow Moon shares vertices between adjacent ribbon segments and batches its attack warnings. The boss materials
still use the same poses, light and reef depth. Use `--spatial-bosses` to compare with the tilted view's surfaces.
For a repeatable fight capture, use `--depth=11 --at=boss-near --fire --dbg-moon-phase=4`. With `--dbg-perf`,
each timing sample reports how many of its frames were spent in active boss combat.

Reef fish and pufferlings use planar vertices with a depth channel for the original fin strokes, banking and puffer
inflation. Paper fish schools upload each group's poses together. Look 8 streams kelp canopies and coral fans as
instanced planar ribbons. They move with the reef's parallax, including the foliage in the band below a dive.
Giant kelp and fluorescent coral use the same planar format with depth while reacting to light. Abyss kelp keeps
its shader-driven sway. `--spatial-reef-life` selects the spatial geometry for the same scene.
Use `--dbg-pufferling --dbg-follow=mob` to frame a pufferling near the start.

Look 8 stores interactive scenery on planar meshes with height for its existing light and depth passes. Clam valves,
pearl outlines, crab claws, tumbling pot shards and relics use the same poses. Mirror plates and lightglass use their
original optical rules, reflectivity and translucency. Seals keep their carvings on the moving walls.
Use `--spatial-scenery` for a rendering comparison, `--at=mirror` or `--at=lightglass` to frame the beam
meeting one, and `--dbg-vases --at=vase --fire --pearls=ink_sac,hammerhead` to capture a breaking pot.

`--canvas-reef` enables the native 2D terrain path in the overhead paper view. The streamed reef's parallax sheets,
swim-plane cut, shallow lip and illuminated shoreline draw as canvas items. The cut and lip write separate channels
of the sheet texture so the world can still depth-test actors while they migrate. The shoreline shares its density,
spindle, colour mixing and secret-crack shader with the spatial view. Turning on a perspective camera or opening a
passage portal restores the spatial terrain for the duration of that view. Compare the same seed with the flag omitted.

`--canvas-water` includes the native terrain and draws its underwater backdrop on an HDR 2D canvas. The compositor uses
the sheet heights, the overhead world transform, and the same beam, sky, point-light, and water-motion fields as the
spatial pass. Focus samples the sheet texture directly using a precomputed disk. The depth bridge keeps the existing
shading for opaque models in front and the existing draw order for transparent actors and effects. Compare it with
`--canvas-reef` to isolate the compositor. Perspective views, enclosed levels, and debug lighting views use the spatial pass.

`--canvas-actors` includes the native water path. Clementine, Murkling shells and cores, their wake and feeding tube,
shots, painted afterlight, dash and arm afterimages, combat particles and fragments draw on the world canvas.
They read the same reef height texture as the spatial depth bridge. In an enclosed level the camera supplies its
resolved depth, including walls, roof cuts and portals. Beam contacts, shadow masks and point lights still use the
existing gameplay light data. The Hollow Moon uses the canvas for its animated bell, ribbons and telegraphs.
Compare with `--canvas-water` to isolate the actor pass over the streamed reef. Tilted views and the title project
Clementine and her light shots using the original camera. The other tilted actors still use their spatial views.

Lumen clouds, magic and ink glyphs, light bombs, and bubble films also draw on the actor canvas.
Glyph batches upload the visible instances once per frame. The film uses the existing animation and reconstructed
heights to clip against the reef. Vaults retain their original draw order over fading roofs.

Boss landing effects, pulse rings, reach warnings, ink blooms and corruption projectiles use the same canvas.
They retain the height of each animated vertex and test it against the scene's depth so arena walls and solid
bodies can cover them. The original shadow casters still supply the scenery's shadows. The tilted and perspective
camera projects combat particles, lumen glyphs, light motes, shot afterlight, tumbling fragments and oral-arm
afterimages at their own depth.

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
