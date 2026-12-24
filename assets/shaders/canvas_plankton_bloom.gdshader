// (0.401.0) A plankton bloom on the paper actor canvas (PocketView): plankton_bloom's grained cyan cloud, drawn on its
// layer (paper_layer.gdshaderinc): each bloom shows on three layers next to one another, one of them her plane, as
// copies that glow together (cloud_glow) each with its own spread of the cloud (cloud_seed). A copy off her plane is
// hidden under rock over it, fogged, and blurred as its layer is (taps over a disc of its blur's radius); its quad is
// grown by that radius (PocketView), cloud_spread being the cloud's share of it.
shader_type canvas_item;
render_mode unshaded, blend_add;
#include "res://assets/shaders/paper_layer.gdshaderinc"

instance uniform float cloud_seed = 0.0;
instance uniform float cloud_radius = 3.0;
instance uniform float cloud_glow = 0.0;
instance uniform float cloud_under = 0.0;
instance uniform float cloud_spread = 1.0;

varying float v_blur;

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

// The cloud at p (−1..1 across its own quad): its density and its folds.
vec2 bloom_cloud(vec2 p, vec2 seed_offset, vec2 drift) {
	vec2 slow = p * 2.3 + seed_offset + drift;
	vec2 curl = vec2(bloom_noise(slow), bloom_noise(slow + vec2(8.7, 4.1))) - 0.5;
	vec2 wisps = (p + curl * 0.42) * vec2(1.03, 1.22);
	vec2 flow = wisps * 3.5 + seed_offset - drift * 1.2;
	float folds = 0.58 * bloom_noise(flow) + 0.29 * bloom_noise(flow * 2.08 + 5.3) + 0.13 * bloom_noise(flow * 4.15 - drift);
	float envelope = 1.0 - smoothstep(0.22, 1.02, length(wisps));
	float feather = 1.0 - smoothstep(0.81, 1.0, length(p));
	return vec2(envelope * feather * smoothstep(0.23, 0.77, folds + 0.12 * envelope), folds);
}

void vertex() {
	v_blur = layer_blur(cloud_under, layer_view_metres(SCREEN_MATRIX, CANVAS_MATRIX));
}

void fragment() {
	if (layer_hidden(SCREEN_UV, cloud_under)) discard;
	vec2 p = (UV * 2.0 - 1.0) / cloud_spread;
	vec2 drift = vec2(0.075, -0.058) * TIME;
	vec2 seed_offset = vec2(cloud_seed * 0.83, cloud_seed * 1.73);
	vec2 cloud = bloom_cloud(p, seed_offset, drift);
	// Out of focus: the cloud averaged over a disc of its blur's radius (in the cloud's own units: 1.175 × its radius).
	float reach = v_blur / (1.175 * cloud_radius);
	float resolved = 1.0;
	if (reach > 0.01) {
		float density = cloud.x, folds = cloud.y;
		for (int i = 1; i < 12; i++) {
			float r = sqrt(float(i) / 11.0) * reach, a = float(i) * 2.3999632;
			vec2 tap = bloom_cloud(p + vec2(cos(a), sin(a)) * r, seed_offset, drift);
			density += tap.x;
			folds += tap.y;
		}
		cloud = vec2(density, folds) / 12.0;
		resolved = 1.0 - smoothstep(0.0, 0.05, reach);
	}
	// Grain stays on the cloud (and goes with its focus), tapering out as its cells approach a screen pixel.
	vec2 grain_at = UV * cloud_radius * 29.0 / cloud_spread;
	float cell_footprint = max(fwidth(grain_at.x), fwidth(grain_at.y));
	resolved *= 1.0 - smoothstep(0.78, 1.55, cell_footprint);
	float grain = bloom_hash(floor(grain_at) + seed_offset);
	float dithered = floor(cloud.x * 11.0 + grain) / 11.0;
	float coverage = mix(cloud.x, dithered * mix(0.67, 1.3, grain), 0.70 * resolved);
	vec3 blue = mix(vec3(0.012, 0.38, 0.48), vec3(0.15, 0.85, 0.95), smoothstep(0.20, 0.87, cloud.y));
	float alpha = (0.045 + 0.59 * cloud_glow) * coverage * layer_seen(cloud_under);
	// (Its own light: not lit by hers, only fogged; the display canvas's curve as the actors'.)
	vec3 col = blue;
	if (cloud_under > 0.0) col = mix(col, REEF_OPEN(0.0) * (REEF_DAY_OPEN * reef_daylight()), reef_layer_fog(cloud_under) * 0.5);
	COLOR = vec4(paper_actor_display(col) * alpha, 1.0);
}
