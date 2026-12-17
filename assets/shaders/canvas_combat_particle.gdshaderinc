#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
uniform sampler2D brush : filter_linear, repeat_disable;
uniform bool projected_view = false;
varying flat float particle_y;

void vertex() {
	particle_y = INSTANCE_CUSTOM.x;
}

void fragment() {
	if (paper_actor_billboard_hidden(SCREEN_UV, particle_y, projected_view)) discard;
	vec4 paint = texture(brush, UV) * COLOR;
	COLOR = vec4(paper_actor_display(paint.rgb), paint.a);
}
