#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
varying vec2 paper_strand;
varying float ribbon_depth;
uniform bool projected_view = false;
uniform mat4 actor_view_projection;
uniform vec2 actor_view_pixels;
#endif

uniform bool paper_ribbon = false;
uniform float hurt = 0.0;
uniform float ink = 0.0;
uniform float glow = 1.0;
// (0.410.0) Her beam is off (0..1, eased): only the tips of her tentacles shine, her arms not at all.
uniform float dark = 0.0;
// Her colours (HerColor.cs, data/clementine_color.cfg): body is the bell and tentacles, gold her light.
global uniform vec3 her_body;
global uniform vec3 her_light;
// Her jelly's tentacle tips (HerColor.SetLook): her_tips_set 1, they glow that colour; 0, they twinkle in random hues.
global uniform vec3 her_tips;
global uniform float her_tips_set;
// A jelly's own look on these strands alone (BellView.Wear: the title's save slots): a: 1 worn (own_tips.a: its tips set).
uniform vec4 own_body = vec4(0.0);
uniform vec4 own_light = vec4(0.0);
uniform vec4 own_tips = vec4(0.0);
#define body (own_body.a > 0.5 ? own_body.rgb : her_body)
#define gold (own_body.a > 0.5 ? own_light.rgb : her_light)
uniform vec3 flash : source_color = vec3(1.0, 0.239, 0.498);
// The absorbing ritual: her strands take on the pearl's colour with her bell (mimic), and flash with the burst.
uniform float mimic = 0.0;
uniform vec3 mimic_c0 : source_color = vec3(1.0);
uniform vec3 mimic_c1 : source_color = vec3(1.0);
uniform float burst = 0.0;
// Her bell (world): under it the strands show only faintly, through its glass.
uniform vec3 bell_centre = vec3(0.0, -1000.0, 0.0);
uniform float bell_radius = 0.42;
varying vec3 v_world;

void vertex() {
#ifdef PAPER_CANVAS
	vec2 at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	v_world = vec3(at.x, CUSTOM0.x, at.y);
	paper_strand = CUSTOM0.yz;
	if (projected_view) {
		vec4 clip = actor_view_projection * vec4(v_world, 1.0);
		float reciprocal = 1.0 / max(clip.w, 0.001);
		VERTEX = (clip.xy * reciprocal * vec2(0.5, -0.5) + 0.5) * actor_view_pixels;
		ribbon_depth = clip.z * reciprocal;
	}
#else
	if (paper_ribbon) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
#endif
}

vec3 hue(float h) {
	return clamp(abs(fract(h + vec3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
}

float hash1(float n) { return fract(sin(n * 127.1) * 43758.5453); }

void fragment() {
	float t = UV.x;
	float s = abs(UV.y * 2.0 - 1.0);
#ifdef PAPER_CANVAS
	if (paper_actor_billboard_hidden(SCREEN_UV, projected_view ? ribbon_depth : v_world.y, projected_view)) discard;
	float kind = paper_strand.x;
	float seed = paper_strand.y;
#else
	float kind = UV2.x;
	float seed = UV2.y;
#endif
	vec3 col;
	float a;
	if (kind > 1.5) {
		// A fibre: a glowing thread to a bright tip in its own colour.
		a = 1.0 - smoothstep(0.15, 1.0, s);
		col = mix(body, vec3(1.0, 0.95, 0.92), 0.4) * 1.15;
		float tip = smoothstep(0.88, 1.0, t);
		vec3 shade = hue(hash1(seed * 91.0));
		shade = own_body.a > 0.5 ? mix(shade, own_tips.rgb, own_tips.a) : mix(shade, her_tips, her_tips_set);
		col = mix(col, mix(shade, vec3(1.0), 0.25) * 1.7, tip);
		a *= 0.2 * (1.0 - 0.5 * t) * (1.0 - 0.9 * dark) + tip * 0.75;
	} else if (kind > 0.5) {
		float twist = COLOR.r;
		// Thin cloth: ruffled margins (coarse folds and fine crinkles, rippling down it as it swims), see-through.
		float coarse = sin(t * 30.0 - TIME * 1.4 + seed * 6.0);
		float fine = sin(t * 110.0 + coarse * 2.0 - TIME * 2.6);
		float edge = 0.86 + 0.08 * coarse + 0.05 * fine;
		float cloth = 1.0 - smoothstep(edge - 0.08, edge, s);
		// Its margins glow (the cloth catches her light at its folds), its middle a faint veil.
		float rim = smoothstep(edge - 0.24, edge - 0.05, s) * cloth;
		vec3 veil = mix(body, vec3(1.0, 0.85, 0.9), 0.2);
		col = mix(veil * 0.9, mix(body, vec3(1.0, 0.95, 0.9), 0.35) * 1.35, rim);
		col *= mix(0.6, 1.0, twist);
		a = cloth * (0.12 + 0.55 * rim * (0.6 + 0.4 * (0.5 + 0.5 * fine)));
		// A faint line down its middle.
		float core = 1.0 - smoothstep(0.0, 0.06, abs(UV.y * 2.0 - 1.0));
		col = mix(col, gold * 1.2, core * 0.2);
		a = max(a, core * 0.12);
		a *= 1.0 - smoothstep(0.78, 1.0, t);
		col *= 1.0 - 0.95 * dark;
		a *= 1.0 - 0.5 * dark;
	} else {
		discard;
	}
	col = mix(col, mix(mimic_c1, mimic_c0, t) * 1.15, clamp(mimic, 0.0, 1.0) * 0.8);
	col = mix(col, vec3(1.0, 0.95, 0.85) * 1.5, clamp(burst, 0.0, 1.0) * 0.6);
	col = mix(col, flash * 1.3, hurt * 0.6);
	col = mix(col, vec3(0.2, 0.1, 0.3), ink * 0.5);
	float under = 1.0 - smoothstep(bell_radius * 0.8, bell_radius * 1.05, length(v_world.xz - bell_centre.xz));
	float opacity = clamp(a * COLOR.a * (1.0 - 0.65 * under), 0.0, 1.0);
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(col * glow), opacity);
#else
	ALBEDO = col * glow;
	ALPHA = opacity;
#endif
}
