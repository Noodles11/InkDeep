global uniform float reef_volume;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform bool beam_in_open_water = false;
uniform bool dark_arena = false;
uniform float edge_flash = 0.0;
uniform float study_bend_gain = 1.6;
uniform float study_deep_blur = 0.16;
uniform float study_hot_gain = 2.5;
uniform float corner_dark = 0.4;
global uniform float reef_biome_on;
global uniform sampler3D reef_biome_rock : filter_linear, repeat_disable;
global uniform sampler3D reef_biome_water : filter_linear, repeat_disable;
global uniform vec3 reef_biome_scale;
global uniform vec3 reef_biome_offset;
global uniform vec2 reef_biome_baseline;
global uniform vec3 reef_grade;

// (0.281.0) The minimal reef's colour by its depth under her plane (linear): her plane's rock a muted green; under it
// the layers run from a sea green through teal to a deep blue 18 m down, past which the open deep is darker still.
// Flat colour (no flecks since a later 0.281.0 pass); the corruption drains it toward grey.
// (0.339.0) Two palettes: warm (ochre rock at her plane, rust, rose and plum down to 18 m) and cool (the sea green to
// deep blue above). (0.349.0) Mixed by the light (w: 1 warm): where her glow, her beam or a lumen's light falls the reef
// is warm, out of it cool. The F1 menu (the reef_palette global, DebugMenu) can hold one: 0 by her light (the
// default), 1 cool, 2 warm.
global uniform int reef_palette;
#include "res://assets/shaders/light_bubble.gdshaderinc"
float reef_warm(float lit) { return reef_palette == 1 ? 0.0 : reef_palette == 2 ? 1.0 : clamp(lit, 0.0, 1.0); }
#define REEF_PLANE_ROCK(w) mix(vec3(0.08, 0.25, 0.13), vec3(0.26, 0.14, 0.08), w)
#define REEF_PEAK(w) mix(vec3(0.22, 0.44, 0.26), vec3(0.44, 0.30, 0.20), w)
#define REEF_SHALLOW(w) mix(vec3(0.07, 0.23, 0.19), vec3(0.24, 0.11, 0.09), w)
#define REEF_MID(w) mix(vec3(0.05, 0.14, 0.20), vec3(0.17, 0.065, 0.10), w)
#define REEF_DEEP(w) mix(vec3(0.035, 0.06, 0.15), vec3(0.09, 0.035, 0.10), w)
// (0.339.0) The open deep is the layers' run carried on 5 m past the deepest drawn (18 m, so 23 m): the water reads as
// the reef's own depth, not a black void.
#define REEF_OPEN(w) max(REEF_DEEP(w) + (REEF_DEEP(w) - REEF_MID(w)) * (5.0 / 9.0), vec3(0.0))

vec3 study_hue() { return reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3); }

vec3 study_sea(vec3 hue) {
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	return hue * mix(0.125, 0.04, smoothstep(0.0, 0.75, threat));
}

// Pack the canvas height separately from its colour so the transition renderer can keep nearer 3D surfaces.
float paper_surface_depth(vec4 sheet) { return sheet.r - sheet.b; }
// Clear is zero while the canvas target is being allocated. Open water has a separate, nonzero tag.
float paper_encode_height(vec4 sheet) { return sheet.a > 0.5 ? 0.75 - 0.5 * paper_surface_depth(sheet) : 0.125; }
float paper_decode_height(float tag) { return reef_plane_y + (tag - 0.75) * 2.0 * reef_view.x; }

vec3 reef_drained(vec3 c) {
	return mix(c, vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), clamp(reef_menace * 1.2, 0.0, 1.0));
}

// (0.341.0) A fog thickening with the depth (t: under her plane over the fog's end), the deepest sheet all but gone into
// the open deep's colour (0.338.0: the last stretch sinks into it whole, so a sheet entering the view does not pop in).
// (0.345.0: back to 0.341.0's 18 m after 0.344.0's 8.75 m hid what lay under the fourth sheet; those are blurred instead.)
const float REEF_FOG_END = 18.0;
float reef_layer_fog(float under) {
	float t = clamp(under / REEF_FOG_END, 0.0, 1.0);
	return mix(0.9 * pow(t, 1.5), 1.0, smoothstep(0.9, 1.0, t));
}

// (0.345.0) How far out of focus a sheet under her plane is (t: its depth over the 18 m drawn), in study_deep_blur
// screen heights: a curve, so the first sheets stay near crisp and those under the fourth (7 m) blur wide.
float reef_deep_focus(float t) { return pow(clamp(t, 0.0, 1.0), 1.5); }

// (lit: how much light falls there, 0..1: reef_warm.)
vec3 reef_open(float lit) { return reef_drained(REEF_OPEN(reef_warm(lit))); }

vec3 reef_layer_colour(float under, float lit) {
	float w = reef_warm(lit);
	// (Over her plane, its rock lighter a step a sheet up, to a pale sage 18 m over it.)
	if (under <= 0.0) return reef_drained(mix(REEF_PLANE_ROCK(w), REEF_PEAK(w), clamp(-under / 18.0, 0.0, 1.0)));
	float t = clamp(under / 18.0, 0.0, 1.0);
	vec3 c = t < 0.5 ? mix(REEF_SHALLOW(w), REEF_MID(w), t * 2.0) : mix(REEF_MID(w), REEF_DEEP(w), t * 2.0 - 1.0);
	return reef_drained(mix(c, REEF_OPEN(w), reef_layer_fog(under)));
}

// (0.345.0) Before the blur, a growing share of a sheet's rock dithered out to the open deep (none at her plane, 60% at
// 18 m), so the deep sheets blur into a grainy haze rather than a smear. Fixed to the rock (at: a world position), so it
// moves with its sheet and no pattern stands on the screen.
vec3 reef_layer_dithered(float under, vec2 at, float lit) {
	vec2 cell = floor(at * 6.0);
	float noise = fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
	return noise < 0.6 * smoothstep(0.0, 18.0, under) ? reef_open(lit) : reef_layer_colour(under, lit);
}

// (0.341.0) A sheet's shoreline under her plane (shore: the sheet canvas's alpha over 1, paper_sea_layer), the same
// lighter stroke as over it (passage_frame), fogged with its sheet. Laid over the paint after its defocus (a line 1.5 px
// wide blurred away), and only as deep as a sheet lies (what swims at her plane over it is not struck through).
vec3 reef_shore_over(vec3 paint, float shore, float under) {
	float k = clamp(shore, 0.0, 0.6) * smoothstep(0.0, 1.0, under) * (1.0 - reef_layer_fog(under));
	// (0.342.0) The stroke darkens the lower its sheet: lighter than the rock near her plane, a shade under it from 10 m.
	float low = smoothstep(1.0, 10.0, under);
	return mix(paint, paint * mix(1.9, 0.55, low) + vec3(0.05 * (1.0 - low)), k);
}

// (0.349.0) Her glow and the lumens near her (ReefWarmLights: each x, z, reach, strength), on every level.
global uniform sampler2D reef_warm_lights : filter_nearest, repeat_disable;
global uniform int reef_warm_count;

// (0.349.0) How much of her light falls at a point of her plane for the reef's colour (0..1): her beam's, her glow's and
// the lumens' (Clementine's light; a crystal's or a spring's does not warm it).
float reef_paint_lit(vec2 at, vec4 beam) {
	float lit = reef_light_coverage(beam.a);
	for (int i = 0; i < reef_warm_count; i++) {
		vec4 l = texelFetch(reef_warm_lights, ivec2(i, 0), 0);
		lit = max(lit, l.w * (1.0 - smoothstep(0.35 * l.z, l.z, distance(at, l.xy))));
	}
	return lit;
}

// (0.350.0) A sheet under her plane shows only in her bubble of light (d: metres from her): out of it, it fades into the
// open deep, and its shoreline (shore, as reef_shore_over) more slowly. Her plane's rock (under 0) is always drawn.
vec3 reef_under_bubble(vec3 paint, float shore, float under, float d, float lit) {
	if (under <= 0.0) return paint;
	paint = mix(reef_open(lit), paint, mix(1.0, light_bubble(d), smoothstep(0.0, 0.3, under)));
	return reef_shore_over(paint, shore * light_bubble_line(d), under);
}

// (rock: 1 where the pixel is the reef's rock, 0 for the open deep, creatures and other objects.)
vec3 reveal_paint(vec3 col, vec2 at, vec4 beam, vec3 beam_hue, float rock) {
	if (!reef_darkness_on && !beam_in_open_water) return col;
	vec4 point_light = reef_darkness_on ? reef_point_light(at) : vec4(0.0);
	float sky = reef_darkness_on ? reef_sky(at) : 1.0;
	float strength = point_light.a + beam.a;
	vec3 hue = (point_light.rgb + beam_hue * beam.a) / max(strength, 1e-4);
	float direct = reef_light_coverage(strength);
	float reveal = mix(sky, 1.0, direct);
	vec3 tint = mix(vec3(1.0), hue, 0.64 * direct * (1.0 - 0.65 * sky));
	// (0.297.0) On the minimal reef the rock (only the rock: not the water, not a creature) is a little desaturated out of
	// her beam; the beam gives it back its full colour where it falls (0.349.0: and her glow and a lumen's light, as
	// reef_paint_lit tells the palette).
	if (!dark_arena && rock > 0.0) {
		float veil = rock * (1.0 - reef_paint_lit(at, beam));
		col = mix(col, vec3(dot(col, vec3(0.299, 0.587, 0.114))), 0.45 * veil);
	}
	// (The minimal reef keeps more of its unlit rock (0.297.0: half), so its contours still show, if barely, in the
	// darkest depths.)
	vec3 lit = col * mix(dark_arena ? 0.0 : 0.5, 1.0, reveal) * tint;
	// (Look 8, 0.270.0: the lights mostly cut the dark away, the sheet seen as it is; a breath of their glow, half of
	// her beam's, so her light stays the warm one on the sea-green paper.)
	bool sheet = reef_volume > 0.5;
	// (0.281.0) On the minimal reef her beam brightens what it lights and tints it with its colour (white by default),
	// the reef still seen through it.
	if (sheet) lit *= vec3(1.0) + 0.9 * beam_hue * (direct * beam.a / max(strength, 1e-4));
	return lit + beam.rgb * (sheet ? 0.5 : 1.0) + point_light.rgb * (0.16 / (1.0 + 0.20 * point_light.a)) * (sheet ? 0.2 : 1.0);
}

