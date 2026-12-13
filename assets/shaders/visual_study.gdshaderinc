// Lantern Passage. The renderer uses height solely to choose a flat ink silhouette. Pigment and brush marks
// are fixed to the print in world space, including when the streamed reef changes its origin.

float paint_brush(vec2 p, vec2 tip, float width, float pigment) {
	float span = dot(tip, tip);
	float t = clamp(dot(p, tip) / span, 0.0, 1.0);
	vec2 bent = tip * t + vec2(-tip.y, tip.x) * (0.16 * sin(t * 3.14159));
	float body = width * (0.25 + 0.75 * sin(t * 3.14159));
	float edge = body * (0.74 + 0.50 * pigment);
	return (1.0 - smoothstep(edge * 0.60, edge + 0.025, length(p - bent))) * smoothstep(0.0, 0.10, t) * (1.0 - smoothstep(0.83, 1.0, t));
}

// A reef fan is a group of tapered bristle strokes. Seeded positions, scale and turn keep the clusters uneven.
vec2 paint_fan(vec2 p, float pigment) {
	vec2 tile = floor(p / 5.4);
	float seed = hash12(tile + 17.0);
	vec2 root = vec2(hash12(tile + 19.0), hash12(tile + 71.0));
	vec2 q = (fract(p / 5.4) - (0.26 + 0.48 * root)) * 5.4;
	if (seed < 0.43 || length(q) > 1.64) return vec2(0.0);
	float angle = hash12(tile + 43.0) * 6.2831853;
	vec2 u = vec2(cos(angle), sin(angle));
	q = vec2(dot(q, u), dot(q, vec2(-u.y, u.x))) / mix(0.62, 1.0, seed);
	float fan = 0.0, tips = 0.0;
	for (int i = -2; i <= 2; i++) {
		float blade = float(i);
		if (abs(i) == 2 && seed < 0.71) continue;
		float jitter = hash12(tile + vec2(blade * 7.9, 99.0));
		vec2 tip = vec2(blade * (0.31 + jitter * 0.12), -1.12 + abs(blade) * 0.15 - jitter * 0.24);
		float mark = paint_brush(q, tip, 0.12 + jitter * 0.105, pigment);
		fan = max(fan, mark);
		tips = max(tips, mark * smoothstep(0.43, 0.97, length(q)));
	}
	return vec2(fan, tips);
}

// Broken dabs of pigment sit on the stone in clusters of different sizes.
float pigment_dab(vec2 p) {
	vec2 cell = floor(p);
	float seed = hash12(cell);
	vec2 center = vec2(seed, hash12(cell + 13.7)) * 0.59 + 0.205;
	vec2 q = fract(p) - center;
	q.x += q.y * (seed - 0.5) * 0.68;
	float brush = length(q * vec2(1.0, 0.8 + 0.45 * seed));
	float radius = 0.045 + 0.24 * seed * seed;
	float fade = clamp(length(fwidth(p)) * 0.55, 0.035, 0.19);
	return (1.0 - smoothstep(radius - fade, radius + fade, brush)) * smoothstep(0.18, 0.9, seed);
}

float reef_dabs(vec3 w, vec3 blend, float scale) {
	return pigment_dab(w.zy * scale + 11.0) * blend.x
		+ pigment_dab(w.xz * scale) * blend.y + pigment_dab(w.xy * scale + 29.0) * blend.z;
}

// (0.144.0) The biome's one hue (ReefLook.Grade), its brightest channel 1.
global uniform vec3 reef_grade;
vec3 study_hue() { return reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3); }

// A colour graded to the biome's hue: its own lightness kept, its colour the hue's (by `amount`).
vec3 study_grade(vec3 c, float amount, vec3 hue) {
	const vec3 LUMA = vec3(0.2126, 0.7152, 0.0722);
	return mix(c, hue * dot(c, LUMA) / max(dot(hue, LUMA), 1e-3), amount);
}

// The water's colour: the biome's hue, sinking darker as the menace grows with each depth down.
vec3 study_sea(vec3 hue) {
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	return hue * mix(0.125, 0.04, smoothstep(0.0, 0.75, threat));
}

vec3 paint_reef(vec3 world, float height, vec3 normal, float raw_value, float hollow, float light, vec3 direction, vec3 rock_hue, vec3 water_hue) {
	vec3 w = world + vec3(world_origin.x, 0.0, world_origin.y);
	vec2 p = w.xz;
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	vec3 shadow = mix(vec3(0.012, 0.016, 0.026), vec3(0.015, 0.012, 0.025), threat);
	vec3 slate = mix(vec3(0.061, 0.070, 0.088), vec3(0.051, 0.046, 0.069), threat);
	vec3 ash = vec3(0.085, 0.092, 0.108);
	vec3 bone = vec3(0.212, 0.220, 0.229);
	vec3 verdigris = vec3(0.064, 0.085, 0.084);
	vec3 sea = study_sea(water_hue);

	// Broad wash, streaked dry brush, and sparse granules in the stone's own coordinates.
	vec3 weights = abs(normal);
	weights *= weights;
	vec2 warp = vec2(value_noise(p * 0.17 + 12.0), value_noise(p * 0.22 + 49.0)) - 0.5;
	// (Under her plane the stone's noise fades out, so what lies below reads by its own shape and moves as it does.)
	float calm = smoothstep(0.5, 3.0, -height);
	float wash = mix(value_noise((p + warp * 2.4) * 0.56 + 19.0), 0.5, calm);
	vec3 d = w + vec3(warp.x, value_noise(w.yz * 0.22) - 0.5, warp.y) * 1.44;
	float bedding = value_noise(d.zy * vec2(1.84, 3.1) + 7.0) * weights.x
		+ value_noise(d.xz * vec2(1.65, 2.48) + 9.0) * weights.y
		+ value_noise(d.xy * vec2(2.22, 2.9) + 31.0) * weights.z;
	bedding = mix(bedding, 0.5, calm);
	float chalk = 0.73 * wash + 0.27 * bedding;
	float broken = smoothstep(0.34, 0.68, chalk);
	float grit = reef_dabs(w + vec3(warp.x, bedding - 0.5, warp.y) * 0.7, weights, 4.3) * (1.0 - calm);
	float bank = smoothstep(0.28, 1.05, height + (wash - 0.5) * 0.48);
	float slope = max(dot(normal, vec3(-0.48, 0.83, 0.28)), 0.0);
	float streak = smoothstep(0.48, 0.75, bedding) * (0.32 + 0.68 * broken);
	float separation = smoothstep(3.0, 18.0, -height);

	// Side silhouettes read before their textures. The deepest crevices are the only dark paint that reaches black.
	vec3 ink = mix(shadow, slate, (0.16 + 0.33 * bank + 0.30 * slope) * (0.35 + 0.65 * broken));
	ink += ash * (0.064 * streak + 0.12 * grit) * (0.28 + 0.72 * slope);
	ink += mix(ash, slate, 0.65) * min(raw_value, 0.32) * (0.23 + 0.58 * broken);
	ink = mix(ink, shadow * (0.85 + 0.38 * wash), separation * 0.67);
	// The water over what lies under her plane: its colour (study_sea), the thicker the deeper.
	ink = mix(ink, sea * (0.8 + 0.4 * wash), smoothstep(0.3, 3.0, -height) * 0.35 + separation * 0.2);
	// What lies below reads by its shape: the next slice's tops (6.5 m down) lighter than its open water (8.5 m), its
	// sides lit along their slope.
	float deep_band = smoothstep(4.5, 6.0, -height);
	float below_top = smoothstep(-8.4, -6.6, height) * deep_band;
	ink = mix(ink, mix(slate, verdigris, 0.5) * 1.2, 0.5 * below_top + 0.35 * deep_band * (1.0 - normal.y));
	float cleft = max(hollow * separation, smoothstep(11.0, 26.0, -height) * (1.0 - smoothstep(0.21, 0.46, chalk)));
	ink = mix(ink, shadow * 0.10, cleft * 0.95);

	vec2 fan = bank > 0.35 ? paint_fan(p, bedding) * bank : vec2(0.0);
	ink = mix(ink, mix(shadow, verdigris * 0.42, fan.y), fan.x * 0.58);

	// The stone graded to the biome's one hue before her light falls on it (her light keeps its own colour).
	ink = study_grade(ink, 0.85, rock_hue);

	// Light reveals dry pigment on the ridges, with the pores contributing only diffuse relief.
	float incident = max(dot(normal, direction), 0.0);
	float reach = 1.0 - exp(-max(light, 0.0) * mix(1.75, 2.35, threat));
	float tint = smoothstep(0.48, 0.78, value_noise(p * 0.27 + 72.0));
	ink = mix(ink, vec3(0.62, 0.94, 0.91) * ink, tint * 0.34 * bank);
	vec3 mineral = mix(mix(ash, bone, 0.37 + 0.58 * broken), verdigris, tint * 0.22);
	float pores = 0.50 + 0.39 * broken + 0.20 * grit + 0.12 * streak;
	ink += mineral * her_show_light * reach * pores * (0.30 + 1.14 * incident);
	ink += ash * max(reef_awake(world) * 0.12, reef_wave_front(world) * 0.25) * broken;
	return min(ink * (1.0 - reef_dark * 0.23), vec3(0.43));
}

// The minimal reef (`--look=8`, ArtLook.Minimal): paint_reef without its stone's wash, streaks, grit or fans. All the
// rock one flat colour, a cool slate drained to ash as the menace grows, told apart only by its height: the deeper under
// her plane, the nearer the open deep's colour (deep), reached a band down (7 m), smoothly (no layers); her light on it
// as on the painted reef.
vec3 minimal_stone() {
	return mix(vec3(0.07, 0.085, 0.11), vec3(0.07, 0.068, 0.066), clamp(reef_menace * 1.2, 0.0, 1.0));
}

vec3 paint_minimal(vec3 world, float height, vec3 normal, float light, vec3 direction, vec3 deep) {
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	vec3 stone = minimal_stone();
	vec3 ink = mix(stone, deep, smoothstep(0.3, 7.0, -height));
	float incident = max(dot(normal, direction), 0.0);
	float reach = 1.0 - exp(-max(light, 0.0) * mix(1.75, 2.35, threat));
	ink += (stone * 2.0 + 0.06) * her_show_light * reach * (0.3 + 1.14 * incident);
	ink += stone * max(reef_awake(world) * 0.12, reef_wave_front(world) * 0.25);
	return min(ink * (1.0 - reef_dark * 0.23), vec3(0.43));
}
