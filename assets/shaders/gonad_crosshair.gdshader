shader_type canvas_item;

uniform int petals = 4;
uniform float design_size = 32.0;
uniform float shot_load : hint_range(0.0, 1.0) = 1.0;
uniform float pulse : hint_range(0.0, 1.0) = 0.0;

float coverage(float distance, float width, float aa) {
	return 1.0 - smoothstep(width - aa, width + aa, distance);
}

void fragment() {
	vec2 p = (UV - 0.5) * design_size;
	// Evaluate the arcs at the current screen resolution, including during the pulse.
	float aa = 0.55 * max(length(dFdx(p)), length(dFdy(p)));
	float orbit = 8.5 + float(petals - 4) * 2.7;
	const vec3 orange = vec3(1.0, 0.58, 0.18);
	const vec3 edge = vec3(0.12, 0.05, 0.02);
	const float radius = 3.8;
	const vec2 tip = vec2(0.55, 0.8351647) * radius;
	vec4 paint = vec4(0.0);
	for (int k = 0; k < petals; k++) {
		float angle = -PI * 0.25 + float(k) * TAU / float(petals);
		vec2 radial = vec2(cos(angle), sin(angle));
		vec2 d = p - orbit * radial;
		vec2 local = vec2(dot(d, -radial), abs(dot(d, vec2(-radial.y, radial.x))));
		float r = length(local);
		float arc = local.x > 0.55 * r ? length(local - tip) : abs(r - radius);
		float inner = coverage(arc, 1.15, aa);
		float outer = coverage(arc, 2.25, aa);
		float lit = clamp(shot_load * float(petals) - float(k), 0.0, 1.0);
		float warmth = max(lit, pulse * 0.35);
		float alpha = max(0.84 * outer, inner) * mix(0.5, 1.0, warmth);
		vec3 petal = mix(edge, orange * mix(0.42, 1.0, warmth), inner);
		if (alpha > paint.a) paint = vec4(petal, alpha);
	}
	float dot_distance = length(p);
	float dot_inner = coverage(dot_distance, 1.3, aa);
	float dot_outer = coverage(dot_distance, 2.6, aa);
	float dot_alpha = max(0.9 * dot_outer, dot_inner);
	if (dot_alpha > paint.a) paint = vec4(mix(edge, orange, dot_inner), dot_alpha);
	COLOR = paint;
}
