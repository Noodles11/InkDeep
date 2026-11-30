// The water's plankton (MarineSnow): tiny plain dots mixed over the scene, one dull grey at every depth, with no
// glow, no glitter and no twinkle.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform float fade_far = 9.0;
global uniform bool passage_clear_water;
global uniform float reef_menace;

varying float v_fade;
varying float ash;

void vertex() {
	float d = length((VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz);
	v_fade = smoothstep(0.2, 0.8, d) * (1.0 - smoothstep(fade_far * 0.5, fade_far, d));
	ash = smoothstep(5.0, 12.0, MODEL_MATRIX[3].y);
	if (passage_clear_water) VERTEX.xy *= mix(vec2(0.8), vec2(1.8, 1.15), ash);
}

void fragment() {
	ALBEDO = vec3(0.28, 0.33, 0.35);
	ALPHA = (1.0 - smoothstep(0.55, 1.0, length(UV * 2.0 - 1.0))) * 0.5 * v_fade;
	if (passage_clear_water) {
		float edge = smoothstep(0.19, 0.48, abs(SCREEN_UV.y - 0.5));
		ALBEDO = mix(vec3(0.19, 0.22, 0.25), mix(vec3(0.025, 0.034, 0.047), vec3(0.024, 0.021, 0.035), min(reef_menace, 1.0)), ash);
		ALPHA *= mix(0.38, edge * 0.75, ash);
	}
}
