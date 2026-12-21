global uniform float reef_volume;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform bool beam_in_open_water = false;
uniform bool dark_arena = false;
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
// (0.388.0: over reef_fog_end, so under the overhang the third sheet is as blurred as the deepest.)
// (0.390.0) The first sheet under her (REEF_SHEET_STEP) crisp too, from there to the fog's end wholly blurred.
float reef_deep_focus(float t) {
	return pow(clamp((t * reef_view.x - REEF_SHEET_STEP) / (reef_fog_end() - REEF_SHEET_STEP), 0.0, 1.0), 1.3);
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


// (0.349.0) How much of her light falls at a point of her plane for the reef's colour (0..1): her beam's, her glow's and
// the lumens' (Clementine's light; a crystal's or a spring's does not warm it).
float reef_paint_lit(vec2 at, vec4 beam) {
	return max(reef_light_coverage(beam.a), reef_warm_lit(at));
}

// (0.361.0) The lumens' plain light at a point (0..1, listed with a negative strength): it brightens what it falls on and
// does not warm its colour.
float reef_plain_lit(vec2 at) {
	float lit = 0.0;
	for (int i = 0; i < reef_warm_count; i++) {
		vec4 l = texelFetch(reef_warm_lights, ivec2(i, 0), 0);
		if (l.w >= 0.0) continue;
		lit = max(lit, -l.w * (1.0 - smoothstep(0.35 * l.z, l.z, distance(at, l.xy))));
	}
	return lit;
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

// (0.388.0) Under the overhang what no light reaches keeps only 1 - OVERHANG_DARK of the half it keeps elsewhere.
const float OVERHANG_DARK = 0.85;
// (rock: 1 where the pixel is the reef's rock, 0 for the open deep, creatures and other objects.)
vec3 reveal_paint(vec3 col, vec2 at, vec4 beam, vec3 beam_hue, float rock) {
	// (0.398.0) The overhang's shade where the point lies (reef_overhang_at), no longer how far she is under it.
	float overhang = reef_overhang_at(at);
	if (!reef_darkness_on && !beam_in_open_water && overhang <= 0.0) return col;
	vec4 point_light = reef_darkness_on ? reef_point_light(at) : vec4(0.0);
	// (0.388.0) Under the overhang no light from above: only her beam's and the lights' show the world.
	float sky = (reef_darkness_on ? reef_sky(at) : 1.0) * (1.0 - overhang);
	float strength = point_light.a + beam.a;
	vec3 hue = (point_light.rgb + beam_hue * beam.a) / max(strength, 1e-4);
	float direct = reef_light_coverage(strength);
	float reveal = mix(sky, 1.0, direct);
	vec3 tint = mix(vec3(1.0), hue, 0.64 * direct * (1.0 - 0.65 * sky));
	// (0.297.0) On the minimal reef the rock (only the rock: not the water, not a creature) is a little desaturated out of
	// her beam; the beam gives it back its full colour where it falls (0.349.0: and her glow and a lumen's light, as
	// reef_paint_lit tells the palette).
	// (0.368.0: no longer: the world is greyed once, in paper_water's three tiers.)
	// (The minimal reef keeps more of its unlit rock (0.297.0: half), so its contours still show, if barely, in the
	// darkest depths.)
	vec3 lit = col * mix(dark_arena ? 0.0 : 0.5 * (1.0 - OVERHANG_DARK * overhang), 1.0, reveal) * tint;
	// (Look 8, 0.270.0: the lights mostly cut the dark away, the sheet seen as it is; a breath of their glow, half of
	// her beam's, so her light stays the warm one on the sea-green paper.)
	bool sheet = reef_volume > 0.5;
	// (0.281.0) On the minimal reef her beam brightens what it lights and tints it with its colour (white by default),
	// the reef still seen through it.
	// (0.368.0: 0.3, was 0.9: the beam's upgrade colour tints its light only lightly; the rock warms to gold by itself.)
	if (sheet) lit *= vec3(1.0) + 0.3 * beam_hue * (direct * beam.a / max(strength, 1e-4));
	return lit + beam.rgb * REEF_LIGHT_WARMTH * (sheet ? 0.5 : 1.0) + point_light.rgb * (0.16 / (1.0 + 0.20 * point_light.a)) * (sheet ? 0.2 : 1.0);
}

