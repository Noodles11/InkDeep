// A pearl calling her (PearlCallGlow, 0.194.0): damage_edge's shape in her warm light, added over the picture, where
// the line toward the pearl meets the screen's edge. strength: how near the pearl is (wider, deeper and brighter).
shader_type canvas_item;
render_mode blend_add;

uniform vec2 anchor = vec2(0.5, 0.0);
uniform bool side_edge = false;
uniform float strength = 0.0;
uniform float opacity = 0.0;

void fragment() {
	// Measure in units of the shorter screen side, so the falloff stays local in any aspect ratio.
	vec2 offset = (SCREEN_UV - anchor) * (max(SCREEN_PIXEL_SIZE.x, SCREEN_PIXEL_SIZE.y) / SCREEN_PIXEL_SIZE);
	vec2 axes = side_edge ? offset : offset.yx;
	float depth = mix(0.06, 0.26, strength);
	float width = mix(0.16, 0.34, strength);
	float radius = length(axes / vec2(depth, width));
	float glow = 1.0 - smoothstep(0.0, 1.0, radius);
	vec3 warm = mix(vec3(1.0, 0.62, 0.24), vec3(1.0, 0.95, 0.82), glow * glow);
	COLOR = vec4(warm * opacity * mix(0.22, 0.85, strength) * glow, 1.0);
}
