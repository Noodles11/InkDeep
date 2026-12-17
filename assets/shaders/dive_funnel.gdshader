// Water slopes down into the dark throat of a dive shaft (0.253.0): its rim in the destination colour, darker and
// more solid the deeper in, black at the throat.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform vec4 tint : source_color = vec4(0.45, 0.92, 0.9, 1.0);
instance uniform bool paper_sheet = false;

void vertex() {
	if (paper_sheet) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
}

void fragment() {
	float depth = UV.y;
	float lip = smoothstep(0.02, 0.32, depth);
	float inside = smoothstep(0.28, 0.94, depth);
	float throat = smoothstep(0.7, 1.0, depth);
	float facing = abs(dot(normalize(NORMAL), VIEW));
	ALBEDO = tint.rgb * 0.3 * (1.0 - inside) * mix(0.75, 1.0, facing);
	ALPHA = tint.a * lip * (0.2 + 0.55 * inside + 0.2 * throat);
}
