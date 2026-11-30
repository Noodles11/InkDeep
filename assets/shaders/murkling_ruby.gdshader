// An unlit black sphere with a ruby core. It is composited over the water lighting.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform float wake = 0.0;

void fragment() {
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	float off = sqrt(max(1.0 - facing * facing, 0.0));
	float radius = mix(0.105, 0.243, wake);
	float heart = exp(-pow(off / radius, 2.0) * 2.0);
	float spill = exp(-pow(off / (radius * 1.65), 2.0) * 2.2);
	vec3 ruby = vec3(0.91, 0.017, 0.104);
	vec3 center = mix(ruby, vec3(1.0, 0.29, 0.31), wake * 0.77);
	ALBEDO = center * heart * mix(0.15, 2.55, wake) + ruby * spill * mix(0.03, 0.20, wake);
	ALPHA = 1.0;
}
