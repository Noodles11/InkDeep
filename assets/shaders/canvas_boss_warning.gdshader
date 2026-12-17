shader_type canvas_item;
render_mode unshaded, blend_mix;

#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"

varying flat float warning_height;

void vertex() {
	warning_height = INSTANCE_CUSTOM.x;
}

void fragment() {
	if (paper_actor_hidden(SCREEN_UV, warning_height)) discard;
	COLOR = vec4(paper_actor_display(COLOR.rgb), COLOR.a);
}
