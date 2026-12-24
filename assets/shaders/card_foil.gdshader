// A Rare or a Legendary pearl's card (PearlBanner.Foil), on the card's own panel and so under its text: a foil's faint
// brushed sheen, and a slanted streak crossing it from left to right, bright silver or the colours of the rainbow.
shader_type canvas_item;

uniform vec2 size = vec2(560.0, 150.0);
uniform float time = 0.0;      // seconds since the card came up
uniform float rainbow = 0.0;   // 0 Rare, 1 Legendary

const float EVERY = 2.4, CROSS = 1.3, HALF_WIDTH = 46.0;

varying vec2 at;

void vertex() {
	at = VERTEX;
}

vec3 hue(float h) {
	return clamp(abs(fract(h + vec3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
}

void fragment() {
	// Along the streak's way: it leans, so it meets the card's foot first.
	float lean = at.x + 0.45 * at.y;
	float reach = size.x + 0.45 * size.y + 4.0 * HALF_WIDTH;
	float middle = fract(time / EVERY) * EVERY / CROSS * reach - 2.0 * HALF_WIDTH;
	float off = (lean - middle) / HALF_WIDTH;
	float grain = 0.82 + 0.18 * sin(lean * 1.9) * sin(at.y * 0.7 + lean * 0.13);
	// (The rainbow's streak is even across, so all its colours show; the silver one's swells to its middle.)
	float streak = mix(exp(-off * off * 1.6), 1.0 - smoothstep(1.0, 1.7, abs(off)), rainbow) * grain;
	// A thin sharp line behind the broad one, as a foil's edge catches the light.
	streak += 0.45 * exp(-pow((off + 2.2) * 5.0, 2.0));
	vec3 silver = vec3(0.86, 0.93, 1.0);
	vec3 spectrum = mix(hue(clamp((off + 1.5) / 3.0, 0.0, 1.0) * 0.8), vec3(1.0), 0.15);
	vec3 sheen = mix(silver, hue(lean / 420.0 + time * 0.05), rainbow) * grain * 0.05;
	vec3 light = mix(silver * 0.5, spectrum * 0.62, rainbow) * streak + sheen;
	COLOR.rgb += light;
	COLOR.a = clamp(COLOR.a * (1.0 + 0.2 * streak), 0.0, 1.0);
}
