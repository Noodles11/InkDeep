shader_type spatial;
render_mode blend_mix, diffuse_burley, specular_schlick_ggx;

#define SCENERY_ALPHA
#include "res://assets/shaders/paper_scenery_paint.gdshaderinc"
