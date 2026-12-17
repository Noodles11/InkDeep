// The ink overlay on its own (0.297.0): the title's save slots stand on it as the game's pause menu and upgrade popup
// stand on the frame pass's (passage_frame): the picture under it blurred and darkened from the edges in.
shader_type canvas_item;
#include "res://assets/shaders/ink_flood.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform float overlay = 0.0;

void fragment() {
	float flood = ink_flood(SCREEN_UV, SCREEN_PIXEL_SIZE, overlay);
	vec3 c = textureLod(screen, SCREEN_UV, ink_flood_lod(flood, flood, SCREEN_PIXEL_SIZE)).rgb;
	COLOR = vec4(c * (1.0 - INK_FLOOD_DARK * flood), 1.0);
}
