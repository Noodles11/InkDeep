// (0.433.0) Something moves out in the Abyss's dark (BiomeRuleView): a pale, broken swell runs out from it toward her and
// is gone, so its bend tells where from. Grey, as all the unlit water is; in her light it does not show. Custom x: how far
// through its life (0..1); y: how far it runs (m, a hundredth of it); w: its look.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

varying flat vec4 v_stir;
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
	v_stir = INSTANCE_CUSTOM;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	if (v_stir.x >= 1.0) discard;
	vec2 p = UV * 2.0 - 1.0;
	float age = v_stir.x, reach = v_stir.y * 100.0, line = 0.0;
	vec2 at = p * reach;
	float r = length(at), front = reach * (0.05 + 0.90 * age);
	if (r > front + 0.6 || r < front - 2.6) discard;
	float bend = 0.9 * (noise2(at * 0.35 + v_stir.w * 31.0) - 0.5);
	for (int i = 0; i < 3; i++) {
		float ring = front - 0.8 * float(i) + bend;
		float torn = smoothstep(0.40, 0.62, noise2(at * 0.55 + vec2(v_stir.w * 57.0, float(i) * 9.0)));
		line = max(line, torn * (1.0 - smoothstep(0.015, 0.10, abs(r - ring))) * (1.0 - 0.28 * float(i)));
	}
	float shown = line * smoothstep(0.0, 0.15, age) * (1.0 - smoothstep(0.7, 1.0, age)) * 0.6 * (1.0 - light_map_at(v_world).a);
	if (shown <= 0.003) discard;
	COLOR = vec4(paper_actor_display(vec3(0.42, 0.43, 0.46)) * shown, shown);
}
