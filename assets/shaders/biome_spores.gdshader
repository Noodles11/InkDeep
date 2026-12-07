shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

instance uniform float density = 0.0;

float hash_cell(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float grains(vec2 p) {
	vec2 cell = floor(p);
	vec2 within = fract(p);
	vec2 blend = within * within * (3.0 - 2.0 * within);
	return mix(mix(hash_cell(cell), hash_cell(cell + vec2(1.0, 0.0)), blend.x),
		mix(hash_cell(cell + vec2(0.0, 1.0)), hash_cell(cell + vec2(1.0)), blend.x), blend.y);
}

void fragment() {
	float mist = grains(UV * 10.0 + vec2(TIME * 0.14, -TIME * 0.21));
	float radius = length((UV - 0.5) * 2.0) + (mist - 0.5) * 0.23;
	float rim = smoothstep(0.68, 0.85, radius) * (1.0 - smoothstep(0.87, 0.98, radius));
	float motes = smoothstep(0.74, 0.9, grains(UV * 37.0 + vec2(TIME * 0.26, 0.0)));
	float inside = 1.0 - smoothstep(0.52, 1.0, radius);
	ALBEDO = mix(vec3(0.18, 0.085, 0.24), vec3(0.65, 0.48, 0.72), 0.35 * mist + motes * 0.45);
	ALPHA = density * (inside * (0.13 + mist * 0.24 + motes * 0.19) + rim * 0.12);
}
