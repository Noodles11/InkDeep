global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform float edge_flash = 0.0;
uniform float study_bend_gain = 1.6;
uniform float study_deep_blur = 0.16;
uniform float study_hot_gain = 2.5;
uniform float corner_dark = 0.4;
global uniform float reef_biome_on;
global uniform sampler3D reef_biome_rock : filter_linear, repeat_disable;
global uniform sampler3D reef_biome_water : filter_linear, repeat_disable;
global uniform vec3 reef_biome_scale;
global uniform vec3 reef_biome_offset;
global uniform vec2 reef_biome_baseline;
global uniform vec3 reef_grade;
#include "res://assets/shaders/light_bubble.gdshaderinc"
#include "res://assets/shaders/reef_palette.gdshaderinc"
#include "res://assets/shaders/light_level.gdshaderinc"


vec3 study_hue() { return reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3); }

vec3 study_sea(vec3 hue) {
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	return hue * mix(0.125, 0.04, smoothstep(0.0, 0.75, threat));
}

// Pack the canvas height separately from its colour so the transition renderer can keep nearer 3D surfaces.
float paper_surface_depth(vec4 sheet) { return sheet.r - sheet.b; }
// Clear is zero while the canvas target is being allocated. Open water has a separate, nonzero tag.
float paper_encode_height(vec4 sheet) { return sheet.a > 0.5 ? 0.75 - 0.5 * paper_surface_depth(sheet) : 0.125; }
float paper_decode_height(float tag) { return reef_plane_y + (tag - 0.75) * 2.0 * reef_view.x; }




// (0.345.0) How far out of focus a sheet under her plane is (t: its depth over the 18 m drawn), in study_deep_blur
// screen heights: a curve, so the first sheets stay near crisp and those under the fourth (7 m) blur wide.
// (0.379.0: t^1.3, was t^1.5: the sheets blur a little sooner; their shorelines now blur with them.)
// (0.390.0) The first sheet under her (REEF_SHEET_STEP) crisp too, from there to the fog's end wholly blurred.
float reef_deep_focus(float t) {
	return pow(clamp((t * reef_view.x - REEF_SHEET_STEP) / (REEF_FOG_END - REEF_SHEET_STEP), 0.0, 1.0), 1.3);
}



// (0.345.0-0.388.0 a share of a sheet's rock was dithered out to the open deep before the blur: (0.389.0) no specks on rock.)

// (0.341.0) A sheet's shoreline under her plane (shore: the sheet canvas's alpha over 1, paper_sea_layer), the same
// lighter stroke as over it (passage_frame), fogged with its sheet. Laid over the paint after its defocus (a line 1.5 px
// wide blurred away), and only as deep as a sheet lies (what swims at her plane over it is not struck through).
vec3 reef_shore_over(vec3 paint, float shore, float under) {
	float k = clamp(shore, 0.0, 0.6) * smoothstep(0.0, 1.0, under) * (1.0 - reef_layer_fog(under));
	// (0.342.0) The stroke darkens the lower its sheet: lighter than the rock near her plane, a shade under it from 10 m.
	float low = smoothstep(1.0, 10.0, under);
	return mix(paint, paint * mix(1.9, 0.55, low) + vec3(0.05 * (1.0 - low)), k);
}

// (0.350.0) A sheet under her plane showed only in her bubble of light; (0.369.0) every sheet is drawn whole, with its
// shoreline (shore, as reef_shore_over), wherever it lies. Her plane's rock (under 0) has none here.
vec3 reef_under_sheet(vec3 paint, float shore, float under) {
	return under <= 0.0 ? paint : reef_shore_over(paint, shore, under);
}
// (The 3D pass, topdown_post_shared, keeps 0.350.0's: only in her bubble of light, d metres from her.)
vec3 reef_under_bubble(vec3 paint, float shore, float under, float d, float lit) {
	if (under <= 0.0) return paint;
	paint = mix(reef_open(lit), paint, mix(1.0, light_bubble(d), smoothstep(0.0, 0.3, under)));
	return reef_shore_over(paint, shore * light_bubble_line(d), under);
}

// The paint in the light that reaches it (light_level: every source, one rule; day: reef_light_at's).
vec3 reveal_paint(vec3 col, vec2 at, vec4 beam, vec3 beam_hue, float day) {
	ReefLight light = reef_light_at(at, beam, beam_hue, day);
	return col * light.gain + light.haze;
}
