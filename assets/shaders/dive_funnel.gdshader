// Water slopes down toward the lit throat of a dive shaft.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform vec4 tint : source_color = vec4(0.45, 0.92, 0.9, 1.0);

void fragment() {
	float depth = UV.y;
	float lip = smoothstep(0.02, 0.32, depth);
	float inside = smoothstep(0.28, 0.94, depth);
	float source = smoothstep(0.78, 1.0, depth);
	float facing = abs(dot(normalize(NORMAL), VIEW));
	vec3 wall = tint.rgb * (0.025 + 0.36 * inside) * mix(0.75, 1.0, facing);
	vec3 light = tint.rgb * (0.46 + 0.42 * source);
	ALBEDO = mix(wall, light, source);
	ALPHA = tint.a * lip * (0.12 + 0.36 * inside + 0.32 * source);
}
