shader_type canvas_item;
render_mode unshaded, blend_mix;
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform float actor_y;

void fragment() {
	if (paper_actor_hidden(SCREEN_UV, actor_y)) discard;
	COLOR = vec4(paper_actor_display(vec3(1.0, 0.0509, 0.0732) * 4.0), 1.0);
}
