// A radial blur vignette (0.281.0: was a tilt-shift band) and optical falloff (no grain: a pattern fixed to the screen hid the layers' parallax). HUD is composited later.
shader_type canvas_item;
#include "res://assets/shaders/ink_flood.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform vec2 focus_center = vec2(0.5);
// The ink overlay under a menu (0.282.0, TopDownMain.StepMenu; ink_flood.gdshaderinc).
uniform float overlay = 0.0;
global uniform float reef_menace;
// (0.285.0) The reef's sheets over her plane (PaperSeaCanvas): their faint veils, summed in the canvas's green (her
// plane's rock 1 under them), laid as a dark ink over everything drawn, her too: the rock overhead's soft shape only.
global uniform sampler2D paper_sheet_canvas;
global uniform bool paper_sheets_above;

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
	// A round in-focus middle round her (in screen heights, the screen's shape taken out), blurring as hard as the old
	// tilt-shift's band did toward every edge alike.
	float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	float defocus = smoothstep(0.2, 0.55, length(focus * vec2(aspect, 1.0)));
	float flood = ink_flood(uv, SCREEN_PIXEL_SIZE, overlay);
	defocus = max(defocus, flood);
	float lod = ink_flood_lod(defocus, flood, SCREEN_PIXEL_SIZE);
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

	if (paper_sheets_above) {
		ivec2 size = textureSize(paper_sheet_canvas, 0);
		float g = texelFetch(paper_sheet_canvas, clamp(ivec2(uv * vec2(size)), ivec2(0), size - 1), 0).g;
		color = mix(color, vec3(0.012, 0.022, 0.03), clamp(g > 0.75 ? g - 1.0 : g, 0.0, 0.5));
	}

	float luma = dot(color, vec3(0.26, 0.56, 0.18));
	vec3 indigo = mix(vec3(0.86, 0.94, 1.12), vec3(0.98, 0.85, 1.14), threat);
	color = mix(luma * indigo, color, 0.72 + 0.28 * smoothstep(0.07, 0.46, luma));
	float vignette = smoothstep(mix(0.46, 0.28, threat), 1.15, edge);
	color *= 1.0 - vignette * mix(0.46, 0.65, threat);
	color *= 1.0 - INK_FLOOD_DARK * flood;
	COLOR = vec4(color, 1.0);
}
