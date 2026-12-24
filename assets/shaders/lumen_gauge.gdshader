// The lumen fill and diagonal hatching over the active pearl's cost. The fill is centred (0.193.0): it grows and shrinks
// from the middle out, the cost hatched in the middle. (0.204.0) The whole bar is her next size step; (0.258.0) its track
// a faint shade, her lumens white (0.317.0: always, whatever her light's colour; no gold middle, never red).
shader_type canvas_item;

uniform vec2 gauge_size = vec2(100.0, 18.0);
uniform float fill = 1.0;
uniform float gain_pulse = 0.0;
uniform vec2 cost_span = vec2(0.0);
// (0.409.0) The hatching: its colour (the active pearl's rim wears it too, ActivePearlView), and whether she can pay (1)
// or not (0, grey, and shown past her lumens too).
uniform vec3 hatch_colour = vec3(0.08, 0.06, 0.12);
uniform float cost_ready = 1.0;
// (0.315.0) What she just lost to a hit (her lumens before it, as a share of the bar), red past the fill till it drains.
uniform float loss_fill = 0.0;
// (0.318.0) Gold, not red, for what she is banking.
uniform bool loss_gold = false;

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
	float lost = 0.0;
	float loss_width = loss_fill * size.x;
	if (loss_width > width + 0.5)
		lost = (1.0 - smoothstep(-aa, aa, rounded_box(point, vec2(loss_width, size.y) * 0.5, min(radius, loss_width * 0.5)))) * (1.0 - filled);
	float bar = 1.0 - smoothstep(-aa, aa, rounded_box(point, size * 0.5, radius));
	vec3 lit = vec3(1.0);
	lit = mix(lit, vec3(1.0), 0.4 * gain_pulse);
	vec3 track = vec3(0.05, 0.05, 0.07);
	vec3 light = mix(mix(track, loss_gold ? vec3(1.0, 0.78, 0.35) : vec3(0.95, 0.08, 0.1), lost), lit, filled);
	float edge_highlight = 1.0 - smoothstep(-aa, aa, pixel.y - rim - size.y * 0.3);
	vec3 paint = mix(light, vec3(1.0), 0.18 * edge_highlight);

	float shown = bar * mix(0.45, 1.0, max(filled, lost));
	if (cost_span.y > cost_span.x) {
		vec2 limits = vec2(rim) + cost_span * size.x;
		float span = smoothstep(-aa, aa, pixel.x - limits.x) * (1.0 - smoothstep(-aa, aa, pixel.x - limits.y));
		float diagonal = pixel.x + pixel.y;
		float stripe_aa = fwidth(diagonal) * 0.5;
		float stripe = abs(mod(diagonal + 4.0, 8.0) - 4.0);
		float hatch = 1.0 - smoothstep(1.35 - stripe_aa, 1.35 + stripe_aa, stripe);
		float opacity = mix(0.9, 0.8 * filled, cost_ready);
		paint = mix(paint, hatch_colour, span * hatch * opacity);
		shown = max(shown, span * hatch * opacity * (1.0 - cost_ready));
	}

	COLOR *= vec4(paint, shown);
}
