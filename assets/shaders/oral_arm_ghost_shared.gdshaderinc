#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
instance uniform float actor_y;
varying float arm_y;
#else
uniform bool paper_arm_ghost = false;
#endif
global uniform vec3 her_light;
instance uniform float fade = 1.0;

void vertex() {
#ifdef PAPER_CANVAS
	if (projected_view) {
		EffectProjection p = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), vec3(0.0, 1.0, 0.0), MODEL_MATRIX[3].xy);
		VERTEX = p.canvas;
		effect_position = p.world;
		effect_depth = p.depth;
	} else {
		arm_y = actor_y + CUSTOM0.x;
	}
#else
	if (paper_arm_ghost) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
#endif
}

void fragment() {
	float edge = pow(abs(UV.x * 2.0 - 1.0), 2.0);
	float shape = smoothstep(0.07, 0.48, UV.y) * (1.0 - smoothstep(0.88, 1.0, UV.y));
	vec3 pigment = mix(her_light, vec3(1.0, 0.92, 0.75), 0.33);
	float opacity = fade * shape * mix(0.10, 0.43, edge);
#ifdef PAPER_CANVAS
	if (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, arm_y)) discard;
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
