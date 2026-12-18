shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;

#include "res://assets/shaders/seal_emblem_paint.gdshaderinc"

instance uniform bool paper_scenery = false;

void vertex() {
	if (paper_scenery) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
}

void fragment() {
	vec4 paint = seal_emblem_paint(UV, light_color);
	ALBEDO = paint.rgb;
	ALPHA = paint.a * COLOR.a;
}
