// A ruby murkling's gold outline grows and fades as Clementine's light rouses it.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

#define RIPPLE
#include "res://assets/shaders/murkling_ruby.gdshaderinc"
