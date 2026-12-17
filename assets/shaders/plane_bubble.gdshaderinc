// The body of plane_bubble.gdshader and vault_bubble.gdshader (each its own render_mode).

instance uniform float fade = 1.0;
instance uniform float rainbow = 0.0;
instance uniform float ink = 0.0;
instance uniform float seed = 0.0;
instance uniform float wobble = 0.0;
instance uniform vec4 hole = vec4(0.0, 1.0, 0.0, 0.0);
instance uniform float lantern = 0.0;
instance uniform float warmth = 0.0;
// In the dark (a bubble vault out of her light, VaultView): 1 its film all but unseen, only a faint pale light of its
// own left (as the water under her plane swallows what she does not light); 0 as it is.
instance uniform float dark = 0.0;
// (0.149.0) A soap film (a bubble vault, VaultView): slow swirling bands of thin-film colour over it, brighter toward
// its rim; still faintly there in the dark (its outline and colours, never a glow).
instance uniform float soap = 0.0;
// (0.162.0) Out of focus (a bubble vault out of her reach, VaultView): 1 its rim spread soft, no glint, its swirls
// and edge washed out and its film fainter, as a thing well off her plane looks; 0 sharp.
instance uniform float blur = 0.0;
// (0.169.0) Dissolving (a bubble vault risen past her reach, VaultView): 0 whole .. 1 gone, in an ordered dither.
instance uniform float dissolve = 0.0;
/// How far in from its silhouette a soap film fades out (in the facing term: 0 at the edge, 1 facing the eye).
uniform float soap_edge = 0.35;
uniform float base_light = 0.0;
uniform bool paper_cap = false;
uniform bool paper_surface = false;
// Her light (HerColor.cs, data/clementine_color.cfg).
global uniform vec3 her_light;
#define gold her_light
const float CORE_MAX = 1.12;

varying vec3 dir_local;
#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
instance uniform vec2 film_elevation;
varying vec3 film_normal;
varying vec2 film_screen_normal;
varying float film_height;
#endif

void vertex() {
#ifdef PAPER_CANVAS
	vec3 normal = CUSTOM0.xyz;
	vec3 p = vec3(VERTEX.x, normal.y, VERTEX.y);
	dir_local = p;
#else
	// The paper film only needs the face visible from above. Its normal gives the height of the unit cap.
	if (paper_cap) VERTEX = vec3(VERTEX.x, max(NORMAL.y, 0.0), VERTEX.y);
	if (paper_surface) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	// VERTEX is now its own direction from the centre.
	dir_local = VERTEX;
	vec3 p = VERTEX;
#endif
	float t = TIME;
	float d = sin(t * 6.3 + seed * 5.1) * p.x * p.z * 1.2
		+ sin(t * 5.1 + seed * 2.7) * (p.x * p.x - p.z * p.z) * 0.9
		+ sin(t * 7.7 + seed * 1.3) * p.y * p.x * 0.8
		+ sin(t * 9.4 + seed * 3.9) * p.x * p.y * p.z * 2.0
		+ sin(t * 4.2 + seed * 0.7) * (3.0 * p.y * p.y - 1.0) * 0.35;
#ifdef PAPER_CANVAS
	vec3 moved = p + normal * d * 0.075 * wobble;
	VERTEX = moved.xz;
	float elevation_scale = max(film_elevation.y, 0.0001);
	film_height = film_elevation.x + moved.y * elevation_scale;
	mat2 basis = mat2(MODEL_MATRIX[0].xy, MODEL_MATRIX[1].xy);
	vec2 outward = transpose(inverse(basis)) * normal.xz;
	film_normal = vec3(outward.x, normal.y / elevation_scale, outward.y);
	film_screen_normal = mat2(CANVAS_MATRIX[0].xy, CANVAS_MATRIX[1].xy) * outward / max(length(CANVAS_MATRIX[0].xy), 0.001);
#else
	VERTEX += NORMAL * d * 0.075 * wobble;
#endif
}
uniform vec3 tint : source_color = vec3(0.86, 0.95, 1.0);

void fragment() {
#ifdef PAPER_CANVAS
#ifndef PAPER_VAULT
	if (paper_actor_hidden(SCREEN_UV, film_height)) discard;
#endif
	vec3 n = normalize(film_normal);
	vec3 portrait = normalize(vec3(film_screen_normal.x, -film_screen_normal.y, film_normal.y));
	float facing = clamp(n.y, 0.0, 1.0);
#else
	vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	vec3 portrait = NORMAL;
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
#endif
	vec3 pigment;
	float opacity;
	if (dissolve > 0.0) {
		const float bayer[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
		ivec2 c = ivec2(mod(FRAGCOORD.xy, 4.0));
		if ((bayer[c.x + c.y * 4] + 0.5) / 16.0 < dissolve) discard;
	}
	// The tear: everything within the hole's reach of the struck point is gone; just outside it the rim shines.
	float gap = 0.0;
	if (hole.w > 0.0) {
		float reach = 1.0 - 2.0 * hole.w;
		gap = dot(normalize(dir_local), normalize(hole.xyz)) - reach;
		if (gap > 0.0) discard;
	}
	float torn_rim = hole.w > 0.0 ? 1.0 - smoothstep(0.0, 0.22, -gap) : 0.0;
	float rim = pow(1.0 - facing, mix(2.2, 0.9, blur)) * mix(1.0, 0.5, blur);
	vec3 irid = 0.5 + 0.5 * cos(6.2831 * (rim * 1.4 + vec3(0.0, 0.33, 0.67)));
	float glint = smoothstep(0.9, 0.97, dot(portrait, normalize(vec3(-0.45, 0.55, 0.7)))) * (1.0 - blur);
	vec3 spectrum = 0.5 + 0.5 * cos(6.2831 * (n.x * 0.6 + n.z * 0.4 + rim * 0.8 - TIME * 0.6 + vec3(0.0, 0.33, 0.67)));
	vec3 base = mix(tint, irid, 0.3 * rim);
	pigment = mix(base, spectrum * 1.25, rainbow * (0.45 + 0.5 * rim)) + vec3(glint);
	opacity = clamp((0.07 + 0.8 * rim + glint + rainbow * 0.22) * fade, 0.0, 1.0);
	// Ink: a swirling dark heart, the rim tinged violet.
	float swirl = 0.5 + 0.5 * sin(n.x * 9.0 + n.z * 7.0 + TIME * 3.0);
	vec3 heart = mix(vec3(0.07, 0.02, 0.12), vec3(0.3, 0.1, 0.45), swirl * 0.6);
	pigment = mix(pigment, mix(heart, vec3(0.75, 0.45, 1.0), rim), ink);
	opacity = mix(opacity, clamp((0.72 - 0.3 * rim + 0.6 * rim * rim + glint) * fade, 0.0, 1.0), ink);
	// The lantern: a hot point in the middle (facing the eye), a soft warm fill through the film, the rim left to
	// the iridescence. A maxed bubble is a small white-gold star; the rainbow above becomes its corona.
	float lamp = lantern + base_light;
	if (lamp > 0.0) {
		float core = pow(facing, 5.0);
		float fill = pow(facing, 1.6);
		vec3 hue = mix(gold, vec3(1.0, 0.95, 0.84), clamp(warmth, 0.0, 1.0));
		vec3 glow = hue * (1.15 * core + 0.32 * fill) * lamp * (1.0 - 0.75 * ink);
		pigment = min(pigment * (1.0 - 0.6 * fill * min(lamp, 1.0)) + glow, vec3(CORE_MAX));
		opacity = max(opacity, clamp((0.95 * core + 0.3 * fill) * min(lamp * 1.5, 1.0), 0.0, 1.0) * fade);
	}
	pigment = mix(pigment, vec3(1.0, 1.0, 0.97), torn_rim * 0.85);
	opacity = max(opacity, torn_rim * 0.9 * fade);
	// In the dark: the film sinks into the water, its rim a faint cold-white line of its own light.
	if (dark > 0.0) {
		pigment = mix(pigment, vec3(0.62, 0.78, 0.86) * (0.25 + 0.5 * rim), dark);
		opacity *= mix(1.0, 0.18 + 0.4 * rim, dark);
	}
	if (soap > 0.0) {
		vec3 q = normalize(dir_local);
		float swirl = sin(q.x * 5.0 + 1.6 * sin(q.z * 4.0 + TIME * 0.35 + seed) + TIME * 0.2)
			+ sin(q.z * 6.0 - q.y * 3.0 + TIME * 0.27 + seed * 2.0);
		float film = 0.5 + 0.22 * swirl + 0.6 * rim;
		vec3 bands = 0.5 + 0.5 * cos(6.2831 * (film * 1.6 + vec3(0.0, 0.33, 0.67)));
		float k = soap * (0.3 + 0.7 * rim) * mix(1.0, 0.5, dark);
		pigment = mix(pigment, bands * mix(0.95, 0.55, dark), 0.6 * k);
		opacity = max(opacity, 0.24 * k * fade);
		// (0.150.0) Its outline melts into the water: the film thins away over the last of it toward the silhouette,
		// so no hard (or faceted) cut at the mesh's edge; its brightest ring sits just inside.
		opacity *= mix(1.0, smoothstep(0.0, mix(soap_edge, 0.9, blur), facing), soap);
	}
	opacity *= 1.0 - 0.4 * blur;
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(pigment), opacity);
#else
	ALBEDO = pigment;
	ALPHA = opacity;
#endif
}
