shader_type canvas_item;
#include "res://assets/shaders/paper_tooth.gdshaderinc"

varying vec2 page_position;
void vertex() {
	page_position = VERTEX;
}

void fragment() {
	float tooth = paper_tooth(page_position * 0.055) - 0.5;
	COLOR.rgb = max(vec3(0.0), COLOR.rgb + vec3(0.065, 0.071, 0.067) * tooth);
}
