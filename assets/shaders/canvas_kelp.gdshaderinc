// (0.385.0) The Kelp Forest's strands on the paper actor canvas (KelpView). Each vertex carries its strand's root (sea
// xz, VERTEX), CUSTOM0 (top depth, bottom depth, its point along the strand, the strand's points) and CUSTOM1 (the
// strand's row in kelp_offsets, its side of the blade, the blade's width, its phase). A point stands over its root at
// its depth, swayed by the water (kelp_sway, KelpView.Sway) and moved by what swims (kelp_offsets), and is seen with
// the reef sheets' parallax (paper_sheet_parallax: a point d metres under her plane drawn toward the eye by
// parallax / (parallax + d)), so from above the strands stand out of the depth toward the eye. The blade is turned
// across its own line on the screen. KELP_UNDER draws the parts under her plane (hidden by rock over them, fading
// into the depth like the sheets), otherwise the parts over it (over her, fading out high above her).
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
#include "res://assets/shaders/reef_beam.gdshaderinc"
global uniform float reef_menace;
#include "res://assets/shaders/reef_palette.gdshaderinc"
global uniform float paper_sheet_parallax;

uniform sampler2D kelp_offsets : filter_nearest, repeat_disable;
uniform vec2 kelp_eye;
uniform vec2 kelp_world;
uniform float kelp_depth;
uniform float kelp_time;

// (Linear) the stipe's dark olive brown, the blade's olive gold toward the tip, and both in her light.
const vec3 KELP_BASE = vec3(0.035, 0.045, 0.018);
const vec3 KELP_TIP = vec3(0.11, 0.12, 0.035);
const vec3 KELP_LIT_BASE = vec3(0.16, 0.13, 0.04);
const vec3 KELP_LIT_TIP = vec3(0.40, 0.36, 0.10);

varying float v_depth;
varying float v_u;
varying float v_across;
varying float v_along;
varying float v_seed;
varying float v_bottom;
varying vec2 v_world;

vec2 kelp_sway(vec2 root, float u, float len, float phase) {
	float lean = 0.55 + 0.35 * sin(kelp_time * 0.55 + phase * 0.3 + root.x * 0.12 + root.y * 0.08);
	return normalize(vec2(0.8, 0.6)) * (lean * 0.06 * len * u * u) + vec2(-0.6, 0.8) * (0.5 * u * sin(kelp_time * 0.9 + phase * 1.7 + u * 2.4));
}

vec2 kelp_point(vec2 root, float k, float n, float len, float phase, float row) {
	float u = k / (n - 1.0);
	return root + kelp_sway(root, u, len, phase) + texelFetch(kelp_offsets, ivec2(int(k), int(row)), 0).xy;
}

float kelp_scale(float under) {
	return paper_sheet_parallax > 0.0 ? paper_sheet_parallax / (paper_sheet_parallax + clamp(under, -30.0, 40.0)) : 1.0;
}

void vertex() {
	vec2 root = VERTEX;
	float top = CUSTOM0.x, bottom = CUSTOM0.y, k = CUSTOM0.z, n = CUSTOM0.w;
	float row = CUSTOM1.x, side = CUSTOM1.y, width = CUSTOM1.z, phase = CUSTOM1.w;
	float len = bottom - top;
	float u = k / (n - 1.0);
	float depth = bottom - len * u;
	float k2 = k < n - 1.0 ? k + 1.0 : k - 1.0;
	float depth2 = bottom - len * k2 / (n - 1.0);
	vec2 p = kelp_point(root, k, n, len, phase, row);
	vec2 q = kelp_point(root, k2, n, len, phase, row);
	float s = kelp_scale(depth - kelp_depth);
	vec2 sp = kelp_eye + (p - kelp_eye) * s;
	vec2 sq = kelp_eye + (q - kelp_eye) * kelp_scale(depth2 - kelp_depth);
	vec2 line = k < n - 1.0 ? sq - sp : sp - sq;
	// Across its line on the screen; seen end on (straight under the eye) it shows its own breadth.
	vec2 own = vec2(cos(phase * 3.0), sin(phase * 3.0));
	float seen = smoothstep(0.03, 0.25, length(line));
	vec2 across = normalize(mix(own, vec2(-line.y, line.x) / max(length(line), 1e-4), seen));
	// A thin stipe at the root, the blade widening up it and rounding off at the tip.
	float w = width * (0.25 + 0.75 * smoothstep(0.0, 0.2, u)) * (1.0 - 0.6 * pow(u, 12.0));
	VERTEX = sp + across * side * w * 0.5 * s;
	v_depth = depth;
	v_u = u;
	v_across = side;
	v_along = len * u;
	v_seed = fract(phase * 7.31);
	v_bottom = bottom;
	v_world = p + kelp_world;
}

void fragment() {
	float under = v_depth - kelp_depth;
#ifdef KELP_UNDER
	if (under < 0.0 || under > reef_fog_end()) discard;
	float alpha = 1.0 - smoothstep(reef_fog_end() * 0.75, reef_fog_end(), under);
#else
	// (Under the forest's levels she sees none of it: a strand ending over her plane is not over her.)
	if (under >= 0.0 || v_bottom < kelp_depth + 0.5) discard;
	float alpha = 0.88 * (1.0 - smoothstep(5.0, 10.0, -under));
#endif
	if (paper_actor_hidden(SCREEN_UV, reef_plane_y - under)) discard;
	// Ruffled margins: the blade's edge waves in and out along it.
	float margin = 0.9 + 0.06 * sin(v_along * 0.9 + v_seed * 40.0) + 0.03 * sin(v_along * 2.3 + v_seed * 17.0);
	if (abs(v_across) > margin) discard;
	// Her light (her glow, the lumens', her beam) where it falls, weaker the deeper under her plane.
	float lit = max(reef_warm_lit(v_world), reef_beam_light(v_world).a) * exp(-max(under, 0.0) / 6.0);
	float w = reef_warm(lit);
	float t = smoothstep(0.0, 0.8, v_u);
	vec3 col = mix(mix(KELP_BASE, KELP_TIP, t), mix(KELP_LIT_BASE, KELP_LIT_TIP, t), w);
	// The midrib, paler; soft bands across the blade; the edge a shade darker.
	col *= 1.0 + 0.3 * (1.0 - smoothstep(0.0, 0.12, abs(v_across)));
	col *= 0.92 + 0.1 * sin(v_along * 0.7 + v_seed * 9.0);
	col *= 1.0 - 0.3 * smoothstep(0.55, 1.0, abs(v_across) / margin);
	if (under > 0.0) col = mix(col, REEF_OPEN(w), reef_layer_fog(under));
	col = reef_drained(col);
	COLOR = vec4(paper_actor_display(col) * alpha, alpha);
}
