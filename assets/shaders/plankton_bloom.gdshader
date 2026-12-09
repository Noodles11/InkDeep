shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform float cloud_seed = 0.0;
instance uniform float cloud_radius = 3.0;
instance uniform float cloud_glow = 0.0;

float bloom_hash(vec2 p) {
	vec3 h = fract(vec3(p.xyx) * 0.1031);
	h += dot(h, h.yzx + 33.33);
	return fract((h.x + h.y) * h.z);
}

float bloom_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(bloom_hash(cell), bloom_hash(cell + vec2(1.0, 0.0)), f.x),
		mix(bloom_hash(cell + vec2(0.0, 1.0)), bloom_hash(cell + vec2(1.0)), f.x), f.y);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	vec2 drift = vec2(0.075, -0.058) * TIME;
	vec2 seed_offset = vec2(cloud_seed * 0.83, cloud_seed * 1.73);
	vec2 slow = p * 2.3 + seed_offset + drift;
	vec2 curl = vec2(bloom_noise(slow), bloom_noise(slow + vec2(8.7, 4.1))) - 0.5;
	vec2 wisps = (p + curl * 0.42) * vec2(1.03, 1.22);
	vec2 flow = wisps * 3.5 + seed_offset - drift * 1.2;
	float folds = 0.58 * bloom_noise(flow) + 0.29 * bloom_noise(flow * 2.08 + 5.3)
		+ 0.13 * bloom_noise(flow * 4.15 - drift);
	float envelope = 1.0 - smoothstep(0.22, 1.02, length(wisps));
	float feather = 1.0 - smoothstep(0.81, 1.0, length(p));
	float density = envelope * feather * smoothstep(0.23, 0.77, folds + 0.12 * envelope);

	// Grain stays on the cloud, tapering out as its cells approach a screen pixel.
	vec2 grain_at = UV * cloud_radius * 29.0;
	float cell_footprint = max(fwidth(grain_at.x), fwidth(grain_at.y));
	float resolved = 1.0 - smoothstep(0.78, 1.55, cell_footprint);
	float grain = bloom_hash(floor(grain_at) + seed_offset);
	float dithered = floor(density * 11.0 + grain) / 11.0;
	float coverage = mix(density, dithered * mix(0.67, 1.3, grain), 0.70 * resolved);
	vec3 blue = mix(vec3(0.012, 0.38, 0.48), vec3(0.15, 0.85, 0.95), smoothstep(0.20, 0.87, folds));
	ALBEDO = blue;
	ALPHA = (0.045 + 0.59 * cloud_glow) * coverage;
}
