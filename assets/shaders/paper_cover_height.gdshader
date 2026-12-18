shader_type canvas_item;
render_mode unshaded, blend_disabled;

#include "res://assets/shaders/crack_cover_motion.gdshaderinc"

uniform vec2 ground_height;
varying float height;
varying float drained;

void vertex() {
	vec4 point = cover_motion(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), UV.x);
	VERTEX = point.xz;
	height = (point.y - ground_height.x) / ground_height.y;
	drained = point.w;
}

void fragment() {
	if (drained > 0.97) discard;
	COLOR = vec4(0.0, 0.0, 0.0, height);
}
