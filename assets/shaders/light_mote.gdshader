// A mote of trapped light (0.153.0): a lumen (a light speck), and a murkling's core, drawn alike so one may be the
// other. A small heart of light and a soft spill round it, both quantised to a few steps and ordered-dithered between
// them (a 4x4 Bayer grid, dither_cell pixels a step), so it reads as light caught in something rather than painted.
// A camera-facing quad (half_size metres to its edge); `red` takes it from a lumen's warm gold-white (0) to a woken
// murkling's ruby (1); `radius` is its heart in metres; `bright` its twinkle and fade; `clip` (> 0) cuts it off past
// that many metres from its middle (the edge of a murkling's shell round it).
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform float red = 0.0;
instance uniform float radius = 0.11;
instance uniform float bright = 1.0;
instance uniform float clip = 0.0;
instance uniform float indigo = 0.0;
uniform float half_size = 0.6;
uniform float spill_wide = 2.4;
uniform float dither_cell = 2.0;
uniform float dither_levels = 4.0;
varying float draw_half;
varying float draw_radius;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	vec4 projected = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0);
	float per_pixel = 2.0 * max(projected.w, 0.0) / (abs(PROJECTION_MATRIX[1][1]) * max(VIEWPORT_SIZE.y, 1.0));
	// A loose lumen (and a sleeping core) keeps a visible heart when the camera pulls away.
	draw_radius = clip > 0.0 ? radius : max(radius, 2.25 * per_pixel);
	draw_half = max(half_size, 2.8 * draw_radius);
	VERTEX.xy *= draw_half / half_size;
}

void fragment() {
	float off = length(UV - 0.5) * 2.0 * draw_half;
	float heart = exp(-pow(off / draw_radius, 2.0) * 2.0);
	float spill = exp(-pow(off / (draw_radius * spill_wide), 2.0) * 2.2);
	float t = bayer4(floor(FRAGCOORD.xy / dither_cell));
	heart = floor(heart * dither_levels + t) / dither_levels;
	spill = floor(spill * dither_levels + t) / dither_levels;
	vec3 heart_col = mix(vec3(1.0, 0.97, 0.88), vec3(1.0, 0.29, 0.31), red);
	vec3 spill_col = mix(vec3(1.0, 0.82, 0.5), vec3(0.91, 0.017, 0.104), red);
	heart_col = mix(heart_col, vec3(0.41, 0.32, 1.0), indigo);
	spill_col = mix(spill_col, vec3(0.18, 0.07, 0.82), indigo);
	vec3 c = heart_col * heart * mix(1.0, 2.55, red) + spill_col * spill * mix(0.35, 0.2, red);
	if (clip > 0.0) c *= step(off, clip);
	ALBEDO = c * bright;
}
