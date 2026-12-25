// (0.432.0) What lies on the floor near a place (PlaceClueView): flecks of nacre by the clam, scattered shells before a
// shop, ink stains round an elite's nest, a crab's scratches and the empty halves it leaves. On the first reef layer under
// her plane (paper_layer.gdshaderinc), so grey out of her light and hidden by the rock over it. Custom x: which of them;
// y: its own look (0..1). They do not shine: only the nacre glints as her light passes.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

instance uniform float layer_under = 0.0;

varying flat vec2 v_clue;
varying vec2 v_world;

float hash21(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

float segment(vec2 p, vec2 a, vec2 b) {
	vec2 ap = p - a, ab = b - a;
	return length(ap - ab * clamp(dot(ap, ab) / dot(ab, ab), 0.0, 1.0));
}

// A half shell seen from above, its hinge down: a fan of ribs. x: how much of it is here, y: its shade.
vec2 half_shell(vec2 p, float look) {
	vec2 q = p - vec2(0.0, -0.55);
	float r = length(q), a = atan(q.x, q.y);
	float rim = 1.15 + 0.045 * cos(a * 14.0);
	float body = (1.0 - smoothstep(rim - 0.06, rim, r)) * (1.0 - smoothstep(0.86, 0.94, abs(a)));
	float ribs = 0.72 + 0.28 * cos(a * 14.0);
	float rings = 0.88 + 0.12 * sin(r * 17.0 + look * 6.0);
	return vec2(body, ribs * rings * mix(0.55, 1.0, smoothstep(0.1, 0.9, r)));
}

void vertex() {
	v_clue = INSTANCE_CUSTOM.xy;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	if (layer_hidden(SCREEN_UV, layer_under)) discard;
	vec2 p = UV * 2.0 - 1.0;
	float look = v_clue.y, cover = 0.0;
	vec3 col = vec3(0.0), glow = vec3(0.0);
	if (v_clue.x < 0.5) {
		// Nacre: a few thin chips, each of its own tone of pearl.
		for (int i = 0; i < 4; i++) {
			vec2 at = 0.62 * (vec2(hash21(vec2(look, float(i))), hash21(vec2(float(i) + 3.0, look))) * 2.0 - 1.0);
			float turn = hash21(vec2(look * 7.0, float(i))) * TAU, size = mix(0.13, 0.27, hash21(vec2(float(i), look * 5.0)));
			vec2 q = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * (p - at);
			float chip = max(abs(q.x) * 0.9 + abs(q.y) * 1.5, abs(q.x + 0.35 * q.y) * 1.25) - size;
			float here = 1.0 - smoothstep(-0.02, 0.03, chip);
			vec3 tone = 0.95 + 0.25 * cos(TAU * (vec3(0.0, 0.33, 0.67) + look + float(i) * 0.27 + 0.5 * q.x));
			col = mix(col, tone, here);
			cover = max(cover, here);
		}
		float lit = light_map_at(v_world).a;
		glow = col * cover * lit * 0.35 * smoothstep(0.55, 1.0, sin(TIME * 1.3 + look * 40.0));
	} else if (v_clue.x < 1.5) {
		vec2 shell = half_shell(p * 1.1, look);
		cover = shell.x;
		col = mix(vec3(1.0, 0.90, 0.76), vec3(0.95, 0.72, 0.66), look) * shell.y;
	} else if (v_clue.x < 2.5) {
		// Ink soaked into the floor, its edge run out in threads.
		float a = atan(p.y, p.x), r = length(p);
		float edge = 0.62 + 0.26 * (noise2(vec2(cos(a), sin(a)) * 2.2 + look * 37.0) - 0.5) + 0.05 * (noise2(vec2(cos(a), sin(a)) * 5.0 + look * 91.0) - 0.5);
		cover = 0.92 * (1.0 - smoothstep(edge - 0.14, edge + 0.05, r));
		float drop = length(p - 0.8 * vec2(cos(look * 50.0), sin(look * 50.0))) - 0.09;
		cover = max(cover, 0.85 * (1.0 - smoothstep(-0.02, 0.03, drop)));
		col = vec3(0.012, 0.010, 0.016);
	} else {
		// Three scratches side by side; by some of them an emptied half shell.
		float cut = 1.0;
		for (int i = -1; i <= 1; i++) {
			float x = float(i) * 0.26, bend = 0.1 * sin(p.y * 2.0 + look * 9.0);
			float long_ = 0.72 - 0.16 * abs(float(i)) - 0.12 * look;
			cut = min(cut, segment(p - vec2(x + bend, 0.0), vec2(-0.05, -long_), vec2(0.05, long_)) - 0.045 * (1.0 - pow(abs(p.y) / 0.9, 2.0)));
		}
		cover = 0.8 * (1.0 - smoothstep(-0.01, 0.03, cut));
		col = vec3(0.05, 0.045, 0.05);
		if (look > 0.55) {
			vec2 shell = half_shell((p - vec2(0.45, 0.42)) * 2.6, look);
			col = mix(col, vec3(0.95, 0.62, 0.48) * shell.y, shell.x);
			cover = max(cover, shell.x);
		}
	}
	if (cover <= 0.003) discard;
	float seen = cover * layer_seen(layer_under);
	COLOR = vec4(layer_paint(col, glow, v_world, layer_under) * seen, seen);
}
