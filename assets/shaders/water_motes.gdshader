// Tiny motes in the water over her plane (ParallaxMotes, 0.304.0): four layers of pale dots fixed to the world, each
// nearer the eye than the last, so it slides past faster than the reef under it (the view is flat: parallax is faked
// here), its dots larger, softer and fainter. They drift slowly. Drawn over the 3D picture, under the frame pass, so
// the edges' blur and a menu's ink overlay take them too.
shader_type canvas_item;
render_mode unshaded;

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
	COLOR = vec4(0.66, 0.74, 0.76, shown);
}
