// A title menu item dissolving as she chooses it (TitleMain.StepChoose): from the side her beam strikes it, outward
// along the beam (dir), a ragged front (front, in screen pixels along dir from origin) eats its text, burning bright at
// its edge (burn). Before the front starts (front far below) it is drawn as it is.
shader_type canvas_item;

#include "res://assets/shaders/menu_dissolve.gdshaderinc"

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec4 c = texture(TEXTURE, UV) * COLOR;
	float past = menu_dissolve(at);
	if (past > 0.0) discard;
	c.rgb = mix(c.rgb, burn * 1.6, menu_burning_edge(past));
	COLOR = c;
}
