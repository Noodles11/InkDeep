#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform float actor_y;
// World-space centre and reverse camera depth when the quad is already positioned in pixels.
instance uniform vec4 mote_projection = vec4(0.0, 0.0, 0.0, -1.0);
#endif

instance uniform float red = 0.0;
instance uniform float radius = 0.11;
instance uniform float bright = 1.0;
instance uniform float clip = 0.0;
instance uniform float indigo = 0.0;
// A light bomb (0.247.0): violet, a small X on its heart. Flash is its pulse: at 1 it is a lumen's gold-white, its X black (0.248.0).
instance uniform float bomb = 0.0;
instance uniform float flash = 0.0;
// A dormant light bomb (0.265.0): unlit, only a purple X until light touches it.
instance uniform float dormant = 0.0;
// A corrupted lumen (a creature's throw, 0.254.0): where it lies in her beam, its heart shows the beam's colour negated.
instance uniform float cut = 0.0;
// (0.259.0) A Murkling's threat band's colour (green, red, burgundy-purple), a its strength: its core's heart and spill.
instance uniform vec4 rating = vec4(0.0);
// (0.398.0) A woken Murkling's core: a brow of its black shell lowered over the top of it, slanting (0..1).
instance uniform float lid = 0.0;
// (0.402.0) Which way its brow slants down: -1 to the left, 1 to the right (toward her).
instance uniform float lid_lean = 0.0;
// (0.296.0) A lumen's colour (red, green, blue), a its strength (0: a white lumen's warm look). Paper lumens: the instance colour.
instance uniform vec4 hue = vec4(0.0);
// Her main beam as BeamView sets it: origin and reach, its way (xz), the shadow grid's half-width (BeamShadow.Margin ×
// its half-angle) and whether it is on; each ray's reach past the creatures; her light's colour.
global uniform vec4 her_beam_frame;
global uniform vec4 her_beam_axis;
global uniform sampler2D her_beam_shadow : filter_linear, repeat_disable;
global uniform vec3 her_light;
uniform float half_size = 0.6;
uniform float spill_wide = 2.4;
uniform float dither_cell = 2.0;
uniform float dither_levels = 4.0;
uniform bool paper_lumens = false;
uniform float paper_lumen_clip = 1.0;
varying float draw_half;
varying float draw_radius;
varying flat float draw_bright;
varying vec3 mote_at;
varying flat vec4 lumen_hue;

// How far a point lies in her main beam's light (0..1): inside its cone, short of where a creature or the rock stops
// its ray (reef_show's rs_beam_shadow).
float in_beam(vec3 p) {
	if (her_beam_axis.w <= 0.0) return 0.0;
	vec2 to = p.xz - her_beam_frame.xz;
	vec2 a = her_beam_axis.xy;
	float x = dot(to, a), z = dot(to, vec2(-a.y, a.x)), d = length(to);
	if (x <= 0.0 || d >= her_beam_frame.w) return 0.0;
	float angle = atan(z, x), half_angle = her_beam_axis.z / 1.08;
	float cone = 1.0 - smoothstep(half_angle * 0.8, half_angle * 1.02, abs(angle));
	float u = angle / (2.0 * her_beam_axis.z) + 0.5;
	float lit = smoothstep(-0.2, 0.2, texture(her_beam_shadow, vec2(clamp(u, 0.0, 1.0), 0.5)).g * her_beam_frame.w - d);
	return cone * lit * smoothstep(0.15, 0.6, d) * (1.0 - smoothstep(her_beam_frame.w * 0.8, her_beam_frame.w, d));
}

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void vertex() {
#ifdef PAPER_CANVAS
	vec2 at = MODEL_MATRIX[3].xy;
	bool projected = mote_projection.w >= 0.0;
	mote_at = projected ? mote_projection.xyz : vec3(at.x, actor_y, at.y);
	float per_pixel = 1.0 / max(projected ? length(MODEL_MATRIX[1].xy) : length(CANVAS_MATRIX[0].xy), 0.001);
#else
	mote_at = MODEL_MATRIX[3].xyz;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	vec4 projected = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0);
	float per_pixel = 2.0 * max(projected.w, 0.0) / (abs(PROJECTION_MATRIX[1][1]) * max(VIEWPORT_SIZE.y, 1.0));
#endif
	// A loose lumen (and a sleeping core) keeps a visible heart when the camera pulls away.
	float min_pixels = red > 0.0 ? 2.25 : 2.0;
	draw_radius = paper_lumens ? INSTANCE_CUSTOM.x : (clip > 0.0 ? radius : max(radius, min_pixels * per_pixel));
	draw_bright = paper_lumens ? INSTANCE_CUSTOM.y : bright;
	lumen_hue = paper_lumens ? COLOR : hue;
	draw_half = max(half_size, 2.8 * draw_radius);
	VERTEX.xy *= draw_half / half_size;
}

void fragment() {
#ifdef PAPER_CANVAS
	bool projected = mote_projection.w >= 0.0;
	if (paper_actor_billboard_hidden(SCREEN_UV, projected ? mote_projection.w : mote_at.y, projected)) discard;
#endif
	float clip_radius = paper_lumens ? paper_lumen_clip : clip;
	float off = length(UV - 0.5) * 2.0 * draw_half;
	float d = off / draw_radius;
	float heart = 1.0 - smoothstep(0.52, 1.12, d);
	float spill = exp(-0.74 * d * d);
	float heart_gain = 1.4;
	if (clip_radius > 0.0 || red > 0.0) {
		float t = bayer4(floor(FRAGCOORD.xy / dither_cell));
		heart = floor(exp(-2.0 * d * d) * dither_levels + t) / dither_levels;
		spill = floor(exp(-2.2 * (d * d) / (spill_wide * spill_wide)) * dither_levels + t) / dither_levels;
		heart_gain = mix(1.0, 2.55, red);
	}
	vec3 heart_col = mix(vec3(1.0, 0.97, 0.88), vec3(1.0, 0.29, 0.31), red);
	vec3 spill_col = mix(vec3(1.0, 0.82, 0.5), vec3(0.91, 0.017, 0.104), red);
	heart_col = mix(heart_col, mix(lumen_hue.rgb, vec3(1.0), 0.35), lumen_hue.a);
	spill_col = mix(spill_col, lumen_hue.rgb, lumen_hue.a);
	heart_col = mix(heart_col, mix(rating.rgb, vec3(1.0), 0.45), rating.a);
	spill_col = mix(spill_col, rating.rgb, rating.a);
	heart_col = mix(heart_col, vec3(0.41, 0.32, 1.0), indigo);
	spill_col = mix(spill_col, vec3(0.18, 0.07, 0.82), indigo);
	heart_col = mix(heart_col, mix(vec3(0.42, 0.15, 0.85), heart_col, flash), bomb);
	spill_col = mix(spill_col, mix(vec3(0.52, 0.16, 0.92), spill_col, flash), bomb);
	vec3 c = heart_col * heart * heart_gain + spill_col * spill * mix(0.35, 0.2, red);
	if (bomb > 0.0) {
		// The X: two strokes along the heart's diagonals, out to about two thirds of its radius.
		vec2 v = (UV - 0.5) * 2.0 * draw_half / draw_radius;
		float arm = abs(abs(v.x) - abs(v.y)) * 0.7071;
		float x = (1.0 - smoothstep(0.12, 0.2, arm)) * (1.0 - smoothstep(0.62, 0.72, max(abs(v.x), abs(v.y))));
		c = mix(c, vec3(1.0, 0.8, 0.38) * 1.3 * (1.0 - flash), x * bomb);
	}
	float sleeping_x = 0.0;
	if (dormant > 0.0) {
		// Just the X, a little bigger than a lit one's, purple, with no heart or glow.
		vec2 v = (UV - 0.5) * 2.0 * draw_half / draw_radius;
		float arm = abs(abs(v.x) - abs(v.y)) * 0.7071;
		sleeping_x = (1.0 - smoothstep(0.1, 0.17, arm)) * (1.0 - smoothstep(0.85, 0.95, max(abs(v.x), abs(v.y)))) * dormant;
		c = vec3(0.5, 0.18, 0.86);
	}
	if (clip_radius > 0.0) c *= step(off, clip_radius);
	// The brow: above a line falling toward her side (lid_lean), lowered over the heart as it wakes, the heart is cut
	// away (its spill dimmed a little farther out), leaving the shell's own black: nothing is drawn over it (0.402.0).
	if (lid > 0.0) {
		vec2 v = (UV - 0.5) * 2.0 * draw_half / draw_radius;
		float edge = mix(1.4, -0.1, lid) - 0.6 * lid_lean * v.x;
		float above = smoothstep(edge - 0.06, edge + 0.06, -v.y);
		c *= 1.0 - above * (1.0 - smoothstep(1.6, 2.6, d));
	}
	// In her beam its heart covers the beam's light with that light negated, so it reads through the beam.
	float negate = cut > 0.0 ? in_beam(mote_at) * (1.0 - smoothstep(0.75, 1.0, d)) : 0.0;
	c = mix(c, (vec3(1.0) - her_light) / max(draw_bright, 0.05), negate);

	// Draw the motes as transparent light after the darkness pass: added (alpha 0, premultiplied), except a light bomb's
	// heart, which covers what lies behind it so its violet and its X read even in her beam (0.249.0).
	float coverage = max(bomb * clamp(heart, 0.0, 1.0) * (clip_radius > 0.0 ? step(off, clip_radius) : 1.0), negate);
	if (dormant > 0.0) {
		coverage = sleeping_x;
		c *= sleeping_x / max(draw_bright, 0.05);
	}
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(c * draw_bright), coverage);
#else
	ALBEDO = c * draw_bright;
	ALPHA = coverage;
#endif
}
