vec3 clam_shell_paint(vec3 point, vec3 light_bone, vec3 dark_bone, vec3 ink, float ribs, float drained, float flash) {
	vec2 h = point.xz - vec2(-1.0, 0.0);
	float ang = atan(h.y, h.x);
	float reach = length(h) * 0.5;
	float rib = 0.5 + 0.5 * cos(ang * ribs * 2.0);
	float growth = 0.5 + 0.5 * sin(reach * 70.0 + sin(ang * 9.0) * 0.6);
	vec3 c = mix(dark_bone, light_bone, smoothstep(0.15, 0.85, rib));
	c *= 0.86 + 0.14 * growth;
	c = mix(c, light_bone * 1.08, smoothstep(0.84, 0.98, reach) * 0.6);
	float grey = dot(c, vec3(0.3, 0.59, 0.11));
	c = mix(c, vec3(grey * 0.8) * vec3(1.04, 1.0, 0.95), drained * 0.85);
	float groove = (1.0 - smoothstep(0.0, 0.35, rib)) * 0.8 + (1.0 - growth) * 0.25;
	c = mix(c, ink, clamp(groove * drained, 0.0, 0.85));
	return mix(c, vec3(1.0, 0.12, 0.1), 0.75 * clamp(flash, 0.0, 1.0));
}
