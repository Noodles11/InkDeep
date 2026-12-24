// A radial blur vignette (0.281.0: was a tilt-shift band) and optical falloff (no grain: a pattern fixed to the screen hid the layers' parallax). HUD is composited later.
shader_type canvas_item;
#include "res://assets/shaders/ink_flood.gdshaderinc"
global uniform float reef_menace;
#include "res://assets/shaders/light_map.gdshaderinc"
#include "res://assets/shaders/eink.gdshaderinc"
global uniform float paper_sheet_parallax;
#include "res://assets/shaders/rock_texture.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform vec2 focus_center = vec2(0.5);
// The ink overlay under a menu (0.282.0, TopDownMain.StepMenu; ink_flood.gdshaderinc).
uniform float overlay = 0.0;
// (0.285.0) The reef's sheets over her plane (PaperSeaCanvas): their faint veils, summed in the canvas's green (her
// plane's rock 1 under them), laid as a dark ink over everything drawn, her too: the rock overhead's soft shape only.
global uniform sampler2D paper_sheet_canvas;
// (0.355.0) The sheets over her plane alone (paper_sea_layer_above): the highest one's veil (green) and shoreline (red)
// where it has rock, a lower one's only where it sticks out.
global uniform sampler2D paper_sheet_above_canvas;
global uniform bool paper_sheets_above;
global uniform vec3 reef_player;
global uniform vec2 reef_view;
// (0.350.0) Where she is on the screen, and a metre across her plane in screen heights (Fisheye.TrackFocus).
uniform vec2 her_at = vec2(0.5);
uniform float metre = 0.05;
// A sheet over her casts a soft shadow down the screen (SHADOW, its offset and blur in metres).
const float SHADOW = 0.13, SHADOW_DROP = 0.45, SHADOW_BLUR = 0.5;
// (0.371.0) The rock over her plane is always a flat fill OVERHANG_FILL seen (partly see-through, so the way under it
// shows); under it ((0.391.0) reef_overhang, eased in time) only UNDER_FILL, so her plane's
// edges show through it. (0.350.0's bubble of light, the sheets over her shown only round her, is gone.)
// (0.375.0: 70% and 5% seen, 5.5 m; were 90%, 50%, 4.5 m.) (0.388.0) Under it none of it: its fill, shadow and lines
// fade out whole (the world under it darkens instead: reef_overhang_at).
// (0.394.0) OVERHANG_FILL 1 (was 0.7): the highest sheet alone shows, nothing under it through it. (0.396.0) 0.75 again,
// see-through by a dither (as its blotches are), not by a blend.
const float OVERHANG_FILL = 0.75, UNDER_FILL = 0.0;
const float EINK_OVER = 0.72;
// (0.363.0) The fog's grain over the sheets over her plane: (0.364.0) light motes, not holes; (0.368.0) the palette's
// pale cool haze (REEF_HAZE).

vec4 sheet_at(vec2 uv) {
	ivec2 size = textureSize(paper_sheet_above_canvas, 0);
	return texelFetch(paper_sheet_above_canvas, clamp(ivec2(uv * vec2(size)), ivec2(0), size - 1), 0);
}
float sheet_veil(vec4 sheet) { return sheet.g; }
// (0.369.0) The red, unpremultiplied, under -0.8 is a speck of grain (paper_sea_layer_above), not a stroke.
bool sheet_speck(vec4 sheet) { return sheet.r < -0.8 * max(sheet.a, 1e-4); }
float sheet_line(vec2 uv) { vec4 s = sheet_at(uv); return sheet_speck(s) ? 0.0 : max(s.r, 0.0); }
// (0.379.0) The sheets over her out of focus by their height over her plane: blurred ABOVE_BLUR m across at the top of
// the stack (× height^1.1), their fill, texture and shoreline alike; the highest sheet within reach sets the blur, so it
// spreads past a sheet's edge too. (Specks taken out: they stay crisp, plankton in the water.)
// (0.390.0) By the sheet (ReefStreamer.OverStep apart): the first crisp, the second ABOVE_BLUR × 0.35, the third whole.
const float ABOVE_BLUR = 0.9, OVER_STEP = REEF_SHEET_STEP * 5.0 / 3.0;
vec4 sheet_clean(vec4 s) { if (sheet_speck(s)) s.r = 0.0; return s; }
vec4 sheet_soft(vec2 uv, vec2 reach) {
	vec4 c = sheet_clean(sheet_at(uv));
	float h = c.a > 0.001 ? c.b / c.a : 0.0, own = h;
	for (int k = 0; k < 6; k++) {
		float a = float(k) * 1.0471976;
		vec4 s = sheet_at(uv + vec2(cos(a), sin(a)) * reach * 0.7);
		if (s.a > 0.001) h = max(h, s.b / s.a);
	}
	vec2 r = reach * pow(clamp((h * reef_view.x - OVER_STEP) / (2.0 * OVER_STEP), 0.0, 1.0), 1.5);
	if (r.y * float(textureSize(paper_sheet_above_canvas, 0).y) < 0.75) return c;
	vec4 sum = c;
	for (int i = 0; i < 16; i++) {
		float a = float(i) * 2.3999632, d = sqrt((float(i) + 0.5) / 16.0);
		vec4 s = sheet_clean(sheet_at(uv + vec2(cos(a), sin(a)) * d * r));
		// (0.395.0) A lower sheet never blurs into a higher one: where a sheet begins only it shows (a higher one's blur
		// still spreads over a lower one, as something nearer the eye does).
		sum += s.a > 0.001 && own > 0.0 && s.b / s.a < own - 0.02 ? c : s;
	}
	return sum / 17.0;
}
// (0.420.0) The light spring's hole: how much nearer the eye its rim is than her plane, its radius over the spring's, and
// how far round it the overhang's fill is kept up, easing into its own (metres).
const float WELL_NEARER = 1.043, WELL_RIM = 1.1, WELL_LIP = 3.2;
// Her plane's rock (its 1 in the green of the sheets' own canvas).
float plane_rock(vec2 uv) {
	ivec2 size = textureSize(paper_sheet_canvas, 0);
	return step(0.75, texelFetch(paper_sheet_canvas, clamp(ivec2(uv * vec2(size)), ivec2(0), size - 1), 0).g);
}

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
	// (0.398.0) The water's paper grain (paper_water), which the blur smooths away toward the edges, laid back on there.
	if (defocus > 0.0) {
		vec3 p3 = fract(vec3(FRAGCOORD.xyx) * 0.1031);
		p3 += dot(p3, p3.yzx + 33.33);
		float grain = (fract((p3.x + p3.y) * p3.z) - 0.5) * defocus;
		color = max(color * (1.0 + 0.2 * grain) + 0.022 * grain, vec3(0.0));
	}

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
		vec4 soft = sheet_soft(uv, ABOVE_BLUR * metre / across);
		// (0.370.0-0.390.0 eased by how near the rock over her was, on rings out to UNDER_BUFFER m.) (0.391.0) The same
		// measure as the darkness: rock right over her, eased in time (reef_overhang, TopDownMain).
		float under = reef_overhang;
		// (0.420.0) The light spring's hole in the overhang: a clean round edge at the first sheet over her (its parallax
		// about the screen's middle), where the blurred sheets leave a smudge; the overhang whole up to it.
		vec2 plane_here = reef_player.xz + (uv - her_at) * across / max(metre, 1e-4);
		float hole = 1e3;
		if (reef_well.w > 0.0) {
			vec2 eye = reef_player.xz + (vec2(0.5) - her_at) * across / max(metre, 1e-4);
			hole = distance(plane_here, eye + (reef_well.xy - eye) * WELL_NEARER) - reef_well.z * WELL_RIM;
			if (hole < 0.0) soft = vec4(0.0);
		}
		// Its shadow: the sheets' cover a little up the screen, blurred, laid 10-15% dark on what lies under them.
		vec2 drop = vec2(0.0, SHADOW_DROP * metre), blur = SHADOW_BLUR * metre / across;
		float cast = 0.0;
		for (int i = 0; i < 8; i++) {
			float a = float(i) * 0.7853982;
			vec2 o = vec2(cos(a), sin(a)) * blur * (i % 2 == 0 ? 1.0 : 0.5);
			cast += smoothstep(0.0, 0.01, sheet_veil(sheet_at(uv - drop + o)));
		}
		// (0.368.0) Its shadow in the palette's deep navy, not black.
		color = mix(color, REEF_SHADOW, SHADOW * (cast / 8.0) * (1.0 - under));
		// (0.369.0) The highest sheet over her at the pixel (paper_sea_layer_above: its height in the blue) filled with its
		// own flat colour, lighter the higher it lies (reef_layer_colour), greyed as the world out of her light. (0.371.0)
		// Everywhere, OVERHANG_FILL seen, UNDER_FILL when she is under it.
		float high = soft.b / max(soft.a, 1e-4);
		// (0.396.0) Its blotches (paper_sea_layer_above's green; crisp over the blur wherever the sheet has rock) a mask:
		// the dark ones see-through. Its cover, the fill and the blotches together, is dithered (paper_dither), not blended.
		vec4 grain = sheet.a > 0.001 ? sheet : soft;
		float beyond = clamp(soft.a, 0.0, 1.0) * mix(OVERHANG_FILL, UNDER_FILL, under)
			* rock_blotch_cover((grain.g / max(grain.a, 1e-4) - 0.02) / 0.98);
		if (hole < 0.0) beyond = 0.0;
		else beyond = max(beyond, mix(OVERHANG_FILL, UNDER_FILL, under) * (1.0 - smoothstep(0.3 * WELL_LIP, WELL_LIP, hole)));
		// (0.430.0) Its dots, and the e-ink's, lie on the sheet and slide with it (eink_threshold).
		vec2 pixel_metre = vec2(metre / SCREEN_PIXEL_SIZE.y);
		float nearer = paper_sheet_parallax > 0.0 ? paper_sheet_parallax / (paper_sheet_parallax - high * reef_view.x) : 1.0;
		vec2 slid = round((reef_player.xz + (vec2(0.5) - her_at) * across / max(metre, 1e-4)) * pixel_metre * nearer);
		beyond = step(eink_threshold(FRAGCOORD.xy, slid), beyond);
		if (beyond > 0.0) {
			// (0.430.0) No light of hers reaches it, so always e-ink: a foreground a little darker than her plane's rock,
			// lighter the higher it lies, the rim that faces the light pale.
			vec2 up_light = vec2(-0.56, -0.83) * 2.0 * SCREEN_PIXEL_SIZE;
			float rim = (1.0 - smoothstep(0.2, 0.8, sheet_at(uv + up_light).a)) * (1.0 - smoothstep(0.0, 0.3, high));
			float tone = (EINK_OVER + 0.15 * high + 0.3 * rim) * eink_light(vec3(reef_daylight()));
			color = mix(color, eink_display(eink(tone, eink_threshold(FRAGCOORD.xy, slid + vec2(23.0, 41.0)))), beyond);
		}
		// (0.363.0-0.388.0 the fog's grain of the sheet over the pixel was laid here: (0.389.0) no specks on rock.)
		float stroked = step(1e-6, soft.r);
		// (0.367.0) A sheet's line and hatching in the colour of the sheet under it, lit as her plane is there (her glow,
		// the lumens: reef_paint_lit at her plane's point under the pixel, a metre `metre` screen heights from her).
		vec3 ink = vec3(0.0);
		if (stroked > 0.0) {
			vec4 light = light_map_at(plane_here);
			float lit_here = light.a;
			// (0.368.0) Its rim catches her light gold.
			ink = mix(reef_layer_colour(REEF_SHEET_STEP - high * reef_view.x, lit_here) * light.rgb, REEF_RIM_GOLD, 0.7 * lit_here);
		}
		// (0.338.0) The sheets' shorelines over her plane (paper_sea_layer_above), half seen: a lighter stroke of what is under them.
		// (0.350.0) A cave's mouth: a shoreline over her plane's open water (no rock under it within a few pixels) is
		// drawn thicker and brighter, so the eye finds the opening without seeing the cave.
		// (0.379.0) Out of focus with its sheet (soft); no hatching over her plane any more.
		float line = max(soft.r, 0.0);
		float rock_near = plane_rock(uv);
		for (int i = 0; i < 4; i++) {
			vec2 o = vec2(i == 0 ? 4.0 : i == 1 ? -4.0 : 0.0, i == 2 ? 4.0 : i == 3 ? -4.0 : 0.0) * px;
			rock_near = max(rock_near, plane_rock(uv + o));
		}
		float wide = max(max(sheet_line(uv + vec2(1.5, 0.0) * px), sheet_line(uv - vec2(1.5, 0.0) * px)),
			max(sheet_line(uv + vec2(0.0, 1.5) * px), sheet_line(uv - vec2(0.0, 1.5) * px)));
		// (0.379.0: the crisp widening only on the low sheets, in focus; a high one's mouth blurs with it.)
		wide *= 1.0 - smoothstep(0.0, 0.3, high);
		float mouth = (1.0 - rock_near) * step(0.02, max(line, wide));
		line = mix(clamp(line, 0.0, 0.6), clamp(max(line, wide) * 1.8, 0.0, 0.9), mouth);
		// (A cave's mouth keeps its bold stroke, (0.368.0) in the palette's cool white: an opening, not a light.)
		color = mix(color, mix(ink, REEF_CAVE_MOUTH, mouth), clamp(line * mix(1.6, 1.0, mouth), 0.0, 0.9) * (1.0 - under));
		// (Its rim: a cave's mouth too.)
		color = mix(color, REEF_CAVE_MOUTH, 0.35 * (1.0 - smoothstep(0.03, 0.03 + 1.5 / (metre * float(textureSize(paper_sheet_canvas, 0).y)), abs(hole))) * (1.0 - under));
	}

	float luma = dot(color, vec3(0.26, 0.56, 0.18));
	// (0.368.0: a cool sea grey in the shadows, was an indigo push that turned the water violet.)
	vec3 indigo = mix(vec3(0.84, 0.98, 1.06), vec3(0.98, 0.85, 1.14), threat);
	color = mix(luma * indigo, color, 0.72 + 0.28 * smoothstep(0.07, 0.46, luma));
	float vignette = smoothstep(mix(0.46, 0.28, threat), 1.15, edge);
	// (0.368.0: into the water's navy, not black.)
	color = mix(color, REEF_VIGNETTE, vignette * mix(0.46, 0.65, threat));
	color *= 1.0 - INK_FLOOD_DARK * flood;
	COLOR = vec4(color, 1.0);
}
