// The intersection of the real reef mesh with the swim boundary, in screen pixels: only where her light (glow, beam,
// lance) falls on it (reef_lit), so a wall no light touches shows no outline.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

#include "res://assets/shaders/level_frame.gdshaderinc"
#include "res://assets/shaders/light_field.gdshaderinc"
#include "res://assets/shaders/reef_show.gdshaderinc"
#include "res://assets/shaders/reef_darkness.gdshaderinc"

uniform float radius = 24.0;
uniform float boundary_height = 0.0;
instance uniform float see_floor : instance_index(0) = 0.0;
instance uniform bool paper_scenery : instance_index(2) = false;

varying vec3 world;

void vertex() {
	if (paper_scenery) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// (The minimal reef, look 8, shows its rock's edges only as the paper's soft bleed: no lines.)
global uniform int reef_art;

void fragment() {
	if (reef_art == 8) discard;
	float height = lf_local(world).y - boundary_height;
	float metres_per_pixel = length(vec2(dFdx(height), dFdy(height)));
	float distance_from_her = distance(world.xz, her_light_at.xz);
	if (metres_per_pixel < 0.00001 || abs(height) >= metres_per_pixel ||
		(!reef_darkness_on && distance_from_her >= radius) || abs(world.y - her_light_at.y) > 3.0 || see_floor > 0.5) discard;
	if (lf_portal_cut(world, FRAGCOORD.xy) || lf_see_cut(world, CAMERA_POSITION_WORLD, FRAGCOORD.xy)) discard;
	float coverage = 1.0 - abs(height) / metres_per_pixel;
	float falloff = 1.0 - smoothstep(radius - 0.95, radius, distance_from_her);
	// (Read at her light's height: the beam lights nothing below its own plane.)
	// (And a little out of the rock toward her: on the wall's own line it counts as in the rock's shadow.)
	vec3 at = vec3(world.x, max(world.y, her_beam_show.y), world.z);
	at.xz += normalize(her_light_at.xz - world.xz + vec2(1e-4)) * 0.5;
	float lit = smoothstep(0.01, 0.12, reef_lit(at, CAMERA_POSITION_WORLD));
	float visible_line = falloff * lit * 0.69;
	if (reef_darkness_on) {
		float light = max(lit, reef_revealed(at.xz));
		float near = reef_near_outline(distance_from_her) * 0.16 * (1.0 - reef_sky(at.xz));
		visible_line = max(near, light * 0.69);
	}
	if (visible_line <= 0.01) discard;
	ALBEDO = vec3(0.54, 0.69, 0.79);
	ALPHA = coverage * visible_line;
}
