// The lumen fill and diagonal hatching over the active pearl's cost. The fill is centred (0.193.0): it grows and shrinks
// from the middle out, the cost hatched in the middle. (0.204.0) The whole bar is her next size step; (0.258.0) its track
// a faint shade, her lumens white, the half lumen she cannot bank (her own) gold in the middle, and all of it red once
// she is below that half lumen.
shader_type canvas_item;

uniform vec2 gauge_size = vec2(100.0, 18.0);
uniform float fill = 1.0;
uniform float gain_pulse = 0.0;
uniform vec2 cost_span = vec2(0.0);
uniform bool cost_on_fill = true;
// The half lumen's share of the bar, her gold, and whether she is below it.
uniform float floor_share = 0.5;
uniform vec3 gold = vec3(1.0, 0.78, 0.35);
uniform bool low = false;

float rounded_box(vec2 point, vec2 half_size, float radius) {
	vec2 d = abs(point) - half_size + radius;
	return length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
}

void fragment() {
	const float rim = 2.0;
	vec2 pixel = UV * gauge_size;
	vec2 half_size = gauge_size * 0.5;
	vec2 point = pixel - half_size;
	vec2 size = gauge_size - 2.0 * rim;
	float radius = min(6.0, size.y * 0.5);
	float aa = max(fwidth(pixel.x) * 0.5, 0.01);

	float width = fill * size.x;
	float filled = 0.0;
	if (width > 0.0)
		filled = 1.0 - smoothstep(-aa, aa, rounded_box(point, vec2(width, size.y) * 0.5, min(radius, width * 0.5)));
	float bar = 1.0 - smoothstep(-aa, aa, rounded_box(point, size * 0.5, radius));
	float core = 1.0 - smoothstep(-aa, aa, abs(point.x) - floor_share * size.x * 0.5);
	vec3 lit = low ? vec3(1.0, 0.22, 0.18) : mix(vec3(1.0), gold, core);
	lit = mix(lit, vec3(1.0), 0.4 * gain_pulse);
	vec3 track = vec3(0.05, 0.05, 0.07);
	vec3 light = mix(track, lit, filled);
	float edge_highlight = 1.0 - smoothstep(-aa, aa, pixel.y - rim - size.y * 0.3);
	vec3 paint = mix(light, vec3(1.0), 0.18 * edge_highlight);

	float shown = bar * mix(0.45, 1.0, filled);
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
		if (!cost_on_fill) shown = max(shown, span * hatch * opacity);
	}

	COLOR *= vec4(paint, shown);
}
