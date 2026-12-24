#include "res://assets/shaders/her_burn.gdshaderinc"
#include "res://assets/shaders/gonad_shape.gdshaderinc"
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
instance uniform vec4 moon_elevation;
instance uniform vec2 moon_lean;
varying vec3 moon_world;
varying float moon_facing;
varying vec2 gonad_at;
#else
#include "res://assets/shaders/boss_paper_vertex.gdshaderinc"
#endif

global uniform vec3 reef_grade;
uniform float pulse;
uniform float waking;
uniform vec4 gonads;
uniform float warning;
uniform bool illuminated;
uniform float gone = 0.0; // (0.428.0) Freed, its ink runs off from the crown out, in a growing dither.

void vertex() {
#ifdef PAPER_CANVAS
	vec3 p = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
#else
	vec3 p = boss_position(VERTEX, CUSTOM0.x);
#endif
	float u = UV.x;
	p.xz *= 1.0 - pulse * (0.07 + 0.18 * u * u);
	p.y *= 1.0 + 0.25 * pulse;
	p.y -= 0.04 * pulse * u * u * u;
	p.y += 0.014 * sin(UV.y * 100.530965 - TIME * 3.1) * pow(u, 5.0);
#ifdef PAPER_CANVAS
	gonad_at = CUSTOM0.yz;
	if (projected_view) {
		EffectProjection surface = effect_project(p, CUSTOM1.xyz, MODEL_MATRIX[3].xy);
		VERTEX = surface.canvas;
		effect_position = surface.world;
		effect_depth = surface.depth;
		effect_normal = surface.normal;
	} else {
		// The projection of local up contributes to the silhouette as the Moon leans.
		mat2 basis = mat2(MODEL_MATRIX[0].xy, MODEL_MATRIX[1].xy);
		VERTEX = p.xz + inverse(basis) * moon_lean * p.y;
		vec2 at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
		moon_world = vec3(at.x, moon_elevation.x + dot(p, moon_elevation.yzw), at.y);
		moon_facing = dot(CUSTOM1.xyz, normalize(moon_elevation.yzw));
	}
#else
	VERTEX = p;
#endif
}

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(floor(p / 2.0), 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void fragment() {
#ifdef PAPER_CANVAS
	float winding = dFdx(UV.x) * dFdy(UV.y) - dFdy(UV.x) * dFdx(UV.y);
	if (winding <= 0.0 || (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, moon_world.y))) discard;
	vec3 world = projected_view ? effect_position : moon_world;
	float facing = max(projected_view ? dot(normalize(effect_normal), effect_eye_direction()) : moon_facing, 0.0);
	vec2 gonad_uv = gonad_at;
#else
	vec3 world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	vec2 gonad_uv = UV2;
#endif
	float lit = illuminated ? clamp(max(her_reveal(world), her_reach(world)), 0.0, 1.0) : 0.0;
	float rim_px = facing / max(fwidth(facing), 1e-4);
	float rim = max(1.0 - smoothstep(0.8 + 1.2 * lit, 2.0 + 1.2 * lit, rim_px), smoothstep(0.96, 1.0, UV.x));
	vec3 edge = mix(reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3),
		vec3(1.0, 0.12, 0.16), waking);
	float neon = 0.0;
	for (int k = 0; k < 4; k++) {
		float a = 0.7853982 + float(k) * 1.5707963;
		vec2 center = vec2(cos(a), sin(a)) * 0.43;
		float open;
		float sd = abs(gonad_sd(gonad_uv - center, center, a, 0.16, open));
		float intensity = (0.7 * (1.0 - smoothstep(0.01, 0.062, sd))
			+ 0.3 * (1.0 - smoothstep(0.05, 0.18, sd))) * open;
		neon = max(neon, intensity * gonads[k] * (k == 0 ? 1.0 + 0.7 * warning : 1.0));
	}
	neon = floor(neon * waking * 5.0 + bayer4(FRAGCOORD.xy)) / 5.0;
	float shell = smoothstep(0.0, 0.12, lit);
	if (shell < 0.003 && neon < 0.01 || gone * 1.6 - 0.6 * UV.x > bayer4(FRAGCOORD.xy)) discard;
	vec3 pigment = vec3(0.004, 0.003, 0.007) + edge * rim * lit * (0.35 + 0.35 * lit)
		+ neon * vec3(2.0, 0.04, 0.09);
	float opacity = max(shell, step(0.01, neon));
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
