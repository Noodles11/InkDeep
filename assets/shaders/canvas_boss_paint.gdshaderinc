#include "res://assets/shaders/paper_effect_surface.gdshaderinc"

uniform vec4 paint : source_color = vec4(1.0);
#ifdef PAPER_SCENERY_PAINT
uniform bool vertex_colour = false;
uniform vec3 glow : source_color = vec3(0.0);
uniform float glow_energy = 0.0;
#endif

void vertex() {
	EffectProjection surface = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), CUSTOM0.yzw, MODEL_MATRIX[3].xy);
	effect_normal = surface.normal;
	effect_position = surface.world;
	effect_depth = surface.depth;
	VERTEX = surface.canvas;
}

void fragment() {
	if (effect_back_face() || effect_hidden(SCREEN_UV)) discard;
	vec4 pigment = paint;
#ifdef PAPER_SCENERY_PAINT
	if (vertex_colour) pigment *= COLOR;
#endif
	vec3 linear = pow(max(pigment.rgb, vec3(0.0)), vec3(2.2));
#ifdef PAPER_SCENERY_PAINT
	linear += pow(max(glow, vec3(0.0)), vec3(2.2)) * glow_energy;
#endif
#ifdef PAPER_BOSS_PAINT_ADDITIVE
	// Approximate the original pre-exposure additive light against the water.
	vec3 water = vec3(0.026, 0.036, 0.05);
	vec3 added = paper_actor_display(water + linear * pigment.a) - paper_actor_display(water);
	COLOR = vec4(added, 1.0);
#else
	COLOR = vec4(paper_actor_display(linear), pigment.a);
#endif
}
