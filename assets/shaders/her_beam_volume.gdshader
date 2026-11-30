// Her beam as a flashlight's in the water (BeamView, BeamShadow): light scattered by the water itself, marched along
// each pixel's line of sight through the cone. At each step the water there glows by as much light as gets to it:
// none where the ray of her light to it was stopped first (shadow: the reach of each ray of a grid over the cone, so
// every creature casts its own round shadow down the beam, and rock and the seabed stop it), brightest down the cone's
// middle and soft to nothing at its rim, dimming with the distance as light does (spreading out, and taken up by the
// water), and a little brighter seen against the way it travels (the water scatters it mostly forward). Tiny motes of
// plankton drift in it, sparkling only where her light reaches them. The light on what it lands on is the spotlight's
// and the reef's own (rs_beam), shadowed alike. The march stops at the reef in front (the depth), so nothing behind
// rock shows and nothing has a hard edge.
//   tint       her light's colour
//   strength   how bright (0: off; the view eases it in and out)
//   origin     her bell (world), reach the beam's full reach (m)
//   axis       its way (world, level), half_angle the cone's (radians), span the shadow grid's half-width (radians)
//   shadow     each ray's reach as a share of the full reach (r): x across the cone (−span..span), y up it
//   The mesh is the cone's hull (BeamView.LayHull), its normals outward: drawn only on its far side, never depth-tested.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/lantern_optics.gdshaderinc"

uniform bool passage_lighting = false;
uniform bool clear_below = false;
global uniform float reef_menace;
uniform float swim_plane = 0.7;
uniform vec3 beam_extinction = vec3(0.057, 0.032, 0.028);
uniform vec3 view_extinction = vec3(0.057, 0.032, 0.028);
uniform vec3 surface_albedo = vec3(0.55, 0.50, 0.45);
uniform float water_scatter = 0.012;
uniform float surface_eta = 1.12528;
global uniform float sea_surface_y;
uniform sampler2D passage_normals : hint_normal_roughness_texture, filter_nearest, repeat_disable;

uniform vec3 tint : source_color = vec3(1.0, 0.82, 0.45);
uniform float strength = 0.0;
uniform vec3 origin = vec3(0.0);
uniform vec3 axis = vec3(1.0, 0.0, 0.0);
uniform float half_angle = 0.38;
uniform float span = 0.41;
uniform float reach = 16.0;
// Flare (Starfish Arm): the cone widens along its length, this much as wide again at its reach (a trumpet).
uniform float flare = 0.0;
uniform sampler2D shadow : filter_linear, repeat_disable, hint_default_white;
// Black Sun: the shadows the creatures cast down it glow a dark violet (0: plain shadows).
uniform float black_sun = 0.0;
const vec3 BLACK_SUN = vec3(0.42, 0.08, 0.78);
// How thick the water's glow is per metre of lit water, how much of the light the water takes up per metre, and how
// forward it scatters (Henyey–Greenstein g).
uniform float density = 0.09;
uniform float absorb = 0.05;
uniform float forward = 0.35;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;

const int STEPS = 28;

varying vec3 v_world;
varying vec3 v_out;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_out = mat3(MODEL_MATRIX) * NORMAL;
}

float bv_hash(vec3 p) { return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453); }

// How much of her light gets to a point (v: from her bell), 0..1: inside the cone, softly to its rim, and not shaded.
float light_at(vec3 v, vec3 across, out float dist, out float dark) {
	dark = 0.0;
	dist = length(v);
	if (dist <= 1e-3 || dist >= reach) return 0.0;
	float x = dot(v, axis), z = dot(v, across);
	float angle = acos(clamp(x / dist, -1.0, 1.0));
	float ha = half_angle * (1.0 + flare * clamp(dist / reach, 0.0, 1.0));
	if (angle >= ha) return 0.0;
	// A flashlight's spot: a hot middle, falling away softly to nothing at its rim.
	float menace = clear_below ? clamp(reef_menace * 1.2, 0.0, 1.0) : 0.0;
	float spot = 1.0 - smoothstep(ha * mix(0.25, 0.68, menace), ha, angle);
	spot *= 0.7 + 0.3 * spot;
	// The shadow: this point's ray in the grid, a few around it (a soft edge, the light a little more than a point).
	float az = atan(z, x), el = atan(v.y, length(vec2(x, z)));
	vec2 uv = vec2(az, el) / (2.0 * span) + 0.5;
	// (The grid's texels blend, so the shadow's edge is soft, the softer the farther.)
	float soft = (0.15 + 0.05 * dist) * mix(1.0, 0.40, menace);
	vec2 sh = texture(shadow, uv).rg;
	float lit = smoothstep(-soft, soft, sh.r * reach - dist);
	// Light spreads out and the water takes it up; not over her own bell.
	float fall = passage_lighting ? 1.0 / max(dist * dist, 0.36) : exp(-absorb * dist) / (1.0 + 0.012 * dist * dist);
	float near = smoothstep(0.15, 0.9, dist);
	// (And it runs out at its reach, fading over the far half of it, so no edge shows where it ends.)
	float out_ = 1.0 - smoothstep(reach * 0.5, reach, dist);
	out_ *= out_;
	// (Black Sun: where a creature, not rock, stopped this ray, the shadow behind it burns.)
	if (black_sun > 0.0) dark = spot * (1.0 - lit) * step(sh.g - sh.r, 0.02) * fall * near * out_;
	return spot * lit * fall * near * (passage_lighting ? 1.0 : out_);
}

// A rough dielectric with a Lambertian body and a GGX reflection lobe.
vec3 passage_surface(vec3 normal, float roughness, vec3 to_light, vec3 to_eye) {
	float nl = max(dot(normal, to_light), 0.0);
	float nv = max(dot(normal, to_eye), 0.0);
	if (nl <= 0.0 || nv <= 0.0) return vec3(0.0);
	if (clear_below) return min(surface_albedo, vec3(0.26)) * (nl / 3.14159265);
	vec3 halfway = normalize(to_light + to_eye);
	float nh = max(dot(normal, halfway), 0.0);
	float vh = max(dot(to_eye, halfway), 0.0);
	float fresnel = optics_fresnel(vh, surface_eta);
	float r = max(roughness, 0.21);
	float a2 = r * r * r * r;
	float denominator = nh * nh * (a2 - 1.0) + 1.0;
	float distribution = a2 / (3.14159265 * denominator * denominator);
	float visibility = 0.5 / max(nl * sqrt(nv * nv * (1.0 - a2) + a2)
		+ nv * sqrt(nl * nl * (1.0 - a2) + a2), 0.0001);
	vec3 diffuse = surface_albedo * (1.0 - fresnel) / 3.14159265;
	return (diffuse + fresnel * distribution * visibility) * nl;
}

float view_water_distance(float t, vec3 cam, vec3 ray) {
	if (cam.y <= sea_surface_y) return max(t, 0.0);
	float enters = (sea_surface_y - cam.y) / min(ray.y, -0.001);
	return max(t - enters, 0.0);
}

void fragment() {
	if (strength <= 0.0001) discard;
	// The line of sight: from the eye (perspective), or straight along the view from this pixel's own point on the
	// camera's plane (orthographic: the crossover's straight-down view, whose rays run parallel).
	bool ortho = PROJECTION_MATRIX[3][3] > 0.5;
	vec3 cam = CAMERA_POSITION_WORLD;
	vec3 d;
	float t_back;
	if (ortho) {
		d = normalize(-INV_VIEW_MATRIX[2].xyz);
		t_back = dot(v_world - cam, d);
		cam = v_world - d * t_back;
	} else {
		vec3 to_back = v_world - cam;
		t_back = length(to_back);
		d = to_back / t_back;
	}
	// (Once per pixel: from its far side only.)
	if (dot(v_out, d) <= 0.0) discard;
	// The reef in front: the march ends there.
	float scene = texture(depth_tex, SCREEN_UV).r;
	vec4 at = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, scene, 1.0);
	float t_scene = ortho ? -at.z / at.w : length(at.xyz / at.w);
	float t_end = min(t_back, t_scene);
	// Where the line of sight comes into the cone (its side; else into its reach, through its far end).
	vec3 co = cam - origin;
	float k = cos(half_angle * (1.0 + flare));
	k *= k;
	float da = dot(d, axis), ca = dot(co, axis);
	float a = da * da - k, b = 2.0 * (da * ca - k * dot(d, co)), c = ca * ca - k * dot(co, co);
	float t_in = -1.0;
	float disc = b * b - 4.0 * a * c;
	if (abs(a) > 1e-5 && disc >= 0.0) {
		float r = sqrt(disc);
		float t1 = (-b - r) / (2.0 * a), t2 = (-b + r) / (2.0 * a);
		float lo = min(t1, t2), hi = max(t1, t2);
		if (lo > 0.0 && dot(co + d * lo, axis) > 0.0 && lo < t_back - 0.01) t_in = lo;
		else if (hi > 0.0 && dot(co + d * hi, axis) > 0.0 && hi < t_back - 0.01) t_in = hi;
	}
	if (t_in < 0.0) {
		float bs = dot(co, d), cs = dot(co, co) - reach * reach;
		float ds = bs * bs - cs;
		t_in = ds > 0.0 ? max(-bs - sqrt(ds), 0.0) : t_back;
	}
	if (t_end <= t_in) discard;
	vec3 across = vec3(-axis.z, 0.0, axis.x);
	float step_len = (t_end - t_in) / float(STEPS);
	// Each pixel starts a little differently along its line (no banding).
	float jitter = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))) + TIME * 0.618);
	float g = forward, g2 = g * g;
	float glow = 0.0, sparkle = 0.0, gloom = 0.0, spine = 0.0;
	vec3 scattered = vec3(0.0);
	vec3 drift = vec3(TIME * 0.11, TIME * 0.04, TIME * 0.07);
	for (int i = 0; i < STEPS; i++) {
		float t = t_in + (float(i) + jitter) * step_len;
		vec3 p = cam + d * t;
		if (clear_below && p.y <= swim_plane) continue;
		vec3 v = p - origin;
		float dist, dark;
		float l = light_at(v, across, dist, dark);
		gloom += dark * step_len;
		if (l <= 0.0) continue;
		// Seen against the way the light goes, the water scatters more of it to the eye.
		float cos_t = dot(v / dist, -d);
		float phase = (1.0 - g2) / pow(1.0 + g2 - 2.0 * g * cos_t, 1.5);
		glow += l * phase * step_len;
		if (clear_below && !passage_lighting) {
			float centerline = dot(v, axis);
			float axial_sq = max(0.0, dot(v, v) - centerline * centerline);
			float core_width = max(0.04, dist * half_angle * 0.30);
			spine += (1.0 - smoothstep(0.15, 1.75, axial_sq / (core_width * core_width))) * l * phase * step_len;
		}
		if (passage_lighting) {
			vec3 trans = optics_transmission(beam_extinction, dist) * optics_transmission(view_extinction, view_water_distance(t, cam, d));
			scattered += trans * l * phase * water_scatter * step_len / (4.0 * 3.14159265);
		}
		// Plankton: a mote in this step's cell of the water, if near the line of sight, catching the light.
		vec3 cell_at = (p + drift) * 3.2;
		vec3 cell = floor(cell_at);
		float seed = bv_hash(cell);
		if (seed > 0.95) {
			vec3 mote = (cell + 0.5 + (vec3(bv_hash(cell + 3.1), bv_hash(cell + 7.7), bv_hash(cell + 1.3)) - 0.5) * 0.7) / 3.2 - drift;
			float off = length(cross(mote - cam, d));
			float twinkle = 0.5 + 0.5 * sin(TIME * (2.0 + 3.0 * seed) + seed * 50.0);
			sparkle += l * twinkle * (1.0 - smoothstep(0.012, 0.03, off));
		}
	}
	if (passage_lighting) {
		vec3 direct = vec3(0.0);
		if (scene > 0.000001 && t_scene <= t_back + 0.05) {
			vec3 surface = cam + d * t_scene;
			vec3 incident = surface - origin;
			float metres, blocked;
			float irradiance = light_at(incident, across, metres, blocked);
			vec4 packed_normal = texture(passage_normals, SCREEN_UV);
			vec3 normal = normalize(mat3(INV_VIEW_MATRIX) * (packed_normal.xyz * 2.0 - 1.0));
			if (irradiance > 0.0 && (!clear_below || surface.y >= swim_plane)) {
				direct = passage_surface(normal, packed_normal.w, -incident / metres, -d) * irradiance
					* optics_transmission(beam_extinction, metres)
					* optics_transmission(view_extinction, view_water_distance(t_scene, cam, d));
			}
		}
		// Calibrate the scene lamp's exposure once. Biome and path data determine hue and reach.
		ALBEDO = (tint * (scattered + direct * 0.34) * 560.0 + BLACK_SUN * black_sun * gloom * 0.10
			+ tint * sparkle * 0.09) * strength;
		ALPHA = 1.0;
	} else {
		float haze = 1.0 - exp(-density * glow * (clear_below ? 1.24 : 1.0));
		float dusk = black_sun * (1.0 - exp(-density * 2.5 * gloom));
		vec3 core = clear_below ? vec3(1.0, 0.93, 0.74) * 1.22 : vec3(1.0);
		ALBEDO = mix(mix(tint, core, clamp(sparkle * 0.6 + (clear_below ? 0.44 * haze : 0.0), 0.0, 1.0)), BLACK_SUN, dusk / max(haze + dusk, 1e-4));
		ALBEDO += core * (1.0 - exp(-0.42 * spine)) * 0.85;
		ALPHA = clamp(strength * (haze + dusk + sparkle * 0.8), 0.0, 1.0);
	}
}
