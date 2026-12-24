#include "res://assets/shaders/sunlight.gdshaderinc"
#include "res://assets/shaders/level_frame.gdshaderinc"
#include "res://assets/shaders/reef_show.gdshaderinc"
#include "res://assets/shaders/reef_darkness.gdshaderinc"
#include "res://assets/shaders/reef_density.gdshaderinc"
#include "res://assets/shaders/reef_beam_contact.gdshaderinc"
#include "res://assets/shaders/rock_hatch.gdshaderinc"

uniform sampler2D density_field : filter_nearest, repeat_disable;
uniform vec3 line_colour = vec3(0.86, 0.83, 0.74);
/// Away from her: the depth's hue (its brightest channel line_hue_bright).
global uniform vec3 reef_grade;
global uniform vec4 reef_secret_crack;
global uniform float reef_secret_light;
uniform float line_hue_bright = 0.62;
/// Its width (pixels) and opacity far from her (toward the screen's edge) and close by (line_near metres: from .x, full
/// by .y); her light (any of it) thickens it by line_lit_px more and makes it line_lit_alpha more opaque.
uniform vec2 line_px = vec2(0.8, 1.8);
uniform vec2 line_alpha = vec2(0.04, 0.1);
uniform vec2 line_near = vec2(2.0, 7.0);
uniform float line_lit_px = 2.4;
uniform float line_lit_alpha = 0.6;
/// Her bell and a little room (metres): the line is not drawn over it (squeezing between rock on two sides).
uniform float line_her_radius = 0.6;
/// (0.406.0) Where no light falls, round her out to dark_reach screen heights (eased in from dark_reach.x): a thin violet
/// line (dark_px wide) and the hatching inside the rock, dark_alpha opaque, so the dark reef still reads round her.
uniform vec3 dark_colour = vec3(0.30, 0.12, 0.78);
uniform float dark_alpha = 0.5;
uniform float dark_px = 1.0;
uniform vec2 dark_reach = vec2(0.25, 0.375);

// (0.285.0) The elite murklings' pulls (CameraRig.SetPulls; topdown_post's pulls): the inward waves they draw through
// the water bend the shoreline too, the same shift the post gives what lies under it, in metres on her plane.
global uniform vec4 water_pull_0;
global uniform vec4 water_pull_1;
global uniform vec4 water_pull_2;
global uniform vec4 water_pull_3;
global uniform vec4 water_pull_dirs_a;
global uniform vec4 water_pull_dirs_b;
global uniform float water_pull_gain;

float pull_hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float pull_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(pull_hash(i), pull_hash(i + vec2(1.0, 0.0)), u.x), mix(pull_hash(i + vec2(0.0, 1.0)), pull_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// (As topdown_post's water_bend for a pull: its uv shift there is pbend × k × (aspect, 1), which is pbend × k screen
// heights, so here pbend × k × the view's height in metres.)
vec2 pull_shift(vec2 at, vec4 pl, vec2 direction, float view_height) {
	vec2 d = at - pl.xy;
	float r = length(d);
	if (r > pl.z || pl.w <= 0.0) return vec2(0.0);
	vec2 out_dir = d / max(r, 1e-3);
	float forward = dot(out_dir, direction);
	float front = smoothstep(0.05, 0.78, forward);
	if (front <= 0.0) return vec2(0.0);
	float wobble = water_pull_gain > 0.0 ? 1.0 : 0.0;
	float age = TIME * wobble;
	vec2 m = out_dir * (r + age * 1.8) * 1.4;
	float pa = pull_noise(m * 0.9 + 3.7 + vec2(0.0, age * 0.3));
	float pb = pull_noise(m * 1.05 + 19.1 - vec2(age * 0.3, 0.0));
	float pf = pull_noise(m * 2.6 + 41.3);
	float arc = r + min(r, 6.0) * (1.0 - forward * forward) * 0.18;
	float crest = 0.5 + 0.5 * sin((arc + age * 3.2) * 2.2);
	vec2 pbend = vec2(pa - 0.5, pb - 0.5) * 0.42 + (pf - 0.5) * vec2(0.24, -0.24) - out_dir * 0.50;
	float mask = front * (1.0 - smoothstep(pl.z * 0.55, pl.z, r)) * smoothstep(0.25, 0.85, r) * pl.w;
	return pbend * 0.76 * mask * crest * crest * water_pull_gain / 25.6 * view_height;
}

// Catmull-Rom weights for the four lattice points round t (0..1 between the middle two).
vec4 cr_weights(float t) {
	float t2 = t * t, t3 = t2 * t;
	return vec4(-0.5 * t3 + t2 - 0.5 * t, 1.5 * t3 - 2.5 * t2 + 1.0, -1.5 * t3 + 2.0 * t2 + 0.5 * t, 0.5 * t3 - 0.5 * t2);
}

// The lattice's density, smooth: Catmull-Rom across the plane (through the lattice's own values, so the line keeps close
// to the wall the sim collides with, its corners rounded), linear between the two layers round it.
float section_density(vec3 point, float tile_y) {
	int row = textureSize(density_field, 0).x;
	ivec3 cell = ivec3(floor(point));
	vec3 f = fract(point);
	vec4 wx = cr_weights(f.x), wz = cr_weights(f.z);
	float layer[2];
	// Ordinary play lies exactly on a lattice slice. Only a moving depth cut or a lit face needs interpolation.
	int layers = f.y < 1e-4 ? 1 : 2;
	for (int k = 0; k < layers; k++) {
		float sum = 0.0;
		for (int j = 0; j < 4; j++) {
			float across = 0.0;
			for (int i = 0; i < 4; i++) {
				// (The field carries one point of margin each side: kept within it.)
				ivec3 c = ivec3(clamp(cell.x + i - 1, -1, row - 2), cell.y + k, clamp(cell.z + j - 1, -1, row - 2));
				across += wx[i] * reef_density_sample(density_field, c, row, tile_y);
			}
			sum += wz[j] * across;
		}
		layer[k] = sum;
	}
	return layers == 1 ? layer[0] : mix(layer[0], layer[1], f.y);
}

// Estimate the illuminated part of the rock face in this column from the density's zero crossing.
// The upper face projects into the rock side of the line, and the lower face into the water side.
float lit_face(vec3 grid, float density, float half_height, float tile_y) {
	float side = density >= 0.0 ? 1.0 : -1.0;
	float span = max(half_height + side * RS_BEAM_LIFT, 0.0);
	float end_density = section_density(grid - vec3(0.0, side * span / REEF_VERTICAL_CELL, 0.0), tile_y);
	float change = side * (density - end_density);
	float height_fraction = abs(density) / max(change, 1e-4);
	return (1.0 - smoothstep(0.08, 1.0, height_fraction)) * smoothstep(0.035, 0.15, change);
}

// A slit narrower than the reef lattice can resolve. Only the light through the rock appears. (0.288.0) A fracture: as
// wide as the break in the edge's line where it meets the rock's edge (into = metres into the rock), thinning to a hair
// toward the chamber.
const float CRACK_MOUTH = 0.09, CRACK_TIP = 0.012;
float crack_light(vec2 at, float density, float into) {
	if (reef_secret_light <= 0.0 || density <= 0.0) return 0.0;
	vec2 q = at - reef_secret_crack.xy;
	vec2 inward = reef_secret_crack.zw;
	float along = dot(q, inward);
	if (along < -1.0 || along > 4.65) return 0.0;
	float deep = smoothstep(0.0, 3.0, into);
	float centre = (sin(along * 2.5) * 0.11 + sin(along * 5.4) * 0.045) * smoothstep(0.0, 1.0, into);
	float across = abs(dot(q, vec2(-inward.y, inward.x)) - centre);
	float half_width = mix(CRACK_MOUTH, CRACK_TIP, deep);
	float run = 1.0 - smoothstep(2.6, 4.65, along);
	float line = 1.0 - smoothstep(half_width * 0.5, half_width, across);
	float glow = 1.0 - smoothstep(half_width, half_width * 3.0 + 0.03, across);
	return reef_secret_light * run * (0.82 * line + 0.18 * glow * glow);
}

// (0.288.0) The fracture's mouth: a small break in the rock edge's line where the crack meets it, seen with or without light.
float crack_gap(vec2 at) {
	vec2 q = at - reef_secret_crack.xy;
	vec2 inward = reef_secret_crack.zw;
	float along = dot(q, inward);
	float across = abs(dot(q, vec2(-inward.y, inward.x)));
	return (1.0 - smoothstep(CRACK_MOUTH * 1.0, CRACK_MOUTH * 1.6, across)) * step(-1.0, along) * (1.0 - step(3.0, along));
}

// (0.366.0) `hatched`: how much of the minimap's hatching (rock_hatch) to draw just inside the rock, in the line's colour.
// (0.367.0) `layer_tint`: the line's own colour (rgb; a: how much), in place of the reef's grade, before her light's.
// (0.368.0) `rim_light`: its colour near her and in her light (line_colour, or the palette's gold rim); with a layer
// tint the beam's own colour tints it only lightly.
vec4 shoreline(vec3 world, vec3 grid_position, vec3 tile_origin, float view_height, vec3 eye, float hatched, vec4 layer_tint,
		vec3 rim_light) {
	float tile_y = tile_origin.y;
	vec2 bent = pull_shift(world.xz, water_pull_0, water_pull_dirs_a.xy, view_height)
		+ pull_shift(world.xz, water_pull_1, water_pull_dirs_a.zw, view_height)
		+ pull_shift(world.xz, water_pull_2, water_pull_dirs_b.xy, view_height)
		+ pull_shift(world.xz, water_pull_3, water_pull_dirs_b.zw, view_height);
	float density = section_density(grid_position, tile_y);
	// The density as metres from the edge (rock positive): over its slope on her plane, read from the screen's
	// derivatives (the plane's own metres per pixel undone). (The slope from the field unbent: the bent one folds
	// where the waves crowd, and the line broke into dashes there.)
	vec2 wx = dFdx(world.xz), wy = dFdy(world.xz);
	mat2 to_screen = transpose(mat2(wx, wy));
	vec2 slope = abs(determinant(to_screen)) > 1e-12 ? inverse(to_screen) * vec2(dFdx(density), dFdy(density)) : vec2(1.0);
	if (dot(bent, bent) > 1e-8) density = section_density(grid_position + vec3(bent.x, 0.0, bent.y) / 2.0, tile_y);
	float gradient = max(length(slope), 1e-4);
	float rock = density / gradient;
	float from_her = distance(world.xz, reef_player.xz);
	// (Its distance from the edge in pixels: the same weight at any zoom.)
	float px = abs(rock) / max(fwidth(rock), 1e-5);
	// (In the dark the sheets over her cannot be seen, so there the hatching is drawn under them too: `strokes`.)
	float strokes = (hatched > 0.0 || reef_darkness_on) && rock > 0.0
		? rock_hatch(world.xz, 1.0 / max(length(wx), 1e-6), px) : 0.0;
	float hatch = hatched * strokes;
	float distance_to_wall = abs(rock);
	float crack = crack_light(world.xz, density, rock);
	// Outside the widest outline, reflection and secret slit, no light samples can affect this pixel.
	float widest = max(line_px.x, line_px.y) + line_lit_px;
	if (px >= widest * 0.5 + 1.0 && distance_to_wall >= 2.15 && crack <= 0.008 && strokes <= 0.0) discard;
	vec4 point_light = vec4(0.0);
	vec3 direct_hue = vec3(1.0);
	float lit;
	if (reef_darkness_on) {
		point_light = reef_point_light(world.xz);
		vec3 hue;
		float beam_strength = reef_beam_light(world.xz, hue).a;
		float strength = point_light.a + beam_strength;
		direct_hue = (point_light.rgb + hue * beam_strength) / max(strength, 1e-4);
		lit = reef_light_coverage(strength);
	} else {
		lit = clamp(max(reef_lit(world, eye), her_reach(world)), 0.0, 1.0);
	}
	// Thin toward the screen's edge, plainer the closer to her; thicker still in her light.
	float near = 1.0 - smoothstep(line_near.x, line_near.y, distance(world.xz, reef_player.xz));
	float width = mix(line_px.x, line_px.y, near) + line_lit_px * lit;
	float line = 1.0 - smoothstep(width * 0.5, width * 0.5 + 1.0, px);
	float above = reef_from_above(world.xz);
	float exposure = mix(above, 1.0, smoothstep(0.0, 0.12, lit));
	float ambient_line = mix(reef_near_outline(from_her) * 0.05, mix(line_alpha.x, line_alpha.y, near), exposure);
	float outline = max(line, 0.8 * hatch) * min(1.0, ambient_line + line_lit_alpha * lit);
	float dark = (1.0 - smoothstep(0.0, 0.12, lit)) * (1.0 - smoothstep(0.1, 0.5, above)) * (1.0 - smoothstep(dark_reach.x, dark_reach.y, from_her / max(view_height, 1e-3)))
		* dark_alpha * max(1.0 - smoothstep(dark_px * 0.5, dark_px * 0.5 + 1.0, px), 0.7 * strokes);
	outline = max(outline, dark);
	float beam_light = 0.0, other_light = 0.0, core = 0.0;
	vec3 beam_tint = vec3(0.0);
	if (distance_to_wall < 2.15 && gradient > 0.01) {
		vec2 rockward = slope / gradient;
		vec2 contact = world.xz - rockward * (rock + 0.24);
		if (reef_darkness_on && reef_beam_in_bounds(contact)) {
			float total = 0.0, lit_wall = 0.0;
			for (int row = 0; row < reef_beam_count; row++) {
				float half_height;
				vec4 beam = reef_beam_sample(contact, row, true, half_height);
				if (beam.a <= 0.005 || half_height <= 0.01) continue;
				// Shade each beam's tapered wall face before mixing overlapping colours.
				vec2 profile = reef_beam_contact_profile(distance_to_wall, half_height);
				float face = lit_face(grid_position, density, half_height, tile_y) * (1.0 - smoothstep(0.9, 2.15, distance_to_wall));
				float strength = reef_beam_contact_strength(beam.a, half_height);
				float reflection = reef_beam_contact_reflection(profile, face, strength);
				beam_light = max(beam_light, reflection);
				lit_wall = max(lit_wall, strength);
				beam_tint += beam.rgb * reflection;
				core += profile.x * reflection;
				total += reflection;
			}
			beam_tint /= max(total, 1e-4);
			core /= max(total, 1e-4);
			// (0.236.0) Under the beam's contact the reef's thin line is gone: the spindle is the wall's edge there, the line
			// coming back only where it tapers away.
			outline *= 1.0 - max(0.47 * lit_wall, smoothstep(0.02, 0.2, beam_light));
		}
		// Radial sources have a tight halo with the same soft edge.
		float point_lit = reef_darkness_on ? reef_light_coverage(point_light.a) : lit;
		float spill = 1.0 - smoothstep(0.035, 0.15 + 0.26 * point_lit, distance_to_wall);
		other_light = spill * spill * point_lit * point_lit * 0.17;
	}
	// Keep the line and its reflected light off her bell.
	float reflection = beam_light + other_light;
	float rim_alpha = max(outline, reflection) * (1.0 - crack_gap(world.xz));
	float alpha = min(1.0, max(rim_alpha, crack)) * smoothstep(line_her_radius * 0.6, line_her_radius * 0.85, from_her);
	if (alpha <= 0.008) discard;
	vec3 hue = reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * line_hue_bright;
	hue = mix(hue, layer_tint.rgb, layer_tint.a);
	vec3 line_tint = mix(hue, rim_light, max(near * near, lit));
	vec3 rim_colour = line_tint;
	if (reef_darkness_on) {
		line_tint = mix(line_tint, direct_hue, mix(0.64, 0.2, layer_tint.a) * lit);
		vec3 point_hue = point_light.rgb / max(point_light.a, 1e-4);
		vec3 wall_hue = (beam_tint * beam_light + point_hue * other_light) / max(reflection, 1e-4);
		vec3 scatter = mix(line_tint, wall_hue, 0.68 + core * 0.22);
		rim_colour = mix(line_tint, scatter, reflection / max(outline + reflection, 1e-4));
	}
	rim_colour = mix(rim_colour, dark_colour, clamp(dark / max(outline, 1e-4), 0.0, 1.0));
	vec3 colour = mix(rim_colour, mix(her_show_light, vec3(0.52, 0.76, 0.77), 0.45), crack / max(rim_alpha + crack, 1e-4));
	return vec4(colour, alpha);
}
