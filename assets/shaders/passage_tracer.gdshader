// A short straight exposure behind a fast shot.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/her_weapon_light.gdshaderinc"

instance uniform vec4 tracer_axis = vec4(1.0, 0.0, 0.0, 1.0);
instance uniform float tracer_width = 0.16;
instance uniform vec4 tracer_tint : source_color = vec4(1.0, 0.58, 0.29, 1.0);

void vertex() {
	vec2 along = normalize((VIEW_MATRIX * vec4(tracer_axis.xyz, 0.0)).xy + vec2(1e-6, 0.0));
	vec2 across = vec2(-along.y, along.x);
	VERTEX.xy = along * ((VERTEX.x - 0.48) * tracer_axis.w) + across * VERTEX.y * tracer_width;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
	float tail = smoothstep(0.0, 0.58, UV.x) * (1.0 - smoothstep(0.85, 1.0, UV.x));
	float y = abs(2.0 * UV.y - 1.0);
	float line = exp(-y * y * 35.0);
	float glow = exp(-y * y * 7.0) * 0.18;
	ALBEDO = mix(weapon_light_colour(tracer_tint.rgb) * 1.16, weapon_light_core(vec3(1.0, 0.93, 0.72)) * 2.2, line * 0.80);
	ALPHA = (line + glow) * tail * tracer_tint.a;
}
