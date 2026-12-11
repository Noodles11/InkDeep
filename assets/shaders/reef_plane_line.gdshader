// The reef's boundary at her plane on an open level (0.141.0; ReefStreamer, the plane cap's next pass): where the reef
// meets her plane, the very edge the sim collides with (OpenSea.Fill, the density at her plane ≥ 0), drawn everywhere over
// the rock that would hide it (no depth test): thin and faint toward the screen's edge, plainer the closer to her, and
// thicker and brighter still where light falls on it. The beam widens the lit face according to its cross-section
// and the wall's density above and below the swim plane. In the depth's hue (ReefLook.Grade) away from her,
// white as it thickens near her or in her light;
// its course rounded (the density blended smoothly across the lattice, not by its tetrahedra), so it has no sharp corners.
// (0.148.0) She never shows past it: where she comes within line_her_radius of it (or past it), the line round her is
// pushed back till it clears her by that much, the push easing off over line_bend metres, so it stretches smoothly in
// front of her, thicker (line_press_px) and white there: the hard stop. (0.194.0) "Close to her" is only the few metres
// round her (line_near): with the closer camera it had spanned most of the screen, so her light made no difference.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, blend_mix, shadows_disabled;

#include "res://assets/shaders/sunlight.gdshaderinc"
#include "res://assets/shaders/level_frame.gdshaderinc"
#include "res://assets/shaders/reef_show.gdshaderinc"
#include "res://assets/shaders/reef_darkness.gdshaderinc"
#include "res://assets/shaders/reef_density.gdshaderinc"
#include "res://assets/shaders/reef_beam_contact.gdshaderinc"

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
/// Her body as the line keeps clear of it (metres, her bell and a little room), how far round her the push eases off
/// (metres), and how much thicker it grows where it is pushed.
uniform float line_her_radius = 0.6;
uniform float line_bend = 1.8;
uniform float line_press_px = 3.5;
const float REEF_BAND = 21.0;

varying vec3 grid_position;
varying vec3 world;

void vertex() {
	float cut = reef_plane_y - MODEL_MATRIX[3].y;
	// (Only the band holding her plane draws it.)
	if (reef_volume < 0.5 || cut > 0.0 || cut <= -REEF_BAND) VERTEX.xz = vec2(0.0);
	VERTEX.y = cut;
	grid_position = vec3(VERTEX.x / 2.0, -cut / REEF_VERTICAL_CELL, VERTEX.z / 2.0);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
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
	for (int k = 0; k < 2; k++) {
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
	return mix(layer[0], layer[1], f.y);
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

// A slit narrower than the reef lattice can resolve. Only the light through the rock appears.
float crack_light(vec2 at, float density) {
	if (reef_secret_light <= 0.0 || density <= 0.0) return 0.0;
	vec2 q = at - reef_secret_crack.xy;
	vec2 inward = reef_secret_crack.zw;
	float along = dot(q, inward);
	if (along < 0.35 || along > 4.65) return 0.0;
	float centre = sin(along * 2.5) * 0.11 + sin(along * 5.4) * 0.045;
	float across = abs(dot(q, vec2(-inward.y, inward.x)) - centre);
	float run = smoothstep(0.35, 0.92, along) * (1.0 - smoothstep(2.3, 4.65, along));
	float line = 1.0 - smoothstep(0.019, 0.068, across);
	float glow = 1.0 - smoothstep(0.035, 0.21, across);
	return reef_secret_light * run * (0.82 * line + 0.18 * glow * glow);
}

void fragment() {
	float tile_y = MODEL_MATRIX[3].y;
	float density = section_density(grid_position, tile_y);
	// The density as metres from the edge (rock positive): over its slope on her plane, read from the screen's
	// derivatives (the plane's own metres per pixel undone).
	vec2 wx = dFdx(world.xz), wy = dFdy(world.xz);
	mat2 to_screen = transpose(mat2(wx, wy));
	vec2 slope = abs(determinant(to_screen)) > 1e-12 ? inverse(to_screen) * vec2(dFdx(density), dFdy(density)) : vec2(1.0);
	float gradient = max(length(slope), 1e-4);
	float rock = density / gradient;
	// Pushed back in front of her: by as much as she has come within line_her_radius of it (the field read at her
	// own place, in this point's metres), full over her body and easing off line_bend past it.
	float from_her = distance(world.xz, reef_player.xz);
	float edge = rock, press = 0.0;
	if (from_her < line_her_radius + line_bend) {
		vec3 her_grid = vec3((reef_player.x - MODEL_MATRIX[3].x) / 2.0, grid_position.y, (reef_player.z - MODEL_MATRIX[3].z) / 2.0);
		float push = max(0.0, line_her_radius + section_density(her_grid, tile_y) / gradient);
		float reach = 1.0 - smoothstep(line_her_radius, line_her_radius + line_bend, from_her);
		edge = rock - push * reach;
		press = smoothstep(0.0, 0.25, push) * reach;
	}
	// (Its distance from the edge in pixels: the same weight at any zoom.)
	float px = abs(edge) / max(fwidth(edge), 1e-5);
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
		lit = clamp(max(reef_lit(world, CAMERA_POSITION_WORLD), her_reach(world)), 0.0, 1.0);
	}
	// Thin toward the screen's edge, plainer the closer to her; thicker still in her light.
	float near = 1.0 - smoothstep(line_near.x, line_near.y, distance(world.xz, reef_player.xz));
	float width = mix(line_px.x, line_px.y, near) + line_lit_px * lit + line_press_px * press;
	float line = 1.0 - smoothstep(width * 0.5, width * 0.5 + 1.0, px);
	float exposure = mix(reef_sky(world.xz), 1.0, smoothstep(0.0, 0.12, lit));
	float ambient_line = mix(reef_near_outline(from_her) * 0.05, mix(line_alpha.x, line_alpha.y, near) + press, exposure);
	float outline = line * min(1.0, ambient_line + line_lit_alpha * lit);
	float distance_to_wall = abs(rock);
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
	float crack = crack_light(world.xz, density);
	float rim_alpha = max(outline, reflection);
	float alpha = min(1.0, max(rim_alpha, crack)) * smoothstep(line_her_radius * 0.6, line_her_radius * 0.85, from_her);
	if (alpha <= 0.008) discard;
	vec3 hue = reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * line_hue_bright;
	vec3 line_tint = mix(hue, line_colour, max(max(near * near, lit), press));
	vec3 rim_colour = line_tint;
	if (reef_darkness_on) {
		line_tint = mix(line_tint, direct_hue, 0.64 * lit);
		vec3 point_hue = point_light.rgb / max(point_light.a, 1e-4);
		vec3 wall_hue = (beam_tint * beam_light + point_hue * other_light) / max(reflection, 1e-4);
		vec3 scatter = mix(line_tint, wall_hue, 0.68 + core * 0.22);
		rim_colour = mix(line_tint, scatter, reflection / max(outline + reflection, 1e-4));
	}
	ALBEDO = mix(rim_colour, mix(her_show_light, vec3(0.52, 0.76, 0.77), 0.45), crack / max(rim_alpha + crack, 1e-4));
	ALPHA = alpha;
}
