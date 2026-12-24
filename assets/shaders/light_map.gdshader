// (0.417.0) The light map (LightMap): one number, and its colour, for the light at every point of her plane in view, from
// every source at once (light_level.gdshaderinc, the rule the water paints by). RGB: the light and its colour (0 pitch
// dark, 1 the paint as it is, over 1 brighter), what a flat bright board is multiplied by. Alpha: her own light (her
// glow, her beam), 0..1. Read by light_map.gdshaderinc.
shader_type canvas_item;
render_mode unshaded, blend_disabled;

global uniform float reef_menace;
#include "res://assets/shaders/light_level.gdshaderinc"

uniform vec2 world_zero;
uniform vec2 world_right;
uniform vec2 world_down;

void fragment() {
	vec2 at = world_zero + UV.x * world_right + UV.y * world_down;
	vec3 beam_hue = vec3(0.0);
	vec4 beam = reef_beam_light(at, beam_hue);
	COLOR = vec4(reef_light_at(at, beam, beam_hue, reef_daylight()).gain, reef_paint_lit(at, beam));
}
