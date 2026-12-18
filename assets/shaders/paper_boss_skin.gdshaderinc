float boss_skin_hash(vec3 p) {
	return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453);
}

float boss_skin_noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	vec3 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(boss_skin_hash(i), boss_skin_hash(i + vec3(1, 0, 0)), u.x), mix(boss_skin_hash(i + vec3(0, 1, 0)), boss_skin_hash(i + vec3(1, 1, 0)), u.x), u.y),
		mix(mix(boss_skin_hash(i + vec3(0, 0, 1)), boss_skin_hash(i + vec3(1, 0, 1)), u.x), mix(boss_skin_hash(i + vec3(0, 1, 1)), boss_skin_hash(i + vec3(1, 1, 1)), u.x), u.y), u.z);
}

void boss_skin(vec3 marks, vec3 world, vec3 normal, vec3 view, vec4 body, vec4 accent,
	vec4 ink, vec4 rim, float wetness, out vec3 colour, out vec3 emission, out vec2 finish) {
	float stain = marks.r;
	float groove = marks.b;
	vec3 c = mix(body.rgb, accent.rgb, clamp(marks.g, 0.0, 1.0));
	c *= 1.0 - 0.3 * groove;
	float grey = dot(c, vec3(0.3, 0.59, 0.11));
	c = mix(c, vec3(grey * 0.72) * vec3(1.03, 1.0, 0.96), body.a * 0.85);
	float n = boss_skin_noise(world * 2.3) * 0.65 + boss_skin_noise(world * 6.1) * 0.35;
	float reach = stain + rim.a * 0.25 + groove * 0.12 * stain;
	float inked = smoothstep(0.32, 0.62, reach + (n - 0.5) * 0.35) * body.a;
	c = mix(c, ink.rgb, inked);
	float fres = pow(1.0 - clamp(dot(normal, view), 0.0, 1.0), 3.0);
	vec3 hit_colour = vec3(1.0, 0.12, 0.1);
	colour = mix(c, hit_colour, 0.75 * clamp(ink.a, 0.0, 1.0));
	finish = vec2(mix(mix(0.85, 0.35, wetness), 0.12, inked), mix(0.3 + 0.4 * wetness, 0.85, inked));
	emission = rim.rgb * fres * inked * 0.45 + hit_colour * ink.a * 0.5;
}
