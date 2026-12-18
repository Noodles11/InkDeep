// A radial blur vignette (0.281.0: was a tilt-shift band) and optical falloff (no grain: a pattern fixed to the screen hid the layers' parallax). HUD is composited later.
shader_type canvas_item;
#include "res://assets/shaders/ink_flood.gdshaderinc"
#include "res://assets/shaders/light_bubble.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform vec2 focus_center = vec2(0.5);
// The ink overlay under a menu (0.282.0, TopDownMain.StepMenu; ink_flood.gdshaderinc).
uniform float overlay = 0.0;
global uniform float reef_menace;
// (0.285.0) The reef's sheets over her plane (PaperSeaCanvas): their faint veils, summed in the canvas's green (her
// plane's rock 1 under them), laid as a dark ink over everything drawn, her too: the rock overhead's soft shape only.
global uniform sampler2D paper_sheet_canvas;
global uniform bool paper_sheets_above;
// (0.350.0) Where she is on the screen, and a metre across her plane in screen heights (Fisheye.TrackFocus).
uniform vec2 her_at = vec2(0.5);
uniform float metre = 0.05;
// (0.350.0) Under the rock the sheets over her fade to UNDER_ROCK round her (inside OPEN_IN m, back by OPEN_OUT): only the
// rock over her, not each sheet whole. Unfaded, a sheet over her casts a soft shadow down the screen (SHADOW, its
// offset and blur in metres).
const float UNDER_ROCK = 0.15, OPEN_IN = 2.5, OPEN_OUT = 5.5;
const float SHADOW = 0.13, SHADOW_DROP = 0.45, SHADOW_BLUR = 0.5;

vec4 sheet_at(vec2 uv) {
	ivec2 size = textureSize(paper_sheet_canvas, 0);
	return texelFetch(paper_sheet_canvas, clamp(ivec2(uv * vec2(size)), ivec2(0), size - 1), 0);
}
// The veils over her plane summed in the green (her plane's rock carries 1 under them).
float sheet_veil(vec4 sheet) { return sheet.g > 0.75 ? sheet.g - 1.0 : sheet.g; }
float sheet_line(vec2 uv) { vec4 s = sheet_at(uv); return min(s.r, s.b); }
float plane_rock(vec2 uv) { return step(0.75, sheet_at(uv).g); }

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
	vec3 color = textureLod(screen, uv, 0.0).rgb;
	if (defocus > 0.0) color = mix(color, textureLod(screen, uv, lod).rgb, defocus);

	vec2 corners = centered * centered;
	float edge = sqrt(sqrt(dot(corners, corners)));
	float fringe = smoothstep(0.88, 1.13, edge);
	if (fringe > 0.0) {
		vec2 offset = centered * SCREEN_PIXEL_SIZE * (2.0 * scale * fringe);
		color.rb = mix(color.rb, vec2(textureLod(screen, uv + offset, lod).r,
			textureLod(screen, uv - offset, lod).b), 0.42 * fringe);
	}

	if (paper_sheets_above) {
		vec2 px = 1.0 / vec2(textureSize(paper_sheet_canvas, 0));
		vec4 sheet = sheet_at(uv);
		vec2 across = vec2(aspect, 1.0);
		float d = length((uv - her_at) * across) / max(metre, 1e-4);
		// (0.350.0) Only in her bubble of light (light_bubble.gdshaderinc), the outlines fading more slowly than the veils.
		float fill = light_bubble(d), outline = light_bubble_line(d);
		// Under the rock: what lies over her fades round her, the rest of each sheet kept.
		float under = smoothstep(0.0, 0.012, sheet_veil(sheet_at(her_at)));
		float clear = 1.0 - under * (1.0 - UNDER_ROCK) * (1.0 - smoothstep(OPEN_IN, OPEN_OUT, d));
		// Its shadow: the sheets' cover a little up the screen, blurred, laid 10-15% dark on what lies under them.
		vec2 drop = vec2(0.0, SHADOW_DROP * metre), blur = SHADOW_BLUR * metre / across;
		float cast = 0.0;
		for (int i = 0; i < 8; i++) {
			float a = float(i) * 0.7853982;
			vec2 o = vec2(cos(a), sin(a)) * blur * (i % 2 == 0 ? 1.0 : 0.5);
			cast += smoothstep(0.0, 0.01, sheet_veil(sheet_at(uv - drop + o)));
		}
		color *= 1.0 - SHADOW * (cast / 8.0) * fill * clear;
		color = mix(color, vec3(0.012, 0.022, 0.03), clamp(sheet_veil(sheet), 0.0, 0.5) * fill * clear);
		// (0.338.0) The sheets' shorelines over her plane (paper_sea_layer_above), half seen: a lighter stroke of what is under them.
		// (0.350.0) A cave's mouth: a shoreline over her plane's open water (no rock under it within a few pixels) is
		// drawn thicker and brighter, so the eye finds the opening without seeing the cave.
		float line = min(sheet.r, sheet.b);
		float rock_near = plane_rock(uv);
		for (int i = 0; i < 4; i++) {
			vec2 o = vec2(i == 0 ? 4.0 : i == 1 ? -4.0 : 0.0, i == 2 ? 4.0 : i == 3 ? -4.0 : 0.0) * px;
			rock_near = max(rock_near, plane_rock(uv + o));
		}
		float wide = max(max(sheet_line(uv + vec2(1.5, 0.0) * px), sheet_line(uv - vec2(1.5, 0.0) * px)),
			max(sheet_line(uv + vec2(0.0, 1.5) * px), sheet_line(uv - vec2(0.0, 1.5) * px)));
		float mouth = (1.0 - rock_near) * step(0.02, max(line, wide));
		line = mix(clamp(line, 0.0, 0.6), clamp(max(line, wide) * 1.8, 0.0, 0.9), mouth) * outline * clear;
		color = mix(color, color * mix(1.9, 2.6, mouth) + vec3(mix(0.05, 0.09, mouth)), line);
	}

	float luma = dot(color, vec3(0.26, 0.56, 0.18));
	vec3 indigo = mix(vec3(0.86, 0.94, 1.12), vec3(0.98, 0.85, 1.14), threat);
	color = mix(luma * indigo, color, 0.72 + 0.28 * smoothstep(0.07, 0.46, luma));
	float vignette = smoothstep(mix(0.46, 0.28, threat), 1.15, edge);
	color *= 1.0 - vignette * mix(0.46, 0.65, threat);
	color *= 1.0 - INK_FLOOD_DARK * flood;
	COLOR = vec4(color, 1.0);
}
