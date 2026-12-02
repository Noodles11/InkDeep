// The cut through the reef at her plane on an open level (ReefStreamer): where the occlusion's grain lets it through
// the rock over her plane (level_frame's lf_reef_dissolve), the rock's inside at her plane shows as the cave chart was inked, as the
// old cutout's cap: solid near-black, a fine-liner along its edge (the very edge the sim collides with: the density at
// her plane, OpenSea.Fill) and bundles of hatching strokes in a band inside it. A flat quad per tile, laid at her plane
// in the band that holds it, its rock read from the tile's density lattice as the volume's top cap is (topdown_ground's
// section_density). Elsewhere the rock over her plane hides it.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

#include "res://assets/shaders/level_frame.gdshaderinc"

uniform sampler2D density_field : filter_nearest, repeat_disable;
// As topdown_ground's cap (its see_* uniforms).
uniform vec3 see_cap = vec3(0.025, 0.028, 0.035);
uniform vec3 see_line = vec3(0.26, 0.27, 0.3);
uniform float see_band = 1.3;
uniform float see_cell = 0.75;
uniform float see_gap = 0.2;
uniform float see_stroke_px = 0.6;
uniform float see_ink_px = 1.6;
const float CAP_DEPTH = 6.0;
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

float see_hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

// The cap's ink at a point (w: world metres; d: metres into the rock from its edge; ppm: pixels a metre): bundles of
// long parallel strokes in a band along the edge, each bundle (a cell see_cell metres across) at its own angle, a few
// left bare, each stopping at its own depth; past the band the odd pebble. All of it laid in world metres, fixed to the
// rock as the camera moves; only the strokes' weight is in pixels (see_stroke_px).
float see_hatch(vec2 w, float d, float ppm) {
	float band = see_band * (1.0 + 0.28 * sin(w.x * 0.21 + w.y * 0.13) + 0.18 * sin(w.y * 0.37 - w.x * 0.11));
	if (d > band + 0.8) return 0.0;
	if (d > band + 0.1) {
		float pc = see_cell * 0.7;
		vec2 id = floor(w / pc);
		if (see_hash(id + 5.3) > 0.12) return 0.0;
		vec2 c = (id + 0.3 + 0.4 * vec2(see_hash(id + 1.7), see_hash(id + 8.2))) * pc;
		float r = see_cell * (0.08 + 0.06 * see_hash(id + 2.9));
		return 1.0 - smoothstep(0.35, 0.9, abs(length(w - c) - r) * ppm);
	}
	vec2 g = w / see_cell, gi = floor(g);
	float best = 1e9;
	vec2 seed = vec2(0.0), id = vec2(0.0);
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		vec2 n = gi + vec2(float(x), float(y));
		vec2 s = n + 0.15 + 0.7 * vec2(see_hash(n), see_hash(n + 17.1));
		float dd = length(g - s);
		if (dd < best) { best = dd; seed = s; id = n; }
	}
	if (see_hash(id + 9.1) < 0.1) return 0.0;
	float ang = see_hash(id + 3.7) * 3.14159;
	vec2 dir = vec2(cos(ang), sin(ang));
	float u = dot(w - seed * see_cell, dir) / see_gap;
	// (Its distance from the nearest stroke's middle, in pixels: the weight stays the same at any zoom.)
	float off_px = abs(fract(u) - 0.5) * see_gap * ppm;
	float stroke = 1.0 - smoothstep(see_stroke_px * 0.5, see_stroke_px * 0.5 + 0.55, off_px);
	float reach = band * (0.7 + 0.3 * see_hash(id + 1.3));
	return stroke * (1.0 - smoothstep(reach - 0.05, reach + 0.03, d));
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
	float ppm = 1.0 / max(length(fwidth(world.xz)) * 0.7071, 1e-4);
	// Its rock and how far into it (metres), from the density's slope a metre (taken before the discard so the
	// derivatives hold along its edge).
	float density = section_density(grid_position);
	float slope = length(vec2(dFdx(density), dFdy(density))) * ppm;
	if (density < 0.0) discard;
	float into = min(density / max(slope, 1e-3), CAP_DEPTH);
	float d_px = into * ppm;
	// The fine-liner along its edge, wavering a little; the hatching inside.
	float liner = 1.0 - smoothstep(see_ink_px * (0.75 + 0.5 * see_hash(floor(world.xz * 0.5))) * 0.5, see_ink_px + 0.5, d_px);
	float ink = max(liner, 0.85 * see_hatch(world.xz, into, ppm));
	// (Unshaded: its ink is its colour.)
	ALBEDO = mix(see_cap, see_line, ink);
}
