// The reef's boundary at her plane on an open level (0.141.0; ReefStreamer, the plane cap's next pass): where the reef
// meets her plane, the very edge the sim collides with (OpenSea.Fill, the density at her plane ≥ 0), drawn everywhere over
// the rock that would hide it (no depth test): thin and faint toward the screen's edge, plainer the closer to her, and
// thicker and brighter still where her light falls on it (any of it: her aura or her beam, reef_show's reef_lit; her lamp, her_reach). Pale, never brighter
// than her.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, blend_mix, shadows_disabled;

#include "res://assets/shaders/sunlight.gdshaderinc"
#include "res://assets/shaders/level_frame.gdshaderinc"
#include "res://assets/shaders/reef_show.gdshaderinc"

uniform sampler2D density_field : filter_nearest, repeat_disable;
uniform vec3 line_colour = vec3(0.86, 0.83, 0.74);
/// Its width (pixels) and opacity far from her (toward the screen's edge) and close by (line_near metres: from .x, full
/// by .y); her light (any of it) thickens it by line_lit_px more and makes it line_lit_alpha more opaque.
uniform vec2 line_px = vec2(0.8, 1.8);
uniform vec2 line_alpha = vec2(0.18, 0.7);
uniform vec2 line_near = vec2(4.0, 16.0);
uniform float line_lit_px = 1.6;
uniform float line_lit_alpha = 0.25;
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

// As topdown_ground's section_density: the lattice's density over the wall mesh's own tetrahedra.
float section_density(vec3 point) {
	int row = textureSize(density_field, 0).x;
	ivec3 cell = ivec3(floor(point));
	vec3 f = fract(point);
	float xy = step(f.y, f.x);
	float xz = step(f.z, f.x);
	float yz = step(f.z, f.y);
	vec3 first = vec3(xy * xz, (1.0 - xy) * yz, (1.0 - xz) * (1.0 - yz));
	vec3 last = vec3((1.0 - xy) * (1.0 - xz), xy * (1.0 - yz), xz * yz);
	float hi = dot(f, first);
	float lo = dot(f, last);
	float mid = dot(f, vec3(1.0) - first - last);
	return sample_grid(cell, row) * (1.0 - hi)
		+ sample_grid(cell + ivec3(first), row) * (hi - mid)
		+ sample_grid(cell + ivec3(vec3(1.0) - last), row) * (mid - lo)
		+ sample_grid(cell + ivec3(1), row) * lo;
}

void fragment() {
	float density = section_density(grid_position);
	// (Its distance from the edge in pixels: the same weight at any zoom.)
	float px = abs(density) / max(fwidth(density), 1e-5);
	float lit = clamp(max(reef_lit(world, CAMERA_POSITION_WORLD), her_reach(world)), 0.0, 1.0);
	// Thin toward the screen's edge, plainer the closer to her; thicker still in her light.
	float near = 1.0 - smoothstep(line_near.x, line_near.y, distance(world.xz, reef_player.xz));
	float width = mix(line_px.x, line_px.y, near) + line_lit_px * lit;
	float line = 1.0 - smoothstep(width * 0.5, width * 0.5 + 1.0, px);
	// (Kept off her: faded within a metre of her.)
	line *= smoothstep(0.6, 1.2, distance(world.xz, reef_player.xz));
	if (line <= 0.01) discard;
	ALBEDO = line_colour * mix(0.7, 1.0, max(near, lit));
	ALPHA = line * min(1.0, mix(line_alpha.x, line_alpha.y, near) + line_lit_alpha * lit);
}
