// (0.401.0) Something the paper actor canvas draws on a reef layer of its own (PaperLayers: fish, a plankton bloom's
// copies), `under` metres under her plane (over it, negative). Its transform already carries the sheets' parallax; here
// it is hidden by rock over it, fogged into the open deep, lit by her light and out of focus as a sheet at its depth
// is: under her by paper_water's curve (reef_deep_focus × study_deep_blur screen heights: the first sheet crisp, to the
// fog's end wholly blurred), over her as passage_frame blurs the sheets there (the first crisp, the third ABOVE_BLUR).
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
#include "res://assets/shaders/reef_beam.gdshaderinc"
global uniform float reef_menace;
#include "res://assets/shaders/reef_palette.gdshaderinc"

// (paper_water's study_deep_blur and passage_frame's ABOVE_BLUR, OVER_STEP.)
const float LAYER_DEEP_BLUR = 0.16, LAYER_ABOVE_BLUR = 0.9, LAYER_OVER_STEP = REEF_SHEET_STEP * 5.0 / 3.0;

// The screen's height in sea metres (in vertex(): its matrices).
float layer_view_metres(mat4 screen, mat4 canvas) {
	return 2.0 / max(abs((screen * canvas)[1][1]), 1e-6);
}

// Its blur's radius (metres) on its layer.
float layer_blur(float under, float view_metres) {
	if (under >= 0.0) {
		float t = clamp((under - REEF_SHEET_STEP) / (reef_fog_end() - REEF_SHEET_STEP), 0.0, 1.0);
		return pow(t, 1.3) * LAYER_DEEP_BLUR * view_metres;
	}
	return 0.5 * LAYER_ABOVE_BLUR * pow(clamp((-under - LAYER_OVER_STEP) / (2.0 * LAYER_OVER_STEP), 0.0, 1.0), 1.5);
}

// Under rock on a sheet over it (only under her plane: over it, the sheets over her are drawn on top).
bool layer_hidden(vec2 screen_uv, float under) {
	return under > 0.05 && paper_actor_hidden(screen_uv, reef_plane_y - under);
}

// How much of it shows through the water's fog (1 at and over her plane).
float layer_seen(float under) {
	return under > 0.0 ? 1.0 - reef_layer_fog(under) : 1.0 - smoothstep(5.0, 10.0, -under) * 0.6;
}

// Her light where it falls on it (her glow, the lumens', her beam), weaker the deeper under her plane: 0..1.
float layer_lit(vec2 world, float under) {
	return max(reef_warm_lit(world), reef_beam_light(world).a) * exp(-max(under, 0.0) / 6.0);
}

// A body's colour (linear) as the paper shows it on its layer: lit by her light, fogged into the deep, drained by the
// corruption, put on the display canvas.
vec3 layer_paint(vec3 col, vec3 glow, vec2 world, float under) {
	float lit = layer_lit(world, under);
	float w = reef_warm(lit);
	col = col * mix(0.22, 1.1, lit) + glow;
	if (under > 0.0) col = mix(col, REEF_OPEN(w), reef_layer_fog(under));
	return paper_actor_display(reef_drained(col));
}
