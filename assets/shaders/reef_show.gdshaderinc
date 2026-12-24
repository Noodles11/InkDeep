// The showcase reef (docs/VISUAL-SHOWCASE.md): her light shows the reef.
//
// Outside her light the reef is the drawn look's dim, drained silhouettes. Where her light falls — her aura round her,
// her beam along its cone, both cut off by the rock between (her_sight, light_field.gdshaderinc) — the reef shows as
// it is: its rock, its crust and its sand in their own colours, lit from where she is. So she paints the reef with her
// light as she swims and looks about.
//
// The reef wakes as she seals its leaks (reef_wake, 0 none to 1 all): a share of that showing stays everywhere, the
// more the more leaks are sealed. Each sealed leak sends a wave of her light out across the reef from where it was
// (reef_wave), and the reef behind the wave's front is as awake as it will be once the wave has passed.
//
//   reef_showcase   1 on a showcase reef, 0 elsewhere (every function here is 0 then)
//   her_show_aura   her aura (world xyz) and its reach (w; 0 none)
//   her_beam_show   her beam's origin (world xyz) and its full reach (w; 0 off)
//   her_show_dir    its direction (x, z in xz), how far it has eased on (y, 0..1), its half-angle (w, radians)
//   her_show_light  her light's colour
//   reef_wake       how awake the reef is (0..1)
//   reef_wave       a wave's middle (xy: world xz), its front's radius (z; 0 none) and how awake the reef is behind it (w)
//   her_beam_shadow where her own beam's light gets to (BeamShadow: each ray's reach past the creatures (g), a share of her_beam_frame.w; x
//                   across the cone, y up it, ±her_beam_axis.z radians), from her_beam_frame.xyz along her_beam_axis.xy
//                   (world xz; w 0: off)
#ifndef REEF_SHOW_INC
#define REEF_SHOW_INC

#include "res://assets/shaders/light_field.gdshaderinc"
#include "res://assets/shaders/reef_darkness.gdshaderinc"

global uniform float reef_showcase;
global uniform float passage_lamp_power;
global uniform vec4 her_show_aura;
global uniform vec4 her_beam_show;
global uniform vec4 her_show_dir;
global uniform vec3 her_show_light;
global uniform float reef_wake;
global uniform vec4 reef_wave;
global uniform sampler2D her_beam_shadow : filter_linear, repeat_disable;
global uniform vec4 her_beam_frame;
global uniform vec4 her_beam_axis;

// Her aura's light on a point (0..1): full round her, fading to its reach, only where it gets to.
float rs_aura(vec3 p) {
	if (her_show_aura.w <= 0.0) return 0.0;
	float d = distance(p.xz, her_show_aura.xz);
	return (1.0 - smoothstep(her_show_aura.w * 0.4, her_show_aura.w * 1.15, d)) * her_sight(p);
}

// How much of her own beam's light gets to a point of the reef (0..1): 0 in the shadow of a creature's body in its
// way, soft at the shadow's edge; 1 outside her own beam's grid (another ray's light). Her light
// on the reef is laid over it from above (rs_beam), so its shadows are too: the ray across her plane at the point's
// side, cast straight down onto it.
float rs_beam_shadow(vec3 p) {
	if (her_beam_axis.w <= 0.0) return 1.0;
	vec3 v = p - her_beam_frame.xyz;
	vec3 a = vec3(her_beam_axis.x, 0.0, her_beam_axis.y), across = vec3(-a.z, 0.0, a.x);
	float x = dot(v, a), z = dot(v, across), dist = length(vec2(x, z));
	if (x <= 0.0) return 1.0;
	float u = atan(z, x) / (2.0 * her_beam_axis.z) + 0.5;
	if (u < 0.0 || u > 1.0) return 1.0;
	float soft = 0.2 + 0.05 * dist;
	if (passage_clear_water) soft *= mix(0.90, 0.38, clamp(reef_menace * 1.2, 0.0, 1.0));
	// (The creatures' shadows only: the rock's is her_sight's.)
	// (Lit right up to the creature, its softness behind it: 0.275.0.)
	return smoothstep(-soft, 0.0, texture(her_beam_shadow, vec2(u, 0.5)).g * her_beam_frame.w - dist);
}

// Matches BeamView.OriginLift. The directed lamp never paints a second shape on the seabed.
const float RS_BEAM_LIFT = 0.3;

// The light at a point in the actual cone or lance, cut off by walls and creatures.
float rs_beam(vec3 p) {
	if (her_beam_show.w <= 0.0 || her_show_dir.y <= 0.0) return 0.0;
	vec3 to = p - her_beam_show.xyz;
	if (passage_clear_water && to.y < -RS_BEAM_LIFT) return 0.0;
	if (!passage_clear_water) to.y = 0.0;
	vec2 heading = normalize(her_show_dir.xz);
	vec3 axis = vec3(heading.x, 0.0, heading.y);
	float along = dot(to, axis);
	if (passage_clear_water && her_lance_radius > 0.0) {
		if (along <= 0.0 || along >= her_beam_show.w) return 0.0;
		float across = length(to - axis * along);
		float stripe = 1.0 - smoothstep(0.45 * her_lance_radius, her_lance_radius, across);
		return stripe * (1.0 - 0.55 * along / her_beam_show.w) * her_show_dir.y * her_sight(p);
	}
	float d = length(to);
	if (d >= her_beam_show.w) return 0.0;
	float angle = acos(clamp(along / max(d, 1e-3), -1.0, 1.0));
	// (Its cone alone, right up to her bell: no lit disc round her, only what lies ahead of her in it.)
	float inner = passage_clear_water ? mix(0.58, 0.85, clamp(reef_menace * 1.2, 0.0, 1.0)) : 0.6;
	float cone = 1.0 - smoothstep(her_show_dir.w * inner, her_show_dir.w * 1.1, angle);
	cone *= smoothstep(0.15, 0.9, d);
	// (Fading out to nothing over its last stretch, so no edge shows where it ends.)
	float fall = pow(1.0 - d / her_beam_show.w, 0.9) * (1.0 - smoothstep(her_beam_show.w * 0.55, her_beam_show.w, d));
	return cone * fall * her_show_dir.y * her_sight(p) * rs_beam_shadow(p);
}

// Where a point of the reef shows on her plane, as the eye sees it from the camera (cam): the point of her plane on the
// same line of sight. Her light lies on her plane; what lies under it (or over it) is lit as the eye sees it lit, so
// the light on the reef falls on the screen just where her beam and her glow are, not laid straight down under them
// (on the tilted view that would show as a pale shape below the beam).
// Orthographic views use the eye on a pixel's own view ray.
vec3 rs_eye(vec3 p, vec3 cam, mat4 iv, mat4 proj) {
	if (proj[3][3] < 0.5) return cam;
	vec3 towards_eye = iv[2].xyz;
	return p + towards_eye * dot(cam - p, towards_eye);
}

vec3 rs_seen(vec3 p, vec3 cam) {
	float plane = her_show_aura.w > 0.0 ? her_show_aura.y : her_beam_show.y;
	vec3 d = p - cam;
	if (abs(d.y) < 1e-3) return p;
	return p + d * ((plane - p.y) / d.y);
}

// Her light's reach up and down (0..1): a cone on her plane, it lights the rock rising a little above her (walls, a ledge)
// and all that lies below, never what stands high over her (an arch's top, a cave's roof: RS_HIGH_FROM–RS_HIGH_TO
// metres above her plane it fades out).
const float RS_HIGH_FROM = 2.6, RS_HIGH_TO = 4.0;
// (Her plane above the swim level: LevelMap.SwimBand.)
const float RS_PLANE = 0.7;
float rs_height(vec3 p, float plane) {
	return 1.0 - smoothstep(plane + RS_HIGH_FROM, plane + RS_HIGH_TO, p.y);
}

// How much of her light falls on a point (0..1): her aura's or her beam's, where the eye sees it on her plane.
float reef_lit(vec3 p, vec3 cam) {
	if (reef_showcase <= 0.0) return 0.0;
	float plane = her_show_aura.w > 0.0 ? her_show_aura.y : her_beam_show.y;
	if (reef_darkness_on) return reef_beam_strength(p.xz) * rs_height(p, plane);
	if (passage_clear_water) {
		float light = her_show_aura.w > 0.0 ? 1.5 * her_reach(p) : rs_beam(p);
		return light * sqrt(passage_lamp_power) * rs_height(p, plane);
	}
	vec3 q = rs_seen(p, cam);
	return max(rs_aura(q), rs_beam(q)) * rs_height(p, plane);
}

// How awake the reef is at a point (0..1): behind a wave's front, as awake as the wave leaves it.
float reef_awake(vec3 p) {
	if (reef_showcase <= 0.0) return 0.0;
	float w = reef_wake;
	if (reef_wave.z > 0.0 && distance(p.xz, reef_wave.xy) < reef_wave.z) w = max(w, reef_wave.w);
	return w;
}

// A wave's front over a point (0..1): a band of her light a few metres deep behind its edge, fading as it runs out.
float reef_wave_front(vec3 p) {
	if (reef_showcase <= 0.0 || reef_wave.z <= 0.0) return 0.0;
	float d = distance(p.xz, reef_wave.xy);
	float band = smoothstep(reef_wave.z - 7.0, reef_wave.z - 0.8, d) * (1.0 - smoothstep(reef_wave.z - 0.8, reef_wave.z, d));
	return band * (1.0 - smoothstep(70.0, 170.0, reef_wave.z));
}

float reef_exposure(vec3 p, float lit) {
	float awake = reef_awake(p);
	awake *= 0.5 + 0.5 * smoothstep(0.9, 1.0, awake);
	return clamp(max(lit, max(awake, reef_wave_front(p))), 0.0, 1.0);
}

// Her light and the colour the reef has recovered as it wakes.
float reef_show(vec3 p, vec3 cam) {
	return reef_exposure(p, reef_lit(p, cam));
}

#endif
