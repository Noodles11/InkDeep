// Tiny motes in the water over her plane (ParallaxMotes, 0.304.0): four layers of pale dots fixed to the world, each
// nearer the eye than the last, so it slides past faster than the reef under it (the view is flat: parallax is faked
// here), its dots larger, softer and fainter. They drift slowly. Drawn over the 3D picture, under the frame pass, so
// the edges' blur and a menu's ink overlay take them too.
// (0.389.0) Only over the water, never over rock (her plane's, a sheet under her as far as it is seen through the fog,
// the overhang where it is drawn), and half as strong as they were.
shader_type canvas_item;
render_mode unshaded;
global uniform float reef_menace;
#include "res://assets/shaders/reef_palette.gdshaderinc"
global uniform sampler2D paper_sheet_canvas;
global uniform sampler2D paper_sheet_above_canvas;
global uniform bool paper_sheets_above;
global uniform vec2 reef_view;

// The world point (x, z) at the screen's middle on her plane, and the world (x, z) one pixel right and one down covers.
uniform vec2 centre;
uniform vec2 right_m;
uniform vec2 down_m;
uniform float drift_time;
const int LAYERS = 4;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

void fragment() {
	vec2 px = (SCREEN_UV - 0.5) / SCREEN_PIXEL_SIZE;
	float shown = 0.0;
	for (int l = 0; l < LAYERS; l++) {
		float k = float(l);
		// How much faster than her plane this layer slides (nearer the eye: faster).
		float near = 1.12 + 0.2 * k + 0.07 * k * k;
		vec2 drift = vec2(sin(drift_time * 0.07 + k * 1.7), cos(drift_time * 0.05 + k)) * 0.6 + vec2(0.0, drift_time * 0.03);
		vec2 w = centre + (px.x * right_m + px.y * down_m) / near + drift + k * 37.3;
		float cell = 1.0 + 0.35 * k;
		vec2 g = w / cell;
		vec2 id = floor(g);
		if (hash(id + k * 7.1 + 3.0) > 0.7) continue;
		vec2 at = id + 0.2 + 0.6 * vec2(hash(id + k * 13.0), hash(id + k * 13.0 + 19.19));
		// The dot's distance in pixels (this layer's metres a pixel: her plane's over its speed).
		float d = length((g - at) * cell) * near / length(right_m);
		float r = 0.7 + 0.45 * k, soft = 0.5 + 0.55 * k;
		float dot_shown = 1.0 - smoothstep(r - 0.5 * soft, r + soft, d);
		float twinkle = 0.75 + 0.25 * sin(drift_time * (0.6 + hash(id) * 0.8) + hash(id + 5.0) * 6.283);
		shown = max(shown, dot_shown * (0.55 - 0.08 * k) * twinkle);
	}
	// How much rock shows at the pixel: a sheet (its depth under her plane: red less blue), faded by its fog, or the
	// overhang (its cover in the alpha) unless she is under it (then it is not drawn).
	vec4 sheet = texture(paper_sheet_canvas, SCREEN_UV);
	float rock = sheet.a > 0.5 ? 1.0 - reef_layer_fog(max(0.0, sheet.r - sheet.b) * reef_view.x) : 0.0;
	if (paper_sheets_above) rock = max(rock, step(1e-4, texture(paper_sheet_above_canvas, SCREEN_UV).a) * (1.0 - reef_overhang));
	COLOR = vec4(0.66, 0.74, 0.76, 0.5 * shown * (1.0 - rock));
}
