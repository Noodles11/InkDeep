// (0.433.0) A cloud of spores hanging over its cap (BiomeRuleView): it bursts out to its rim, drifts, and thins away.
// Custom x: how far out it is (0..1); y: how thick (0..1); w: its own look (0..1).
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

varying flat vec4 v_cloud;
varying vec2 v_world;

float hash21(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0)), f.x), f.y);
}

void vertex() {
	v_cloud = INSTANCE_CUSTOM;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	if (v_cloud.y <= 0.0) discard;
	vec2 p = (UV * 2.0 - 1.0) * 1.12 / max(v_cloud.x, 0.05);
	float turn = TIME * 0.16;
	vec2 drift = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * p;
	float mist = 0.6 * noise2(drift * 2.6 + v_cloud.w * 31.0) + 0.4 * noise2(drift * 6.0 - v_cloud.w * 17.0 + TIME * 0.12);
	float r = length(p) + (mist - 0.5) * 0.42;
	float inside = 1.0 - smoothstep(0.62, 1.0, r);
	// Its spores: fine grains, each drifting with the cloud.
	vec2 cell = drift * 15.0, id = floor(cell);
	vec2 at = fract(cell) - 0.5 - 0.3 * (vec2(hash21(id), hash21(id + 7.0)) - 0.5);
	float grain = (1.0 - smoothstep(0.08, 0.15, length(at))) * step(0.45, hash21(id + 3.0));
	float cover = v_cloud.y * inside * (0.34 + 0.56 * mist);
	vec3 col = mix(vec3(0.44, 0.33, 0.50), vec3(0.78, 0.66, 0.80), mist);
	float speck = v_cloud.y * inside * grain;
	col = mix(col, vec3(0.96, 0.88, 0.94), speck);
	cover = max(cover, 0.75 * speck);
	if (cover <= 0.003) discard;
	COLOR = vec4(layer_paint(col, vec3(0.0), v_world, 0.0) * cover, cover);
}
