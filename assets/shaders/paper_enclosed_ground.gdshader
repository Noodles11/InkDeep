shader_type canvas_item;
render_mode unshaded, blend_disabled;

uniform vec2 ground_height;
varying vec4 surface;

void vertex() {
	surface = vec4(CUSTOM0.yzw * 0.5 + 0.5, (CUSTOM0.x - ground_height.x) / ground_height.y);
}

void fragment() {
	COLOR = surface;
}
