// The intersection of the real reef mesh with the swim boundary, in screen pixels.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

#include "res://assets/shaders/level_frame.gdshaderinc"
#include "res://assets/shaders/light_field.gdshaderinc"

uniform float radius = 9.0;
uniform float boundary_height = 0.0;
uniform float slide = 0.0;
instance uniform float see_floor = 0.0;

varying vec3 world;

void vertex() {
	if (slide > 0.0) VERTEX.y = mix(VERTEX.y, CUSTOM0.x, slide);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float height = lf_local(world).y - boundary_height;
	float metres_per_pixel = length(vec2(dFdx(height), dFdy(height)));
	float distance_from_her = distance(world.xz, her_light_at.xz);
	if (metres_per_pixel < 0.00001 || abs(height) >= metres_per_pixel ||
		distance_from_her >= radius || abs(world.y - her_light_at.y) > 3.0 || see_floor > 0.5) discard;
	if (lf_portal_cut(world, FRAGCOORD.xy) || lf_see_cut(world, CAMERA_POSITION_WORLD, FRAGCOORD.xy)) discard;
	float coverage = 1.0 - abs(height) / metres_per_pixel;
	float falloff = 1.0 - smoothstep(radius - 0.95, radius, distance_from_her);
	ALBEDO = vec3(0.54, 0.69, 0.79);
	ALPHA = coverage * falloff * 0.69;
}
