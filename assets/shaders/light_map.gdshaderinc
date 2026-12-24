#ifndef LIGHT_MAP_INC
#define LIGHT_MAP_INC

// (0.418.0) The light map as everything drawn reads it (LightMap draws it; light_level.gdshaderinc is its rule): at a
// point of her plane (world x, z), RGB the light and its colour (0 pitch dark, 1 the paint as it is, over 1 brighter),
// alpha her own light there (her glow, her beam: what warms the reef's colours), 0..1.
#include "res://assets/shaders/reef_darkness.gdshaderinc"
#include "res://assets/shaders/reef_palette.gdshaderinc"

global uniform sampler2D light_map : filter_linear, repeat_disable;
// The map's UV: light_map_zero, plus light_map_axes.xy a metre along x and .zw a metre along z.
global uniform vec4 light_map_axes;
global uniform vec2 light_map_zero;
global uniform bool light_map_on;

vec4 light_map_at(vec2 world) {
	// (The title screen has no map: the day's light, and her own measured here.)
	if (!light_map_on) {
		float lit = max(reef_warm_lit(world), reef_beam_strength(world));
		return vec4(vec3(mix(reef_daylight(), 1.0, lit)), lit);
	}
	return texture(light_map, light_map_zero + world.x * light_map_axes.xy + world.y * light_map_axes.zw);
}

// What the dark leaves of something whose paint already carries its depth's (a corrupted orb): the light against the open
// water's there, never brighter than it is.
vec3 light_shade(vec4 light) { return min(light.rgb / reef_daylight(), vec3(1.0)); }

#endif
