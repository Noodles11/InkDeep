shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

global uniform vec3 her_light;
instance uniform float fade = 1.0;

void fragment() {
	float edge = pow(abs(UV.x * 2.0 - 1.0), 2.0);
	float shape = smoothstep(0.07, 0.48, UV.y) * (1.0 - smoothstep(0.88, 1.0, UV.y));
	ALBEDO = mix(her_light, vec3(1.0, 0.92, 0.75), 0.33);
	ALPHA = fade * shape * mix(0.10, 0.43, edge);
}
