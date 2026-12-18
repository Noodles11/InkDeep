// Free-standing reef rock in the reef's skin (reef_surface.gdshaderinc): arches, overhangs, cave roofs, boulders and
// the rubble of a secret's seal. Lumped along its normal so primitive shapes read as rock, and dissolved with an ordered dither while
// Clementine is underneath (THEME-BIBLE §6.1: canopy dissolves in a dithered cutout), and carved away round her where it
// stands between the camera and her (level_frame's lf_see_cut). Dithering keeps the rock opaque
// in the depth buffer, so the depth focus blurs it like any other high rock.
#include "res://assets/shaders/reef_surface.gdshaderinc"

/// 1 solid, 0 gone.
uniform float fade = 1.0;
/// How far the surface is lumped in or out along its normal (metres).
uniform float lumps = 0.0;
/// A colour wash.
uniform vec3 tint : source_color = vec3(1.0);
instance uniform bool paper_scenery = false;

#ifdef PAPER_ROOF_RECEIVER
#include "res://assets/shaders/paper_level_sheet.gdshaderinc"
#else
varying vec3 surface_world;
varying vec3 surface_normal;

void vertex() {
	if (paper_scenery) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	vec3 wp = lf_pattern(lf_local((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz));
	if (lumps > 0.0) VERTEX += NORMAL * (rs_fbm(wp * 0.45) - 0.5) * 2.0 * lumps;
	surface_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	surface_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
#endif



void fragment() {
	if (fade < 0.999 && lf_dither(FRAGCOORD.xy) >= fade) discard;
#ifdef PAPER_ROOF_RECEIVER
	vec4 ground = paper_sheet_surface(SCREEN_UV);
	if (ground.a <= 0.0) discard;
	vec3 world = paper_sheet_position(SCREEN_UV, ground.a);
	vec3 world_normal = ground.rgb * 2.0 - 1.0;
	vec3 view = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	vec4 clip = PROJECTION_MATRIX * vec4(view, 1.0);
	if (clip.z < 0.0 || clip.z > clip.w) discard;
	DEPTH = clip.z / clip.w;
	LIGHT_VERTEX = view;
#else
	vec3 world = surface_world;
	vec3 world_normal = surface_normal;
#endif
	if (lf_portal_cut(world, FRAGCOORD.xy) || !IN_SHADOW_PASS && lf_see_cut(world, CAMERA_POSITION_WORLD, FRAGCOORD.xy)) discard;
	vec3 local = lf_local(world);
	float px = length(fwidth(world.xz));
	ReefSkin s = reef_surface(local, normalize(world_normal), TIME, px);
	art_minimal(s, local, normalize(world_normal));
	ReefSkin nat = s;
	float show = reef_show_skin(s, nat, world, rs_eye(world, CAMERA_POSITION_WORLD, INV_VIEW_MATRIX, PROJECTION_MATRIX));
	// The caustics ride to light() in BACKLIGHT (this shader does its own lighting, so nothing else reads it).
	// (And how much the showcase shows it as it is, in .y: lit plainly there, not in the drawn look's steps.)
	BACKLIGHT = vec3(s.caustic * 1.5, show, 0.0);
	vec3 c = s.albedo * tint;
	ALBEDO = c;
	EMISSION = s.emission + LF_SEE_RIM * lf_see_rim(world, CAMERA_POSITION_WORLD) * 0.35;
	NORMAL = normalize((VIEW_MATRIX * vec4(s.normal, 0.0)).xyz);
	// (Lantern look: roughness 0 marks rock for the post, topdown_post's study_rock; light() adds no sheen there.)
	ROUGHNESS = passage_clear_water ? 0.0 : s.rough;
	// Matte: next to no reflection of the water's light.
	SPECULAR = passage_clear_water ? 0.0 : 0.06;
}

void light() {
	float plain = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float ndl = plain;
	// The sun also brings the caustics; other lights (her glow) light the reef plainly.
	float extra = LIGHT_IS_DIRECTIONAL ? BACKLIGHT.x : 0.0;
	DIFFUSE_LIGHT += (ndl + extra) * ATTENUATION * LIGHT_COLOR / PI;
	// Her light (and other near lights) leaves only a faint dull sheen on the matte rock and sand.
	if (!LIGHT_IS_DIRECTIONAL && !passage_clear_water) {
		vec3 hv = normalize(LIGHT + VIEW);
		float spec = pow(clamp(dot(NORMAL, hv), 0.0, 1.0), 10.0) * (1.0 - ROUGHNESS) * ndl;
		SPECULAR_LIGHT += spec * ATTENUATION * LIGHT_COLOR * 0.4;
	}
}
