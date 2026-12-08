// Water slopes down toward the lit throat of a dive shaft.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform vec4 tint : source_color = vec4(0.45, 0.92, 0.9, 1.0);
uniform float flow_speed = 1.0;

void fragment() {
	float depth = UV.y;
	float angle = UV.x * TAU;
	float flow = TIME * flow_speed;
	float spiral = 3.0 * angle - 12.0 * depth + flow * 4.8 + 0.6 * sin(7.0 * angle + depth * 14.0);
	float crest = smoothstep(0.28, 1.0, 0.5 + 0.5 * cos(spiral));
	float lip = smoothstep(0.02, 0.32, depth);
	float inside = smoothstep(0.28, 0.94, depth);
	float source = smoothstep(0.78, 1.0, depth);
	float facing = abs(dot(normalize(NORMAL), VIEW));
	float sheen = crest * (0.32 + 0.68 * facing) * (1.0 - source);
	vec3 wall = tint.rgb * (0.025 + 0.36 * inside + 0.28 * sheen);
	vec3 light = tint.rgb * (0.46 + 0.42 * source);
	ALBEDO = mix(wall, light, source);
	ALPHA = tint.a * lip * (0.12 + 0.36 * inside + 0.12 * sheen + 0.32 * source);
}
