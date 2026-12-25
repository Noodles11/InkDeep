// The icons engraved on a pearl (PearlIcon, in its order; docs/PEARLS.md, "Reading a pearl"): what kind of thing it does.
// pearl_engraving gives the distance from a point to the icon (below 0 inside it), on a face where the pearl's disc spans
// −1..1 and y is up; a shader cuts the pearl where that is below 0.

float eng_segment(vec2 p, vec2 a, vec2 b) {
	vec2 pa = p - a, ba = b - a;
	return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0));
}

// Up: a stat raised.
float eng_arrow(vec2 p) {
	float stem = eng_segment(p, vec2(0.0, -0.56), vec2(0.0, 0.5));
	float left = eng_segment(p, vec2(-0.36, 0.12), vec2(0.0, 0.54));
	float right = eng_segment(p, vec2(0.36, 0.12), vec2(0.0, 0.54));
	return min(stem, min(left, right)) - 0.1;
}

// Three dots in a chevron pointing up: a change to her shots.
float eng_chevron(vec2 p) {
	float d = length(p - vec2(0.0, 0.3));
	d = min(d, length(p - vec2(-0.42, -0.22)));
	d = min(d, length(p - vec2(0.42, -0.22)));
	return d - 0.2;
}

// A heater shield: defence.
float eng_shield(vec2 p) {
	float y = clamp(-p.y / 0.66, 0.0, 1.0);
	float w = 0.48 * sqrt(1.0 - y * y);
	return max(max(p.y - 0.54, abs(p.x) - w), -0.66 - p.y) * 0.8;
}

// A nautilus shell: a solid body stepping out at its opening, the one thin line of its coil left standing in it. Luck,
// shells and maps.
float eng_nautilus(vec2 p) {
	const float grow = 0.135;
	float r = length(p);
	float a = mod(atan(p.y, p.x) + 0.5, 6.2831853);
	float outer = 0.27 * exp(grow * a);
	float shell = r - outer;
	return max(shell, 0.03 - abs(r - outer * exp(-grow * 6.2831853)));
}

// A feather, leaning, its rachis left standing down the vane, a nick in its edge: mobility.
float eng_feather(vec2 p) {
	p = vec2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
	float y = clamp((p.y - 0.08) / 0.56, -1.0, 1.0);
	float w = 0.28 * sqrt(1.0 - y * y) * (1.0 + 0.2 * y);
	float vane = max(abs(p.x) - w, abs(p.y - 0.08) - 0.56);
	vane = max(vane, 0.03 - abs(p.x));
	vane = max(vane, 0.03 - eng_segment(p, vec2(0.06, 0.14), vec2(0.34, 0.32)));
	return min(vane, eng_segment(p, vec2(0.0, -0.72), vec2(0.0, -0.3)) - 0.045);
}

// A thin swirl, two turns: a status.
float eng_swirl(vec2 p) {
	const float pitch = 0.05;
	float r = length(p);
	float a = mod(atan(p.y, p.x), 6.2831853);
	float inner = pitch * a, outer = pitch * (a + 6.2831853);
	return min(abs(r - inner), abs(r - outer)) - 0.075;
}

// A five-armed star: an active pearl.
float eng_star(vec2 p) {
	const float r = 0.68, rf = 0.46;
	const vec2 k1 = vec2(0.809016994375, -0.587785252292);
	const vec2 k2 = vec2(-0.809016994375, -0.587785252292);
	p.x = abs(p.x);
	p -= 2.0 * max(dot(k1, p), 0.0) * k1;
	p -= 2.0 * max(dot(k2, p), 0.0) * k2;
	p.x = abs(p.x);
	p.y -= r;
	vec2 ba = rf * vec2(-k1.y, k1.x) - vec2(0.0, 1.0);
	float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
	return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
}

float shot_line(vec2 p, vec2 a, vec2 b) { return eng_segment(p, a, b) - 0.057; }
float shot_dot(vec2 p, vec2 at, float r) { return length(p - at) - r; }
float shot_ring(vec2 p, vec2 at, float r) { return abs(length(p - at) - r) - 0.052; }

float eng_shotgun(vec2 p) {
	float d = eng_segment(p, vec2(-0.61, -0.24), vec2(-0.61, 0.24)) - 0.085;
	d = min(d, shot_line(p, vec2(-0.56, 0.0), vec2(-0.33, 0.0)));
	d = min(d, shot_dot(p, vec2(-0.08, 0.0), 0.086));
	d = min(d, shot_dot(vec2(p.x, abs(p.y)), vec2(0.15, 0.23), 0.093));
	d = min(d, shot_dot(vec2(p.x, abs(p.y)), vec2(0.46, 0.39), 0.094));
	return min(d, shot_dot(p, vec2(0.55, 0.0), 0.094));
}

float eng_trishot(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y));
	float d = shot_line(side, vec2(-0.62, 0.0), vec2(0.49, 0.41));
	d = min(d, shot_dot(side, vec2(0.49, 0.41), 0.085));
	d = min(d, shot_line(p, vec2(-0.62, 0.0), vec2(0.62, 0.0)));
	return min(d, shot_dot(p, vec2(0.62, 0.0), 0.085));
}

float eng_helix(vec2 p) {
	return max(abs(p.x) - 0.65, abs(abs(p.y) - abs(0.28 * sin(4.5 * p.x))) - 0.058);
}

float eng_machinegun(vec2 p) {
	float d = shot_line(p, vec2(-0.64, -0.32), vec2(-0.08, -0.32));
	d = min(d, shot_line(p, vec2(-0.37, -0.11), vec2(0.26, -0.11)));
	d = min(d, shot_line(p, vec2(-0.12, 0.10), vec2(0.57, 0.10)));
	return min(d, shot_line(p, vec2(-0.39, 0.31), vec2(0.29, 0.31))) - 0.014;
}

float eng_rifle(vec2 p) {
	float d = shot_ring(p, vec2(-0.04, 0.0), 0.35);
	d = min(d, shot_line(p, vec2(-0.70, 0.0), vec2(0.68, 0.0)));
	return min(d, shot_line(vec2(p.x, abs(p.y)), vec2(0.45, 0.18), vec2(0.68, 0.0)));
}

float eng_ricochet(vec2 p) {
	float d = shot_line(p, vec2(-0.67, 0.46), vec2(0.65, 0.46));
	d = min(d, shot_line(p, vec2(-0.57, -0.31), vec2(-0.04, 0.30)));
	d = min(d, shot_line(p, vec2(-0.04, 0.30), vec2(0.51, -0.31)));
	d = min(d, shot_line(p, vec2(0.23, -0.28), vec2(0.51, -0.31)));
	return min(d, shot_line(p, vec2(0.49, -0.05), vec2(0.51, -0.31)));
}

float eng_piercing(vec2 p) {
	float d = min(shot_ring(p, vec2(-0.28, 0.0), 0.20), shot_ring(p, vec2(0.25, 0.0), 0.20));
	d = min(d, shot_line(p, vec2(-0.70, 0.0), vec2(0.71, 0.0)));
	return min(d, shot_line(vec2(p.x, abs(p.y)), vec2(0.54, 0.14), vec2(0.71, 0.0)));
}

float eng_heavy(vec2 p) {
	float d = shot_dot(p, vec2(-0.34, 0.0), 0.27);
	d = min(d, max(shot_ring(p, vec2(-0.24, 0.0), 0.53), 0.14 - p.x));
	return min(d, max(shot_ring(p, vec2(-0.14, 0.0), 0.77), 0.46 - p.x));
}

float eng_longshot(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y));
	float d = max(shot_ring(p, vec2(0.48, 0.0), 0.65), p.x - 0.05);
	d = min(d, max(shot_ring(p, vec2(-0.77, 0.0), 0.65), -0.34 - p.x));
	d = min(d, shot_line(side, vec2(-0.55, 0.34), vec2(-0.22, 0.34)));
	d = min(d, shot_line(p, vec2(-0.56, 0.0), vec2(0.54, 0.0)));
	d = min(d, shot_line(side, vec2(-0.05, 0.32), vec2(0.54, 0.0)));
	return min(d, shot_dot(p, vec2(0.54, 0.0), 0.09));
}

float eng_split(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y));
	float d = min(shot_line(p, vec2(-0.65, 0.0), vec2(-0.10, 0.0)), shot_ring(p, vec2(-0.02, 0.0), 0.13));
	d = min(d, shot_line(side, vec2(0.10, 0.05), vec2(0.55, 0.40)));
	return min(d, shot_dot(side, vec2(0.55, 0.40), 0.106));
}

float eng_concussion(vec2 p) {
	vec2 first = abs(p);
	float d = min(shot_line(first, vec2(0.29, 0.0), vec2(0.66, 0.0)),
		shot_line(first, vec2(0.0, 0.29), vec2(0.0, 0.66)));
	d = min(d, shot_line(first, vec2(0.205), vec2(0.368)));
	return min(d, length(p) - 0.14);
}

float eng_grenade(vec2 p) {
	float d = shot_ring(p, vec2(0.23, 0.14), 0.31) - 0.014;
	d = min(d, shot_line(p, vec2(0.31, -0.18), vec2(0.38, -0.41)));
	d = min(d, shot_line(p, vec2(0.38, -0.41), vec2(0.57, -0.46)));
	d = min(d, shot_dot(p, vec2(-0.25, 0.02), 0.087));
	d = min(d, shot_dot(p, vec2(-0.47, -0.11), 0.070));
	return min(d, shot_dot(p, vec2(-0.65, -0.27), 0.052));
}

// A whirl: three arms curving out from her as she turns (Maelstrom).
float eng_whirl(vec2 p) {
	float r = length(p);
	float turn = mod(atan(p.y, p.x) - 3.4 * r + 0.5236, 2.0943951) - 1.0471976;
	float arm = abs(turn) * r * 0.75 - mix(0.15, 0.05, smoothstep(0.1, 0.7, r));
	return min(max(arm, r - 0.72), r - 0.17);
}

// A cone of her light from `at` along `way`, this long, as wide as `spread` times its length.
float beam_cone(vec2 p, vec2 at, vec2 way, float len, float spread) {
	vec2 d = p - at;
	float along = dot(d, way), across = abs(d.x * way.y - d.y * way.x);
	return max(across - 0.035 - along * spread, max(-along, along - len));
}

// A lens standing upright at `at`: its half height.
float eng_glass(vec2 p, vec2 at, float tall) {
	vec2 d = abs(p - at);
	float bow = tall * tall / 0.24 - 0.06;
	return length(vec2(d.x + bow - 0.12, d.y)) - bow;
}

// The optics pearls. A lens and a long thin beam through it (Deep Lens).
float eng_deeplens(vec2 p) {
	float d = eng_glass(p, vec2(-0.36, 0.0), 0.42);
	return min(d, beam_cone(p, vec2(-0.16, 0.0), vec2(1.0, 0.0), 0.86, 0.09));
}

// Three beams from one point (Split Beam).
float eng_splitbeam(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y)), at = vec2(-0.5, 0.0);
	float d = beam_cone(p, at + vec2(0.18, 0.0), vec2(1.0, 0.0), 0.92, 0.12);
	d = min(d, beam_cone(side, at + vec2(0.12, 0.14), vec2(0.643, 0.766), 0.66, 0.12));
	return min(d, shot_dot(p, at, 0.1));
}

// A beam thrown back by a mirror (Mirror Light).
float eng_mirrorlight(vec2 p) {
	float d = eng_segment(p, vec2(0.5, -0.56), vec2(0.5, 0.56)) - 0.075;
	d = min(d, shot_line(p, vec2(-0.56, -0.42), vec2(0.33, 0.0)));
	return min(d, beam_cone(p, vec2(0.33, 0.03), vec2(-0.905, 0.426), 0.95, 0.13));
}

// Her body with a beam ahead and one astern (Stern Light).
float eng_sternlight(vec2 p) {
	float d = shot_dot(p, vec2(-0.05, 0.0), 0.15);
	d = min(d, beam_cone(p, vec2(0.17, 0.0), vec2(1.0, 0.0), 0.52, 0.42));
	return min(d, beam_cone(p, vec2(-0.27, 0.0), vec2(-1.0, 0.0), 0.42, 0.42));
}

// A beam through a wall, fainter beyond (Ghost Light).
float eng_ghostlight(vec2 p) {
	float d = eng_segment(p, vec2(0.0, -0.58), vec2(0.0, 0.58)) - 0.1;
	d = min(d, shot_line(p, vec2(-0.68, 0.0), vec2(-0.2, 0.0)));
	d = min(d, shot_dot(p, vec2(0.24, 0.0), 0.07));
	d = min(d, shot_dot(p, vec2(0.44, 0.0), 0.06));
	return min(d, shot_dot(p, vec2(0.62, 0.0), 0.05));
}

// A pool of light left behind, fading in rings (Afterglow).
float eng_afterglow(vec2 p) {
	vec2 at = vec2(0.16, 0.0);
	float d = shot_dot(p, at, 0.16);
	d = min(d, shot_ring(p, at, 0.31));
	d = min(d, max(shot_ring(p, at, 0.5), 0.22 - abs(p.y)));
	return min(d, shot_line(p, vec2(-0.7, 0.0), vec2(-0.48, 0.0)));
}

// A lens gathering light to a burning point (Burning Glass).
float eng_burningglass(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y));
	float d = eng_glass(p, vec2(-0.42, 0.0), 0.5);
	d = min(d, shot_line(side, vec2(-0.22, 0.34), vec2(0.28, 0.05)));
	d = min(d, shot_dot(p, vec2(0.36, 0.0), 0.12));
	d = min(d, shot_line(p, vec2(0.58, 0.0), vec2(0.7, 0.0)));
	return min(d, shot_line(side, vec2(0.5, 0.2), vec2(0.6, 0.32)));
}

// An ember: a flame with a hollow heart (Ember Glass).
float eng_emberglass(vec2 p) {
	float y = clamp((p.y + 0.66) / 1.2, 0.0, 1.0);
	float w = 0.44 * sqrt(max(0.0, 1.0 - pow(1.0 - y, 2.0))) * mix(0.35, 1.0, y) * sqrt(max(0.0, 1.0 - pow(y, 6.0)));
	float flame = max(abs(p.x) - w, abs(p.y + 0.06) - 0.6) * 0.8;
	return max(flame, 0.13 - length(vec2(p.x, (p.y - 0.24) * 0.75)));
}

// The biology pearls. A horseshoe magnet, its ends up, a speck between them (Lumen Magnet).
float eng_magnet(vec2 p) {
	vec2 side = vec2(abs(p.x), p.y);
	float bow = max(abs(length(p - vec2(0.0, 0.1)) - 0.38) - 0.11, 0.1 - p.y);
	float leg = max(abs(side.x - 0.38) - 0.11, max(-0.42 - p.y, p.y - 0.1));
	leg = max(leg, 0.03 - abs(p.y + 0.2));
	return min(min(bow, leg), shot_dot(p, vec2(0.0, -0.38), 0.09));
}

// Her body with the water streaming off it (Slipstream).
float eng_slipstream(vec2 p) {
	vec2 side = vec2(p.x, abs(p.y));
	float d = shot_dot(p, vec2(0.4, 0.0), 0.2);
	d = min(d, shot_line(p, vec2(-0.68, 0.0), vec2(0.06, 0.0)));
	return min(d, max(shot_ring(vec2(p.x * 0.55, side.y), vec2(0.1, 0.0), 0.36), side.x - 0.36));
}

// A mending ring round her heart (Regrowth).
float eng_regrowth(vec2 p) {
	float gap = max(-p.y - p.x * 0.3, 0.0) * step(0.0, p.x);
	float d = max(shot_ring(p, vec2(0.0), 0.5) - 0.02, min(gap * 4.0, 1.0) * (0.24 - abs(p.x - 0.24)));
	d = min(d, shot_line(p, vec2(0.52, -0.34), vec2(0.5, -0.08)));
	d = min(d, shot_line(p, vec2(0.52, -0.08), vec2(0.27, -0.12)));
	return min(d, shot_dot(p, vec2(0.0), 0.17));
}

// A slow heartbeat (Slow Pulse).
float eng_slowpulse(vec2 p) {
	float d = shot_line(p, vec2(-0.7, 0.08), vec2(-0.28, 0.08));
	d = min(d, shot_line(p, vec2(-0.28, 0.08), vec2(-0.1, -0.42)));
	d = min(d, shot_line(p, vec2(-0.1, -0.42), vec2(0.12, 0.42)));
	d = min(d, shot_line(p, vec2(0.12, 0.42), vec2(0.27, 0.08)));
	return min(d, shot_line(p, vec2(0.27, 0.08), vec2(0.7, 0.08))) - 0.012;
}

// Two thick domes, one in the other (Thick Mesoglea).
float eng_mesoglea(vec2 p) {
	vec2 at = vec2(0.0, 0.3);
	float r = length(p - at);
	float d = min(abs(r - 0.62) - 0.1, abs(r - 0.32) - 0.09);
	return max(d, p.y - 0.3);
}

// Her, and the double she leaves (Cast-Off Light).
float eng_castoff(vec2 p) {
	float d = shot_dot(p, vec2(0.3, 0.12), 0.27);
	return min(d, max(shot_ring(p, vec2(-0.24, -0.14), 0.33), 0.35 - length(p - vec2(0.3, 0.12))));
}

// The active pearls. The sun half over the sea's edge (Daybreak).
float eng_daybreak(vec2 p) {
	vec2 at = vec2(0.0, 0.28);
	float d = max(length(p - at) - 0.28, p.y - 0.28);
	d = min(d, shot_line(p, vec2(-0.64, 0.44), vec2(0.64, 0.44)));
	vec2 side = vec2(abs(p.x), p.y);
	d = min(d, shot_line(p, vec2(0.0, -0.16), vec2(0.0, -0.44)));
	d = min(d, shot_line(side, at + vec2(0.31, -0.31), at + vec2(0.5, -0.5)));
	return min(d, shot_line(side, at + vec2(0.44, -0.06), at + vec2(0.66, -0.09)));
}

// A ping going out (Sounding).
float eng_sounding(vec2 p) {
	vec2 at = vec2(-0.46, 0.0);
	float d = shot_dot(p, at, 0.13), r = length(p - at), way = abs(p.y) - (p.x - at.x) * 0.95;
	return min(d, max(min(abs(r - 0.36), min(abs(r - 0.66), abs(r - 0.96))) - 0.058, way));
}

// Light through a prism, three ways out (Prism Pearl).
float eng_prism(vec2 p) {
	vec2 side = vec2(abs(p.x + 0.06), p.y);
	float tri = max(max(side.x * 0.866 - (p.y + 0.46) * 0.5, p.y - 0.34), -0.46 - p.y);
	float d = abs(tri + 0.05) - 0.055;
	d = min(d, shot_line(p, vec2(-0.72, 0.16), vec2(-0.42, 0.04)));
	d = min(d, shot_line(p, vec2(0.33, -0.08), vec2(0.7, -0.2)));
	d = min(d, shot_line(p, vec2(0.38, 0.04), vec2(0.72, 0.05)));
	return min(d, shot_line(p, vec2(0.43, 0.17), vec2(0.7, 0.29)));
}

float pearl_engraving(vec2 q, int icon) {
	if (icon == 0) return eng_arrow(q);
	if (icon == 1) return eng_chevron(q);
	if (icon == 2) return eng_shield(q);
	if (icon == 3) return eng_nautilus(q);
	if (icon == 4) return eng_feather(q);
	if (icon == 5) return eng_swirl(q);
	vec2 p = vec2(q.x, -q.y);
	if (icon == 7) return eng_shotgun(p);
	if (icon == 8) return eng_trishot(p);
	if (icon == 9) return eng_helix(p);
	if (icon == 10) return eng_machinegun(p);
	if (icon == 11) return eng_rifle(p);
	if (icon == 12) return eng_ricochet(p);
	if (icon == 13) return eng_piercing(p);
	if (icon == 14) return eng_heavy(p);
	if (icon == 15) return eng_longshot(p);
	if (icon == 16) return eng_split(p);
	if (icon == 17) return eng_concussion(p);
	if (icon == 18) return eng_grenade(p);
	if (icon == 19) return eng_whirl(p);
	if (icon == 20) return eng_deeplens(p);
	if (icon == 21) return eng_splitbeam(p);
	if (icon == 22) return eng_mirrorlight(p);
	if (icon == 23) return eng_sternlight(p);
	if (icon == 24) return eng_ghostlight(p);
	if (icon == 25) return eng_afterglow(p);
	if (icon == 26) return eng_burningglass(p);
	if (icon == 27) return eng_emberglass(p);
	if (icon == 28) return eng_magnet(p);
	if (icon == 29) return eng_slipstream(p);
	if (icon == 30) return eng_regrowth(p);
	if (icon == 31) return eng_slowpulse(p);
	if (icon == 32) return eng_mesoglea(p);
	if (icon == 33) return eng_castoff(p);
	if (icon == 34) return eng_daybreak(p);
	if (icon == 35) return eng_sounding(p);
	if (icon == 36) return eng_prism(p);
	return eng_star(q);
}
