#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform float actor_y;
#endif

instance uniform float tension = 0.0;
instance uniform float length_scale = 1.0;
global uniform vec3 reef_grade;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void fragment() {
#ifdef PAPER_CANVAS
	if (paper_actor_hidden(SCREEN_UV, actor_y)) discard;
#endif
	float front = 1.0 - tension;
	float tight = smoothstep(front - 0.08, front + 0.06, UV.x) * smoothstep(0.0, 0.1, tension);
	float cross = abs(UV.y * 2.0 - 1.0);
	float grain = sin(UV.x * 149.0 * length_scale + UV.y * 43.0 - TIME * 9.0) * (1.0 - tight);
	float edge = 0.88 + 0.11 * grain;
	float taper = smoothstep(0.0, 0.095, UV.x * length_scale) * (1.0 - smoothstep(edge - 0.35, edge, cross));
	if (taper < bayer4(floor(FRAGCOORD.xy / 2.0))) discard;
	vec3 reef = reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 0.001);
	float rim = smoothstep(0.39, 0.83, cross);
	float pulse = (1.0 - smoothstep(0.015, 0.16, abs(UV.x - front))) * smoothstep(0.0, 0.13, tension);
	vec3 colour = mix(reef * 0.22, vec3(0.66, 0.065, 0.085), max(tight * 0.52, pulse)) * rim;
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(colour), 1.0);
#else
	ALBEDO = colour;
	ALPHA = 1.0;
#endif
}
