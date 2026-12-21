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

#endif
