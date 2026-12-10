#ifndef REEF_DARKNESS_INC
#define REEF_DARKNESS_INC

#include "res://assets/shaders/reef_beam.gdshaderinc"

global uniform bool reef_darkness_on;
global uniform sampler2D reef_sky_mask : filter_linear, repeat_disable;
global uniform vec4 reef_sky_rect;
// Linear RGB light energy and total strength in alpha, summed over nearby emitters on her plane.
global uniform sampler2D reef_reveal_mask : filter_linear, repeat_disable;
global uniform vec4 reef_reveal_rect;
global uniform float reef_outline_scale;

vec4 reef_mask_sample(sampler2D field, vec4 rect, vec2 at) {
	vec2 uv = (at - rect.xy) / rect.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return vec4(0.0);
	return texture(field, uv);
}

float reef_sky(vec2 at) {
	return reef_darkness_on ? reef_mask_sample(reef_sky_mask, reef_sky_rect, at).r : 1.0;
}

vec4 reef_point_light(vec2 at) {
	return reef_mask_sample(reef_reveal_mask, reef_reveal_rect, at);
}

float reef_light_coverage(float strength) {
	float t = clamp(strength, 0.0, 1.0);
	return t + t * t * (1.0 - t);
}

float reef_revealed(vec2 at) {
	return reef_darkness_on ? reef_light_coverage(reef_point_light(at).a + reef_beam_light(at).a) : 0.0;
}

float reef_near_outline(float distance) {
	return 1.0 - smoothstep(2.0, 7.0, distance / max(0.1, reef_outline_scale));
}

#endif
