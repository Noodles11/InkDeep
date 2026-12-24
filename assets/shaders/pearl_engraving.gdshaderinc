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
	return eng_star(q);
}
