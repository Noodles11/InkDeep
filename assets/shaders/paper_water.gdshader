shader_type canvas_item;
render_mode unshaded, blend_disabled;

#include "res://assets/shaders/reef_show.gdshaderinc"
#include "res://assets/shaders/paper_tooth.gdshaderinc"
#include "res://assets/shaders/paper_water_paint.gdshaderinc"
#include "res://assets/shaders/reef_water_motion.gdshaderinc"

uniform sampler2D sheet_field : filter_nearest, repeat_disable;
uniform vec2 world_zero;
uniform vec2 world_right;
uniform vec2 world_down;
uniform float eye_height;
uniform float swim_level;
global uniform float her_glow_on;

// The same disk used by the spatial pass, built once and rotated per pixel rather than evaluating trigonometry per tap.
const vec2 focus_disk[24] = {
	vec2(0.1443376, 0.0000000),
	vec2(-0.1843422, 0.1688726),
	vec2(0.0282165, -0.3215128),
	vec2(0.2323515, 0.3030613),
	vec2(-0.4263935, -0.0754229),
	vec2(0.4039171, -0.2569391),
	vec2(-0.1351023, 0.5025741),
	vec2(-0.2576550, -0.4960987),
	vec2(0.5590080, 0.2041487),
	vec2(-0.5815546, 0.2400575),
	vec2(0.2803476, -0.5990870),
	vec2(0.2071701, 0.6604901),
	vec2(-0.6244125, -0.3618595),
	vec2(0.7325068, -0.1610399),
	vec2(-0.4470373, 0.6358651),
	vec2(-0.1032764, -0.7969739),
	vec2(0.6340137, 0.5343469),
	vec2(-0.8531834, 0.0352822),
	vec2(0.6223314, -0.6193036),
	vec2(-0.0416359, 0.9004257),
	vec2(-0.5921511, -0.7095941),
	vec2(0.9380321, 0.1262103),
	vec2(-0.7947923, 0.5529966),
	vec2(0.2171824, -0.9654007)
};

vec2 paper_world_at(vec2 uv) { return world_zero + uv.x * world_right + uv.y * world_down; }

// (lit: the light at the pixel for the reef's palette, reef_paint_lit: 0.349.0.)
vec3 paper_layer(vec4 sheet, vec2 uv, float lit) {
	return sheet.a > 0.5 ? reef_layer_dithered(max(0.0, paper_surface_depth(sheet)) * reef_view.x, paper_world_at(uv), lit) : reef_open(lit);
}

vec3 paper_focused(vec2 uv, vec2 pixels, float radius, vec4 sheet, vec2 frag, float lit) {
	vec3 base = paper_layer(sheet, uv, lit);
	float span = study_deep_blur * pixels.y;
	if (reef_deep_focus(radius) * span <= 0.75) return base;
	float turn = TAU * fract(sin(dot(frag, vec2(12.9898, 78.233))) * 43758.5453);
	mat2 rotate = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn)));
	vec2 pixel_radius = reef_deep_focus(radius) * span / pixels;
	vec3 sum = base;
	float total = 1.0;
	for (int i = 0; i < 24; i++) {
		vec2 tap_at = uv + (rotate * focus_disk[i]) * pixel_radius;
		vec4 tap = texture(sheet_field, tap_at);
		float depth = tap.a > 0.5 ? paper_surface_depth(tap) : 1.0;
		// Nearer sheets stay crisp: only take the tap if its own focus reaches this pixel.
		if (reef_deep_focus(depth) < reef_deep_focus(radius) * sqrt((float(i) + 0.5) / 24.0)) continue;
		sum += paper_layer(tap, tap_at, lit);
		total += 1.0;
	}
	return sum / total;
}

void fragment() {
	vec2 uv = UV;
	vec2 pixels = 1.0 / SCREEN_PIXEL_SIZE;
	vec4 rock = texture(sheet_field, uv);
	vec2 at = paper_world_at(uv);
	float world_y = reef_plane_y - paper_surface_depth(rock) * reef_view.x;
	vec3 water_hue = study_hue();
	if (reef_biome_on > 0.5) {
		vec3 biome_at = vec3(at, -world_y) * reef_biome_scale + reef_biome_offset;
		water_hue = texture(reef_biome_water, biome_at).rgb;
	}

	float swell_density, wake_glint;
	vec2 wave_shift;
	vec2 shift = water_bend_at(at, pixels, study_hot_gain, 1.0, swell_density, wake_glint, wave_shift) * study_bend_gain;
	vec2 sample_at = uv + shift;
	vec4 sample_sheet = texture(sheet_field, sample_at);
	float focus = rock.a > 0.5 ? clamp(sample_sheet.a > 0.5 ? paper_surface_depth(sample_sheet) : 1.0, 0.0, 1.0) : 0.0;
	// The lamp's silhouette stays sharp as the water moves. Point lights are sampled through the ripples.
	vec3 beam_hue = vec3(0.0);
	bool beam_active = reef_darkness_on || beam_in_open_water;
	vec4 beam = beam_active ? reef_beam_light(at, beam_hue) : vec4(0.0);
	vec2 lit_at = beam_active ? paper_world_at(uv + wave_shift * study_bend_gain) : at;
	float paint_lit = reef_paint_lit(lit_at, beam);
	vec3 paint = paper_focused(sample_at, pixels, focus, sample_sheet, FRAGCOORD.xy, paint_lit);
	// (0.350.0) The sheets under her only in her bubble of light, their shorelines fading more slowly.
	if (sample_sheet.a > 0.5) paint = reef_under_bubble(paint, sample_sheet.a - 1.0, paper_surface_depth(sample_sheet) * reef_view.x,
		distance(at, her_light_at.xz), paint_lit);
	paint += vec3(0.54, 0.72, 0.76) * wake_glint * 0.064;
	if (her_glow_on > 0.5 && her_scatter > 0.0) {
		vec3 eye = vec3(at.x, eye_height, at.y);
		float end_at = max(0.0, eye_height - max(rock.a > 0.5 ? world_y : -200.0, swim_level + RS_PLANE));
		float distance_from_light = distance(at, her_light_at.xz) / max(her_light_at.w, 0.1);
		float falloff = 1.0 - smoothstep(0.19, 0.61, distance_from_light);
		if (falloff > 0.0) {
			float glow = her_water(eye, vec3(0.0, -1.0, 0.0), 0.0, end_at, 0.5);
			vec3 pearl = mix(her_show_light, vec3(1.0, 0.81, 0.60), 0.31);
			paint += pearl * min(1.20 * glow, 0.09) * falloff;
		}
	}
	vec2 corner = (uv - 0.5) * vec2(pixels.x / pixels.y, 1.0);
	paint *= 1.0 - corner_dark * smoothstep(0.4, 1.0, length(corner));

	vec3 drawn = mix(reveal_paint(paint, lit_at, beam, beam_hue, step(0.5, rock.a)), vec3(0.84, 0.76, 0.63), edge_flash * 0.30);
	COLOR = vec4(water_pressure_shade(drawn, water_hue, at), paper_encode_height(rock));
}
