shader_type canvas_item;
render_mode unshaded, blend_add;

#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"

global uniform vec3 her_light;
varying float height;
varying float facing;
varying flat float fade;

void vertex() {
	height = INSTANCE_CUSTOM.x + CUSTOM0.x * INSTANCE_CUSTOM.y;
	facing = CUSTOM1.y;
	fade = INSTANCE_CUSTOM.z;
}

void fragment() {
	if (paper_actor_hidden(SCREEN_UV, height)) discard;
	float rim = 1.0 - clamp(facing, 0.0, 1.0);
	float a = fade * (0.04 + 0.75 * pow(rim, 2.4));
	COLOR = vec4(paper_actor_display(mix(her_light, vec3(1.0), 0.15)), a);
}
