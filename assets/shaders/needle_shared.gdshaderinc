instance uniform float fade = 1.0;
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform float actor_y;
const bool paper_needle = true;
#else
uniform bool paper_needle = false;

void vertex() {
	if (paper_needle) {
		vec2 along = normalize((VIEW_MATRIX * vec4(MODEL_MATRIX[1].xyz, 0.0)).xy);
		vec2 across = vec2(along.y, -along.x);
		VERTEX = vec3(across * VERTEX.x + along * VERTEX.y, 0.0);
		MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	}
}

#endif

void fragment() {
	// UV.y runs along the cylinder: 0 at the point (its top), 1 at the base.
	float tip = 1.0 - UV.y;
	vec3 pink = vec3(1.0, 0.18, 0.62);
	vec3 lime = vec3(0.55, 1.0, 0.2);
	vec3 col = mix(pink, lime, smoothstep(0.62, 0.9, tip));
	// A pale hot core down the middle of each face, a deeper edge: it reads as a solid spike, not a smear.
	float core = 1.0 - smoothstep(0.0, 0.5, abs((paper_needle ? UV.x : fract(UV.x * 8.0)) - 0.5));
	col = mix(col * 0.7, mix(col, vec3(1.0, 0.85, 0.95), 0.12), core);
#ifdef PAPER_CANVAS
	if (paper_actor_hidden(SCREEN_UV, actor_y)) discard;
	COLOR = vec4(paper_actor_display(col * 1.1), clamp(fade, 0.0, 1.0));
#else
	ALBEDO = col * 1.1;
	ALPHA = clamp(fade, 0.0, 1.0);
#endif
}
