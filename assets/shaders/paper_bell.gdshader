shader_type canvas_item;
render_mode unshaded, blend_mix;
#include "res://assets/shaders/clementine_glass.gdshaderinc"

uniform mat3 pose;
uniform vec2 sprite_size;
uniform float span;
varying vec3 view_normal;
varying vec2 plan;

void vertex() {
	vec3 p = bell_pulse(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), UV);
	vec3 at = pose * p;
	VERTEX = sprite_size * (vec2(0.5) + at.xy / span);
	view_normal = transpose(inverse(pose)) * CUSTOM1.xyz;
	plan = CUSTOM0.yz;
}

void fragment() {
	float winding = dFdx(UV.x) * dFdy(UV.y) - dFdy(UV.x) * dFdx(UV.y);
	if (winding <= 0.0) discard;
	COLOR = bell_glass(plan, UV.x, normalize(view_normal).z);
}
