#include "res://assets/shaders/her_burn.gdshaderinc"
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
#include "res://assets/shaders/reef_darkness.gdshaderinc"
#else
#include "res://assets/shaders/boss_paper_vertex.gdshaderinc"
#endif

instance uniform float ember = 0.4;
instance uniform float wobble = 1.0;
instance uniform float seed = 0.0;
instance uniform float swell = 0.0;
instance uniform float fade = 1.0;
uniform vec3 ember_color : source_color = vec3(1.0, 0.42, 0.16);
// One body's own ember (alpha 1 to use it): a lesser murkling's carries its fish's old colour.
instance uniform vec4 ember_tint = vec4(0.0);
uniform vec3 rim_color : source_color = vec3(0.34, 0.09, 0.6);
// A kind's own base colour (alpha: how much of it): its skin under the ink and its rim (murklings stay ink-black).
instance uniform vec4 skin = vec4(0.0);
instance uniform vec3 aim = vec3(0.0, 0.0, 1.0);
instance uniform float pull = 0.0;
instance uniform float bud = 0.0;
instance uniform float drip = 0.0;
// Struck by her light (1 at the hit, fading): the outline flashes bright.
instance uniform float hit = 0.0;
// How far her light has worn it down (1 − its corruption left; 0 while full): the outline stays, thickening.
instance uniform float worn = 0.0;

uniform bool paper_vertices = false;
varying vec3 v_dir;

void vertex() {
#ifdef PAPER_CANVAS
	vec3 surface = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	vec3 normal = CUSTOM0.yzw;
#else
	vec3 surface = paper_vertices ? vec3(VERTEX.x, CUSTOM0.x, VERTEX.y) : boss_position(VERTEX, CUSTOM0.x);
	vec3 normal = NORMAL;
#endif
	v_dir = surface;
	vec3 p = normalize(surface);
	float t = TIME;
	float d = sin(t * 3.1 + seed * 5.1) * p.x * p.z * 1.1 + sin(t * 2.3 + seed * 2.7) * (p.x * p.x - p.z * p.z) * 0.8
		+ sin(t * 4.1 + seed * 1.3) * p.y * p.x * 0.7 + sin(t * 1.7 + seed) * (3.0 * p.y * p.y - 1.0) * 0.3;
	surface += normal * (d * 0.09 * wobble + swell * 0.18);
	if (pull != 0.0 || bud > 0.0 || drip > 0.0) {
		vec3 A = normalize(aim);
		float a = dot(p, A);
		vec3 lateral = surface - A * dot(surface, A);
		// The slingshot, bent in the water's plane: drawn back, it bows into a C (its middle hauled back, its tips left
		// reaching toward its aim), thinned along its aim, shivering with the strain; snapping, it whips through into the
		// opposite arc, its middle flung forward. P runs across the aim.
		vec3 P = normalize(vec3(-A.z, 0.0, A.x));
		float l = clamp(dot(surface, P), -1.0, 1.0);
		float arch = 1.0 - l * l;
		float back = max(-pull, 0.0), fwd = max(pull, 0.0);
		surface -= A * back * arch * (0.8 + 1.5 * max(a, 0.0));
		surface -= A * dot(surface, A) * back * 0.3;
		surface += P * l * back * 0.3;
		surface.y *= 1.0 - 0.15 * back;
		surface += normal * sin(TIME * 70.0 + seed * 9.0 + dot(p, vec3(5.0, 3.0, 4.0))) * 0.08 * back * back;
		surface += A * fwd * arch * (0.8 + 1.4 * max(-a, 0.0));
		surface -= A * dot(surface, A) * fwd * 0.2;
		surface += P * l * fwd * 0.12;
		// The piece of itself it throws, swelling out of its front: a knob on a narrowing neck.
		surface += A * bud * 0.7 * smoothstep(0.55, 1.0, a);
		surface -= lateral * bud * 0.45 * smoothstep(0.55, 0.85, a) * (1.0 - smoothstep(0.85, 1.0, a));
		// A throw parting from it: its back drawn out into a tapering neck, as a drop leaves a surface.
		float tail = smoothstep(0.2, 1.0, -a);
		surface -= A * drip * 1.6 * tail * tail;
		surface -= lateral * drip * 0.6 * tail;
	}
#ifdef PAPER_CANVAS
	EffectProjection projection = effect_project(surface, normal, MODEL_MATRIX[3].xy);
	effect_normal = projection.normal;
	effect_position = projection.world;
	effect_depth = projection.depth;
	VERTEX = projection.canvas;
#else
	VERTEX = surface;
#endif
}

float hash3(vec3 p) { return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453); }

void fragment() {
	// A burst eats it away in specks.
	if (fade < 1.0 && hash3(floor(v_dir * 9.0) + seed) > fade) discard;
#ifdef PAPER_CANVAS
	if (effect_back_face() || effect_hidden(SCREEN_UV)) discard;
	vec3 n = normalize(effect_normal);
	float facing = clamp(dot(n, effect_eye_direction()), 0.0, 1.0);
#else
	vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
#endif
	float fres = pow(1.0 - facing, 2.4);
	float swirl = 0.5 + 0.5 * sin(n.x * 7.0 + n.z * 5.0 + TIME * 1.6 + seed);
	vec3 albedo = vec3(0.012, 0.01, 0.018) + vec3(0.02, 0.008, 0.026) * swirl;
	albedo = mix(albedo, skin.rgb * (0.16 + 0.1 * swirl), skin.a);
	vec3 rim = mix(rim_color, skin.rgb, skin.a);
	// Matte rubber: rough, a weak broad sheen; its skin finely dimpled, as if tacky.
	vec3 dimple = vec3(hash3(floor(v_dir * 26.0) + seed), hash3(floor(v_dir * 26.0) + seed + 3.1), hash3(floor(v_dir * 26.0) + seed + 7.7)) - 0.5;
	vec3 fine = vec3(hash3(floor(v_dir * 61.0) + seed + 1.3), hash3(floor(v_dir * 61.0) + seed + 5.9), hash3(floor(v_dir * 61.0) + seed + 9.2)) - 0.5;
#ifndef PAPER_CANVAS
	NORMAL = normalize(NORMAL + (dimple * 0.22 + fine * 0.1) * (1.0 - fres));
	SPECULAR = 0.22;
#endif
	float flicker = 0.7 + 0.3 * sin(TIME * 7.0 + seed * 3.0) * sin(TIME * 4.3 + seed);
	vec3 glow = ember_tint.a > 0.5 ? ember_tint.rgb : ember_color;
	// Its rim glows in its colour, brighter for a coloured kind, so it reads in the dark depths.
	// A soft rim (no hard polished edge).
	float soft_rim = pow(1.0 - facing, 1.7);
	vec3 emission = rim * soft_rim * (0.32 + 0.15 * swirl + swell * 0.8) * (1.0 + 1.0 * skin.a) + rim * skin.a * 0.06 + glow * pow(facing, 6.0) * ember * flicker * 1.4;
	// Her light's outline along the silhouette: thin at first, thicker the less corruption is left (at most about a
	// fifth of its radius), flashing bright on each hit.
	if (worn > 0.0 || hit > 0.0) {
		float edge = mix(0.72, 0.42, clamp(worn, 0.0, 1.0));
		float line = smoothstep(edge, edge + 0.2, 1.0 - facing);
		float strength = (worn > 0.0 ? 1.1 + 0.9 * worn : 0.0) + hit * 3.0;
		emission += vec3(1.0, 0.93, 0.75) * line * strength;
	}
	float rough = 0.72;
#ifdef PAPER_CANVAS
	her_burn_paint(effect_position, n, seed, 1.0, albedo, emission, rough);
	vec4 lamps = reef_darkness_on ? reef_point_light(effect_position.xz) : vec4(0.0);
	float sky = reef_darkness_on ? reef_sky(effect_position.xz) : 1.0;
	vec3 pigment = albedo * (vec3(0.20 + 0.54 * sky) + lamps.rgb * 0.22) + emission;
	COLOR = vec4(paper_actor_display(pigment), 1.0);
#else
	her_burn_paint((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, n, seed, 1.0, albedo, emission, rough);
	ALBEDO = albedo;
	EMISSION = emission;
	ROUGHNESS = rough;
#endif
}
