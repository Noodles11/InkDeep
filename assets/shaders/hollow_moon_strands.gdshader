shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

#include "res://assets/shaders/her_burn.gdshaderinc"

uniform float summoning;
uniform float charge_time;
uniform bool illuminated;
varying vec3 world_at;

void vertex() {
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float along = UV.x;
	float crosswise = abs(UV.y * 2.0 - 1.0);
	float lit = illuminated ? clamp(max(her_reveal(world_at), her_reach(world_at)), 0.0, 1.0) : 0.0;
	float arm = 1.0 - step(0.25, abs(UV2.x - 1.0));
	float seed = UV2.y;
	float clock = charge_time * mix(0.55, 1.0, seed) + seed * 1.2 + sin(charge_time * 2.0 + seed * 21.0) * 0.08;
	float toward_bell = 1.0 - fract(clock);
	float band = 1.0 - smoothstep(0.035, 0.26, abs(along - toward_bell));
	float spine = 1.0 - smoothstep(0.04, 0.29, crosswise);
	float neon = arm * summoning * band * spine;
	float shell = lit * COLOR.a;
	if (max(neon, shell) < 0.005) discard;
	float edge = smoothstep(0.68, 0.96, crosswise);
	ALBEDO = vec3(0.008, 0.005, 0.012) + edge * lit * vec3(0.26, 0.026, 0.046)
		+ neon * vec3(1.55, 0.035, 0.09);
	ALPHA = clamp(max(shell, neon), 0.0, 1.0);
}
