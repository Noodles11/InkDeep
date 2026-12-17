varying flat float v_shape;
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
uniform bool projected_view = false;
varying flat float v_height;
#endif

void vertex() {
#ifdef PAPER_CANVAS
	v_height = INSTANCE_CUSTOM.x;
	v_shape = INSTANCE_CUSTOM.y;
#else
	v_shape = INSTANCE_CUSTOM.x;
#endif
}

// A stroke through the middle at this angle, tapering toward both tips.
float stroke(vec2 p, float ang, float len, float w) {
	vec2 d = vec2(cos(ang), sin(ang));
	float t = clamp(dot(p, d), -len, len);
	float dist = length(p - d * t);
	float width = w * mix(1.0, 0.3, abs(t) / len);
	return 1.0 - smoothstep(width * 0.55, width, dist);
}

void fragment() {
#ifdef PAPER_CANVAS
	if (paper_actor_billboard_hidden(SCREEN_UV, v_height, projected_view)) discard;
#endif
	// The quad is twice the drawing: the halo spills round it.
	vec2 p = (UV - 0.5) * 4.0;
	bool star = v_shape > 0.5;
	int arms = star ? 3 : 2;
	float len = star ? 0.78 : 0.88;
	float ink = 0.0;
	for (int i = 0; i < arms; i++)
		ink = max(ink, stroke(p, float(i) * 3.14159265 / float(arms), len, 0.2));
	vec3 pigment = mix(COLOR.rgb, vec3(1.0, 0.99, 0.95), ink * 0.15) * 2.4;
	float opacity = ink * COLOR.a;
#ifdef PAPER_CANVAS
	// A small bloom replaces the world pass for these HDR marks on the display canvas.
	float halo = 0.16 * exp(-2.2 * dot(p, p)) * (1.0 - ink) * COLOR.a;
	COLOR = vec4(paper_actor_display(pigment) * opacity + paper_actor_display(COLOR.rgb * 0.6) * halo, opacity + halo);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
