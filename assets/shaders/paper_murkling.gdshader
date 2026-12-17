// Flat ink shell. The rim follows the same outline used for beam tracing.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#define PAPER_SHELL
#include "res://assets/shaders/murkling_ruby.gdshaderinc"
