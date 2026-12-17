shader_type canvas_item;
render_mode unshaded, blend_add;

#define PAPER_CANVAS
#define PAPER_TRACER_SPRITE
#include "res://assets/shaders/passage_tracer_shared.gdshaderinc"
