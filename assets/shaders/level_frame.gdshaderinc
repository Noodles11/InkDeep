// A level's frame (DESIGN-TOPDOWN §4.6). The level below sits under the current one, 8 m down and moved so its start
// lies under the hole; when Clementine has dived, the whole world is moved back to the origin in one frame. So every
// level shader works in its level's own coordinates:
//   level_offset  where the level sits in the world right now (its node's translation)
//   level_origin  a fixed absolute position (xz) of the level's own origin, for patterns: they never jump when the
//                 level is moved
//   portal        the dive's opening: world xz centre, radius, and mode (0 off, 1 this level is cut away inside it,
//                 2 only the inside is drawn) — the level above opens like an iris onto the level below
//   see_through   her world xz, how far round her the reef is cut open, and how open (0–1); see_through_y the
//   see_through_y height of her plane — what stands between the camera and her plane round her (a wall in front of
//                 her, a tunnel's roof, the coral on them) is cut away as she swims (lf_see_cut), so nothing hides her
// Instance-free uniforms: set per material by LevelView.

uniform vec3 level_offset = vec3(0.0);
uniform vec2 level_origin = vec2(0.0);
uniform vec4 portal = vec4(0.0);
uniform vec4 see_through = vec4(0.0);
uniform float see_through_y = 0.0;
uniform vec3 see_through_ray = vec3(0.0);
// The rock behind her line cut with the wall in front of her (LevelView.SeeCut; box: x, z of its corner, its span in
// metres, 0 for none): 1 where it is, a metre a texel.
uniform sampler2D see_cut : filter_linear, repeat_disable;
uniform vec3 see_cut_box = vec3(0.0);

// The dissolve threshold at a pixel (0..1): interleaved gradient noise, fine and even, with no grid to it (an ordered
// 4×4 dither showed as a screen door over a fade).
float lf_dither(vec2 frag) {
	return fract(52.9829189 * fract(dot(floor(frag), vec2(0.06711056, 0.00583715))));
}

// A world position in this level's own coordinates.
vec3 lf_local(vec3 world) { return world - level_offset; }

// A local position where patterns are drawn: absolute across the dive.
vec3 lf_pattern(vec3 local) { return vec3(local.x + level_origin.x, local.y, local.z + level_origin.y); }

// The cutout: no wall is drawn but one that may be (LevelView.SeeCut): all rock on the camera's side of her line, and
// behind it every body of rock rooted in front of her or coming up to her, is cut whole, off flat
// LF_SEE_OVER over her level's swim plane (see_through_y): all its walls gone down to their stumps, showing the reef's
// cap there (a flat dotted fill drawn inside all the rock at that height at all times, topdown_ground's cap), and
// outlined. A body behind her line rooted behind it stands whole, seen only from outside (a rock's inside is never drawn). It
// is on (see_through.w > 0) or off: no transition; in the reef it is always on.

// How open it is, and the height it cuts at (the caps' own: LevelView.CapHeight).
float lf_see_open() { return clamp(see_through.w, 0.0, 1.0); }
const float LF_SEE_OVER = 0.5;
float lf_see_height() { return see_through_y + LF_SEE_OVER; }
// (The lowest height anything is cut at.)
float lf_see_slice() { return lf_see_height(); }

// How far (metres) a point stands on the camera's side of the cut's back line (> 0: on the camera's side, cut there).
float lf_see_front(vec3 world, vec3 cam) {
	vec2 toward = normalize(cam.xz - see_through.xy + vec2(1e-5, 0.0));
	return dot(world.xz - see_through.xy, toward) + see_through.z;
}

// Whether the cut takes what stands over a point (at any height over the cut): the rock that may not be drawn, whole
// (see_cut, LevelView.SeeCut); without its map, all that lies on the camera's side of her line.
bool lf_see_column(vec3 world, vec3 cam) {
	if (see_through.w <= 0.0) return false;
	if (see_cut_box.z <= 0.0) return lf_see_front(world, cam) > 0.0;
	vec2 uv = (world.xz - see_cut_box.xy) / see_cut_box.z;
	// (Past its map, far off: cut, no wall drawn but one known to be allowed.)
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return true;
	return texture(see_cut, uv).r > 0.5;
}

// How far (metres) a point is from the cut away (< 0 inside it, > 0 outside), for the cut and its outline.
float lf_see_dist(vec3 world, vec3 cam) {
	if (!lf_see_column(world, cam)) return 1e3;
	return lf_see_height() - world.y;
}

// lf_see_dist, and whether the point may be cut at all (in .y).
vec2 lf_see_edge(vec3 world, vec3 cam) {
	if (see_through.w <= 0.0) return vec2(1e3, 0.0);
	return vec2(lf_see_dist(world, cam), 1.0);
}

// Round her sight line (LF_SEE_HER metres round the line from the camera to her middle, short of her): whatever lies
// there would cover her, behind her line or not, and is cut too.
const float LF_SEE_HER = 1.2;
bool lf_see_covers(vec3 world, vec3 cam) {
	vec3 her = vec3(see_through.x, see_through_y + 0.4, see_through.y);
	vec3 d = her - cam;
	float t = dot(world - cam, d) / max(dot(d, d), 1e-4);
	if (t <= 0.0 || t >= 0.97) return false;
	return length(world - (cam + d * t)) < LF_SEE_HER;
}

// The reef volume (the Reef Survey's sea, maps/reef.gdshader): on (reef_volume 1) the rock ahead of her toward the
// camera dissolves into a sparse dither instead of the cut. reef_plane_y: her plane's world height; reef_player: her;
// reef_camera_back: the camera's back axis; reef_view: how far below (x) and above (y) her plane the walls are drawn;
// reef_dissolve_noise: a 32×32 blue-noise rank map, its threshold a pixel.
global uniform float reef_volume;
global uniform float reef_plane_y;
global uniform vec3 reef_player;
global uniform vec3 reef_camera_back;
global uniform vec2 reef_view;
global uniform sampler2D reef_dissolve_noise : filter_linear, repeat_enable;

// Her layer's line (0..1): about a pixel and a bit either side of her plane's height.
float lf_reef_line(vec3 world) {
	float h = world.y - reef_plane_y;
	return 1.0 - smoothstep(0.36, 1.18, abs(h) / max(fwidth(h), 0.02));
}

// A slow drift of the noise across the screen (0..1), varying the dissolve's feather and coverage.
float lf_reef_drift(vec2 frag) {
	vec2 size = vec2(textureSize(reef_dissolve_noise, 0));
	return texture(reef_dissolve_noise, frag / (size * 11.0) + vec2(0.37, 0.19)).r;
}

// How dissolved a point is (0..1): ramping up ahead of her toward the camera, broader off her axis so she stays clear,
// within a well round her axis; only rock over her plane (the swimming layer and what lies under it always show, the
// cut through the rock at her plane filled by its hatched cap: reef_plane_cap.gdshader).
float lf_reef_dissolved(vec3 world, vec2 frag) {
	if (world.y <= reef_plane_y + 0.02) return 0.0;
	vec3 from = world - reef_player;
	float ahead = dot(from, reef_camera_back);
	if (ahead <= 0.0) return 0.0;
	vec3 offset = from - ahead * reef_camera_back;
	float feather = 0.9 + (3.4 + lf_reef_drift(frag) * 2.0) * smoothstep(25.0, 625.0, dot(offset, offset));
	// (InkDeep's camera looks nearly straight down: all over her would go, so only a well round her axis does, 8–18 m.)
	return smoothstep(0.0, feather, ahead) * (1.0 - smoothstep(64.0, 324.0, dot(offset, offset)));
}

// True where the dissolve drops this pixel: all of it where fully dissolved, dithered only over its feather. The
// threshold is the screen's, shared by every layer, so the gaps stay open through any stack of rock.
// (0.137.0) Rock high over her plane is half-faded everywhere (LF_REEF_HIGH_FADE of it kept from LF_REEF_HIGH_FROM to
// LF_REEF_HIGH_FULL metres over it), the cutout over that where she swims under it.
const float LF_REEF_HIGH_FROM = 1.0, LF_REEF_HIGH_FULL = 4.0, LF_REEF_HIGH_FADE = 0.5;

bool lf_reef_dissolve(vec3 world, vec2 frag) {
	float d = lf_reef_dissolved(world, frag);
	float high = smoothstep(LF_REEF_HIGH_FROM, LF_REEF_HIGH_FULL, world.y - reef_plane_y) * (1.0 - LF_REEF_HIGH_FADE);
	float coverage = min(1.0 - d, 1.0 - high);
	if (coverage >= 0.999) return false;
	if (coverage <= 0.001) return true;
	ivec2 size = textureSize(reef_dissolve_noise, 0);
	float rank = texelFetch(reef_dissolve_noise, ivec2(frag) % size, 0).r;
	float threshold = (rank * 255.0 + 0.5) / 256.0;
	return threshold >= coverage;
}

// True where something in front of her is cut away: its edge sharp (in the reef volume, dissolved).
bool lf_see_cut(vec3 world, vec3 cam, vec2 frag) {
	if (reef_volume > 0.5) return lf_reef_dissolve(world, frag);
	return see_through.w > 0.0 && (lf_see_dist(world, cam) < 0.0 || lf_see_covers(world, cam));
}

// The outline along the cut (0..1), on what is left at its edge.
float lf_see_rim(vec3 world, vec3 cam) {
	if (see_through.w <= 0.0) return 0.0;
	float e = lf_see_dist(world, cam);
	return e >= 0.0 && e < 0.3 ? 1.0 : 0.0;
}

// The outline's colour (the cut's dots').
const vec3 LF_SEE_RIM = vec3(0.26, 0.27, 0.3);

// True where the portal hides this pixel; its edge dissolves over a few metres.
bool lf_portal_cut(vec3 world, vec2 frag) {
	if (portal.w < 0.5) return false;
	float inside = 1.0 - smoothstep(-3.0, 3.0, distance(world.xz, portal.xy) - portal.z);
	float t = lf_dither(frag);
	return portal.w < 1.5 ? inside > t : 1.0 - inside > t;
}
