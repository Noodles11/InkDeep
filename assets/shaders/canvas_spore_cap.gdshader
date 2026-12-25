// (0.433.0) The Spore Grottos' caps (BiomeRuleView): a cluster of puffballs seen from above, each with a pore in its
// crown. In her beam they swell and the pore opens; the cloud out, they lie slack until they have filled again. Custom x:
// how near to opening (0..1); y: open (1), closed (0); z: how much of its rest is left (0..1); w: its own look (0..1).
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

varying flat vec4 v_cap;
varying vec2 v_world;

float hash11(float p) {
	return fract(sin(p * 127.1) * 43758.5453);
}

void vertex() {
	v_cap = INSTANCE_CUSTOM;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float look = v_cap.w, full = 1.0 - 0.55 * max(v_cap.y, v_cap.z);
	vec3 col = vec3(0.0);
	float cover = 0.0, glow = 0.0;
	for (int i = 0; i < 5; i++) {
		float n = float(i), a = (n + 0.35 * hash11(look * 9.0 + n)) * TAU / 4.0 + look * TAU;
		vec2 at = i == 4 ? vec2(0.06, -0.04) : 0.5 * vec2(cos(a), sin(a));
		float size = (i == 4 ? 0.40 : mix(0.22, 0.32, hash11(look * 3.0 + n)));
		// Slack it is smaller and creased; filling, it swells and trembles.
		float swell = mix(0.82, 1.0, full) + 0.14 * v_cap.x + 0.02 * v_cap.x * sin(TIME * 34.0 + n * 2.0);
		vec2 q = (p - at) / (size * swell);
		float r = length(q), turn = atan(q.y, q.x);
		float here = 1.0 - smoothstep(0.94, 1.0, r * (1.0 + (1.0 - full) * 0.10 * sin(turn * 7.0 + look * 20.0)));
		float dome = sqrt(max(1.0 - r * r, 0.0));
		float warts = 0.90 + 0.10 * sin(q.x * 17.0 + look * 11.0) * sin(q.y * 19.0 + n);
		vec3 skin = mix(vec3(0.46, 0.35, 0.50), vec3(0.86, 0.74, 0.78), dome) * warts;
		float pore = 1.0 - smoothstep(0.10, 0.16, r / mix(0.75, 2.2, max(v_cap.x, v_cap.y)));
		skin = mix(skin, vec3(0.10, 0.05, 0.12), pore);
		skin *= mix(0.55, 1.0, smoothstep(1.0, 0.8, r));
		col = mix(col, skin, here);
		cover = max(cover, here);
		glow = max(glow, here * (1.0 - smoothstep(0.1, 0.55, r)) * v_cap.x);
	}
	if (cover <= 0.003) discard;
	COLOR = vec4(layer_paint(col, vec3(0.62, 0.44, 0.70) * glow * 0.5, v_world, 0.0) * cover, cover);
}
