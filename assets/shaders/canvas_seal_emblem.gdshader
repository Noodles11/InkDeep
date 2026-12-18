shader_type canvas_item;
render_mode unshaded, blend_mix;

#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
#include "res://assets/shaders/seal_emblem_paint.gdshaderinc"

void vertex() {
	EffectProjection surface = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), CUSTOM0.yzw, MODEL_MATRIX[3].xy);
	effect_normal = surface.normal;
	effect_position = surface.world;
	effect_depth = surface.depth;
	VERTEX = surface.canvas;
}

void fragment() {
	if (effect_hidden(SCREEN_UV, 0.002)) discard;
	vec4 paint = seal_emblem_paint(UV, paper_actor_linear(light_color));
	COLOR = vec4(paper_actor_display(paint.rgb), paint.a * COLOR.a);
}
