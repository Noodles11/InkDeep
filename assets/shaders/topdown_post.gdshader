// The water (THEME-BIBLE Ã‚Â§6.1 depth focus, Ã‚Â§6.2 light, Ã‚Â§6.9 post stack), drawn over the reef as one full-screen pass.
// Everything is judged by its height against the swim level (0), where Clementine floats; that layer stays sharp.
//   Below it the world blurs, more the deeper it lies; above it rock blurs into soft foreground silhouettes. The reef's
//   colour is the same at every height, over the layer and under it, seen through one even water (turquoise in the
//   Shallows, murk further down).
//   God rays rake across the view: shafts of sunlight marched along each view ray through the water column, parallel
//   to the sun, ending in the caustics they make below, cut off where the reef shades the water (SunMap). Never into
//   the lens: the camera looks down.
//   Her light glows in the water along every view ray, shadowed by the reef (light_field, DESIGN-TOPDOWN Â§5.3); her bell
//   and her bubbles throw caustics on the floor.
//   A faint refraction wobble, a grade (saturation, cool shadows, sunlit highlights) and a vignette tinted by the
//   water, all deepening with Menace.
// A full-screen quad in the transparent pass, drawn first, so Clementine and the other glowing things land on top sharp.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;

#include "res://assets/shaders/sunlight.gdshaderinc"
#include "res://assets/shaders/light_field.gdshaderinc"
#include "res://assets/shaders/reef_show.gdshaderinc"

global uniform vec3 reef_water_deep;
global uniform vec3 reef_murk;
global uniform float reef_biome_on;
global uniform sampler3D reef_biome_rock : filter_linear, repeat_disable;
global uniform sampler3D reef_biome_water : filter_linear, repeat_disable;
global uniform vec3 reef_biome_scale;
global uniform vec3 reef_biome_offset;
global uniform vec2 reef_biome_baseline;
// A cave's dark (ReefLook.Dark): never black, the outlines of what is there drawn faintly.
global uniform float reef_dark;
global uniform vec3 reef_sun;
global uniform float reef_rays;
global uniform float reef_caustics;
global uniform float reef_saturation;
global uniform float reef_vignette;
global uniform float reef_fog;
global uniform float reef_volume;
global uniform float reef_plane_y;
global uniform sampler2D reef_dissolve_noise : filter_nearest, repeat_enable;
/// Clementine's bell in world space and her glow pool's radius; how strong her glow on the floor is (BellView).
global uniform vec4 her_glow;
global uniform float her_glow_strength;
/// Her glow on (1) or gone (0, the crossover: PlaneOptions.Glow): her light round her on the reef and its veil cleared.
/// Her beam's light (reef_show) is her light then.
global uniform float her_glow_on;
/// Her light's afterimage (LightMemory): over the level (her_after_rect: its corner and size in world xz), how much her
/// light still shows each point (R), a moment after it has moved on.
global uniform sampler2D her_after : filter_linear, repeat_disable;
global uniform vec4 her_after_rect;
/// The depth's lantern (ReefLook.Lantern): how much her light carries against the dark.
global uniform float her_lantern;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform float swim_level = 0.0;
uniform bool beam_in_open_water = false;
/// Heights within this band of the swim level stay in focus (the bell floats ~0.7 m above it).
uniform float focus_above = 1.6;
uniform float focus_below = 0.6;
uniform float below_blur = 5.2;
uniform float above_blur = 3.4;
uniform float deep_fog = 0.06;
/// One reef at every height (the game's own look): all of it is seen through this many metres of water, its colour the
/// same over her plane and under it, and only its blur tells how deep it lies. What lies past far_water under her plane
/// is no reef of this level (the level below, down the shaft): it sinks into the water as far things do.
uniform float reef_water = 3.0;
uniform bool dark_arena = false;
#include "res://assets/shaders/reef_darkness.gdshaderinc"
uniform float far_water = 28.0;
// Debug (F1 "Floor fog", --dbg-nofog): off, the floor below her plane is seen clear â€” no murk, no depth blur.
uniform bool floor_fog = true;
// Prism Pearl's split (CameraRig.Aberrate): the picture's red and blue pulled apart from its middle for a moment, 0..1.
uniform float aberration = 0.0;
// An art direction under study (reef_art.gdshaderinc, docs/ART-LOOKS.md): painted, depth is told by flat layers of
// water, not by a lens's blur (look 4: by felt-tip stippling, the water a light veil; 0 and 5: the game's own water).
global uniform int reef_art;
// (The minimal reef, look 8, is the painted reef to the post: only its surfaces differ.)
#define post_art (reef_art == 8 ? 0 : reef_art)
// The showcase reef (reef_show.gdshaderinc, docs/VISUAL-SHOWCASE.md): its colours kept through the water, her light
// whiter (its reef_showcase global comes with the include).
// The game's look (CameraRig.SetShowcase): a thick fog under her plane (below_fog: how much of it, thickening over
// below_fog_depth metres down), and the reef drained of its colour and dimmed outside her light (unlit_saturation,
// unlit_dim: what is left of them there), so she is the one who brings the colour, and her light reads.
// Watercolour (look 7): how soft all that lies under her plane runs (mip levels), and how dark its wash of water is
// (a share of the depth's water colour).
uniform float paper_blur = 3.0;
uniform float paper_dark = 0.62;
uniform float below_fog = 0.0;
uniform float below_fog_depth = 5.0;
uniform float unlit_saturation = 1.0;
uniform float unlit_dim = 1.0;
// Readability (docs/GAME.md Â§11): outside her light the reef's values are drawn together toward a quiet mid-dark
// (unlit_flatten: how far), the brightest of the reef is rolled off so nothing of it outshines her (highlight_knee: the
// brightness it starts at, 0 off).
uniform float unlit_flatten = 0.0;
uniform float highlight_knee = 0.0;
// Her seat: the reef right under her held darker (her_seat: by how much at its middle, over about a metre), so her
// bell stands off her own pool of light instead of melting into it.
uniform float her_seat = 0.0;
// The mountains' tall tops (DESIGN-TOPDOWN Â§4.1): above peak_from metres over her plane, rock softens further out of
// focus, rising to full over peak_span â€” so the range reads as distant and calm, and the floor she plays on stays the
// sharpest thing on screen.
uniform float peak_from = 4.0;
uniform float peak_span = 6.0;
uniform float peak_blur = 2.2;
/// Where the camera follows her (the swim layer the bubbles' halos lie on).
uniform vec3 player_pos = vec3(0.0);
/// The bubbles' halos' strength (her own glow in the water is light_field's in-scatter).
uniform float halo_strength = 0.16;
/// Light bubbles (docs/archive/LIGHT-BUBBLES.md): up to 16 small halos on the swim layer, from her bubbles and the blooms they
/// leave where they pop: x, z (world), radius (metres), strength (a share of her halo's, â‰¤ 0.4).
uniform vec4 bubble_lights[16];
// Pearls' glows (xz, radius, strength): a clam room's filling the room and spilling from its mouth (ClamRoomView), and
// each pearl lying loose or on a stand its own, laid over the water's veil so it reads through the depth; round each
// the reef keeps its colour, as in her light.
uniform vec4 clam_glows[12];
uniform int clam_count = 0;
// Each glow in its pearl's colour.
uniform vec3 clam_colors[12];
uniform int bubble_count = 0;
/// Swells in the water where she set off, turned or dashed (WaterSwells): x, z (world), age 0 â†’ 1, strength; and the
/// way she was going (x, z; none for a ring) and its reach (a share of 2.6 m; 0 for 1). A faint spreading ring of
/// refraction at her plane, strongest behind her.
uniform vec4 swells[16];
uniform vec4 swell_dirs[16];
uniform vec4 swell_shapes[64];
uniform float swell_bases[16];
uniform int swell_count = 0;

// The currents (CurrentView): over her plane, how far along its course each point lies (m), how far off to its side (m),
// how strongly it shows and which current it is; and each current's roll along its course (m) and strength.
uniform sampler2D current_map : filter_linear, repeat_disable;
uniform sampler2D current_ids : filter_nearest, repeat_disable;
uniform vec2 current_flows[6];
uniform int current_count = 0;
// How many metres a side the currents' map covers (the level's size).
uniform float current_span = 110.0;
// Movement wakes (WakeField): outward water push, packed around byte 128 (still).
uniform sampler2D wake_map : filter_linear, repeat_disable;
uniform vec2 wake_origin = vec2(0.0);
uniform float wake_span = 64.0;
uniform float wake_gain = 0.0;
uniform vec2 current_origin = vec2(0.0);
// The leaks (AdventureView): where each is on her plane (x, z) and how open (0..1).
uniform vec3 leaks[8];
uniform int leak_count = 0;
// The elite murklings drawing her in (BlightView.Pulls, 0.154.0): where (x, z), how far they reach (m) and how hard (0..1).
uniform vec4 pulls[4];
uniform vec2 pull_directions[4];
uniform int pull_count = 0;
// The bubble vaults dissolving as they rise past her (VaultView.Heats, 0.169.0): where (x, z), how far (m), how hot (0..1).
uniform vec4 heats[4];
// Dive shaft centres, outer radii and strengths, with the destination biome's tint.
uniform int dive_current_count = 0;
uniform vec4 dive_currents[4];
// The water's draw toward the nearest funnel (0.202.0): its bend, how fast its shimmer runs in (m/s), how far it
// rises toward a funnel (m) and its share far out.
uniform float exit_flow_gain = 0.5;
uniform float exit_flow_speed = 1.2;
uniform float exit_flow_reach = 30.0;
uniform float exit_flow_far = 0.25;
uniform int heat_count = 0;
uniform vec4 oral_arm_heat = vec4(0.0);
uniform vec2 oral_arm_heading = vec2(0.0, -1.0);
// The ways down (x, z, radius of its opening, how much): below each one's rim there is no seabed, only water; down a
// template level's holes the ground fades into it as it falls.
uniform vec4 holes[4];
uniform int hole_count = 0;
// How dark the water down them is against the deep's own colour (1: as the water; a template level's holes darker, so
// they read against a floor painted in the water's wash).
uniform float hole_shade = 1.0;
// Blasts' marks (CameraRig.AddBlur): where a burst of her light went off, a small round smear of the picture on her
// plane â€” a zoom blur drawn in toward its middle â€” that fades: world x, z, age (0 â†’ 1), radius (m).
uniform vec4 blurs[4];
uniform int blur_count = 0;
// The crossover's ink look (docs/proposals/CROSSOVER.md Â§12, CameraRig.SetInk), 0 off .. 1: the world in flat washes
// of ash and ink with a halftone at the soft edge of each step, bold brush lines round the rock and what lies at her
// plane, the unlit water near-black blue; her light a sunset (white, gold, hot coral, a magenta rim), and what it shows
// or has cleansed keeps its colour, its lines traced in coral and magenta light. (The paper's grain lies over all of
// it: fisheye.gdshader's grain.)
uniform float ink_look = 0.0;
// How much of its wash the rock keeps where no light falls on it (CameraRig.UnlitRock): low, the walls her light does
// not touch stay all but dark, and only what light reaches shows the reef's contours.
uniform float ink_unlit_rock = 1.0;
uniform bool painted_study = false;
uniform sampler2D passage_normals : hint_normal_roughness_texture, filter_nearest, repeat_disable;
// The biome's own ink (CameraRig.SetInkBiome): the colour its muted reef is washed in, always dark (the Sunlit Reef
// blue, the Kelp Forest green, the Shipwreck red, the Ruins yellow). Its pattern is the reef's in every biome.
uniform vec3 ink_tint = vec3(0.32, 0.5, 0.85);
// Her shots' light on the reef (LightMemory.ShotSpread, ShotShown, via CameraRig.SetShotLight).
// The world's dithering (the ink look): the whole picture under the pass (the rock, the water, her light on them) is
// drawn in a few tones of brightness, the steps between them an ordered (8 Ã— 8 Bayer) dither fixed to the world (dither_cell metres a cell, so it never
// crawls as the camera moves); the washes' soft edges dither too, in place of the halftone dots. (Clementine, her shots and
// the HUD are drawn after the pass and stay clean.) 0: off.
uniform float dither = 1.0;
uniform float dither_cell = 0.05;
uniform float dither_levels = 9.0;
uniform float dither_strength = 0.75;
// The paper the reef is drawn on (0.244.0): how strong its grain is on the floor and walls, and the paper's own colour
// where it shows through the darks. 0: none.
uniform float reef_grain = 1.0;
uniform vec3 paper_ink = vec3(0.31, 0.35, 0.53);
// What is dithered: 0 the rock and what stands on it; 1 the water and the floor too; 2 everything, her light included.
uniform int dither_scope = 2;
uniform float shot_spread = 3.0;
uniform float shot_gain = 4.0;
// Ink, ash and the unlit water. (The traced light's colour is the biome's: ink_tint.)
const vec3 INK = vec3(0.012, 0.014, 0.024);
const vec3 ASH = vec3(0.6, 0.59, 0.56);
const vec3 INK_WATER = vec3(0.012, 0.022, 0.05);
// Her light and the warm tint of her glow (HerColor.cs, data/clementine_color.cfg).
global uniform vec3 her_light;
global uniform vec3 her_warm;
#define bubble_color her_light
/// A big-merge kill: a white lift at the screen's edges only, 1 â†’ 0 over 60 ms.
uniform float edge_flash = 0.0;
/// The faint refraction wobble (0 with reduced motion).
/// The absolute position (xz) of the world's origin: the god rays never jump after a dive.
uniform vec2 world_origin = vec2(0.0);
uniform float wobble = 1.0;
/// Verification (--dbg-lightview): 1 shows where the sun reaches (yellow) and her light reaches (orange) on what is drawn.
uniform int debug_view = 0;
// The camera's tilt (CameraRig): how far south of a point what lies a metre under it shows (0.577 tilted 60Â°, 0 from
// straight overhead), and how much a level disc is squashed up the screen (0.866; 1 overhead).
uniform float look_slant = 0.977;
uniform float look_squash = 0.866;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// A soft blur: rings of taps spread wide over a moderately coarse mip (fine mips smoothed by distance, never the
// coarsest ones, whose big texels show as blocky steps). Fixed tap pattern, so nothing crawls over the screen.
vec3 blurred(vec2 uv, float amount) {
	if (amount < 0.05) return textureLod(screen_tex, uv, 0.0).rgb;
	vec2 px = 1.0 / vec2(textureSize(screen_tex, 0));
	float lod = min(amount, 3.0);
	float r = exp2(amount) * 0.7;
	vec3 sum = textureLod(screen_tex, uv, lod).rgb;
	float w = 1.0;
	for (int ring = 1; ring <= 3; ring++) {
		float rr = r * float(ring) / 3.0;
		float k = 1.0 - float(ring) * 0.22;
		for (int i = 0; i < 8; i++) {
			float a = float(i) * 0.785398 + float(ring) * 0.39;
			sum += textureLod(screen_tex, uv + vec2(cos(a), sin(a)) * rr * px, lod).rgb * k;
			w += k;
		}
	}
	return sum / w;
}

// This pixel's line of sight in the world: o a point on it (on the near plane), d its way. Right for either camera:
// the perspective one's rays fan out from the eye, the orthographic one's (the crossover's straight-down view) run
// parallel, each from its own point.
void view_ray(vec2 uv, mat4 ip, mat4 iv, out vec3 o, out vec3 d) {
	vec4 a = ip * vec4(uv * 2.0 - 1.0, 1.0, 1.0);
	vec4 b = ip * vec4(uv * 2.0 - 1.0, 0.5, 1.0);
	vec3 pa = (iv * vec4(a.xyz / a.w, 1.0)).xyz;
	vec3 pb = (iv * vec4(b.xyz / b.w, 1.0)).xyz;
	o = pa;
	d = normalize(pb - pa);
}

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float value_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), u.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), u.x), u.y);
}

// The minimal reef's paper (look 8, 0.270.0): the scene drawn on watercolour paper. The sheet a blue-green drained to grey
// as the menace grows; the rock on it in one pigment, granulated: dots set closer where it is denser, settling in the
// paper's hollows, so a shape reads as a smooth gradient of dots inside its outline. All fixed to the world.
vec3 paper_tint() {
	// (Linear: a soft sea-green sheet, sRGB about 0.51 0.65 0.63, down to a grey of about 0.3.)
	return mix(vec3(0.22, 0.38, 0.36), vec3(0.07, 0.072, 0.075), smoothstep(0.0, 1.0, clamp(reef_menace * 1.2, 0.0, 1.0)));
}

vec3 paper_pigment() {
	return mix(vec3(0.004, 0.045, 0.075), vec3(0.008, 0.008, 0.009), smoothstep(0.0, 1.0, clamp(reef_menace * 1.2, 0.0, 1.0)));
}

// Cold-pressed paper's tooth (0 a hollow, 1 a crest): rounded bumps a few pixels across, finer ones on them.
float paper_tooth(vec2 wp) {
	return value_noise(wp * 6.0) * 0.45 + value_noise(wp * 14.0 + 3.1) * 0.35 + value_noise(wp * 29.0 + 7.7) * 0.2;
}

// Whether passage_normals' alpha holds this roughness: a stamp's (a plant, a fish: ArtLook.Stamp) or a crystal's
// (ChargeStoneView). (Godot 4.7 keeps it as the roughness itself, flipped to 1 minus it for what moves: read back so for
// the tags, both under a half.)
bool paper_tagged(float stored, float tag) {
	return abs((stored > 0.5 ? 1.0 - stored : stored) - tag) < 1.5 / 255.0;
}

// Pigment at this density (0 bare paper, 1 full) laid on the sheet as granulated dots, in that pigment.
vec3 paper_paint_in(float density, vec2 wp, vec3 pigment) {
	float grain = value_noise(wp * 24.0 + 11.0) * 0.6 + value_noise(wp * 47.0 + 23.0) * 0.4;
	// (The noise spread out to the whole range, so the dots thin over the whole of a gradient; and a thin wash paler too.)
	float n = clamp((mix(grain, 1.0 - paper_tooth(wp), 0.35) - 0.5) * 2.0 + 0.5, 0.0, 1.0);
	density = clamp(density, 0.0, 1.0);
	float dots = smoothstep(n - 0.15, n + 0.15, mix(-0.1, 1.1, density));
	return mix(paper_tint(), pigment, dots * mix(0.25, 1.0, density));
}

vec3 paper_paint(float density, vec2 wp) { return paper_paint_in(density, wp, paper_pigment()); }

// How far into the view this pixel's surface lies (metres).
float view_depth(vec2 at, mat4 inv_projection) {
	vec4 v = inv_projection * vec4(at * 2.0 - 1.0, texture(depth_tex, at).r, 1.0);
	return -v.z / v.w;
}

// Felt tip and highlighter (look 6, docs/ART-LOOKS.md): the picture as a minimal illustration. What is drawn before
// this pass (the reef, the creatures, the bosses, the kelp) is filled in a few flat marker tones and inked with a felt
// tip's wavering line wherever its depth breaks (a silhouette against what lies behind it); her glow and her bubbles'
// light are laid like a highlighter, vivid and flat-edged; the whole sheet has a paper's grain. What is drawn after it
// (Clementine, her light's shots, the particles, the shimmer of hot water) keeps its own look.

// The marker's fill: the light stepped into a few flat tones (in perceived brightness, the step between them soft) as
// far as steps says (the creatures at her plane; the reef's walls and floor keep their even shading, or its gradients
// would step into stripes), its colour lifted by sat (the creatures vivid, the reef round them held back).
vec3 art_marker_fill(vec3 c, float sat, float steps) {
	float l = max(dot(c, vec3(0.299, 0.587, 0.114)), 1e-4);
	float x = sqrt(l) * 4.0;
	float q = (floor(x) + smoothstep(0.65, 1.0, fract(x))) / 4.0;
	q = mix(l, max(q * q, l * 0.55), steps);
	vec3 o = c * (q / l);
	float lo = dot(o, vec3(0.299, 0.587, 0.114));
	return max(mix(vec3(lo), o, sat), vec3(0.0));
}

// The height over her plane (the swim level) of what is drawn at this point of the screen.
float art_height(vec2 at, mat4 inv_projection, mat4 inv_view) {
	vec4 v = inv_projection * vec4(at * 2.0 - 1.0, texture(depth_tex, at).r, 1.0);
	return (inv_view * vec4(v.xyz / v.w, 1.0)).y - swim_level;
}

// The felt tip's line: how much ink lies here, where the depth breaks between this pixel and its neighbours (a
// silhouette): a step of a third of a metre or more (the camera hangs some 30 m off, so a slope's own gentle change
// never draws one). Only what swims or lies at her plane is inked: a break whose nearer side stands well above or below
// it (a wall's lip over the floor) draws nothing, so the reef has no line. The line runs along both sides of the
// break, round the whole shape, its width wavering as a hand-held tip's does.
// As art_outline, round what lies between two heights (relative to her plane).
float art_outline_in(vec2 uv, vec2 frag, mat4 inv_projection, mat4 inv_view, vec2 viewport, float lo, float hi) {
	float wob = value_noise(frag * 0.045) * 0.7 + value_noise(frag * 0.011 + 5.0) * 0.3;
	vec2 px = (0.55 + 0.7 * wob) / viewport;
	float zc = view_depth(uv, inv_projection);
	float hc = art_height(uv, inv_projection, inv_view);
	float step_m = 0.0;
	for (int k = 0; k < 8; k++) {
		float a = float(k) * 0.785398;
		vec2 at = uv + vec2(cos(a), sin(a)) * px;
		float zk = view_depth(at, inv_projection);
		float near_h = zk < zc ? art_height(at, inv_projection, inv_view) : hc;
		if (near_h > hi || near_h < lo) continue;
		step_m = max(step_m, abs(zk - zc));
	}
	return smoothstep(0.2, 0.45, step_m) * (0.82 + 0.18 * value_noise(frag * 0.3));
}

float art_outline(vec2 uv, vec2 frag, mat4 inv_projection, mat4 inv_view, vec2 viewport) {
	return art_outline_in(uv, frag, inv_projection, inv_view, viewport, -1.3, 1.5);
}

// Her light's sunset (the ink look): by how far out of her reach a point lies (0 at her, 1 at its edge), white at the
// core, through gold and hot coral to a magenta rim.
vec3 ink_sunset(float r) {
	vec3 c = mix(vec3(1.0, 0.97, 0.92), vec3(1.0, 0.76, 0.34), smoothstep(0.04, 0.28, r));
	c = mix(c, vec3(1.0, 0.44, 0.34), smoothstep(0.3, 0.6, r));
	return mix(c, vec3(0.9, 0.24, 0.62), smoothstep(0.62, 0.95, r));
}

// The brush's lines (the ink look), 0..1 each: x where the rock rises through her plane (the caves' own outline, its
// weight wavering along it as a loaded brush's does, anchored to the rock so it never crawls) and, lighter, a floor
// contour a few metres down; y wherever the depth breaks round what lies at her plane (art_outline: the creatures, the
// bosses, the pots, the stones).
vec2 ink_line(float h, vec2 wp, vec2 uv, vec2 frag, mat4 ip, mat4 iv, vec2 viewport) {
	// (About a pixel wide, a fine pen's: its weight barely wavering.)
	float weight = 0.8 + 0.4 * value_noise(wp * 0.22);
	float dh = max(fwidth(h), 1e-4);
	float rim = 1.0 - smoothstep(weight * 0.5, weight * 0.5 + 0.6, abs(h - 0.35) / dh);
	// (The rock's alone: what stands well above the terrain there, a boss's shell, a creature, rises through her plane too,
	// and is outlined as what it is, below. The sun's map holds the terrain's height, SunMap.)
	if (sun_has_shadow > 0.5) {
		// (Read from where the sun's map lies, sun_offset: an open level's window moves on before its map is cast again.)
		vec2 suv = sun_plane(vec3(wp.x - world_origin.x, h + swim_level, wp.y - world_origin.y) - sun_offset) / reef_extent;
		if (suv.x > 0.0 && suv.y > 0.0 && suv.x < 1.0 && suv.y < 1.0)
			rim *= 1.0 - smoothstep(0.9, 1.6, h + swim_level - texture(sun_shadow, suv).r);
	}
	float floor_line = (1.0 - smoothstep(0.3, 1.1, abs(h + 2.4) / dh)) * 0.2;
	// (Dry-brush gaps: here and there the line thins out.)
	float dry = smoothstep(0.12, 0.3, value_noise(wp * 0.6 + 31.0));
	return vec2(max(rim * dry, floor_line), art_outline(uv, frag, ip, iv, viewport) * 0.9);
}

// The reef's halftone screen (the ink look), fixed to the world (about 0.22 m a cell): 45Â° dots, the threshold field they
// grow by. Every biome has it (only its ink's tint differs).
float ink_screen(vec2 wp) {
	vec2 g = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * wp * 4.5;
	return length(fract(g) - 0.5) * 1.414;
}

// An 8 Ã— 8 Bayer threshold (0..1) for a cell: the bits of x and x ^ y interleaved and reversed, the classic ordered dither.
float bayer8(vec2 cell) {
	ivec2 i = ivec2(mod(cell, 8.0));
	int x = i.x, xy = i.x ^ i.y;
	int v = ((xy & 1) << 5) | ((x & 1) << 4) | ((xy & 2) << 2) | ((x & 2) << 1) | ((xy & 4) >> 1) | ((x & 4) >> 2);
	return (float(v) + 0.5) / 64.0;
}

// A colour drawn in dither_levels tones of its brightness (on a square-root scale, so the dark reef keeps its steps), the
// step between two tones an ordered dither fixed to the world; its hue kept (the biome's tint never speckles).
vec3 dither_world(vec3 c, vec2 wp) {
	float t = bayer8(floor(wp / dither_cell));
	float l = max(dot(c, vec3(0.299, 0.587, 0.114)), 1e-4);
	float s = floor(sqrt(l) * dither_levels + t) / dither_levels;
	return c * (s * s / l);
}

// The reef's motif on its unlit rock (the ink look), 0..1 where it marks it: scattered polyps.
float ink_motif(vec2 wp) {
	vec2 c = floor(wp / 0.9);
	vec2 j = vec2(hash12(c), hash12(c + 17.0));
	float dd = length(fract(wp / 0.9) - (0.2 + 0.6 * j)) * 0.9;
	return (1.0 - smoothstep(0.08, 0.14, dd)) * step(0.35, hash12(c + 41.0));
}

// The reef's relief (the ink look), from its surface's height (the sun's map, sunlight.gdshaderinc): x its slopes lit from
// the north-west (0..1), y how far it stands proud of what is round it (+ a crest, âˆ’ a hollow at a wall's foot, metres),
// z the terrain's own height there (what stands higher than it is a thing on it: a wreck's timbers, a fallen wall).
vec3 ink_relief(vec3 p) {
	if (sun_has_shadow < 0.5) return vec3(0.6, 0.0, p.y);
	// (Read from where the sun's map lies, as sun_lit reads it.)
	vec2 uv = sun_plane(p - sun_offset) / reef_extent;
	// (Past the map's edge it knows nothing: flat, no relief, the terrain where the point is.)
	if (uv.x < 0.02 || uv.y < 0.02 || uv.x > 0.98 || uv.y > 0.98) return vec3(0.6, 0.0, p.y);
	vec2 e = vec2(0.6) / reef_extent;
	float c = texture(sun_shadow, uv).r;
	float hx = texture(sun_shadow, uv + vec2(e.x, 0.0)).r - texture(sun_shadow, uv - vec2(e.x, 0.0)).r;
	float hz = texture(sun_shadow, uv + vec2(0.0, e.y)).r - texture(sun_shadow, uv - vec2(0.0, e.y)).r;
	vec3 n = normalize(vec3(-hx / 1.2, 1.0, -hz / 1.2));
	float lit = clamp(dot(n, normalize(vec3(-0.55, 0.7, -0.45))), 0.0, 1.0);
	float around = 0.0;
	vec2 f = vec2(1.8) / reef_extent;
	for (int i = 0; i < 8; i++) {
		float a = float(i) * 0.7853982;
		around += texture(sun_shadow, uv + vec2(cos(a), sin(a)) * f).r;
	}
	return vec3(lit, c - around / 8.0, c);
}

#include "res://assets/shaders/visual_study.gdshaderinc"

// How far a point lies down a way down's opening (0 out of it or above 2 m down, 1 at 5 m down within its rim).
float hole_at(vec3 p) {
	float at = 0.0;
	for (int i = 0; i < hole_count; i++) {
		vec4 hole = holes[i];
		if (hole.w > 0.0)
			at = max(at, hole.w * (1.0 - smoothstep(hole.z * 0.72, hole.z * 1.02, distance(p.xz, hole.xy))) * (1.0 - smoothstep(-5.0, -2.0, p.y)));
	}
	return at;
}

// The Lantern look's layers (painted_study): her plane in focus, each layer of the reef blurred the more the farther it
// lies above or below it (study_blur_px pixels a metre past the focus band, at most study_blur_most), and the deeper
// the darker (study_deep_dark at study_deep_full metres down).
uniform float study_focus_low = -0.5;
uniform float study_focus_high = 2.0;
uniform float study_blur_px = 1.1;
uniform float study_blur_most = 11.0;
// Under her plane the layers blur less (pixels a metre, at most), so what lies below shows.
uniform float study_blur_below_px = 0.35;
// The water's bending in the Lantern look: all of it times study_bend_gain, the leaks' hot air times study_hot_gain more.
uniform float study_bend_gain = 1.6;
uniform float study_hot_gain = 2.5;
uniform float study_blur_below_most = 4.0;
uniform float study_deep_dark = 0.55;
uniform float study_deep_full = 14.0;
global uniform vec2 reef_view;
// (0.144.0, replacing the height's smooth lift and sink) The reef's layers under her plane: one every study_layer_step
// metres, each study_layer_dark of the one above and study_layer_haze more of the deep water; the rock over her plane
// study_over_black near-black.
uniform float study_layer_step = 3.5;
// (The first layer under her plane lifted study_layer_top, so the steps below read against it.)
uniform float study_layer_top = 1.6;
uniform float study_layer_dark = 0.74;
uniform float study_layer_haze = 0.12;
uniform float study_over_black = 0.82;
// The lower layers' blur: this many pixels more a layer.
uniform float study_layer_blur = 1.2;
uniform float corner_dark = 0.4;

// (0.201.0) Clear value ranges, by the paint's own lightness in units of the sea colour's (study_sea): under her plane
// what is dark (under layer_split: rock cut at her plane) stays rock, at most layer_rock; the rest reads as the water,
// mid-dark round layer_water, its own light and shade kept at layer_contrast (so the walls going down no longer shine
// pale), muted (layer_mute) and sunk (layer_sink) each layer further down. Rock over her plane is held to layer_rock
// too, darker than any water. Her light lifts both as before.
uniform float layer_water = 0.42;
uniform float layer_contrast = 0.3;
uniform float layer_mute = 0.6;
uniform float layer_sink = 0.9;
uniform float layer_rock = 0.06;
uniform float layer_split = 0.07;
const vec3 LAYER_LUMA = vec3(0.2126, 0.7152, 0.0722);

// The sea the bands are placed on: the depth's own (study_sea) sinks to a third with the menace, which left the deep
// depths' water as dark as their rock; this one sinks only a little, so the water stays mid-dark all the way down.
// (Its brightness from the hue's colour alone: a habitat's local water tint can be a dark one, or none at all, then the
// depth's own hue.)
vec3 layer_sea(vec3 hue) {
	float most = max(hue.r, max(hue.g, hue.b));
	return (most > 0.02 ? hue / most : study_hue()) * mix(0.125, 0.095, smoothstep(0.0, 0.75, clamp(reef_menace * 1.2, 0.0, 1.0)));
}

// (Read in units of the depth's own sea, placed in units of layer_sea.)
vec3 band_under(vec3 paint, float k, float light, vec3 water_hue) {
	vec3 hue = max(water_hue.r, max(water_hue.g, water_hue.b)) > 0.02 ? water_hue : study_hue();
	float own = max(dot(study_sea(hue), LAYER_LUMA), 1e-4), placed = dot(layer_sea(water_hue), LAYER_LUMA);
	float l = dot(paint, LAYER_LUMA) / own;
	float w = layer_water * pow(layer_sink, k);
	float water = w * (1.0 + layer_contrast * pow(layer_mute, k) * (clamp(l / w, 0.5, 1.8) - 1.0));
	float shown = mix(min(l, layer_rock), water, smoothstep(0.8 * layer_split, 1.3 * layer_split, l));
	return mix(paint * shown * placed / max(l * own, 1e-5), paint, clamp(light, 0.0, 1.0));
}

vec3 band_over(vec3 paint, float light, vec3 water_hue) {
	float l = dot(paint, LAYER_LUMA) / max(dot(layer_sea(water_hue), LAYER_LUMA), 1e-4);
	return l > layer_rock ? paint * mix(layer_rock / l, 1.0, clamp(light, 0.0, 1.0)) : paint;
}

// Which layer a depth under her plane lies in: whole steps, each edge eased over the last tenth of its step.
float study_layer(float under) {
	float x = under / study_layer_step;
	return floor(x) + smoothstep(0.9, 1.0, fract(x));
}

// The minimal reef's pigment density at a point of the screen (0.270.0): rock over her plane full (its flat tops a little
// thinner, so a mass darkens toward its rims), rock under it thinning out with its depth (gone 8 m down, its walls a shade
// denser than its tops), the open deep none. False where an object (a creature, a pearl, her) covers it. Per pixel, so
// the rock at her plane ends crisp: thinning pigment is kept to say what lies under the plane of motion.
bool paper_density(vec2 uv, mat4 inv_proj, mat4 inv_view, out float density) {
	density = 0.0;
	float depth = texture(depth_tex, uv).r;
	if (depth <= 1e-6) return true;
	vec4 packed_normal = texture(passage_normals, uv);
	if (packed_normal.a > 0.5 / 255.0 && packed_normal.a < 254.5 / 255.0) return false;
	vec4 view = inv_proj * vec4(uv * 2.0 - 1.0, depth, 1.0);
	float under = reef_plane_y - (inv_view * vec4(view.xyz / view.w, 1.0)).y;
	float up = clamp((mat3(inv_view) * (packed_normal.xyz * 2.0 - 1.0)).y, 0.0, 1.0);
	density = under > 0.0 ? (1.0 - smoothstep(0.0, 8.0, under)) * mix(1.0, 0.72, up) : mix(1.0, 0.78, smoothstep(0.6, 1.0, up));
	return true;
}

// The Lantern look's paint at a point of the screen (h: its height over the swim level; the open deep's -40).
vec3 study_paint(vec2 uv, mat4 inv_proj, mat4 inv_view, mat4 proj, vec3 cam, vec3 void_color,
	vec3 rock_hue, vec3 water_hue, float haze, float beam_coverage, out float h) {
	float depth = texture(depth_tex, uv).r;
	if (depth <= 1e-6) {
		h = -40.0;
		// (0.201.0) In the reef volume the open deep is water too: the water's band, a layer down.
		if (reef_art == 8 && reef_volume > 0.5) {
			vec4 far = inv_proj * vec4(uv * 2.0 - 1.0, 1e-6, 1.0);
			vec3 at = (inv_view * vec4(far.xyz / far.w, 1.0)).xyz;
			return paper_paint(0.0, at.xz + world_origin);
		}
		return reef_volume > 0.5 ? layer_sea(water_hue) * layer_water * layer_sink : void_color;
	}
	vec4 view = inv_proj * vec4(uv * 2.0 - 1.0, depth, 1.0);
	view.xyz /= view.w;
	vec3 world = (inv_view * vec4(view.xyz, 1.0)).xyz;
	h = world.y - swim_level;
	vec3 eye = rs_eye(world, cam, inv_view, proj);
	vec4 packed_normal = texture(passage_normals, uv);
	vec3 normal = normalize(mat3(inv_view) * (packed_normal.xyz * 2.0 - 1.0));
	vec3 source = her_glow_on > 0.5 ? her_light_at.xyz : her_beam_show.xyz;
	vec3 to_light = source - world;
	vec3 raw = textureLod(screen_tex, uv, 0.0).rgb;
	float value = dot(raw, vec3(0.26, 0.56, 0.18));
	float light = reef_darkness_on ? beam_coverage * rs_height(world, swim_level + RS_PLANE) : reef_lit(world, eye);
	float hollow = hole_at(world);
	bool minimal = reef_art == 8 && reef_volume > 0.5;
	vec3 reef = minimal ? paint_minimal(world, h, normal, light, to_light / max(length(to_light), 0.01), layer_sea(water_hue) * layer_water * layer_sink)
		: paint_reef(world, h, normal, value, hollow, light, to_light / max(length(to_light), 0.01), rock_hue, water_hue);
	vec3 paint = reef;
	bool object = packed_normal.a > 0.5 / 255.0 && packed_normal.a < 254.5 / 255.0;
	// Only rock takes the reef's paint: the rock shaders mark it with roughness 0 (stored as 0, or 1 once flagged
	// moving); a creature, a clam's shell or any other object keeps the look its own shader gives it.
	// (0.144.0: graded to the biome's hue too, partly; what shines, her body, a pearl, a burst, keeps its colour.)
	if (object)
		paint = study_grade(raw, 0.6 * (1.0 - smoothstep(0.22, 0.5, max(raw.r, max(raw.g, raw.b)))), rock_hue);
	// The cutout's cap (topdown_ground's, flat at the cut's height, LevelView.CapHeight).
	// (Its hatching blends into the reef's top: the stone's own paint there, the strokes and the fine-liner a lighter
	// shade of it rather than lines of their own. The cap is drawn near-black, see_cap, with its ink see_line: how much ink
	// read back from how light it is.)
	if (abs(h - (RS_PLANE + 0.48)) < 0.05 && normal.y > 0.97) {
		float ink = clamp((value - 0.03) / 0.24, 0.0, 1.0);
		paint = mix(reef * 0.85, reef * 1.8 + vec3(0.035, 0.04, 0.045), ink);
	}
	// The minimal reef (0.270.0): all of it pigment on the paper (paper_paint), as dense as paper_density has it.
	float density;
	if (minimal && paper_density(uv, inv_proj, inv_view, density))
		paint = paper_paint(density, world.xz + world_origin);
	// A plant or a fish a stamp: its own outline crisp, inside it its own hue (deepened to a pigment) in dots, densest
	// at its rims where it turns away, thinnest where it faces up.
	else if (minimal && paper_tagged(packed_normal.a, 0.42)) {
		float facing = clamp(packed_normal.z * 2.0 - 1.0, 0.0, 1.0);
		float most = max(raw.r, max(raw.g, raw.b));
		vec3 pigment = most > 0.01 ? mix(paper_pigment(), raw / most * 0.09, 0.75) : paper_pigment();
		paint = paper_paint_in(mix(1.0, 0.4, facing * facing), world.xz + world_origin, pigment);
	}
	else if (reef_volume > 0.5) {
		// (0.144.0) The reef in flat layers of brightness (the deeper, the darker): a step every study_layer_step metres
		// under her plane, each darker and hazier, flattened toward the deep water's colour; the last ones sink into the
		// void. Over her plane the rock is a near-black silhouette (still seen through its grain), her light still on it.
		float under = reef_plane_y - swim_level - h;
		if (under > 0.0) {
			float k = study_layer(under);
			// (The top layer's lift eased in off the plane: the cut lies right on it, and a hard step there flickered in
			// rows with the depth buffer's precision.)
			float top = mix(1.0, study_layer_top, smoothstep(0.15, 0.6, under));
			paint = mix(paint * top * pow(study_layer_dark, k), void_color * 0.8, min(study_layer_haze * k * haze, 0.85));
			// (The hatched cap at her plane, read a hair under it by the depth's precision, is rock, not water.)
			if (!object) paint = under < 0.15 ? band_over(paint, light, water_hue) : band_under(paint, k, light, water_hue);
		} else {
			paint = mix(paint, rock_hue * 0.006, study_over_black * smoothstep(0.0, 0.6, -under) * (1.0 - 0.75 * clamp(light, 0.0, 1.0)));
			if (!object) paint = band_over(paint, light, water_hue);
		}
	} else
		// The deeper, the darker.
		paint *= mix(1.0, study_deep_dark, smoothstep(0.0, study_deep_full, study_focus_low - h));
	// High near-camera ribs sit quietly at the edges and leave the playable band readable.
	float peripheral = smoothstep(0.22, 0.50, abs(uv.y - 0.5));
	return mix(paint, void_color * 0.9, 0.53 * peripheral * smoothstep(4.5, 11.0, h));
}

// The water's bending of the picture at a point of the screen (uv offset): her swells, the leaks' hot air (times
// hot_gain), the currents and the wakes. The pull and shaft waves also refract the swimplane's lighting.
// The exit funnels' spiral (0.246.0), as water_bend turns it: its crests over every funnel (0 off them), fading in
// from the throat and out at the rim.
float funnel_spiral(vec2 p) {
	float f = 0.0;
	for (int i = 0; i < dive_current_count; i++) {
		vec4 shaft = dive_currents[i];
		vec2 delta = p - shaft.xy;
		float r = length(delta) / shaft.z;
		if (r >= 1.0) continue;
		float phase = 3.0 * atan(delta.y, delta.x + 0.00001) + 16.0 * r + 6.0 * TIME * wobble;
		f += (0.5 + 0.5 * cos(phase)) * smoothstep(0.08, 0.3, r) * (1.0 - smoothstep(0.75, 1.0, r)) * shaft.w;
	}
	return f;
}

// The funnels' shading at a pixel (0.246.0), so they read over the open water's dark too: x its spiral's relief (+ the
// crest's side facing the north-west light, − the side in its shadow), y how deep into a throat (darker toward it).
vec2 funnel_shade(vec2 uv, mat4 ip, mat4 iv) {
	if (dive_current_count == 0) return vec2(0.0);
	vec3 cam, ray;
	view_ray(uv, ip, iv, cam, ray);
	vec2 p = (cam + ray * ((swim_level + 0.4 - cam.y) / min(ray.y, -1e-3))).xz;
	const vec2 L = vec2(-0.7071, -0.7071) * 0.14;
	float depth = 0.0;
	for (int i = 0; i < dive_current_count; i++) {
		float r = length(p - dive_currents[i].xy) / dive_currents[i].z;
		depth = max(depth, (1.0 - smoothstep(0.0, 1.0, r)) * dive_currents[i].w);
	}
	return vec2(funnel_spiral(p + L) - funnel_spiral(p - L), depth);
}

// A blast's pressure ring as a faint blurred band (0.252.0), so it shows on open water where there is nothing for it
// to bend: the swells with a blast's snap (5: BlastView's ring, CombatView.Shockwave), running out and fading as
// they spend their energy (as water_bend's).
float blast_ring(vec2 uv, mat4 ip, mat4 iv) {
	if (swell_count == 0) return 0.0;
	vec3 cam, ray;
	view_ray(uv, ip, iv, cam, ray);
	vec2 p = (cam + ray * ((swim_level + 0.4 - cam.y) / min(ray.y, -1e-3))).xz;
	float shade = 0.0;
	for (int i = 0; i < swell_count; i++) {
		float snap = swell_dirs[i].w;
		if (snap < 4.5) continue;
		vec4 s = swells[i];
		float reach = 2.6 * swell_dirs[i].z, start = swell_bases[i];
		float front = mix(start, reach, 1.0 - pow(1.0 - s.z, snap));
		float width = (0.45 + 0.9 * s.z) * sqrt(swell_dirs[i].z);
		float ahead = length(p - s.xy) - front;
		float fade = (1.0 - s.z) * exp(-1.6 * max(front - start, 0.0) / reach);
		shade += exp(-pow(ahead / width, 2.0)) * fade * min(s.w, 1.6) / 1.6;
	}
	return min(shade, 1.0);
}

vec2 water_bend(vec2 uv, mat4 ip, mat4 iv, vec2 vp, float hot_gain, out float swell_density, out float wake_glint, out vec2 wave_shift) {
	vec2 shift = vec2(0.0);
	wave_shift = vec2(0.0);
	swell_density = 0.0;
	wake_glint = 0.0;
	if (swell_count > 0 || current_count > 0 || leak_count > 0 || pull_count > 0 || heat_count > 0 || dive_current_count > 0 || oral_arm_heat.w > 0.0 || wake_gain > 0.0) {
		vec3 cam, ray;
		view_ray(uv, ip, iv, cam, ray);
		vec3 sp = cam + ray * ((swim_level + 0.4 - cam.y) / min(ray.y, -1e-3));
		// The water's eddies (as the currents' own): slow swirls with fine shivers riding them.
		vec2 q = sp.xz;
		float big = value_noise(q * 0.42 + vec2(0.0, TIME * 0.22));
		float ea = value_noise(q * 1.1 + vec2(big * 1.5, TIME * 0.55) + 3.7);
		float eb = value_noise(q * 0.95 + vec2(-TIME * 0.45, big * 1.5) + 19.1);
		float fine = value_noise(q * 2.8 + vec2(TIME * 0.9, -TIME * 0.7) + 41.3);
		vec2 eddy = vec2(ea - 0.5, eb - 0.5) + (fine - 0.5) * vec2(0.55, -0.55);
		float patch = mix(0.5, 1.0, smoothstep(0.25, 0.7, big));
		vec2 bend = vec2(0.0);
		for (int i = 0; i < swell_count; i++) {
			vec4 s = swells[i];
			vec2 d = sp.xz - s.xy;
			float r = length(d);
			if (r > 2.6 * swell_dirs[i].z + 3.0) continue;
			vec2 out_dir = d / max(r, 1e-3);
			float age = s.z;
			// Out to about 2.6 m (times its reach, z), quick at first (sharper still with a snap, w), easing; widening as
			// it goes; fading out.
			float reach = swell_dirs[i].z > 0.0 ? swell_dirs[i].z : 1.0;
			// (A snap below naught: drawn in toward its middle rather than out: a murkling regrowing.)
			bool inward = swell_dirs[i].w < 0.0;
			float snap = abs(swell_dirs[i].w) > 0.0 ? abs(swell_dirs[i].w) : 2.0;
			float sample_at = mod(atan(d.y, d.x + 0.00001) * (16.0 / TAU), 16.0);
			int start_sample = int(sample_at);
			int next_sample = (start_sample + 1) % 16;
			float start = mix(swell_shapes[i * 4 + start_sample / 4][start_sample % 4],
				swell_shapes[i * 4 + next_sample / 4][next_sample % 4], fract(sample_at));
			float end = 2.6 * reach + (start - swell_bases[i]) * 0.62;
			float front = inward ? mix(2.6 * reach, 0.05, pow(age, 1.0 / snap)) : mix(start, end, 1.0 - pow(1.0 - age, snap));
			if (inward && snap >= 8.0) {
				// The Teleporter's inward ripple springs past its endpoint and settles at the centre.
				float left = age - 1.0;
				float spring = 1.0 + left * left * (2.55 * left + 1.55);
				front = abs(mix(2.6 * reach, 0.0, spring)) + 0.05;
			}
			float width = (0.35 + 0.55 * age) * sqrt(reach);
			// A sharp leading edge, a softer wake behind it.
			float ahead = r - front;
			float band = exp(-pow(ahead / (ahead > 0.0 ? width * 0.6 : width * 1.3), 2.0));
			// Strongest behind her (the water she pushed), still there ahead of her; a ring with no way, even.
			float behind = dot(swell_dirs[i].xy, swell_dirs[i].xy) > 0.25 ? 0.45 + 0.55 * max(0.0, dot(out_dir, -swell_dirs[i].xy)) : 1.0;
			// (0.252.0) The water takes its energy as it runs: out at its reach a fifth is left (WaterRipple.Damping).
			float spent = inward ? 1.0 : exp(-1.6 * max(front - start, 0.0) / (2.6 * reach));
			float k = s.w * band * behind * patch * spent * (inward ? sin(3.14159 * age) : (1.0 - age) * (1.0 - age));
			bend += ((inward ? -out_dir : out_dir) * 0.6 + eddy) * k;
			swell_density += k;
		}

		// Metres on her plane to the screen (east is right, south, +z, is down): the framing shows about 25.6 m top to
		// bottom.
		shift += bend * 2.5 / 25.6 * vec2(vp.y / vp.x, 1.0) * wobble;
		// The leaks: hot air over each one's disc, where the ink comes through (the framing's 60Â° tilt taken out of its
		// height).
		for (int i = 0; i < leak_count; i++) {
			vec2 d = (sp.xz - leaks[i].xy) * vec2(1.0, look_squash);
			if (dot(d, d) > 4.0) continue;
			float hot = (1.0 - smoothstep(0.35, 1.1, length(d))) * leaks[i].z;
			shift += (d / max(length(d), 0.06) * 0.28 + eddy * 0.9) * hot * 0.6 * hot_gain / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// An elite murkling's pull: inward waves on the open side of its horseshoe, fading toward its flanks.
		for (int i = 0; i < pull_count; i++) {
			vec4 pl = pulls[i];
			vec2 d = sp.xz - pl.xy;
			float r = length(d);
			if (r > pl.z || pl.w <= 0.0) continue;
			vec2 out_dir = d / max(r, 1e-3);
			float forward = dot(out_dir, pull_directions[i]);
			float front = smoothstep(0.05, 0.78, forward);
			if (front <= 0.0) continue;
			float age = TIME * wobble;
			vec2 m = out_dir * (r + age * 1.8) * 1.4;
			float pa = value_noise(m * 0.9 + 3.7 + vec2(0.0, age * 0.3));
			float pb = value_noise(m * 1.05 + 19.1 - vec2(age * 0.3, 0.0));
			float pf = value_noise(m * 2.6 + 41.3);
			float arc = r + min(r, 6.0) * (1.0 - forward * forward) * 0.18;
			float crest = 0.5 + 0.5 * sin((arc + age * 3.2) * 2.2);
			float wave = crest * crest;
			vec2 pbend = vec2(pa - 0.5, pb - 0.5) * 0.42 + (pf - 0.5) * vec2(0.24, -0.24) - out_dir * 0.50;
			float mask = front * (1.0 - smoothstep(pl.z * 0.55, pl.z, r)) * smoothstep(0.25, 0.85, r) * pl.w;
			wave_shift += pbend * 0.76 * mask * wave * wobble / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// A bubble vault dissolving (0.169.0): a quick breath of hot air over it, a fast fine shimmer rising through it.
		for (int i = 0; i < heat_count; i++) {
			vec4 h = heats[i];
			float r = length(sp.xz - h.xy);
			if (r > h.z || h.w <= 0.0) continue;
			vec2 hq = sp.xz * 3.2 + vec2(0.0, TIME * 3.5);
			vec2 hb = vec2(value_noise(hq + 7.3) - 0.5, value_noise(hq * 1.15 + 23.9) - 0.5);
			float hot = (1.0 - smoothstep(h.z * 0.35, h.z, r)) * h.w;
			vec2 expansion = (sp.xz - h.xy) / max(r, 0.05);
			shift += (expansion * 0.36 + hb * 1.4 + eddy * 0.4) * hot / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// The phase advances as the wave travels to smaller radii, drawing the water down the shaft.
		for (int i = 0; i < dive_current_count; i++) {
			vec4 shaft = dive_currents[i];
			vec2 delta = sp.xz - shaft.xy;
			float distance_to_center = length(delta);
			float r = distance_to_center / shaft.z;
			if (r >= 1.0) continue;
			vec2 radial = delta / max(distance_to_center, 0.001);
			vec2 tangent = vec2(-radial.y, radial.x);
			float angle = atan(radial.y, radial.x + 0.00001);
			float phase = 3.0 * angle + 16.0 * r + 6.0 * TIME * wobble + big * 0.6;
			float crest = 0.5 + 0.5 * cos(phase);
			float gradient = (1.0 - smoothstep(0.05, 1.0, r)) * shaft.w;
			float wave = crest * crest * smoothstep(0.10, 0.30, r);
			vec2 swirl = 0.32 * radial + 0.65 * tangent + 0.26 * eddy;
			wave_shift += swirl * 0.46 * wave * gradient * wobble / 25.6 * vec2(vp.y / vp.x, 1.0);
		}
		// The water's slow draw toward the nearest way down (0.202.0): a faint hot-air shimmer carried to the nearest
		// funnel, stronger the nearer it; a background to everything else. (Faded where two funnels' waters meet.)
		if (dive_current_count > 0 && exit_flow_gain > 0.0) {
			float d1 = 1e9, d2 = 1e9;
			vec2 to = vec2(0.0);
			for (int i = 0; i < dive_current_count; i++) {
				if (dive_currents[i].w < 0.05) continue;
				vec2 delta = dive_currents[i].xy - sp.xz;
				float d = length(delta);
				if (d < d1) { d2 = d1; d1 = d; to = delta; } else if (d < d2) { d2 = d; }
			}
			if (d1 < 1e8) {
				vec2 fq = sp.xz - to / max(d1, 1e-3) * TIME * exit_flow_speed * wobble;
				vec2 fa = vec2(value_noise(fq * 1.3 + 5.1) - 0.5, value_noise(fq * 1.3 + 31.7) - 0.5);
				vec2 fb = vec2(value_noise(fq * 3.1 + 13.9) - 0.5, value_noise(fq * 3.1 + 47.3) - 0.5);
				float near = 1.0 - smoothstep(0.0, exit_flow_reach, d1);
				float amount = mix(exit_flow_far, 1.0, near * near) * smoothstep(0.0, 4.0, d2 - d1);
				shift += (fa + fb * 0.6) * amount * exit_flow_gain / 25.6 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The oral arm sheds a thin cone of shimmering water along the strike.
		if (oral_arm_heat.w > 0.0 && oral_arm_heat.z > 0.05) {
			vec2 q = sp.xz - oral_arm_heat.xy;
			float along = dot(q, oral_arm_heading);
			float across = dot(q, vec2(-oral_arm_heading.y, oral_arm_heading.x));
			float progress = clamp(along / oral_arm_heat.z, 0.0, 1.0);
			float width = 0.09 + progress * oral_arm_heat.z * 0.21;
			float cone = smoothstep(0.0, 0.18, progress) * (1.0 - smoothstep(0.76, 1.0, progress));
			cone *= (1.0 - smoothstep(width * 0.15, width, abs(across))) * oral_arm_heat.w;
			if (cone > 0.0) {
				vec2 hq = vec2(along * 5.2 - TIME * 23.0, across * 8.5);
				vec2 jitter = vec2(value_noise(hq) - 0.5, value_noise(hq + vec2(11.0, 4.0)) - 0.5);
				shift += (jitter + oral_arm_heading * 0.28) * cone * 0.085 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The currents: the picture wavers, like the air over a hot road, bent by eddies of denser water rolling down the
		// course with the flow and boiling as they go. It only bends: the water stays as bright as it is.
		if (current_count > 0) {
			vec2 cuv = sp.xz / current_span;
			vec4 cm = texture(current_map, cuv);
			vec2 flow = current_flows[clamp(int(texture(current_ids, cuv).a + 0.5), 0, 5)];
			if (cm.b * flow.y > 0.001 && cuv.x > 0.0 && cuv.y > 0.0 && cuv.x < 1.0 && cuv.y < 1.0) {
				vec2 m = vec2(cm.r - flow.x, cm.g);
				float t = TIME;
				float cbig = value_noise(m * vec2(0.32, 0.42) + vec2(0.0, t * 0.22));
				float ca = value_noise(m * vec2(0.9, 1.25) + vec2(cbig * 1.5, t * 0.55) + 3.7);
				float cb = value_noise(m * vec2(1.05, 0.85) + vec2(-t * 0.45, cbig * 1.5) + 19.1);
				float cfine = value_noise(m * vec2(2.6, 3.1) + vec2(t * 0.9, -t * 0.7) + 41.3);
				vec2 cbend = vec2(ca - 0.5, cb - 0.5) + (cfine - 0.5) * vec2(0.55, -0.55);
				float cmask = cm.b * flow.y * mix(0.35, 1.0, smoothstep(0.25, 0.7, cbig));
				shift += cbend * 0.5 * cmask / 25.6 * vec2(vp.y / vp.x, 1.0);
			}
		}
		// The two sides of the trail push in opposite directions, with fine shivers in the disturbed water.
		if (wake_gain > 0.0) {
			vec2 wuv = (sp.xz - wake_origin) / wake_span;
			if (wuv.x > 0.0 && wuv.y > 0.0 && wuv.x < 1.0 && wuv.y < 1.0) {
				vec2 push = (texture(wake_map, wuv).rg * 255.0 - 128.0) / 127.0;
				float wk = min(length(push), 1.0);
				if (wk > 0.008) {
					float shiver = value_noise(q * 3.5 + eddy * 2.0 + vec2(TIME * 2.4, -TIME * 1.5));
					vec2 shimmer = push * mix(0.56, 1.02, shiver) + eddy * wk * 0.82;
					shift += shimmer * (0.016 * wake_gain) * vec2(vp.y / vp.x, 1.0);
					wake_glint = wk * wake_gain * mix(0.30, 0.90, smoothstep(0.34, 0.73, shiver));
				}
			}
		}
	}
	return shift + wave_shift;
}

// Read the lighting through the same water as the scene, so a clear wave also bends the light behind it.
vec2 refracted_light_at(vec2 uv, mat4 ip, mat4 iv) {
	vec3 cam, ray;
	view_ray(uv, ip, iv, cam, ray);
	return cam.xz + ray.xz * (swim_level + RS_PLANE - cam.y) / min(ray.y, -0.001);
}

vec3 reveal_paint(vec3 col, vec2 at, vec4 beam, vec3 beam_hue) {
	if (!reef_darkness_on && !beam_in_open_water) return col;
	vec4 point_light = reef_darkness_on ? reef_point_light(at) : vec4(0.0);
	float sky = reef_darkness_on ? reef_sky(at) : 1.0;
	float strength = point_light.a + beam.a;
	vec3 hue = (point_light.rgb + beam_hue * beam.a) / max(strength, 1e-4);
	float direct = reef_light_coverage(strength);
	float reveal = mix(sky, 1.0, direct);
	vec3 tint = mix(vec3(1.0), hue, 0.64 * direct * (1.0 - 0.65 * sky));
	// (The minimal reef keeps a little more of its unlit rock, so its contours are almost seen in the darkest depths.)
	vec3 lit = col * mix(dark_arena ? 0.0 : reef_art == 8 ? 0.08 : 0.035, 1.0, reveal) * tint;
	// (Look 8, 0.270.0: the lights mostly cut the dark away, the sheet seen as it is; a breath of their glow, half of
	// her beam's, so her light stays the warm one on the sea-green paper.)
	bool sheet = reef_art == 8 && reef_volume > 0.5;
	return lit + beam.rgb * (sheet ? 0.5 : 1.0) + point_light.rgb * (0.16 / (1.0 + 0.20 * point_light.a)) * (sheet ? 0.2 : 1.0);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	float depth = texture(depth_tex, uv).r;
	vec4 view = INV_PROJECTION_MATRIX * vec4(uv * 2.0 - 1.0, depth, 1.0);
	view.xyz /= view.w;
	vec3 world = (INV_VIEW_MATRIX * vec4(view.xyz, 1.0)).xyz;
	float h = world.y - swim_level;
	// Nothing drawn (reverse-Z far plane): the open deep.
	bool open_deep = depth <= 1e-6;
	bool reef_water_fx = reef_volume > 0.5 && floor_fog;
	float reef_gap = open_deep ? reef_view.x : reef_plane_y - world.y;
	vec3 rock_hue = study_hue();
	vec3 water_hue = rock_hue;
	float biome_haze = 1.0;
	if (reef_biome_on > 0.5 && reef_volume > 0.5) {
		vec3 sample_at = world;
		if (open_deep) {
			vec3 cam, ray;
			view_ray(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, cam, ray);
			sample_at = cam + ray * (reef_plane_y - cam.y) / min(ray.y, -0.001);
		}
		vec3 p = vec3(sample_at.x, sample_at.z, -sample_at.y) * reef_biome_scale + reef_biome_offset;
		vec4 local_rock = texture(reef_biome_rock, p);
		vec4 local_water = texture(reef_biome_water, p);
		rock_hue = local_rock.rgb;
		water_hue = local_water.rgb;
		biome_haze = max(0.0, biome_haze + 2.0 * local_rock.a - reef_biome_baseline.x);
	}
	if (painted_study && debug_view == 0) {
		float menace = clamp(reef_menace * 1.2, 0.0, 1.0);
		vec3 void_color = study_sea(water_hue) * 0.45;
		vec3 eye = rs_eye(world, CAMERA_POSITION_WORLD, INV_VIEW_MATRIX, PROJECTION_MATRIX);
		float h0;
		// The water bends the picture here too (her swells, the leaks' hot air, the currents, the wakes): the paint is
		// read through it, the hot air stronger (study_hot_gain) so it shows over the painted reef.
		float swell_density, wake_glint;
		vec2 wave_shift;
		vec2 suv = uv + water_bend(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE, study_hot_gain, swell_density, wake_glint, wave_shift) * study_bend_gain;
		bool beam_active = reef_darkness_on || beam_in_open_water;
		vec2 lit_at = beam_active ? refracted_light_at(uv + wave_shift * study_bend_gain, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX) : world.xz;
		vec3 beam_hue = vec3(0.0);
		vec4 beam = beam_active ? reef_beam_light(lit_at, beam_hue) : vec4(0.0);
		vec3 paint = study_paint(suv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, PROJECTION_MATRIX, CAMERA_POSITION_WORLD,
			void_color, rock_hue, water_hue, biome_haze, beam.a, h0);
		// Out of focus: the paint gathered from a disc round the pixel, as wide as the layer lies far from her plane
		// (a spiral of taps, turned per pixel so no pattern shows).
		float off = open_deep ? 0.0 : h0 < study_focus_low ? study_focus_low - h0 : max(h0 - study_focus_high, 0.0);
		float radius = h0 < study_focus_low ? min(off * study_blur_below_px, study_blur_below_most) : min(off * study_blur_px, study_blur_most);
		float plane = reef_plane_y - swim_level;
		float lower_focus = reef_water_fx && !open_deep ? smoothstep(0.9, 10.0, plane - h0) : 0.0;
		radius += 2.0 * lower_focus;
		// (The minimal reef keeps its depth in its pigment's thinning, never blurred: the dots stay crisp.)
		if (reef_art == 8) radius = -1.0;
		if (reef_volume > 0.5 && !open_deep && plane - h0 > 0.0) radius += study_layer_blur * study_layer(plane - h0);
		if (radius > 0.75) {
			const int TAPS = 8;
			float turn = 6.2831853 * fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
			vec3 sum = paint;
			float total = 1.0;
			for (int i = 0; i < TAPS; i++) {
				float a = float(i) * 2.3999632 + turn;
				vec2 o = vec2(cos(a), sin(a)) * radius * sqrt((float(i) + 0.5) / float(TAPS)) / VIEWPORT_SIZE;
				float ht;
				vec3 tap = study_paint(suv + o, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, PROJECTION_MATRIX, CAMERA_POSITION_WORLD,
					void_color, rock_hue, water_hue, biome_haze, beam.a, ht);
				// Keep the foreground from bleeding into the softer water seen through its dither.
				float weight = 1.0 - smoothstep(0.0, 0.25, lower_focus) * smoothstep(plane - 0.3, plane, ht);
				sum += tap * weight;
				total += weight;
			}
			paint = sum / total;
		}
		if (reef_water_fx && reef_gap > 0.9 && reef_art != 8) {
			vec3 cam, ray;
			view_ray(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, cam, ray);
			// (0.144.0) A sheet of haze at each layer's step, drifting, between her plane and what the ray meets: the
			// lower the layer, the more sheets over it.
			float down = 1.0 / min(ray.y, -0.001);
			for (int i = 1; i <= 4; i++) {
				float sheet_at = float(i) * study_layer_step;
				if (reef_gap <= sheet_at) break;
				vec2 q = cam.xz + ray.xz * (reef_plane_y - sheet_at - cam.y) * down + world_origin;
				float n = value_noise(q * 0.09 + vec2(float(i) * 13.1, TIME * 0.05 * float(i)));
				paint = mix(paint, void_color * 0.75, 0.16 * biome_haze * smoothstep(0.3, 0.8, n));
			}
		}
		paint += vec3(0.54, 0.72, 0.76) * wake_glint * 0.064;
		// A compact glow is visible around her bell even over a floor beyond the lamp's reach.
		// Integrate only the water above the swimming plane, stopping at any nearer surface.
		if (her_glow_on > 0.5 && her_scatter > 0.0) {
			vec3 ray = normalize(world - eye);
			float above_water = (eye.y - swim_level - RS_PLANE) / max(-ray.y, 0.001);
			float end_at = max(0.0, min(distance(world, eye), above_water));
			float sideways = length(cross(her_light_at.xyz - eye, ray)) / max(her_light_at.w, 0.1);
			float falloff = 1.0 - smoothstep(0.19, 0.61, sideways);
			float glow = her_water(eye, ray, 0.0, end_at, 0.5);
			vec3 pearl = mix(her_show_light, vec3(1.0, 0.81, 0.60), 0.31);
			paint += pearl * min(1.20 * glow, 0.09) * falloff;
		}
		// The frame's dark corners (no film grain since 0.194.0: it speckled the water).
		vec2 corner = (uv - 0.5) * vec2(VIEWPORT_SIZE.x / VIEWPORT_SIZE.y, 1.0);
		paint *= 1.0 - corner_dark * smoothstep(0.4, 1.0, length(corner));
		// (Look 8: the whole sheet's tooth, paper and pigment alike, read where the pixel's ray meets her plane.)
		if (reef_art == 8 && reef_volume > 0.5) paint *= 0.9 + 0.2 * paper_tooth(lit_at + world_origin);
		// (Look 8: any light, hers or another's, washes the sheet's pigment pale toward the bare paper, rock and open deep
		// alike; what stands on the sheet (a stamp, a creature's ink) keeps its own colour.)
		if (reef_art == 8 && reef_volume > 0.5 && reef_darkness_on) {
			float stored = texture(passage_normals, uv).a;
			bool on_sheet = open_deep || stored <= 0.5 / 255.0 || stored >= 254.5 / 255.0 || paper_tagged(stored, 0.12);
			if (on_sheet) paint = mix(paint, max(paint, paper_tint()), 0.6 * reef_light_coverage(beam.a + reef_point_light(lit_at).a));
		}
		vec3 drawn = mix(reveal_paint(paint, lit_at, beam, beam_hue), vec3(0.84, 0.76, 0.63), edge_flash * 0.30);
		// The exit funnels shaded (0.246.0): the spiral's crests catch a cool glint on their lit side and throw a shadow on
		// the other, and the water darkens down toward the throat, so a funnel shows over the open water's dark.
		vec2 funnel = funnel_shade(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
		if (funnel.y > 0.0) {
			drawn *= max(0.0, 1.0 - 0.8 * funnel.y * funnel.y - 0.6 * max(-funnel.x, 0.0));
			drawn += mix(vec3(0.3, 0.4, 0.45), water_hue, 0.4) * 0.09 * max(funnel.x, 0.0);
		}
		// A blast's pressure ring (0.252.0): a faint blurred band in the funnels' tint riding it, lifting the open
		// water's dark a little and dimming what is bright, so the wave reads anywhere.
		float ring = blast_ring(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
		if (ring > 0.0) drawn = drawn * (1.0 - 0.1 * ring) + mix(vec3(0.3, 0.4, 0.45), water_hue, 0.4) * 0.4 * ring;
		// The reef drawn on fine-grained paper (0.244.0; finer in 0.245.0): its floor and walls, lit or not, under a dense
		// even grain fixed to the world, as fine as sand, a little lighter and darker by turns: soft, never blotched.
		// What stands clear of the terrain at her plane (a creature, a boss) stays clean, as she does.
		if (reef_grain > 0.0 && !open_deep && reef_art != 8) {
			float thing = sun_has_shadow > 0.5 ? smoothstep(0.45, 0.8, world.y - ink_relief(world).z) * smoothstep(-1.0, -0.3, h) : 0.0;
			vec2 wp = world.xz + world_origin;
			float sand = value_noise(wp * 52.0) * 0.65 + value_noise(wp * 23.0 + 5.0) * 0.35;
			float g = reef_grain * (1.0 - thing);
			float dark = 1.0 - smoothstep(0.0, 0.15, dot(drawn, vec3(0.33)));
			drawn = drawn * (1.0 + g * 0.2 * (sand - 0.5)) + g * paper_ink * 0.012 * sand * dark;
		}
		ALBEDO = drawn;
	} else {
	float below = open_deep ? 40.0 : max(-h - focus_below, 0.0);
	if (!floor_fog && !open_deep) below = 0.0;
	float above = open_deep ? 0.0 : max(h - focus_above, 0.0);
	// Soften the blur's edge where high rock meets lower ground: take the highest of a few nearby depths, so the
	// boundary is a smooth margin instead of the mesh's stair-stepped silhouette.
	{
		vec2 px = 3.0 / VIEWPORT_SIZE;
		for (int k = 0; k < 4; k++) {
			vec2 o = vec2(k == 0 ? px.x : k == 1 ? -px.x : 0.0, k == 2 ? px.y : k == 3 ? -px.y : 0.0);
			float dk = texture(depth_tex, uv + o).r;
			if (dk <= 1e-6) continue;
			vec4 vk = INV_PROJECTION_MATRIX * vec4((uv + o) * 2.0 - 1.0, dk, 1.0);
			vk.xyz /= vk.w;
			float hk = (INV_VIEW_MATRIX * vec4(vk.xyz, 1.0)).y - swim_level;
			above = max(above, max(hk - focus_above, 0.0) * 0.85);
		}
	}

	// Refraction: the picture swims very slightly, more for what lies deeper.
	vec2 wob = vec2(sin(uv.y * 38.0 + TIME * 1.3 + uv.x * 9.0), cos(uv.x * 31.0 + TIME * 1.1 - uv.y * 7.0));
	vec2 suv = uv + wob * wobble * (0.0006 + 0.0012 * smoothstep(0.0, 6.0, below));
	// Her swells: where this pixel's ray crosses her plane, a ring of moving water spreading from where she pushed off â€”
	// the currents' shimmer (CurrentView): the picture wavers, bent by eddies of denser water boiling as they go, and is
	// shoved outward along the ring; the water thickens a shade where it passes. No surface ripple, no lines.
	float swell_density, wake_glint;
	vec2 wave_shift;
	suv += water_bend(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE, 1.0, swell_density, wake_glint, wave_shift);
	bool beam_active = reef_darkness_on || beam_in_open_water;
	vec2 lit_at = beam_active ? refracted_light_at(uv + wave_shift, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX) : world.xz;
	vec3 beam_hue = vec3(0.0);
	vec4 beam = beam_active ? reef_beam_light(lit_at, beam_hue) : vec4(0.0);

	float hole_deep = hole_at(world);

	// Painted, the depths below her are stated as flat layers of water (each a step deeper, hazier), barely blurred.
	float layered = below;
	// (Watercolour, look 7: its own water, below.)
	bool paper = post_art == 7;
	// (Water: all that lies under the walls' line, as the reef's surface paints it, reef_art.gdshaderinc's art_water.)
	float paper_deep = !paper ? 0.0 : open_deep ? 1.0 : 1.0 - smoothstep(0.06, 0.14, h);
	if (post_art > 0 && post_art != 4 && post_art != 5 && !paper && !open_deep) {
		float x = below / 2.2;
		layered = (floor(x) + smoothstep(0.8, 1.0, fract(x))) * 2.2;
	}
	// The deeper, the softer: a few metres down (a shallow seabed's dunes) only a little, its full blur by about 14 m.
	// Drawn in felt tip (look 4), the deep is not blurred at all: the stippling states it.
	float lod = below_blur * (post_art == 4 ? 0.0 : post_art > 0 && post_art != 5 ? 0.12 : 1.0) * (below > 0.0 ? 0.2 + 0.8 * smoothstep(0.0, 14.0, below) : 0.0) * smoothstep(0.0, 0.8, below)
		+ above_blur * smoothstep(0.0, 9.0, above);
	float peak = open_deep ? 0.0 : smoothstep(peak_from, peak_from + peak_span, h);
	lod += peak_blur * peak;
	// Watercolour: the walls stay crisp at every height; all that lies under her plane runs soft, wet into wet.
	if (paper) lod = paper_blur * smoothstep(0.5, 4.0, below);
	if (reef_water_fx && !open_deep && (post_art == 0 || post_art == 5)) lod += 0.65 * smoothstep(0.9, 10.0, reef_gap);
	vec3 col = blurred(suv, lod);
	// Blasts' marks: inside each, the picture smeared in toward its middle (a zoom blur), strongest at its heart,
	// softening out to its rim and fading as it ages â€” painterly, never a bright disc.
	if (blur_count > 0) {
		vec3 bcam, bray;
		view_ray(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, bcam, bray);
		vec3 bp = bcam + bray * ((swim_level - bcam.y) / min(bray.y, -1e-3));
		for (int i = 0; i < blur_count; i++) {
			vec4 b = blurs[i];
			float r = distance(bp.xz, b.xy);
			float k = (1.0 - smoothstep(b.w * 0.35, b.w, r)) * (1.0 - b.z) * (1.0 - b.z);
			if (k < 0.002) continue;
			vec4 c = PROJECTION_MATRIX * VIEW_MATRIX * vec4(b.x, swim_level, b.y, 1.0);
			vec2 cuv = c.xy / c.w * 0.5 + 0.5;
			vec3 acc = col;
			for (int t = 1; t <= 6; t++) acc += blurred(mix(suv, cuv, float(t) / 6.0 * 0.18 * k), lod + 0.8 * k);
			col = mix(col, acc / 7.0, clamp(k * 1.6, 0.0, 1.0));
		}
	}

	// Felt tip and highlighter (look 6): the marker's flat tones, and the felt tip's line round every silhouette. Laid on
	// before the water, so what lies deep has its line softened by the water over it, as all else there.
	if (post_art == 6 && !open_deep) {
		float reef = max(smoothstep(0.9, 2.2, below), smoothstep(0.6, 2.0, above));
		col = art_marker_fill(col, mix(1.25, 0.85, reef), 1.0 - reef);
		// The boldest line on what is at her plane (the creatures, the bosses); the floor's own things under it lightly,
		// so the reef never takes the eye from them.
		float line = art_outline(uv, FRAGCOORD.xy, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE) * mix(1.0, 0.3, smoothstep(0.9, 2.2, below));
		// Navy ink on the lit page; in a cave's dark a fluorescent line instead, as a highlighter on black paper.
		col = mix(col, mix(vec3(0.025, 0.035, 0.085), vec3(0.12, 0.55, 0.7), reef_dark), line * mix(0.7, 0.35, reef_dark));
	}

	// How much water this pixel is seen through (the painted looks: as deep as it lies).
	bool one_reef = (post_art == 0 || post_art == 5 || paper) && !open_deep;
	float seen = !floor_fog ? 0.0 : one_reef ? mix(reef_water, below, smoothstep(far_water, far_water + 6.0, below)) : layered;
	// Everything is seen through water: reds fade and a turquoise in-scatter rises with the water between the sea
	// surface and what this pixel shows.
	float column_in = clamp((sea_surface_y - (open_deep ? -40.0 : one_reef ? swim_level - seen : world.y)) / 20.0, 0.0, 1.5);
	// What her own light falls on keeps its warmth: her light travels a few metres, not down from the surface.
	float lit = open_deep ? 0.0 : her_clear(world) * her_glow_on;
	if (reef_biome_on > 0.5 && reef_volume > 0.5)
		col = study_grade(col, 0.48 * (1.0 - lit) * (1.0 - smoothstep(0.20, 0.48, max(col.r, max(col.g, col.b)))), rock_hue);
	column_in *= 1.0 - 0.55 * reef_showcase;
	col *= mix(vec3(1.0), vec3(0.64, 0.9, 1.05), column_in * (1.0 - 0.6 * lit));
	col = mix(col, reef_water_deep * 0.7, 0.13 * column_in);

	// The water over it: clear in the Shallows (a light veil), thick murk deeper down (reef_fog); and past the reef, the
	// deeps sink into it, the depth's murk far below.
	vec3 water = mix(reef_water_deep, reef_murk, smoothstep(2.0, 16.0, seen));
	if (reef_biome_on > 0.5 && reef_volume > 0.5)
		water = study_grade(water, 0.85, water_hue);
	float veil = mix(0.18, 0.5, reef_fog) * (post_art > 0 && post_art != 5 && !paper ? 0.7 : 1.0);
	float fog = smoothstep(0.0, 1.8, seen) * (veil + (0.85 - veil) * (1.0 - exp(-seen * deep_fog * (0.6 + reef_fog))));
	// Drawn in felt tip (look 4), the water a lighter veil, so the stippling under it still reads.
	if (post_art == 4) fog *= 0.55;
	// The water she lights is a thinner veil over what she shows, never none: what lies deeper still sinks into the water
	// in her light, so the reef keeps its depth round her.
	col = mix(col, water, min(fog * biome_haze, 0.96) * (1.0 - 0.45 * lit));
	// Under her plane, the water thickens into a fog that hides the depths (thinner where her light reaches down).
	if (below_fog > 0.0 && !paper && !open_deep && below > 0.0) {
		float under = below_fog * smoothstep(0.15, below_fog_depth, below) * (1.0 - 0.5 * lit);
		col = mix(col, mix(reef_water_deep, reef_murk, 0.2), under);
	}
	// Watercolour: where nothing is drawn (the open deep), the water's dark wash and its paper, as the reef's surface
	// paints them under her plane (reef_art.gdshaderinc's art_wash).
	if (paper && open_deep) {
		float deep = 1.0;
		vec3 dark = mix(reef_water_deep, reef_murk, 0.45) * paper_dark;
		col = mix(col, dark, deep * (0.86 - 0.3 * lit));
		vec3 pcam, pray;
		view_ray(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, pcam, pray);
		vec2 on_plane = (pcam + pray * ((swim_level - pcam.y) / min(pray.y, -1e-3))).xz + world_origin;
		float tooth = value_noise(on_plane * 9.0) * 0.55 + value_noise(on_plane * 21.0 + 13.0) * 0.45;
		float mottle = value_noise(on_plane * 0.9 + 5.0) * 0.6 + value_noise(on_plane * 2.3 + 17.0) * 0.4;
		// (And the wash itself uneven: broad soft clouds where it dried lighter and darker.)
		float cloud = value_noise(on_plane * 0.13 + 71.0) * 0.6 + value_noise(on_plane * 0.37 + 9.0) * 0.4;
		float hollow = smoothstep(0.35, 0.75, tooth);
		col *= mix(1.0, (0.9 + 0.12 * mottle) * (1.0 - 0.26 * hollow) * (1.0 + 0.08 * (1.0 - hollow)) * (0.7 + 0.6 * cloud), deep);
	}
	// A way down: the ground gives way to the water itself.
	col = mix(col, reef_water_deep * hole_shade, hole_deep);
	// Her swells thicken the water a shade where they pass.
	col = mix(col, reef_water_deep, clamp(swell_density, 0.0, 1.0) * 0.05);
	// The wakes: a faint shimmer of light along each arm.
	col += vec3(0.9, 1.0, 1.0) * wake_glint * 0.06 * (0.4 + dot(col, vec3(0.3, 0.5, 0.2)));

	// Her glow lands on the floor (DESIGN-TOPDOWN Â§5): in daylight bioluminescence reads not as brightness but as a
	// warm tint on what is near, and as shadow contrast. A broad warm pool (her_glow.w metres, showing on pale sand
	// too) lets the reef advertise her; a small soft dark blob straight under the bell (about 1.2Ã— its radius) gives her
	// bright body the dark anchor it needs to pop. Laid on after the water's veil so neither is washed out; only on what
	// lies below her (never rock over her head), fading as the gap below her grows. She herself is drawn after this
	// pass, so the shadow never darkens her.
	if (her_glow_strength > 0.0 && !open_deep) {
		float gap = her_glow.y - world.y;
		// Round her as the eye sees her: the point of the floor behind her on the screen (the camera is tilted, so what lies
		// straight under her shows south of her).
		float d = distance(world.xz, her_glow.xz - vec2(0.0, look_slant * gap));
		float k = her_glow_strength * smoothstep(0.1, 0.5, gap) * (1.0 - smoothstep(5.0, 10.0, gap));
		// Only where her light reaches: the reef's walls and rises keep it from what lies behind them.
		float pool = exp(-pow(d / (her_glow.w * 0.55), 2.0)) * k * her_sight(world);
		vec3 warm = her_warm;
		if (post_art == 6) {
			// A highlighter's wash: flat to its edge, the edge a little ragged, the colour vivid.
			float r = d / (her_glow.w * 0.45) + (value_noise(world.xz * 1.3) - 0.5) * 0.12;
			pool = (1.0 - smoothstep(0.78, 0.9, r)) * k * her_sight(world);
			// Her light's own colour, paled toward white, not the orange of her warm tint.
			warm = mix(her_light, vec3(1.0), 0.45);
			col = mix(col, col * warm * 1.15 + warm * 0.04, pool * 0.18);
		}
		else col = mix(col, col * warm * 1.15 + warm * 0.06, pool * 0.65);
		float shadow = (1.0 - smoothstep(0.1, 0.62, d)) * k * (1.0 - smoothstep(2.0, 5.0, gap));
		col *= 1.0 - 0.6 * shadow;
	}
	vec3 cam, ray;
	view_ray(uv, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, cam, ray);

	// God rays: march the view ray through the water column, from the sea surface down to what it hits, summing the
	// shaft density (parallel to the sun, drifting with the swell) where the sun reaches. Longer water paths gather more
	// light; rock that shades the water leaves it dark, so the light falls in beams past the walls and through arches.
	vec3 hit = open_deep ? cam + ray * 90.0 : world;
	float t0 = ray.y < -1e-3 ? max((sea_surface_y - cam.y) / ray.y, 0.0) : 0.0;
	float t1 = max(dot(hit - cam, ray), t0);
	float span = t1 - t0;
	float shafts = 0.0;
	if (reef_rays > 0.0 && span > 0.1) {
		// (Evenly spaced samples, not jittered per pixel: the jitter read as grain in the water, 0.194.0.)
		for (int i = 0; i < 10; i++) {
			vec3 q = cam + ray * (t0 + span * (float(i) + 0.5) / 10.0);
			// Only where the sun reaches: rock, arches and cave roofs cut the shafts off (SunMap).
			shafts += sun_shafts(q + vec3(world_origin.x, 0.0, world_origin.y), TIME) * sun_lit(q);
		}
		shafts /= 10.0;
	}
	float column = smoothstep(0.0, 26.0, span);
	col += reef_sun * shafts * column * reef_rays * light_strength * 0.22 * (1.0 - 0.5 * smoothstep(0.0, 8.0, above));

	// Her glow scatters in the water her light passes through, along this pixel's whole view ray (light_field): a soft
	// glow round her.
	vec3 on_layer = cam + ray * ((player_pos.y - cam.y) / min(ray.y, -1e-3));
	float ign = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	// (The drawn look's bubbles' halos are stronger, for their fluorescence; her own glow in the water fainter and
	// nearer white, so the floor round her is not washed orange.)
	float glow_boost = post_art == 6 ? 1.35 : 1.0;
	vec3 her_tint = post_art == 6 ? mix(her_warm, vec3(1.0), 0.4) : mix(her_warm, vec3(0.95, 0.97, 1.0), 0.55 * reef_showcase);
	float her_k = post_art == 6 ? 0.55 : 1.0;
	// (The ink look: her light a sunset, by how far from her each point of her plane lies.)
	if (ink_look > 0.0 && her_light_at.w > 0.0)
		her_tint = mix(her_tint, ink_sunset(distance(on_layer.xz, her_light_at.xz) / her_light_at.w), ink_look);
	col += her_tint * her_inscatter(cam, ray, t0, open_deep ? t0 + 120.0 : t1, ign) * her_k;
	// Her light: a faint glow in the water all round her, and where it falls on the reef a warm lift of what is there
	// (its own colour brightened, not a haze laid over it), fading as a lamp's light does.
	col += her_tint * her_water(cam, ray, t0, open_deep ? t0 + 120.0 : t1, ign) * 0.15 * her_k;
	if (!open_deep) {
		float on = her_reach(world) * her_k * her_glow_on;
		col = col * (1.0 + her_tint * on * (her_seat > 0.0 ? 0.42 : 0.6) * her_lantern) + her_tint * on * on * 0.05 * her_lantern;
		vec2 seat = on_layer.xz - player_pos.xz;
		col *= 1.0 - her_seat * exp(-dot(seat, seat) / 1.7);
	}
	// Her bubbles carry light: each a small halo of its own on the same layer, the same depth-darkness scaling as hers
	// (subtle in the bright Shallows, glorious in the deep).
	float bubbles = 0.0;
	// (In the ink look her bubbles' light shows the reef round them as her beam's does, the harder the shot the wider
	// and the more: LightMemory.ShotShown.)
	float shot_shown = 0.0;
	// (How wide and how strongly: LightMemory's own numbers, so the light now and its afterimage are the same light.)
	for (int i = 0; !reef_darkness_on && i < bubble_count; i++) {
		vec4 b = bubble_lights[i];
		vec2 ob = on_layer.xz - b.xy;
		float e = exp(-dot(ob, ob) / (b.z * b.z));
		bubbles += e * b.w;
		shot_shown = max(shot_shown, exp(-dot(ob, ob) / (b.z * b.z * shot_spread)) * clamp(b.w * shot_gain, 0.0, 1.0));
	}
	col += bubble_color * bubbles * halo_strength * glow_boost * glow_boost * (0.35 + 0.65 * fog) * (1.0 - smoothstep(0.0, 4.0, above)) * (0.6 + 0.8 * reef_menace);
	// The clam rooms' light, each in its pearl's colour: lifting what lies in them toward it, and a haze of it in the
	// water over them, so a room shows from afar what it holds.
	vec3 clam = vec3(0.0);
	float pearl_shown = 0.0;
	for (int i = 0; !reef_darkness_on && i < clam_count; i++) {
		vec4 g = clam_glows[i];
		vec2 og = on_layer.xz - g.xy;
		float near_glow = exp(-dot(og, og) / (g.z * g.z));
		clam += clam_colors[i] * near_glow * g.w;
		pearl_shown = max(pearl_shown, near_glow * min(g.w * 3.0, 1.0));
	}
	// (Gently: lifted hard, the room and its pearl wash out and the pearl's pattern is lost.)
	col = col * (1.0 + clam * 0.45) + clam * 0.1;

	// Grade: the depth's saturation; shadows cooled toward the water, highlights a touch of sun. Outside her light (her
	// glow and her beam, and what the sealed leaks have woken) the reef keeps little of its colour and some of its light.
	float shown = open_deep ? 0.0 : max(max(lit, reef_show(world, rs_eye(world, CAMERA_POSITION_WORLD, INV_VIEW_MATRIX, PROJECTION_MATRIX))), pearl_shown * 0.9);
	// (The ink look: her shots' light, and the afterimage of where her light has just been.)
	if (ink_look > 0.0 && !open_deep) {
		float after = 0.0;
		if (her_after_rect.z > 0.0) {
			// (Softened over about a metre, so its edge is a smooth fall, never the grid's cells.)
			vec2 a = (world.xz - her_after_rect.xy) / her_after_rect.zw, t = 0.45 / her_after_rect.zw;
			after = texture(her_after, a).r * 0.36
				+ (texture(her_after, a + vec2(t.x, 0.0)).r + texture(her_after, a - vec2(t.x, 0.0)).r
				+ texture(her_after, a + vec2(0.0, t.y)).r + texture(her_after, a - vec2(0.0, t.y)).r) * 0.16;
			after = smoothstep(0.0, 1.0, after);
		}
		// (As high as her light reaches, never an arch over her: rs_height.)
		shown = max(shown, max(shot_shown, after) * ink_look * rs_height(world, swim_level + RS_PLANE));
	}
	col *= mix(unlit_dim, 1.0, shown);
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	// (Its values drawn together where she does not light it: darks lifted a little, lights held down.)
	if (unlit_flatten > 0.0) {
		float flat_to = mix(luma, 0.2 * unlit_dim, unlit_flatten * (1.0 - shown) * (paper ? 0.0 : 1.0));
		col *= flat_to / max(luma, 1e-3);
		luma = flat_to;
	}
	// (The reef's brightest rolled off: her own body and light, drawn after this pass, stay the brightest on screen.)
	if (highlight_knee > 0.0) {
		float over_knee = max(luma - highlight_knee, 0.0);
		float rolled = 1.0 / (1.0 + 2.2 * over_knee);
		col *= rolled;
		luma *= rolled;
	}
	col = mix(vec3(luma), col, reef_saturation * mix(paper ? max(unlit_saturation, 0.55) : unlit_saturation, 1.0, shown));
	// Shadows take the water's hue at their own brightness (cool, not lifted).
	float wl = max(dot(reef_water_deep, vec3(0.299, 0.587, 0.114)), 0.01);
	// (Not what her own light falls on: her warmth reaches the eye.)
	col = mix(col, reef_water_deep / wl * luma, (1.0 - smoothstep(0.0, 0.3, luma)) * 0.45 * (1.0 - lit) * (1.0 - 0.5 * reef_showcase));
	col = mix(col, col * (reef_sun * 0.2 + 0.82), smoothstep(0.5, 1.0, luma) * 0.3 * (1.0 - lit));

	// A cave's dark is never black: where the depth breaks (an edge of rock, a ledge, a creature's rim) a faint cool line
	// shows what is there, all but hidden; not where her light already shows it.
	if (reef_dark > 0.0) {
		vec2 px = 1.5 / VIEWPORT_SIZE;
		float zc = view_depth(uv, INV_PROJECTION_MATRIX);
		float e = abs(view_depth(uv + vec2(px.x, 0.0), INV_PROJECTION_MATRIX) - zc) + abs(view_depth(uv - vec2(px.x, 0.0), INV_PROJECTION_MATRIX) - zc)
			+ abs(view_depth(uv + vec2(0.0, px.y), INV_PROJECTION_MATRIX) - zc) + abs(view_depth(uv - vec2(0.0, px.y), INV_PROJECTION_MATRIX) - zc);
		float edge = smoothstep(0.015, 0.09, e / max(zc, 1.0));
		col += vec3(0.2, 0.25, 0.4) * edge * 0.22 * reef_dark * (1.0 - lit);
	}

	// The sheet's paper (look 6): a fine tooth, and the faint unevenness of a wash dried on it.
	if (post_art == 6) {
		float tooth = hash12(floor(FRAGCOORD.xy * 0.5));
		float wash = value_noise(FRAGCOORD.xy * 0.006) * 0.6 + value_noise(FRAGCOORD.xy * 0.02 + 9.0) * 0.4;
		col *= 0.955 + 0.05 * tooth + 0.06 * (wash - 0.5);
	}
	// The ink look (CROSSOVER.md Â§12): laid over the graded world, before the vignette.
	if (ink_look > 0.0) {
		// (Read where the water bends the picture, suv: a wake's or a current's bend then ripples the washes, the dots and
		// the lines too, so what swims shows in the dark as a hot-air shimmer of the reef.)
		float idepth = texture(depth_tex, suv).r;
		vec4 iview = INV_PROJECTION_MATRIX * vec4(suv * 2.0 - 1.0, idepth, 1.0);
		vec3 iworld = (INV_VIEW_MATRIX * vec4(iview.xyz / iview.w, 1.0)).xyz;
		float ih = iworld.y - swim_level;
		vec2 wp = iworld.xz + world_origin;
		float il = max(dot(col, vec3(0.299, 0.587, 0.114)), 0.0);
		// Its light as it was before the unlit reef was dimmed: the wash's value.
		float il0 = min(il / max(mix(unlit_dim, 1.0, shown), 0.05), 1.0);
		// Flat washes: the light stepped into four tones, each step's soft edge a halftone (a 45Â° dot screen whose dots
		// grow as the edge goes on), so a shadow is a flat fill with dots at its edge, never a gradient.
		// (The biome's own screen, fixed to the reef: ink_screen.)
		// (The rock's steps dithered at their edges, the water's dotted: q0 the rock's, qw the water's.)
		float dotted = ink_screen(wp);
		float x0 = sqrt(il0) * 4.0;
		float edge = sqrt(smoothstep(0.45, 1.0, fract(x0)));
		float qw = (floor(x0) + step(dotted, edge)) / 4.0;
		float q0 = dither > 0.5 ? (floor(x0) + step(bayer8(floor(wp / dither_cell)), edge)) / 4.0 : qw;
		if (dither > 0.5 && dither_scope >= 1) qw = q0;
		// Where she does not light it: the rock a wash of ash, the water and the floor under it near-black blue ink.
		// (What stands on the floor, higher than the terrain under it, is washed as the rock is: the biomes' things.)
		vec3 relief = ink_relief(iworld);
		float thing = sun_has_shadow > 0.5 ? smoothstep(0.45, 0.8, iworld.y - relief.z) : 0.0;
		float rock = max(smoothstep(-0.3, 0.5, ih), thing);
		// (Washed in the biome's colour, always dark; its motif drawn darker into the rock, faintly on the floor.)
		vec3 wash = mix(ASH * 0.4, ink_tint * 0.42, 0.7);
		vec3 ash = mix(INK * 2.0 + ink_tint * 0.02, wash, min(q0 * q0 * 1.5, 1.0));
		ash *= 1.0 - 0.4 * ink_motif(wp);
		// Its relief: its slopes lit from the north-west and shaded away from it, crests lighter, the hollows at a wall's
		// foot darker, the higher rock a little lighter, and a fine grain of stone through it all.
		float grain = value_noise(wp * 1.4) * 0.5 + value_noise(wp * 3.9 + 5.0) * 0.3 + value_noise(wp * 10.0 + 9.0) * 0.2;
		float crest = clamp(relief.y * 0.12, -0.45, 0.35);
		ash *= (0.55 + 0.65 * relief.x) * (1.0 + crest) * (0.8 + 0.4 * grain) * (0.85 + 0.3 * smoothstep(0.3, 9.0, ih));
		vec3 water = mix(INK_WATER, ink_tint * 0.07, 0.35);
		vec3 deep = mix(water, water * 1.7 + ink_tint * 0.03, qw);
		deep *= 1.0 - 0.15 * ink_motif(wp * 0.8 + 11.0);
		// (The floor darkens into the hollow at a wall's foot, as the rock above shades it.)
		deep *= clamp(1.0 + min(relief.y, 0.0) * 0.12, 0.55, 1.0) * (0.9 + 0.2 * grain);
		// (Down a template level's hole the floor falls away into the dark: hole_shade.)
		deep *= 1.0 - (1.0 - hole_shade) * hole_at(iworld);
		// (The rock and what stands on it dithered, never the water: a few tones of brightness, an ordered dither between
		// them, softened by dither_strength. Her light below is not.)
		if (dither > 0.0) ash = mix(ash, dither_world(ash, wp), dither * dither_strength);
		if (dither > 0.0 && dither_scope >= 1) deep = mix(deep, dither_world(deep, wp), dither * dither_strength);
		vec3 unlit = mix(deep, ash * ink_unlit_rock, rock);
		// In her light (and what she has cleansed) its own colour, clean and smooth: her light is never put through the
		// washes' steps or the halftone, and it comes in quickly at its edge (the ash's dots never catch its gradient).
		vec3 inked = mix(unlit, col, smoothstep(0.0, 0.3, shown));
		// The open deep sinks into the dark water; her glow in it still shows.
		if (open_deep) inked = INK_WATER + col * smoothstep(0.06, 0.5, il);
		// The brush's lines: the caves' outline ink where she does not light it, traced in coral and magenta light where
		// she does; round what lies at her plane always ink (the corruption's creatures are never traced in light).
		vec2 lines = open_deep ? vec2(0.0) : ink_line(ih, wp, suv, FRAGCOORD.xy, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE);
		float traced = smoothstep(0.15, 0.7, shown);
		// (In the biome's own colour, its ink's tint made bright: the reef's blue, the kelp's green, the wreck's red, the
		// ruins' yellow, the wreck's cyan, the temple's orange, Atlantis's violet; wavering a little toward white.)
		vec3 glow = ink_tint / max(max(ink_tint.r, max(ink_tint.g, ink_tint.b)), 1e-3);
		vec3 neon = mix(glow, mix(glow, vec3(1.0), 0.45), value_noise(wp * 0.15 + 3.0));
		inked = mix(inked, INK, lines.x * (1.0 - traced) * 0.95);
		inked = mix(inked, neon * 1.1, lines.x * traced * 0.8);
		inked = mix(inked, INK, lines.y * 0.95);
		// (And round the things that stand on the floor or the rock out of her light, a wreck's timbers, a fallen wall: so
		// they read in the dark.)
		if (thing > 0.05 && !open_deep) inked = mix(inked, INK, art_outline_in(suv, FRAGCOORD.xy, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE, -9.0, 12.0) * thing * 0.85 * (1.0 - traced));
		// (A wake's disturbed water catches a little light even out of hers: where something swims.)
		inked += vec3(0.55, 0.62, 0.7) * wake_glint * 0.12 * (1.0 - smoothstep(0.0, 0.3, shown));
		// (Everything dithered, her light too: dither_scope 2.)
		if (dither > 0.0 && dither_scope >= 2) inked = mix(inked, dither_world(inked, wp), dither * dither_strength);
		col = mix(col, inked, ink_look);
	}

	col = reveal_paint(col, lit_at, beam, beam_hue);

	// Vignette, oval to the screen, tinted by the deep water; heavier as the depths darken (and for the drawn look's
	// contrast).
	vec2 d = (uv - 0.5) * vec2(VIEWPORT_SIZE.x / VIEWPORT_SIZE.y, 1.0);
	float v = smoothstep(0.32, 1.05, length(d) * 1.3);
	col = mix(col, reef_murk * 0.25, v * reef_vignette * (post_art == 6 ? 1.3 : 1.0));
	// A big-merge kill lifts the screen's edges toward white for an instant (never its middle).
	col = mix(col, vec3(1.0, 0.97, 0.9), edge_flash * 0.55 * smoothstep(0.45, 1.15, length(d) * 1.3));

	// Chromatic aberration: red pushed out, blue pulled in, more toward the edges (the prism's split).
	if (aberration > 0.001) {
		vec2 dir = (uv - 0.5) * aberration * 0.035;
		vec3 base = textureLod(screen_tex, uv, 0.0).rgb;
		float r = textureLod(screen_tex, uv + dir, 0.0).r, b = textureLod(screen_tex, uv - dir, 0.0).b;
		col += (vec3(r, base.g, b) - base);
	}

	if (debug_view == 1 && !open_deep) {
		float g = dot(textureLod(screen_tex, uv, 0.0).rgb, vec3(0.3, 0.6, 0.1));
		col = vec3(g * 0.35) + vec3(0.9, 0.8, 0.1) * sun_lit(world) * 0.35 + vec3(1.0, 0.35, 0.0) * her_vis(world) * smoothstep(her_light_at.w, her_light_at.w * 0.8, distance(world, her_light_at.xyz)) * 0.6;
	}
	if (debug_view == 7) col = vec3(art_outline(uv, FRAGCOORD.xy, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE)) * (post_art == 6 ? vec3(1.0, 0.2, 0.2) : vec3(0.2, 1.0, 0.2));
	ALBEDO = max(col, vec3(0.0));
	}
}
