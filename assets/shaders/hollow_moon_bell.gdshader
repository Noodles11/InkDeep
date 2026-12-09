shader_type spatial;
render_mode unshaded, cull_back, blend_mix, depth_draw_never;

#include "res://assets/shaders/her_burn.gdshaderinc"
#include "res://assets/shaders/gonad_shape.gdshaderinc"

global uniform vec3 reef_grade;
uniform float pulse;
uniform float waking;
uniform vec4 gonads;
uniform float warning;
uniform bool illuminated;

void vertex() {
	float u = UV.x;
	VERTEX.xz *= 1.0 - pulse * (0.07 + 0.18 * u * u);
	VERTEX.y *= 1.0 + 0.25 * pulse;
	VERTEX.y -= 0.04 * pulse * u * u * u;
	VERTEX.y += 0.014 * sin(UV.y * 100.530965 - TIME * 3.1) * pow(u, 5.0);
}

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(floor(p / 2.0), 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void fragment() {
	vec3 world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float lit = illuminated ? clamp(max(her_reveal(world), her_reach(world)), 0.0, 1.0) : 0.0;
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	float rim_px = facing / max(fwidth(facing), 1e-4);
	float rim = max(1.0 - smoothstep(0.8 + 1.2 * lit, 2.0 + 1.2 * lit, rim_px), smoothstep(0.96, 1.0, UV.x));
	vec3 edge = mix(reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3),
		vec3(1.0, 0.12, 0.16), waking);
	float neon = 0.0;
	for (int k = 0; k < 4; k++) {
		float a = 0.7853982 + float(k) * 1.5707963;
		vec2 center = vec2(cos(a), sin(a)) * 0.43;
		float open;
		float sd = abs(gonad_sd(UV2 - center, center, a, 0.16, open));
		float intensity = (0.7 * (1.0 - smoothstep(0.01, 0.062, sd))
			+ 0.3 * (1.0 - smoothstep(0.05, 0.18, sd))) * open;
		neon = max(neon, intensity * gonads[k] * (k == 0 ? 1.0 + 0.7 * warning : 1.0));
	}
	neon = floor(neon * waking * 5.0 + bayer4(FRAGCOORD.xy)) / 5.0;
	float shell = smoothstep(0.0, 0.12, lit);
	if (shell < 0.003 && neon < 0.01) discard;
	ALBEDO = vec3(0.004, 0.003, 0.007) + edge * rim * lit * (0.35 + 0.35 * lit)
		+ neon * vec3(2.0, 0.04, 0.09);
	ALPHA = max(shell, step(0.01, neon));
}
