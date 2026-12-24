shader_type canvas_item;
render_mode unshaded, blend_disabled;

#include "res://assets/shaders/reef_show.gdshaderinc"
#include "res://assets/shaders/paper_tooth.gdshaderinc"
#include "res://assets/shaders/paper_water_paint.gdshaderinc"
#include "res://assets/shaders/rock_texture.gdshaderinc"
#include "res://assets/shaders/reef_water_motion.gdshaderinc"

uniform sampler2D sheet_field : filter_nearest, repeat_disable;
uniform vec2 world_zero;
uniform vec2 world_right;
uniform vec2 world_down;
uniform float eye_height;
uniform float swim_level;
// (0.363.0) The eye over her plane (world x, z) and how far over the deep it stands for the sheets' parallax
// (PaperSeaCanvas.ParallaxDistance; 0 without parallax): where a pixel lies on its own sheet, for its grain.
uniform vec2 eye_at;
global uniform float paper_sheet_parallax;
global uniform float her_glow_on;
uniform float paper_grain = 0.2;
uniform float paper_grain_floor = 0.022;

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

// (lit: the light at the pixel for the reef's palette, reef_paint_lit: 0.349.0; direct: how much of the light there is not
// the light from above, which alone fades with the depth: 0.419.0.)
vec3 paper_layer(vec4 sheet, vec2 uv, float lit, float direct) {
	if (sheet.a <= 0.5) return reef_open(lit) * mix(REEF_DAY_OPEN, 1.0, direct);
	// (0.379.0) With its shoreline (the sheet canvas's alpha over 1), so the line blurs with its sheet.
	float under = max(0.0, paper_surface_depth(sheet)) * reef_view.x;
	return reef_under_sheet(reef_layer_colour(under, lit), sheet.a - 1.0, under) * reef_day_under(under, direct);
}

vec3 paper_focused(vec2 uv, vec2 pixels, float radius, vec4 sheet, vec2 frag, float lit, float direct) {
	vec3 base = paper_layer(sheet, uv, lit, direct);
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
		sum += paper_layer(tap, tap_at, lit, direct);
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
	// (0.379.0) The open deep at the deepest focus too (was none), so a sheet's blur spreads out over the water past its
	// edge, its shoreline with it.
	float focus = clamp(sample_sheet.a > 0.5 ? paper_surface_depth(sample_sheet) : 1.0, 0.0, 1.0);
	// The lamp's silhouette stays sharp as the water moves. Point lights are sampled through the ripples.
	vec3 beam_hue = vec3(0.0);
	bool beam_active = reef_darkness_on || beam_in_open_water;
	vec4 beam = beam_active ? reef_beam_light(at, beam_hue) : vec4(0.0);
	vec2 lit_at = beam_active ? paper_world_at(uv + wave_shift * study_bend_gain) : at;
	float paint_lit = reef_paint_lit(lit_at, beam);
	ReefLight light = reef_light_at(lit_at, beam, beam_hue, reef_daylight());
	vec3 paint = paper_focused(sample_at, pixels, focus, sample_sheet, FRAGCOORD.xy, paint_lit, light.direct);
	// (0.369.0) The sheets under her drawn whole, not only in her bubble, with their shorelines ((0.379.0) in paper_layer,
	// before the blur).
	// (0.376.0) No fog specks under her plane (0.363.0-0.375.0): a sheet there just fades into the open deep the lower it
	// lies (reef_layer_fog), the deepest all but gone.
	// (0.378.0-0.395.0 every sheet's rock was shaded rough and porous by rock_texture here.) (0.396.0) Its blotches are a
	// mask instead: the sheets under her dither their dark ones away in the canvas (paper_sea_layer); her plane's rock
	// shows the sheet under it there (its colour), dithered too.
	if (sample_sheet.a > 0.5 && paper_surface_depth(sample_sheet) * reef_view.x < 0.01
			&& paper_dither(FRAGCOORD.xy) >= rock_blotch_cover(rock_blotch(paper_world_at(sample_at), 0.5)))
		paint = reef_layer_colour(REEF_SHEET_STEP, paint_lit) * reef_day_under(REEF_SHEET_STEP, light.direct);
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

	// (0.366.0) Out of her light and her beam the world keeps only 60% of its colour. (0.368.0) Three tiers, the only
	// greying: 60% out of her light, 82% in her glow (0.371.0: her glow and the lumens', no longer her bubble), all of it
	// in her beam; the world's own colour only, before the lights are laid on it (her beam's own colour is kept).
	float in_beam = beam_active ? reef_light_coverage(beam.a) : 0.0;
	float colour_kept = max(mix(0.6, 0.82, max(reef_warm_lit(at), light.direct)), mix(0.6, 1.0, in_beam));
	paint = mix(vec3(dot(paint, vec3(0.299, 0.587, 0.114))), paint, colour_kept);
	vec3 drawn = mix(paint * light.gain + light.haze, vec3(0.84, 0.76, 0.63), edge_flash * 0.30);
	drawn = water_pressure_shade(drawn, water_hue, at);
	// (0.398.0) The paper's grain over all the water, as the deep sheets' blur leaves it where they are light: a pixel's
	// worth lighter or darker by turns, by its share and a little more, so the dark water shows it too.
	float grain = hash12(FRAGCOORD.xy) - 0.5;
	drawn = max(drawn * (1.0 + paper_grain * grain) + paper_grain_floor * grain, vec3(0.0));
	COLOR = vec4(drawn, paper_encode_height(rock));
}
