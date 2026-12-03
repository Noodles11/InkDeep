// A ruby murkling waking (0.154.0): a copy of its outline in red, grown a little past its body and fading
// (murkling_ruby.gdshaderinc, RIPPLE; BlightView.DrawRubyMurkling sets three in a row).
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

#define RIPPLE
#include "res://assets/shaders/murkling_ruby.gdshaderinc"
