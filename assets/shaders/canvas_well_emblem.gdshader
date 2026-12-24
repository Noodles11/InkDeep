// (0.420.0) The openings of a light spring's disc of light (SpringView), her own four gonads, where her beam falls on them.
// (0.421.0) They are cut out of the light (light_level's reef_well_light) and move with it: dark, but in her beam they
// glow a little over it, so the sign is not lost in it.
shader_type canvas_item;
render_mode unshaded, blend_mix;
#include "res://assets/shaders/paper_layer.gdshaderinc"

const float IN_BEAM = 0.75;
varying vec2 v_at;

void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy; }

void fragment() {
	// (Only over the spring, and only as bright as the light they are cut from.)
	float shape = reef_well_gonads((UV - 0.5) * 2.0) * reef_well_moon.z * (1.0 - smoothstep(-0.6, 0.2, distance(v_at, reef_well.xy) - reef_well.z));
	if (shape <= 0.0) discard;
	COLOR = vec4(paper_actor_display(vec3(3.5, 3.3, 2.9)), shape * IN_BEAM * light_map_at(v_at).a);
}
