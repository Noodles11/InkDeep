varying flat float v_shape;
// (0.348.0) A particle's halo at its pulse's height (it adds up where many crowd).
const float HALO = 0.03;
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
	// (0.362.0) Shape 3: a lumen's flash, a bright point with four long thin rays in an X fading to their tips, in the
	// lumen's own colour (whiter at the heart); COLOR.a its strength. Only adds light (LumenClouds turns and scales it).
	if (v_shape > 2.5) {
		vec2 p = (UV - 0.5) * 2.0;
		float ray = 0.0;
		for (int i = 0; i < 2; i++) {
			vec2 d = i == 0 ? vec2(0.70710678, 0.70710678) : vec2(-0.70710678, 0.70710678);
			float along = min(abs(dot(p, d)), 1.0);
			float across = abs(dot(p, vec2(-d.y, d.x)));
			float width = 0.028 * (1.0 - along) + 0.004;
			ray = max(ray, (1.0 - along) * exp(-(across * across) / (width * width)));
		}
		float r2 = dot(p, p);
		float heart = exp(-r2 * 220.0) + 0.1 * exp(-r2 * 30.0);
		vec3 flash = mix(COLOR.rgb, vec3(1.0, 0.99, 0.96), clamp(heart, 0.0, 1.0) * 0.7) * (2.4 * ray + 1.6 * heart) * COLOR.a;
#ifdef PAPER_CANVAS
		COLOR = vec4(paper_actor_display(flash), 0.0);
#else
		ALBEDO = flash;
		ALPHA = 0.0;
#endif
	} else
	// (0.348.0) Shape 2: a particle's own halo, a soft additive glow filling its quad (LumenClouds: ten times the
	// drawing); COLOR.a its pulse. Premultiplied with no alpha, so it only adds light.
	if (v_shape > 1.5) {
		float r2 = dot(UV - 0.5, UV - 0.5) * 4.0;
		vec3 glow = COLOR.rgb * (HALO * COLOR.a * exp(-5.0 * r2) * (1.0 - smoothstep(0.7, 1.0, r2)));
#ifdef PAPER_CANVAS
		COLOR = vec4(paper_actor_display(glow), 0.0);
#else
		ALBEDO = glow;
		ALPHA = 0.0;
#endif
	} else {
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
		ALBEDO = pigment * opacity;
		ALPHA = opacity;
#endif
	}
}
