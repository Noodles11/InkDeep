// The rounded HUD track, lumen fill, and diagonal hatching over the active pearl's cost.
shader_type canvas_item;

uniform vec2 gauge_size = vec2(100.0, 18.0);
uniform float fill = 1.0;
uniform float incorporated = 1.0;
uniform float gain_pulse = 0.0;
uniform vec2 cost_span = vec2(0.0);
uniform bool cost_on_fill = true;

float rounded_box(vec2 point, vec2 half_size, float radius) {
	vec2 d = abs(point) - half_size + radius;
	return length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
}

void fragment() {
	const float rim = 2.0;
	const float radius = 6.0;
	vec2 pixel = UV * gauge_size;
	vec2 half_size = gauge_size * 0.5;
	vec2 point = pixel - half_size;
	vec2 size = gauge_size - 2.0 * rim;
	float aa = max(fwidth(pixel.x) * 0.5, 0.01);
	float inside = 1.0 - smoothstep(-aa, aa, rounded_box(point, size * 0.5, radius));
	float outside = 1.0 - smoothstep(-aa, aa, rounded_box(point, half_size, radius + rim));

	float width = fill * size.x;
	float filled = 0.0;
	if (width > 0.0) {
		vec2 fill_point = pixel - vec2(rim + width * 0.5, half_size.y);
		filled = 1.0 - smoothstep(-aa, aa, rounded_box(fill_point, vec2(width, size.y) * 0.5, min(radius, width * 0.5)));
	}
	float boundary = rim + incorporated * size.x;
	float remainder = incorporated < fill ? smoothstep(-aa, aa, pixel.x - boundary) : 0.0;
	vec3 purple = mix(vec3(0.65, 0.32, 0.96), vec3(0.82, 0.56, 1.0), gain_pulse);
	vec3 light = mix(vec3(1.0), purple, remainder);
	float edge_highlight = 1.0 - smoothstep(-aa, aa, pixel.y - rim - size.y * 0.3);
	light = mix(light, vec3(1.0), 0.18 * edge_highlight);
	vec3 paint = mix(vec3(0.05, 0.05, 0.08), light, filled);

	if (cost_span.y > cost_span.x) {
		vec2 limits = vec2(rim) + cost_span * size.x;
		float span = smoothstep(-aa, aa, pixel.x - limits.x) * (1.0 - smoothstep(-aa, aa, pixel.x - limits.y));
		float diagonal = pixel.x + pixel.y;
		float stripe_aa = fwidth(diagonal) * 0.5;
		float stripe = abs(mod(diagonal + 4.0, 8.0) - 4.0);
		float hatch = 1.0 - smoothstep(1.35 - stripe_aa, 1.35 + stripe_aa, stripe);
		vec3 warning = mix(vec3(1.0, 0.25, 0.2), vec3(0.32, 0.04, 0.05), filled);
		vec3 hatch_colour = cost_on_fill ? vec3(0.08, 0.06, 0.12) : warning;
		float opacity = cost_on_fill ? 0.8 * filled : 0.9;
		paint = mix(paint, hatch_colour, span * hatch * opacity);
	}

	float alpha = inside + 0.6 * outside * (1.0 - inside);
	COLOR *= vec4(paint * inside / max(alpha, 0.0001), alpha);
}
