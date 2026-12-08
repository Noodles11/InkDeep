// The reef's boundary at her plane on an open level (0.141.0; ReefStreamer, the plane cap's next pass): where the reef
// meets her plane, the very edge the sim collides with (OpenSea.Fill, the density at her plane ≥ 0), drawn everywhere over
// the rock that would hide it (no depth test): thin and faint toward the screen's edge, plainer the closer to her, and
// thicker and brighter still where her light falls on it (any of it: her aura or her beam, reef_show's reef_lit; her lamp, her_reach). Pale, never brighter
// than her. (0.146.0) In the depth's hue (ReefLook.Grade) away from her, white as it thickens near her or in her light;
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

uniform sampler2D density_field : filter_nearest, repeat_disable;
uniform vec3 line_colour = vec3(0.86, 0.83, 0.74);
/// Away from her: the depth's hue (its brightest channel line_hue_bright).
global uniform vec3 reef_grade;
uniform float line_hue_bright = 0.62;
/// Its width (pixels) and opacity far from her (toward the screen's edge) and close by (line_near metres: from .x, full
/// by .y); her light (any of it) thickens it by line_lit_px more and makes it line_lit_alpha more opaque.
uniform vec2 line_px = vec2(0.8, 1.8);
uniform vec2 line_alpha = vec2(0.16, 0.45);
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
	grid_position = vec3(VERTEX.x / 2.0, -cut / 7.0, VERTEX.z / 2.0);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float sample_grid(ivec3 cell, int row) {
	return texelFetch(density_field, ivec2(cell.x + 1, (cell.y + 1) * row + cell.z + 1), 0).r;
}

// Catmull-Rom weights for the four lattice points round t (0..1 between the middle two).
vec4 cr_weights(float t) {
	float t2 = t * t, t3 = t2 * t;
	return vec4(-0.5 * t3 + t2 - 0.5 * t, 1.5 * t3 - 2.5 * t2 + 1.0, -1.5 * t3 + 2.0 * t2 + 0.5 * t, 0.5 * t3 - 0.5 * t2);
}

// The lattice's density, smooth: Catmull-Rom across the plane (through the lattice's own values, so the line keeps close
// to the wall the sim collides with, its corners rounded), linear between the two layers round it.
float section_density(vec3 point) {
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
				across += wx[i] * sample_grid(c, row);
			}
			sum += wz[j] * across;
		}
		layer[k] = sum;
	}
	return mix(layer[0], layer[1], f.y);
}

void fragment() {
	float density = section_density(grid_position);
	// The density as metres from the edge (rock positive): over its slope on her plane, read from the screen's
	// derivatives (the plane's own metres per pixel undone).
	vec2 wx = dFdx(world.xz), wy = dFdy(world.xz);
	mat2 to_screen = transpose(mat2(wx, wy));
	vec2 slope = abs(determinant(to_screen)) > 1e-12 ? inverse(to_screen) * vec2(dFdx(density), dFdy(density)) : vec2(1.0);
	float rock = density / max(length(slope), 1e-4);
	// Pushed back in front of her: by as much as she has come within line_her_radius of it (the field read at her
	// own place, in this point's metres), full over her body and easing off line_bend past it.
	float from_her = distance(world.xz, reef_player.xz);
	float edge = rock, press = 0.0;
	if (from_her < line_her_radius + line_bend) {
		vec3 her_grid = vec3((reef_player.x - MODEL_MATRIX[3].x) / 2.0, grid_position.y, (reef_player.z - MODEL_MATRIX[3].z) / 2.0);
		float push = max(0.0, line_her_radius + section_density(her_grid) / max(length(slope), 1e-4));
		float reach = 1.0 - smoothstep(line_her_radius, line_her_radius + line_bend, from_her);
		edge = rock - push * reach;
		press = smoothstep(0.0, 0.25, push) * reach;
	}
	// (Its distance from the edge in pixels: the same weight at any zoom.)
	float px = abs(edge) / max(fwidth(edge), 1e-5);
	float lit = clamp(max(reef_lit(world, CAMERA_POSITION_WORLD), her_reach(world)), 0.0, 1.0);
	// Thin toward the screen's edge, plainer the closer to her; thicker still in her light.
	float near = 1.0 - smoothstep(line_near.x, line_near.y, distance(world.xz, reef_player.xz));
	float width = mix(line_px.x, line_px.y, near) + line_lit_px * lit + line_press_px * press;
	float line = 1.0 - smoothstep(width * 0.5, width * 0.5 + 1.0, px);
	// (Kept off her body itself.)
	line *= smoothstep(line_her_radius * 0.6, line_her_radius * 0.85, from_her);
	if (line <= 0.01) discard;
	// The depth's hue away from her; white as it thickens close to her or in her light.
	vec3 hue = reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * line_hue_bright;
	ALBEDO = mix(hue, line_colour, max(max(near * near, lit), press));
	ALPHA = line * min(1.0, mix(line_alpha.x, line_alpha.y, near) + line_lit_alpha * lit + press);
}
