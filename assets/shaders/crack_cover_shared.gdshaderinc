// The sand over a boss level's Crack (DESIGN-TOPDOWN §4.6): while the Crack is sealed it lies flush with the arena
// floor, painted by the reef's own skin (reef_surface.gdshaderinc) so it reads as more of the same ground. When the
// Crack opens, `sink` runs 0 → 1: the middle sags first, the sand turns slowly round as it drains, and the whole cover
// slides down into the dark, its rim last.
//   UV.x: how far out from the middle (0 → 1 at the rim); UV.y: unused.
#include "res://assets/shaders/reef_surface.gdshaderinc"

#ifdef PAPER_COVER_RECEIVER
#include "res://assets/shaders/paper_level_sheet.gdshaderinc"
#else
#include "res://assets/shaders/crack_cover_motion.gdshaderinc"
varying vec3 world;
varying vec3 world_normal;
varying float gone;

void vertex() {
	vec4 point = cover_motion(VERTEX, UV.x);
	VERTEX = point.xyz;
	gone = point.w;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
#endif

void fragment() {
#ifdef PAPER_COVER_RECEIVER
	vec4 surface = paper_sheet_surface(SCREEN_UV);
	if (surface.a <= 0.0) discard;
	vec3 world = paper_sheet_position(SCREEN_UV, surface.a);
	vec3 world_normal = vec3(0.0, 1.0, 0.0);
	vec3 view = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	vec4 clip = PROJECTION_MATRIX * vec4(view, 1.0);
	if (clip.z < 0.0 || clip.z > clip.w) discard;
	DEPTH = clip.z / clip.w;
	LIGHT_VERTEX = view;
#else
	if (gone > 0.97) discard;
#endif
	if (lf_portal_cut(world, FRAGCOORD.xy)) discard;
	ReefSkin s = reef_surface(lf_local(world), normalize(world_normal), TIME, length(fwidth(world.xz)));
	BACKLIGHT = vec3(s.caustic * 1.5);
	ALBEDO = s.albedo;
	EMISSION = s.emission;
	NORMAL = normalize((VIEW_MATRIX * vec4(s.normal, 0.0)).xyz);
	ROUGHNESS = s.rough;
	// Matte: next to no reflection of the water's light.
	SPECULAR = 0.06;
}

void light() {
	float ndl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float extra = LIGHT_IS_DIRECTIONAL ? BACKLIGHT.x : 0.0;
	DIFFUSE_LIGHT += (ndl + extra) * ATTENUATION * LIGHT_COLOR / PI;
}
