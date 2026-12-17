shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#define PAPER_SHELL
#define RIPPLE
#include "res://assets/shaders/murkling_ruby.gdshaderinc"
