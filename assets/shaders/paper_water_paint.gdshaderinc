global uniform int reef_art;
global uniform float reef_volume;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform bool beam_in_open_water = false;
uniform bool dark_arena = false;
uniform float edge_flash = 0.0;
uniform float study_bend_gain = 1.6;
uniform float study_deep_blur = 0.075;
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
const vec3 REEF_PLANE_ROCK = vec3(0.08, 0.25, 0.13);
const vec3 REEF_PEAK = vec3(0.22, 0.44, 0.26);
const vec3 REEF_SHALLOW = vec3(0.07, 0.23, 0.19);
const vec3 REEF_MID = vec3(0.05, 0.14, 0.20);
const vec3 REEF_DEEP = vec3(0.035, 0.06, 0.15);
const vec3 REEF_OPEN = vec3(0.02, 0.035, 0.08);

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

vec3 reef_layer_colour(float under) {
	// (Over her plane, its rock lighter a step a sheet up, to a pale sage 18 m over it.)
	if (under <= 0.0) return reef_drained(mix(REEF_PLANE_ROCK, REEF_PEAK, clamp(-under / 18.0, 0.0, 1.0)));
	float t = clamp(under / 18.0, 0.0, 1.0);
	return reef_drained(t < 0.5 ? mix(REEF_SHALLOW, REEF_MID, t * 2.0) : mix(REEF_MID, REEF_DEEP, t * 2.0 - 1.0));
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
	// her beam; the beam alone gives it back its full colour where it falls.
	if (reef_art == 8 && !dark_arena && rock > 0.0) {
		float veil = rock * (1.0 - reef_light_coverage(beam.a));
		col = mix(col, vec3(dot(col, vec3(0.299, 0.587, 0.114))), 0.45 * veil);
	}
	// (The minimal reef keeps more of its unlit rock (0.297.0: half), so its contours still show, if barely, in the
	// darkest depths.)
	vec3 lit = col * mix(dark_arena ? 0.0 : reef_art == 8 ? 0.5 : 0.035, 1.0, reveal) * tint;
	// (Look 8, 0.270.0: the lights mostly cut the dark away, the sheet seen as it is; a breath of their glow, half of
	// her beam's, so her light stays the warm one on the sea-green paper.)
	bool sheet = reef_art == 8 && reef_volume > 0.5;
	// (0.281.0) On the minimal reef her beam brightens what it lights and tints it with its colour (white by default),
	// the reef still seen through it.
	if (sheet) lit *= vec3(1.0) + 0.9 * beam_hue * (direct * beam.a / max(strength, 1e-4));
	return lit + beam.rgb * (sheet ? 0.5 : 1.0) + point_light.rgb * (0.16 / (1.0 + 0.20 * point_light.a)) * (sheet ? 0.2 : 1.0);
}

