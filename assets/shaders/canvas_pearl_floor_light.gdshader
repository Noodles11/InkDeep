shader_type canvas_item;
render_mode unshaded, blend_add;

#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
#define PAPER_PEARL_FLOOR
#include "res://assets/shaders/pearl_floor_paint.gdshaderinc"

void vertex() {
	EffectProjection p = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), CUSTOM0.yzw, MODEL_MATRIX[3].xy);
	VERTEX = p.canvas;
	effect_normal = p.normal;
	effect_position = p.world;
	effect_depth = p.depth;
	glow_world = p.world;
}

void fragment() {
	// This wash hugs the floor. A sprite-sized depth allowance would let it show through the terrain.
	if (glow_strength <= 0.0 || effect_hidden(SCREEN_UV, 0.002)) discard;
	vec3 water = vec3(0.026, 0.036, 0.05);
	COLOR = vec4(paper_actor_display(water + pearl_floor_paint()) - paper_actor_display(water), 1.0);
}
