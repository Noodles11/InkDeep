#include "res://assets/shaders/her_burn.gdshaderinc"

uniform float summoning;
uniform float charge_time;
uniform bool illuminated;
uniform float gone = 0.0; // (0.428.0) Freed, they go from their tips in.
uniform bool paper_ribbon = false;
varying vec3 world_at;
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
varying vec2 strand_style;
#endif

void vertex() {
#ifdef PAPER_CANVAS
	if (projected_view) {
		EffectProjection surface = effect_project(vec3(VERTEX.x, CUSTOM0.x, VERTEX.y), vec3(0.0, 1.0, 0.0), MODEL_MATRIX[3].xy);
		VERTEX = surface.canvas;
		effect_position = surface.world;
		effect_depth = surface.depth;
		world_at = surface.world;
	} else {
		vec2 at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
		world_at = vec3(at.x, CUSTOM0.x, at.y);
	}
	strand_style = CUSTOM0.yz;
#else
	if (paper_ribbon) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
#endif
}

void fragment() {
	float along = UV.x;
	float crosswise = abs(UV.y * 2.0 - 1.0);
	float lit = illuminated ? clamp(max(her_reveal(world_at), her_reach(world_at)), 0.0, 1.0) : 0.0;
#ifdef PAPER_CANVAS
	if (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, world_at.y)) discard;
	vec2 style = strand_style;
#else
	vec2 style = UV2;
#endif
	float arm = 1.0 - step(0.25, abs(style.x - 1.0));
	float seed = style.y;
	float clock = charge_time * mix(0.55, 1.0, seed) + seed * 1.2 + sin(charge_time * 2.0 + seed * 21.0) * 0.08;
	float toward_bell = 1.0 - fract(clock);
	float band = 1.0 - smoothstep(0.035, 0.26, abs(along - toward_bell));
	float spine = 1.0 - smoothstep(0.04, 0.29, crosswise);
	float neon = arm * summoning * band * spine;
	float shell = lit * COLOR.a;
	if (max(neon, shell) < 0.005 || along > 1.0 - gone) discard;
	float edge = smoothstep(0.68, 0.96, crosswise);
	vec3 pigment = vec3(0.008, 0.005, 0.012) + edge * lit * vec3(0.26, 0.026, 0.046)
		+ neon * vec3(1.55, 0.035, 0.09);
	float opacity = clamp(max(shell, neon), 0.0, 1.0);
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
