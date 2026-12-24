// (0.417.0) The light map shown on the screen (LightMap, F4): as a heat map over the game (mode 1), or the light alone on
// a flat bright board (mode 2). `legend` draws the heat scale from 0 to 1.6 along x.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D light_map : filter_linear, repeat_disable;
uniform int mode = 1;
uniform bool legend = false;
uniform float margin = 1.0; // how much wider than the screen the map is (LightMap.Margin)

const float TOP = 1.6;

// Black-violet, blue, green, yellow at full light (1), white at the top.
vec3 heat(float level) {
	const vec3 stops[6] = {
		vec3(0.03, 0.0, 0.09), vec3(0.20, 0.07, 0.55), vec3(0.05, 0.42, 0.72),
		vec3(0.16, 0.72, 0.36), vec3(1.0, 0.85, 0.15), vec3(1.0, 1.0, 1.0)
	};
	float t = level <= 1.0 ? max(level, 0.0) * 4.0 : 4.0 + min((level - 1.0) / (TOP - 1.0), 1.0);
	int i = min(int(t), 4);
	return mix(stops[i], stops[i + 1], t - float(i));
}

void fragment() {
	if (legend) COLOR = vec4(heat(UV.x * TOP), 1.0);
	else {
		vec4 light = texture(light_map, (UV - 0.5) / margin + 0.5);
		// (The board under full light at 62%, so what is over 1 still shows brighter.)
		COLOR = mode == 2 ? vec4(pow(clamp(light.rgb * 0.62, 0.0, 1.0), vec3(1.0 / 2.2)), 1.0)
			: vec4(heat(max(light.r, max(light.g, light.b))), 0.8);
	}
}
