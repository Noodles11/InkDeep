shader_type canvas_item;

uniform vec2 anchor = vec2(0.5, 0.0);
uniform bool side_edge = false;
uniform float strength = 0.0;
uniform float opacity = 0.0;

void fragment() {
	// Measure in units of the shorter screen side, so the falloff stays local in any aspect ratio.
	vec2 offset = (SCREEN_UV - anchor) * (max(SCREEN_PIXEL_SIZE.x, SCREEN_PIXEL_SIZE.y) / SCREEN_PIXEL_SIZE);
	vec2 axes = side_edge ? offset : offset.yx;
	float depth = mix(0.07, 0.29, strength);
	float width = mix(0.18, 0.32, strength);
	float radius = length(axes / vec2(depth, width));
	float glow = 1.0 - smoothstep(0.0, 1.0, radius);
	vec3 red = mix(vec3(0.66, 0.012, 0.045), vec3(1.0, 0.08, 0.11), glow);
	COLOR = vec4(red, opacity * mix(0.54, 0.94, strength) * glow);
}
