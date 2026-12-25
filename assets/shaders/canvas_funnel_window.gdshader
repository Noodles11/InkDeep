// (0.434.0) A funnel is a window on the depth below (FunnelWindowView, DiveHint). Unlit, it shows only where the rock
// lies down there, round the spot she would land on, in its biome's tint. In her light the side she shines from chooses
// what comes up through the spiral, over that rock, as a double-exposed picture with its colours pulled apart toward the
// rim: from the south the shape of the biome, from the east the tracks of what lives there, from the north how
// dangerous it is, from the west a glint of something rare, if there is any near the landing.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

// The rock round the landing: 0.5 its edge, over it rock (32 m to 1), DiveHint.Reach metres each way.
uniform sampler2D rock : filter_linear, repeat_disable;
// The game's own pictures (tools/funnel-pictures.ps1), grey.
uniform sampler2D shape : filter_linear, repeat_disable;
uniform sampler2D animal : filter_linear, repeat_disable;
uniform sampler2D threat : filter_linear, repeat_disable;
uniform sampler2D rare : filter_linear, repeat_disable;
// How much she shines from the south, the east, the north and the west (their sum 1).
uniform vec4 sides = vec4(1.0, 0.0, 0.0, 0.0);
uniform vec3 tint : source_color = vec3(1.0);
// How much of her beam goes down it (0..1): the water in it carries that light all round.
uniform float into = 0.0;
uniform float danger = 0.0;
// Whether an animal lives there, the Murklings there throw, something rare is near, and it is the last arena.
uniform bool has_animal = false;
uniform bool throwers = false;
uniform bool has_rare = false;
uniform bool finale = false;
// How far it has come up since it was read (0..1).
uniform float shown = 1.0;

varying vec2 v_world;

const vec3 HER_GOLD = vec3(1.0, 0.80, 0.46), CORE_RED = vec3(1.0, 0.10, 0.07);

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

// (Of whole numbers alone: a sine's rounding differs from one corner's reckoning to the next, and tears the noise.)
float hash21(vec2 p) {
	uvec2 u = uvec2(ivec2(p));
	uint h = u.x * 374761393u + u.y * 668265263u;
	h = (h ^ (h >> 13u)) * 1274126177u;
	return float((h ^ (h >> 16u)) & 65535u) / 65535.0;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

mat2 turned(float a) {
	return mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a)));
}

// A picture at a point of the window (-1..1), its three colours taken a little apart.
vec3 exposed(sampler2D picture, vec2 q, vec2 apart) {
	vec2 uv = q * 0.5 + 0.5;
	return vec3(texture(picture, uv + apart).r, texture(picture, uv).r, texture(picture, uv - apart).r);
}

// The Murklings' tracks: a smear of ink where they glide, a string of drops where they throw. x ink, y its wet edge.
vec2 track(vec2 q, float n) {
	q = turned(n * 2.1 + 0.4) * q;
	float along = q.x + TIME * 0.05, off = q.y - 0.42 * (n - 1.0) - 0.12 * sin(along * 4.0 + n * 2.6);
	float width = 0.045 + 0.02 * sin(along * 9.0 + n);
	if (throwers) {
		float cell = floor(along * 6.0);
		vec2 d = vec2((fract(along * 6.0) - 0.5) / 6.0, off + 0.05 * (hash21(vec2(cell, n)) - 0.5));
		off = length(d);
		width = mix(0.022, 0.055, hash21(vec2(cell, n + 7.0)));
	}
	float edge = abs(off) - width;
	return vec2(1.0 - smoothstep(-0.008, 0.008, edge), 1.0 - smoothstep(0.0, 0.012, abs(edge)));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r >= 1.0 || layer_hidden(SCREEN_UV, 0.1)) discard;
	vec2 out_way = p / max(r, 1e-3);
	// The water's own spiral over it (reef_water_motion's funnel_spiral), which bends what is seen through it; and all of
	// it wound toward the throat.
	float phase = 3.0 * atan(p.y, p.x + 1e-5) + 16.0 * r + 6.0 * TIME;
	float crest = 0.5 + 0.5 * cos(phase), swirl = smoothstep(0.08, 0.3, r) * (1.0 - smoothstep(0.75, 1.0, r));
	vec2 q = turned(0.8 * (1.0 - r) * (1.0 - r)) * p + (0.32 * out_way + 0.65 * vec2(-out_way.y, out_way.x)) * 0.035 * crest * crest * swirl;
	float rim = 1.0 - smoothstep(0.72, 1.0, r);

	vec4 light = light_map_at(v_world);
	float lit = max(smoothstep(0.02, 0.55, light.a), into * (0.72 - 0.25 * r));

	// The rock down there.
	float d = (texture(rock, q * 0.5 + 0.5).r - 0.5) * 32.0;
	float solid = finale ? 0.0 : smoothstep(-0.15, 0.15, d);
	float line = finale ? 0.0 : 1.0 - smoothstep(0.6, 1.8, abs(d) / max(fwidth(d), 1e-4));

	// Unlit: its outline and the biome's tint, faint, in the dark of a way down whose water turns.
	vec3 faint = mix(vec3(dot(tint, vec3(0.2126, 0.7152, 0.0722))), tint, 0.45);
	vec3 dim = faint * (0.010 + 0.012 * solid + 0.16 * line + 0.045 * crest * crest * swirl);
	float dim_cover = mix(0.80, 0.55, r) + 0.2 * line;

	// Lit.
	vec2 apart = out_way * (0.004 + 0.022 * r * r);
	vec3 ghost = exposed(shape, q, apart);
	vec3 col = faint * mix(0.05, 0.11, solid) * (0.6 + 1.2 * ghost) + tint * 0.26 * line;
	if (sides.x > 0.01) {
		col = mix(col, ghost * mix(vec3(1.0), tint, 0.55) * mix(0.75, 1.15, solid) + tint * 0.22 * line, sides.x * 0.9);
	}
	if (sides.y > 0.01) {
		vec3 there = faint * mix(0.20, 0.10, solid) * (0.5 + ghost) + tint * 0.12 * line;
		for (int i = 0; i < 3; i++) {
			vec2 t = track(q, float(i));
			there = mix(there, vec3(0.006, 0.006, 0.009), t.x * 0.9) + vec3(0.10) * t.y;
		}
		if (has_animal) {
			// Where it was, a moment apart, and where it is.
			for (int i = 0; i < 4; i++) {
				float a = TIME * 0.22 - 0.42 * float(3 - i);
				vec2 at = (turned(-a) * (q - 0.45 * vec2(cos(a), sin(a)))) / 0.42;
				float soft = 1.0 - smoothstep(0.55, 0.95, length(at));
				if (soft > 0.0) there += exposed(animal, turned(1.2) * at, i == 3 ? apart * 1.5 : vec2(0.0)) * soft * (i == 3 ? 0.9 : 0.10 + 0.08 * float(i));
			}
		}
		col = mix(col, there, sides.y * 0.95);
	}
	if (sides.z > 0.01) {
		// The more danger, the more of it is under ink, in threads from the rim; and the more cores glow in it.
		vec3 there = exposed(threat, q, apart * 1.6) * mix(vec3(0.75), tint, 0.25) + tint * 0.10 * line;
		float threads = noise(q * 3.2 + vec2(0.0, TIME * 0.10)) * 0.65 + noise(q * 8.0 - vec2(TIME * 0.07, 0.0)) * 0.35;
		float edge = threads - 1.05 + 0.60 * danger + 0.35 * r;
		there = mix(there, vec3(0.004, 0.004, 0.006), smoothstep(0.0, 0.06, edge));
		there += vec3(0.30) * (1.0 - smoothstep(0.0, 0.025, abs(edge)));
		int cores = int(1.0 + 7.0 * danger);
		for (int i = 0; i < cores; i++) {
			float n = float(i), a = n * 2.4 + 0.10 * TIME, away = 0.22 + 0.55 * fract(n * 0.618 + 0.2);
			float near = length(q - away * vec2(cos(a), sin(a)));
			float beat = 0.75 + 0.25 * sin(TIME * 2.2 + n * 1.7);
			there += CORE_RED * beat * (1.4 * (1.0 - smoothstep(0.012, 0.030, near)) + 0.30 * exp(-near * near * 160.0));
		}
		col = mix(col, there, sides.z * 0.95);
	}
	if (sides.w > 0.01 && has_rare) {
		vec3 seen = exposed(rare, q * 1.15, apart * 1.4);
		float glint = pow(max(0.0, sin(TIME * 1.1)), 24.0), band = exp(-pow((q.x + q.y) * 3.0 - 3.0 * sin(TIME * 0.55), 2.0));
		col = mix(col, seen * mix(vec3(1.0), HER_GOLD, 0.7) * (1.0 + 1.2 * band * seen) + HER_GOLD * glint * exp(-dot(q, q) * 30.0), sides.w * 0.9);
	}
	// Down a throat: the walls' shade, the spiral's crests over it.
	col *= mix(0.55, 1.0, smoothstep(0.0, 0.35, r)) * mix(1.0, 0.55 + 0.75 * crest, swirl * 0.7);

	vec3 paint = mix(dim, col, lit);
	float cover = mix(dim_cover, 0.94, lit) * rim * shown;
	// (The corruption drains it as it does the world.)
	COLOR = vec4(paper_actor_display(reef_drained(paint)) * cover, cover);
}
