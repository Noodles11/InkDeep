// (0.398.0) A lit Murkling's smoke: specks of its colour streaming off the side of its shell her light does not reach,
// the way her light runs, swaying and thinning as they go. Ordered-dithered (a 4x4 Bayer grid, dither_cell pixels a
// step), never smooth. The quad runs along x from the murkling's middle (UV.x 0) `len` metres away from her light, and
// across z `span` metres; its shell (drawn over it) hides the part inside, so the smoke leaves its shadowed edge.
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform float actor_y;
#endif

instance uniform float len = 2.0;
instance uniform float span = 1.6;
instance uniform float body = 0.6;
instance uniform float seed = 0.0;
instance uniform vec4 tint = vec4(1.0, 0.2, 0.16, 1.0);
uniform float flow = 0.9;
uniform float dither_cell = 2.0;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

float hash2(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), f.x), mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
#ifdef PAPER_CANVAS
	if (paper_actor_hidden(SCREEN_UV, actor_y)) discard;
#endif
	float u = UV.x * len;
	float x = UV.x;
	// It sways more the farther it has drifted, and spreads a little.
	float sway = sin(u * 2.6 / body - TIME * 2.4 + seed) * 0.16 * body * x;
	float v = (UV.y - 0.5) * span + sway;
	float spread = body * (0.8 + 0.55 * x);
	float side = 1.0 - smoothstep(0.45, 1.0, abs(v) / spread);
	float wisps = 0.65 * noise2(vec2((u - TIME * flow) * 2.2 / body, v * 3.5 / body + seed))
		+ 0.35 * noise2(vec2((u - TIME * flow * 1.6) * 5.0 / body, v * 8.0 / body + seed * 1.7));
	float density = side * (1.0 - smoothstep(0.15, 1.0, x)) * smoothstep(0.26, 0.62, wisps) * tint.a;
	float t = bayer4(floor(FRAGCOORD.xy / dither_cell));
	if (density <= t) discard;
	vec3 pigment = tint.rgb * mix(0.85, 0.4, x);
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(pigment), 1.0);
#else
	ALBEDO = pigment;
	ALPHA = 1.0;
#endif
}
