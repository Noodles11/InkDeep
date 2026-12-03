// A murkling drinking her light (0.155.0; BlightView.DrawRubyMurkling): a tube from it to her, flat on her plane. Its
// wall is a ray of black specks of ink streaming from the murkling to her; down its middle a thinner line of specks of
// her light streams the other way, into the murkling. Both are ordered-dithered (a 4x4 Bayer grid, dither_cell pixels a
// step), never smooth. The quad runs along x from the murkling (UV.x 0) to her (UV.x 1), `len` metres, and across z
// `width` metres; its ends fade in under the murkling's shell and under her.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform float len = 1.0;
instance uniform float on = 1.0;
instance uniform float seed = 0.0;
uniform float width = 0.36;
uniform float line = 0.08;
uniform float ink_flow = 1.4;
uniform float light_flow = 2.4;
uniform vec3 light_col = vec3(1.0, 0.9, 0.62);
uniform float light_bright = 1.6;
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
	float u = UV.x * len;
	float v = (UV.y - 0.5) * width;
	float t = bayer4(floor(FRAGCOORD.xy / dither_cell));
	float ends = smoothstep(0.0, 0.08, UV.x) * (1.0 - smoothstep(0.92, 1.0, UV.x)) * on;
	// The ink, streaming to her: thick in the middle of the tube, thinning to its edges.
	float wall = 1.0 - smoothstep(0.35, 1.0, abs(v) / (width * 0.5));
	float ink = smoothstep(0.2, 0.62, noise2(vec2((u - TIME * ink_flow) * 9.0, v * 16.0 + seed))) * wall * ends;
	// Her light, streaming back into it down the middle.
	float core = 1.0 - smoothstep(0.3, 1.0, abs(v) / (line * 0.5));
	float glow = smoothstep(0.35, 0.8, noise2(vec2((u + TIME * light_flow) * 14.0, v * 40.0 + seed * 3.0))) * core * ends;
	if (glow > t) {
		ALBEDO = light_col * light_bright;
	} else if (ink > t) {
		ALBEDO = vec3(0.0);
	} else {
		discard;
	}
	ALPHA = 1.0;
}
