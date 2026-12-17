shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;

#define PAPER_LOD0
#include "res://assets/shaders/topdown_post_shared.gdshaderinc"
