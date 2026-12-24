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
// (0.420.0) The light spring's round hole in the overhang (SpringView): its middle (a map's point), its radius, and how
// much daylight falls through it (0: no spring).
global uniform vec4 reef_well;
// (0.420.0) The disc of light that slides in over that hole as she banks: its middle and its strength.
global uniform vec4 reef_well_moon;

// (0.421.0) Her four gonads, open toward the middle as on her bell, cut out of the disc of light and moving with it: how
// far inside one a point p of the disc lies (p −1..1 across it; 1 in the opening, 0 in the light).
float reef_well_gonads(vec2 p) {
	float open = 0.0;
	for (int k = 0; k < 4; k++) {
		vec2 way = vec2(k % 2 == 0 ? 0.7071 : -0.7071, k < 2 ? 0.7071 : -0.7071);
		vec2 d = p - way * 0.47;
		float ring = 1.0 - smoothstep(0.045, 0.085, abs(length(d) - 0.2));
		open = max(open, ring * (1.0 - smoothstep(0.42, 0.66, dot(normalize(d + 1e-4), -way))));
	}
	return open;
}

vec4 reef_mask_sample(sampler2D field, vec4 rect, vec2 at) {
	vec2 uv = (at - rect.xy) / rect.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return vec4(0.0);
	return texture(field, uv);
}

float reef_sky(vec2 at) {
	return reef_darkness_on ? reef_mask_sample(reef_sky_mask, reef_sky_rect, at).r : 1.0;
}

// (0.398.0) The overhang's shade by place (TopDownMain.StepOverhangShade: ReefStreamer.OverheadField, a map's point
// rect): at each point the share of the water round it the overhang covers, blurred over a few metres, so the dark
// deepens the further in under it a point lies and an opening in it (its mouth, a hole) lets a soft light down, seen
// from under it or from outside alike.
global uniform sampler2D reef_overhang_map : filter_linear, repeat_disable;
global uniform vec4 reef_overhang_rect;
global uniform bool reef_overhang_on;
float reef_overhang_at(vec2 at) {
	if (!reef_overhang_on) return 0.0;
	vec2 uv = (at - reef_overhang_rect.xy) / reef_overhang_rect.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return 0.0;
	return texture(reef_overhang_map, uv).r;
}
// The light from above that gets down to a point: none under a roof; (0.388.0) nor under the overhang, where only her
// beam's and the lights' show the world.
float reef_from_above(vec2 at) { return reef_sky(at) * (1.0 - reef_overhang_at(at)); }

vec4 reef_point_light(vec2 at) {
	return reef_mask_sample(reef_reveal_mask, reef_reveal_rect, at);
}

float reef_light_coverage(float strength) {
	float t = clamp(strength, 0.0, 1.0);
	return t + t * t * (1.0 - t);
}

float reef_near_outline(float distance) {
	return 1.0 - smoothstep(2.0, 7.0, distance / max(0.1, reef_outline_scale));
}

#endif
