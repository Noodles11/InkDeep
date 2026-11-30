// Tilt-shift, very fine canvas grain, and optical falloff. HUD is composited later.
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform vec2 focus_center = vec2(0.5);
global uniform float reef_menace;

float grit_hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 centered = uv * 2.0 - 1.0;
	vec2 focus = uv - focus_center;
	float threat = clamp(reef_menace * 1.2, 0.0, 1.0);
	float scale = 1.0 / (900.0 * SCREEN_PIXEL_SIZE.y);
	// An approximately 44% high in-focus band, gently rounded toward the sides.
	float defocus = smoothstep(0.215, 0.485, length(focus * vec2(0.32, 1.0)));
	float lod = log2(1.0 + 23.0 * scale * defocus);
	vec3 sharp = textureLod(screen, uv, 0.0).rgb;
	vec3 soft = textureLod(screen, uv, lod).rgb;
	vec3 color = mix(sharp, soft, defocus);

	vec2 corners = centered * centered;
	float edge = sqrt(sqrt(dot(corners, corners)));
	float fringe = smoothstep(0.88, 1.13, edge);
	if (fringe > 0.0) {
		vec2 offset = centered * SCREEN_PIXEL_SIZE * (2.0 * scale * fringe);
		color.rb = mix(color.rb, vec2(textureLod(screen, uv + offset, lod).r,
			textureLod(screen, uv - offset, lod).b), 0.42 * fringe);
	}

	float luma = dot(color, vec3(0.26, 0.56, 0.18));
	vec3 indigo = mix(vec3(0.86, 0.94, 1.12), vec3(0.98, 0.85, 1.14), threat);
	color = mix(luma * indigo, color, 0.72 + 0.28 * smoothstep(0.07, 0.46, luma));
	vec2 paper = FRAGCOORD.xy / scale;
	float grain = grit_hash(floor(paper)) - 0.5;
	float fibers = grit_hash(floor(paper * vec2(0.41, 1.0))) - 0.5;
	float vignette = smoothstep(mix(0.46, 0.28, threat), 1.15, edge);
	color *= (1.0 + (grain * 0.071 + fibers * 0.021) * (1.0 - 0.82 * smoothstep(0.08, 0.55, luma)));
	color *= 1.0 - vignette * mix(0.46, 0.65, threat);
	COLOR = vec4(color, 1.0);
}
