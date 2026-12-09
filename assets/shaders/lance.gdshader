shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://assets/shaders/her_weapon_light.gdshaderinc"

uniform vec4 tint : source_color = vec4(1.0, 0.86, 0.68, 1.0);
uniform float strength = 1.0;
uniform float length_m = 12.0;

void fragment() {
	float side = abs(UV.y - 0.5);
	float core = exp(-side * side * 380.0);
	float halo = exp(-side * side * 34.0) * (1.0 - smoothstep(0.34, 0.5, side));
	float edge = min(UV.x, 1.0 - UV.x) * length_m;
	float end_fade = smoothstep(0.0, 0.085, edge);
	ALBEDO = mix(weapon_light_colour(tint.rgb) * 1.05, weapon_light_core(vec3(1.0, 0.93, 0.72)) * 2.05, core * 0.84);
	ALPHA = end_fade * (1.0 - 0.43 * UV.x) * (core * 0.88 + halo * 0.22) * strength;
}
