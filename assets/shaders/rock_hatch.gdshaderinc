#ifndef ROCK_HATCH_INC
#define ROCK_HATCH_INC

// (0.366.0) The minimap's hatching (topo_map.gdshader hatch_ink, without its pebbles) along a rock's outline in play: a
// band of bundles of short parallel strokes just inside the rock, each bundle (a cell ~10 px across) at its own angle, a
// few left bare, each stopping at its own depth so the band's inner edge is ragged. Fixed to the rock (`w`, in any unit
// of the rock's own, `ppu` pixels to one), sized in pixels; `d_px`: pixels into the rock from its edge. 0-1 ink.
const float ROCK_HATCH_BAND = 12.0;

float rock_hatch_hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float rock_hatch(vec2 w, float ppu, float d_px) {
	if (d_px <= 0.5 || d_px > ROCK_HATCH_BAND * 1.5) return 0.0;
	float mpp = 1.0 / max(ppu, 1e-4);
	vec2 m = w * ppu / 3.0; // (its wobble as wide in pixels as on the minimap, ~3 px to the metre)
	float band = ROCK_HATCH_BAND * (1.0 + 0.28 * sin(m.x * 0.21 + m.y * 0.13) + 0.18 * sin(m.y * 0.37 - m.x * 0.11));
	float cell = 10.0 * mpp;
	vec2 g = w / cell, gi = floor(g);
	float best = 1e9;
	vec2 seed = vec2(0.0), id = vec2(0.0);
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		vec2 n = gi + vec2(float(x), float(y));
		vec2 s = n + 0.15 + 0.7 * vec2(rock_hatch_hash(n), rock_hatch_hash(n + 17.1));
		float d = length(g - s);
		if (d < best) { best = d; seed = s; id = n; }
	}
	if (rock_hatch_hash(id + 9.1) < 0.1) return 0.0;
	float ang = rock_hatch_hash(id + 3.7) * 3.14159;
	vec2 dir = vec2(cos(ang), sin(ang));
	float u = dot(w - seed * cell, dir) / (2.9 * mpp);
	float stroke = 1.0 - smoothstep(0.3, 0.85, abs(fract(u) - 0.5) * 2.9);
	float reach = band * (0.7 + 0.3 * rock_hatch_hash(id + 1.3));
	return stroke * (1.0 - smoothstep(reach - 1.0, reach + 0.5, d_px));
}

#endif
