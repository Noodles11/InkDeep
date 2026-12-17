// Topographic chart of a reef sector, grayscale: contour lines from the heightfield (sampled with a cubic B-spline, so
// the 1 m grid reads as smooth terrain) above and below the swim level alike. The swim level (0, the coastline of
// everything that blocks) is bold, a thin contour every `interval` metres, an index contour every 5 of them. Land is
// white paper with soft hill shading; water is a light grey that darkens with depth.
//
// The minimap and the Tab map (edges_only) are a hand-inked cave chart instead (docs/archive/CAVEGEN.md): the water in the
// depth's own colour, the rock in its stone tone, a soft shadow along the walls, a wavering fineliner outline, and
// bundles of hatching in a band along the walls with the odd pebble past it. The heights texture carries the height
// (r), the distance into the rock from the water (g) and into the water from the rock (b), in metres.
shader_type canvas_item;
#include "res://assets/shaders/paper_tooth.gdshaderinc"
global uniform int reef_art;
varying vec2 chart_position;
void vertex() {
	chart_position = VERTEX;
}

uniform sampler2D heights : filter_nearest;
uniform vec2 view_origin = vec2(0.0);   // metres at the top-left corner
uniform vec2 view_size = vec2(150.0);   // metres across the rect
uniform float samples = 151.0;
uniform float shore = 0.0;
uniform float interval = 2.0;
// The minimap and the Tab map: the hand-inked cave chart (see the top), under fog of war.
uniform bool edges_only = false;
uniform vec3 water_col : source_color = vec3(0.5, 0.86, 0.82);
uniform vec3 deep_col : source_color = vec3(0.09, 0.44, 0.48);
uniform vec3 rock_col : source_color = vec3(0.58, 0.6, 0.55);
uniform float ppm = 4.0;                // screen pixels per metre
uniform float line_px = 2.4;            // the fineliner's width
uniform float band_px = 14.0;           // the hatching band's depth into the rock
uniform bool hatching = true;
uniform bool use_fog = false;
// The Tab map cut out of its square: the level's own outline — its water and the rock just round it, seen or not (the
// unseen under fog as ever) — its edges fading softly into a dimming of the game behind (`backdrop` its darkness);
// the solid rock past it is gone.
uniform bool cutout = false;
uniform float rock_keep = 2.5;
uniform float rock_fade = 3.0;
uniform float backdrop = 0.72;
uniform sampler2D fog : filter_linear;
// The minimap: what is not yet seen is filled as the reef's rock (rock_col), not dark fog.
uniform bool fog_rock = false;
// (0.303.0) The minimap: what is not yet seen is left clear (the game shows through), not filled.
uniform bool fog_clear = false;
// (0.326.0) Both maps: only the rock's outline and hatching, in line_col, nothing filled (fog_clear). (0.328.0) The
// Tab map darkens by level_dark what she has not seen of the level: its swimmable water and level_pad cells round it
// (level_reach: cells to the nearest water, ×16, its first texel's centre at level_lo in sample cells); the minimap
// brightens by seen_light what she has seen.
uniform bool lines_only = false;
uniform vec3 line_col : source_color = vec3(1.0, 0.85, 0.5);
uniform sampler2D level_reach : filter_linear;
uniform vec2 level_lo = vec2(0.0);
uniform vec2 level_dims = vec2(0.0);
uniform float level_pad = 4.0;
uniform float level_dark = 0.0;
uniform float seen_light = 0.0;
// (0.329.0) A thin line round the level's outline (its alpha its strength; none at 0).
uniform vec4 level_rim : source_color = vec4(0.0);
const vec3 FOG = vec3(0.16, 0.19, 0.21);

const vec3 LAND = vec3(0.985, 0.983, 0.975);
const vec3 SHALLOW = vec3(0.9, 0.9, 0.895);
const vec3 DEEP = vec3(0.74, 0.74, 0.74);
const vec3 OUTSIDE = vec3(0.55, 0.55, 0.55);
const vec3 MINOR = vec3(0.42, 0.42, 0.42);
const vec3 INDEX = vec3(0.24, 0.24, 0.24);
const vec3 SHORE = vec3(0.12, 0.12, 0.12);
const vec3 LINE = vec3(0.11, 0.1, 0.1);

vec4 bspline(float t) {
	float t2 = t * t, t3 = t2 * t, u = 1.0 - t;
	return vec4(u * u * u, 3.0 * t3 - 6.0 * t2 + 4.0, -3.0 * t3 + 3.0 * t2 + 3.0 * t + 1.0, t3) / 6.0;
}

vec3 field_at(vec2 p) {
	vec2 i = floor(p);
	vec2 f = p - i;
	vec4 wx = bspline(f.x), wy = bspline(f.y);
	ivec2 hi = ivec2(int(samples) - 1);
	vec3 s = vec3(0.0);
	for (int y = 0; y < 4; y++) {
		vec3 row = vec3(0.0);
		for (int x = 0; x < 4; x++)
			row += texelFetch(heights, clamp(ivec2(i) + ivec2(x - 1, y - 1), ivec2(0), hi), 0).rgb * wx[x];
		s += row * wy[y];
	}
	return s;
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p), f = p - i;
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i), b = hash21(i + vec2(1.0, 0.0)), c = hash21(i + vec2(0.0, 1.0)), d = hash21(i + vec2(1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// Ink in the rock band along the walls: bundles of short parallel strokes, each bundle (a cell ~10 px across) at its
// own angle, a few cells left bare; past the band the odd pebble. `d_px`: pixels into the rock from the water.
float hatch_ink(vec2 w, float d_px) {
	float mpp = 1.0 / ppm;
	float band = band_px * (1.0 + 0.28 * sin(w.x * 0.21 + w.y * 0.13) + 0.18 * sin(w.y * 0.37 - w.x * 0.11));
	if (d_px > band + 12.0) return 0.0;
	if (d_px > band + 1.5) {
		// Pebbles: small rings, sparse.
		vec2 g = w / (7.0 * mpp), id = floor(g);
		if (hash21(id + 5.3) > 0.12) return 0.0;
		vec2 c = (id + 0.3 + 0.4 * vec2(hash21(id + 1.7), hash21(id + 8.2))) * 7.0 * mpp;
		float r = (1.1 + 0.9 * hash21(id + 2.9));
		float at = length(w - c) * ppm;
		return 1.0 - smoothstep(0.35, 0.9, abs(at - r));
	}
	float cell = 10.0 * mpp;
	vec2 g = w / cell, gi = floor(g);
	float best = 1e9;
	vec2 seed = vec2(0.0), id = vec2(0.0);
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		vec2 n = gi + vec2(float(x), float(y));
		vec2 s = n + 0.15 + 0.7 * vec2(hash21(n), hash21(n + 17.1));
		float d = length(g - s);
		if (d < best) { best = d; seed = s; id = n; }
	}
	if (hash21(id + 9.1) < 0.1) return 0.0;
	float ang = hash21(id + 3.7) * 3.14159;
	vec2 dir = vec2(cos(ang), sin(ang));
	float spacing = 2.9 * mpp;
	float u = dot(w - seed * cell, dir) / spacing;
	float off_px = abs(fract(u) - 0.5) * 2.9;
	float stroke = 1.0 - smoothstep(0.3, 0.85, off_px);
	// Each bundle stops at its own depth, so the band's inner edge is ragged.
	float reach = band * (0.7 + 0.3 * hash21(id + 1.3));
	return stroke * (1.0 - smoothstep(reach - 1.0, reach + 0.5, d_px));
}

float height_at(vec2 p) {
	return field_at(p).x;
}

// Coverage of an iso line where f crosses an integer, `px` pixels wide, antialiased. Flat ground (a pinned floor or a
// clamped plateau) has no contour.
float iso(float f, float px) {
	float aa = fwidth(f);
	if (aa < 1e-5) return 0.0;
	float d = abs(fract(f - 0.5) - 0.5) / aa;
	return 1.0 - smoothstep(px * 0.5 - 0.5, px * 0.5 + 0.5, d);
}

// (0.304.0) How much of this point she has seen, smoothed: the fog grid read in a tent of taps 1.5 cells wide and its
// middle tightened, so the edge of what she has seen is a soft curve, not the grid's steps. (0.325.0) Wider: taps
// 1.5 cells apart (a tent about 6 cells across) and barely tightened, a long smooth fade into the clear.
float seen_at(vec2 w) {
	float sum = 0.0;
	for (int y = -2; y <= 2; y++)
	for (int x = -2; x <= 2; x++) {
		float weight = (3.0 - abs(float(x))) * (3.0 - abs(float(y)));
		sum += weight * texture(fog, (w + vec2(float(x), float(y)) * 1.5 + 0.5) / samples).r;
	}
	return smoothstep(0.05, 0.95, sum / 81.0);
}

float level_cells(vec2 w) {
	vec2 t = w - level_lo;
	if (level_dims.x <= 0.0 || t.x < -0.5 || t.y < -0.5 || t.x > level_dims.x - 0.5 || t.y > level_dims.y - 0.5) return 99.0;
	return texture(level_reach, (t + 0.5) / level_dims).r * 255.0 / 16.0;
}

float level_in(vec2 w) {
	float cells = level_cells(w);
	return 1.0 - smoothstep(level_pad - 0.8, level_pad + 0.8, cells);
}

// The level's rim: a line about 1.5 px wide where its outline runs.
vec4 with_rim(vec4 base, vec2 w) {
	if (level_rim.a <= 0.0) return base;
	float d = abs(level_cells(w) - level_pad) * ppm;
	float rim = level_rim.a * (1.0 - smoothstep(0.6, 2.0, d));
	float alpha = rim + base.a * (1.0 - rim);
	return vec4((level_rim.rgb * rim + base.rgb * base.a * (1.0 - rim)) / max(alpha, 1e-4), alpha);
}

void fragment() {
	vec2 w = view_origin + UV * view_size;
	float in_level = level_in(w);
	if (lines_only && (w.x < 0.0 || w.y < 0.0 || w.x > samples - 1.0 || w.y > samples - 1.0)) {
		COLOR = with_rim(vec4(0.0, 0.0, 0.0, level_dark * in_level), w);
	} else if (w.x < 0.0 || w.y < 0.0 || w.x > samples - 1.0 || w.y > samples - 1.0) {
		COLOR = cutout ? vec4(0.0, 0.0, 0.0, backdrop) : use_fog && fog_clear ? vec4(0.0) : vec4(use_fog ? (fog_rock ? rock_col : FOG) : OUTSIDE, 1.0);
	} else {
		vec3 fld = field_at(w);
		float h = fld.x;
		vec3 col;
		vec4 lined = vec4(0.0);
		if (edges_only) {
			float aa = max(fwidth(h), 1e-4);
			float rock = smoothstep(-aa, aa, h - shore);
			// The water in the depth's colour, deepening into the shaft, with a soft shadow along the walls.
			vec3 water = mix(water_col, deep_col, clamp((shore - 1.6 - h) / 6.0, 0.0, 1.0));
			water *= 1.0 - 0.3 * (1.0 - smoothstep(0.0, 7.0, fld.z * ppm));
			col = mix(water, rock_col, rock);
			float hatch_line = hatching ? 0.85 * rock * hatch_ink(w, fld.y * ppm) : 0.0;
			col = mix(col, LINE, hatch_line);
			// The fineliner: a wavering bold line, and a finer second pass beside it.
			float wob = vnoise(w * 0.45);
			float bold = iso((h - shore) / 100.0, line_px * (0.75 + 0.5 * wob));
			float fine = 0.8 * iso((h - shore - 0.35 * (vnoise(w * 0.9 + 7.0) - 0.5)) / 100.0, line_px * 0.4);
			col = mix(col, LINE, bold);
			col = mix(col, LINE, fine);
			if (lines_only) {
				float seen = seen_at(w);
				float ink = max(max(hatch_line, bold), fine) * seen;
				float light = seen_light * seen;
				float dark = level_dark * in_level * (1.0 - seen);
				float ground = light + dark * (1.0 - light);
				float alpha = ink + ground * (1.0 - ink);
				lined = vec4((line_col * ink + vec3(light) * (1.0 - ink)) / max(alpha, 1e-4), alpha);
			}
		} else {
			col = h > shore ? LAND : mix(SHALLOW, DEEP, clamp((shore - h) / 20.0, 0.0, 1.0));
			// Soft hill shading, lit from the north-west, on land and sea floor alike.
			vec2 metres_per_px = view_size / (vec2(1.0) / vec2(dFdx(UV.x), dFdy(UV.y)));
			vec3 nrm = normalize(vec3(-dFdx(h) / metres_per_px.x, -dFdy(h) / metres_per_px.y, 2.5));
			float lit = dot(nrm, normalize(vec3(-1.0, -1.0, 1.6)));
			col *= mix(0.86, 1.03, clamp(lit, 0.0, 1.0));
			float minor = iso((h - shore) / interval, 1.0);
			float index = iso((h - shore) / (interval * 5.0), 1.7);
			float edge = iso((h - shore) / 100.0, 2.2);
			col = mix(col, MINOR, minor * (h < shore ? 0.55 : 0.75));
			col = mix(col, INDEX, index);
			col = mix(col, SHORE, edge);
		}
		float seen = use_fog ? (fog_clear ? seen_at(w) : smoothstep(0.0, 1.0, texture(fog, (w + 0.5) / samples).r)) : 1.0;
		if (use_fog && !fog_clear) col = mix(fog_rock ? rock_col : FOG, col, seen);
		if (lines_only && edges_only) COLOR = with_rim(lined, w);
		else if (cutout) {
			// Water, or rock near it: drawn; its edges soft, a little ragged, as a chart torn from its sheet.
			float keep = rock_keep + rock_fade * (0.35 * vnoise(w * 0.3) - 0.1);
			float near = 1.0 - smoothstep(keep, keep + rock_fade, fld.y);
			COLOR = mix(vec4(0.0, 0.0, 0.0, backdrop), vec4(col, 1.0), near);
		} else COLOR = vec4(col, fog_clear ? seen : 1.0);
	}
	if (reef_art == 8) COLOR.rgb *= 0.94 + 0.12 * paper_tooth(chart_position * 0.055);
}
