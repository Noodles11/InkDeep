#include "res://assets/shaders/her_weapon_light.gdshaderinc"

uniform bool use_weapon_tint = false;

uniform bool paper_sheet = false;

varying vec4 v_col;
varying vec2 v_pass;

#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
varying float stroke_y;
#endif

void vertex() {
	#ifndef PAPER_CANVAS
	if (paper_sheet) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	#endif
	v_col = COLOR;
#ifdef PAPER_CANVAS
	stroke_y = CUSTOM0.x;
	v_pass = CUSTOM0.yz;
	if (projected_view) {
		EffectProjection surface = effect_project(vec3(VERTEX.x, stroke_y, VERTEX.y), vec3(0.0, 1.0, 0.0), MODEL_MATRIX[3].xy);
		effect_position = surface.world;
		effect_depth = surface.depth;
		VERTEX = surface.canvas;
	}
#else
	v_pass = UV2;
#endif
}

float hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	float x = UV.x * 2.0 - 1.0;
	float s = UV.y;
	float seed = v_pass.y;
	float pass = v_pass.x;
	vec3 base = use_weapon_tint ? weapon_light_colour(v_col.rgb) : v_col.rgb;
	vec3 hot = use_weapon_tint ? weapon_light_core(vec3(1.0, 0.97, 0.9)) : vec3(1.0, 0.97, 0.9);
	vec3 col;
	float a;
	vec3 neon = max(mix(vec3(dot(base, vec3(0.299, 0.587, 0.114))), base, 1.5), vec3(0.0));
	if (pass > 4.5) {
		a = exp(-x * x * 7.0);
		col = hot * 1.7;
	} else if (pass > 3.5) {
		a = exp(-x * x * 4.0) * 0.85;
		col = mix(neon, hot, 0.12) * 1.3;
	} else if (pass > 2.5) {
		a = exp(-x * x * 2.6) * 0.3;
		col = neon;
	} else if (pass < 0.5) {
		// The wash: a soft warm bloom, its breadth breathing along the stroke, a little blotchy.
		float wander = 0.75 + 0.25 * noise(vec2(s * 0.9 + seed, seed * 3.1));
		float r = abs(x) / wander;
		a = exp(-r * r * 2.6) * (0.75 + 0.5 * noise(vec2(s * 1.6 + seed * 2.0, x * 1.5)));
		col = mix(base, base * vec3(1.15, 0.85, 0.6), 0.35);
		a *= 0.32;
	} else if (pass < 1.5) {
		// The body: one loaded stroke — its edge wanders and tears, bristles drag streaks along it, its paint thins
		// in places (dry brush).
		float edge = 0.62 + 0.3 * noise(vec2(s * 2.4 + seed * 1.3, seed)) + 0.12 * noise(vec2(s * 7.0 + seed, 2.0));
		float r = abs(x) / edge;
		float bristle = noise(vec2(x * 7.0 + seed * 4.0, s * 0.9 + seed));
		float streak = noise(vec2(x * 15.0 + seed * 9.0, s * 0.35));
		float load = 0.55 + 0.6 * noise(vec2(s * 0.7 + seed * 5.0, 0.5));
		float dry = smoothstep(0.2, 0.65, bristle * 0.7 + streak * 0.5 + load * 0.4 - r * 0.55);
		a = (1.0 - smoothstep(0.7, 1.0, r)) * dry;
		// Paler where it is laid thickest, its warm colour at the thin edges.
		col = mix(base * 1.1, mix(base, hot, 0.55), (1.0 - r) * load);
		a *= 0.75;
	} else {
		// The core: a white-hot thread, broken where the brush lifted, flaring where it pressed.
		float gate = smoothstep(0.3, 0.55, noise(vec2(s * 2.6 + seed * 7.0, 0.5)));
		float press = 0.7 + 0.6 * noise(vec2(s * 5.0 + seed * 3.0, 1.5));
		a = exp(-x * x * 9.0) * gate * press;
		col = hot * 1.6;
	}
	vec3 pigment = col;
	float opacity = clamp(a * v_col.a, 0.0, 1.0);
#ifdef PAPER_CANVAS
	if (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, stroke_y)) discard;
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
