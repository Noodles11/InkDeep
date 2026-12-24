#ifndef ROCK_TEXTURE_INC
#define ROCK_TEXTURE_INC

// (0.378.0) The rock's own surface, fixed to its sheet (at: metres on that sheet): rough and porous. A broad mottle, a
// fine grit over it, and small pores pitted into it (dark), each a value noise; 0 dark .. 1 light, about 0.5 on average.
// The paper passes darken and lighten the rock's flat colour by it (rock_texture_shade).
float rock_texture_hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}
float rock_texture_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(rock_texture_hash(i), rock_texture_hash(i + vec2(1.0, 0.0)), f.x),
		mix(rock_texture_hash(i + vec2(0.0, 1.0)), rock_texture_hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float rock_texture(vec2 at) {
	float mottle = 0.6 * rock_texture_noise(at * 0.7) + 0.4 * rock_texture_noise(at * 1.9 + 7.1);
	float grit = 0.55 * rock_texture_noise(at * 5.0 + 3.7) + 0.45 * rock_texture_noise(at * 11.0 + 11.3);
	// Pores: the low hollows of a finer noise, soft-edged pits 5-15 cm across, more of them where the mottle is dark.
	float pit = rock_texture_noise(at * 6.0 + 29.0) * 0.7 + rock_texture_noise(at * 14.0 + 5.0) * 0.3;
	float pore = 1.0 - smoothstep(0.16, 0.26 + 0.1 * (1.0 - mottle), pit);
	return clamp(0.5 + 0.7 * (mottle - 0.5) + 0.45 * (grit - 0.5) - 0.45 * pore, 0.0, 1.0);
}
// The rock's colour shaded by its texture: from 75% in a pore to 112% on a light grain; strength 0..1 (fogged sheets less).
vec3 rock_texture_shade(vec3 colour, float texture_value, float strength) {
	return colour * mix(1.0, mix(0.75, 1.12, texture_value), strength);
}

// (0.396.0) The rock's texture as a mask: big irregular blotches (about 7 m across, warped value noise), each sheet its
// own (sheet: any number, its seed), 0 dark .. 1 light. A dark blotch is see-through (rock_blotch_cover: down to
// 1 - ROCK_BLOTCH_CLEAR), a light one filled; the paper passes dither it (paper_dither) rather than shade by it.
float rock_blotch(vec2 at, float sheet) {
	// (0.430.0: the seed's offset wrapped small. Thousands of metres off, the hash lost its last digits and the noise broke
	// along straight lines.)
	vec2 p = at * 0.14 + mod(sheet * vec2(37.17, 91.73), 61.0);
	p += (vec2(rock_texture_noise(p * 0.7 + 3.1), rock_texture_noise(p * 0.7 + 17.9)) - 0.5) * 1.6;
	return smoothstep(0.32, 0.68, 0.65 * rock_texture_noise(p) + 0.35 * rock_texture_noise(p * 2.3 + 5.7));
}
const float ROCK_BLOTCH_CLEAR = 0.65;
float rock_blotch_cover(float blotch) { return 1.0 - ROCK_BLOTCH_CLEAR * (1.0 - clamp(blotch, 0.0, 1.0)); }
// (0.396.0) A 4 × 4 ordered dither's threshold at a pixel (0..1): a pixel is drawn where its cover exceeds it.
float paper_dither(vec2 frag) {
	const float order[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };
	ivec2 p = ivec2(mod(floor(frag), 4.0));
	return (order[p.x + p.y * 4] + 0.5) / 16.0;
}

#endif
