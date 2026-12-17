#include "res://assets/shaders/her_weapon_light.gdshaderinc"

uniform bool paper_sheet = false;

varying vec4 v_col;
varying float v_seed;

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
	v_seed = CUSTOM0.z;
	if (projected_view) {
		EffectProjection surface = effect_project(vec3(VERTEX.x, stroke_y, VERTEX.y), vec3(0.0, 1.0, 0.0), MODEL_MATRIX[3].xy);
		effect_position = surface.world;
		effect_depth = surface.depth;
		VERTEX = surface.canvas;
	}
#else
	v_seed = UV2.y;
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
	float wander = 0.7 + 0.3 * noise(vec2(s * 0.9 + v_seed, v_seed * 3.1));
	float r = abs(x) / wander;
	float blot = 0.7 + 0.6 * noise(vec2(s * 1.6 + v_seed * 2.0, x * 1.5));
	float a = exp(-r * r * 2.2) * blot;
	vec3 pigment = weapon_light_colour(mix(v_col.rgb, vec3(0.95, 0.5, 0.16), 0.55));
	float opacity = clamp(a * v_col.a * 0.5, 0.0, 0.7);
#ifdef PAPER_CANVAS
	if (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, stroke_y)) discard;
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
