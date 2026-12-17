shader_type canvas_item;
render_mode unshaded, blend_add;

#include "res://assets/shaders/paper_effect_surface.gdshaderinc"

uniform vec3 tint : source_color = vec3(1.0, 0.82, 0.45);
instance uniform float fade = 0.0;

void vertex() {
	EffectProjection surface = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), CUSTOM0.yzw, MODEL_MATRIX[3].xy);
	effect_normal = surface.normal;
	effect_position = surface.world;
	effect_depth = surface.depth;
	VERTEX = surface.canvas;
}

void fragment() {
	if (effect_back_face() || effect_hidden(SCREEN_UV)) discard;
	float facing = clamp(dot(normalize(effect_normal), effect_eye_direction()), 0.0, 1.0);
	float heart = pow(facing, 2.2);
	float left = 1.0 - fade;
	float pulse = 0.85 + 0.15 * sin(TIME * 11.0);
	vec3 pigment = mix(pow(tint, vec3(2.2)), vec3(1.0), heart * 0.6);
	COLOR = vec4(paper_actor_display(pigment), clamp(heart * left * left * pulse * 1.4, 0.0, 1.0));
}
