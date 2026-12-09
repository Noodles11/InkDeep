#ifndef REEF_DARKNESS_INC
#define REEF_DARKNESS_INC

#include "res://assets/shaders/reef_beam.gdshaderinc"

global uniform bool reef_darkness_on;
global uniform sampler2D reef_sky_mask : filter_linear, repeat_disable;
global uniform vec4 reef_sky_rect;
global uniform sampler2D reef_reveal_mask : filter_linear, repeat_disable;
global uniform vec4 reef_reveal_rect;
global uniform float reef_outline_scale;

vec3 reef_mask_sample(sampler2D field, vec4 rect, vec2 at) {
	vec2 uv = (at - rect.xy) / rect.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return vec3(0.0);
	return texture(field, uv).rgb;
}

float reef_sky(vec2 at) {
	return reef_darkness_on ? smoothstep(0.08, 0.92, reef_mask_sample(reef_sky_mask, reef_sky_rect, at).r) : 1.0;
}

vec2 reef_glows(vec2 at) {
	return reef_mask_sample(reef_reveal_mask, reef_reveal_rect, at).rg;
}

float reef_revealed(vec2 at) {
	return reef_darkness_on ? max(reef_glows(at).r, reef_beam_light(at).a) : 0.0;
}

float reef_near_outline(float distance) {
	return 1.0 - smoothstep(2.0, 7.0, distance / max(0.1, reef_outline_scale));
}

#endif
