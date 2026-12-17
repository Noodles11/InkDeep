#include "res://assets/shaders/her_weapon_light.gdshaderinc"

instance uniform vec4 tracer_axis = vec4(1.0, 0.0, 0.0, 1.0);
instance uniform float tracer_width = 0.16;
instance uniform vec4 tracer_tint : source_color = vec4(1.0, 0.58, 0.29, 1.0);

uniform bool paper_batch = false;
varying flat vec4 tint;
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
varying flat float tracer_y;
#ifdef PAPER_TRACER_SPRITE
instance uniform float actor_y;
uniform bool projected_view = false;
uniform vec2 projected_shot_aim = vec2(1.0, 0.0);
uniform float projected_shot_depth;
#endif
#endif

void vertex() {
#ifdef PAPER_CANVAS
#ifdef PAPER_TRACER_SPRITE
	vec2 direction = projected_view ? projected_shot_aim : vec2(tracer_axis.x, -tracer_axis.z);
	vec2 along = normalize(direction + vec2(1e-6, 0.0));
	vec2 across = vec2(-along.y, along.x);
	VERTEX = along * ((VERTEX.x - 0.48) * tracer_axis.w) + across * VERTEX.y * tracer_width;
	tracer_y = actor_y;
	tint = tracer_tint;
#else
	VERTEX.x -= 0.48;
	tracer_y = INSTANCE_CUSTOM.x;
	tint = COLOR;
#endif
#else
	vec4 axis = tracer_axis;
	float width = tracer_width;
	tint = tracer_tint;
	if (paper_batch) {
		axis = vec4(INSTANCE_CUSTOM.x, 0.0, INSTANCE_CUSTOM.yz);
		width = INSTANCE_CUSTOM.w;
		tint = COLOR;
	}
	vec2 along = normalize((VIEW_MATRIX * vec4(axis.xyz, 0.0)).xy + vec2(1e-6, 0.0));
	vec2 across = vec2(-along.y, along.x);
	VERTEX.xy = along * ((VERTEX.x - 0.48) * axis.w) + across * VERTEX.y * width;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
#endif
}

void fragment() {
	float tail = smoothstep(0.0, 0.58, UV.x) * (1.0 - smoothstep(0.85, 1.0, UV.x));
	float y = abs(2.0 * UV.y - 1.0);
	float line = exp(-y * y * 35.0);
	float glow = exp(-y * y * 7.0) * 0.18;
	vec3 pigment = mix(weapon_light_colour(tint.rgb) * 1.16, weapon_light_core(vec3(1.0, 0.93, 0.72)) * 2.2, line * 0.80);
	float alpha = (line + glow) * tail * tint.a;
#ifdef PAPER_CANVAS
#ifdef PAPER_TRACER_SPRITE
	if (projected_view) {
		if (texture(paper_actor_scene_depth, SCREEN_UV).r > projected_shot_depth + 0.00001) discard;
	} else
#endif
	if (paper_actor_hidden(SCREEN_UV, tracer_y)) discard;
	COLOR = vec4(paper_actor_display(pigment), alpha);
#else
	ALBEDO = pigment;
	ALPHA = alpha;
#endif
}
