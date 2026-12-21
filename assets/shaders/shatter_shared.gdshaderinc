#ifdef PAPER_CANVAS
#include "res://assets/shaders/paper_effect_surface.gdshaderinc"
instance uniform float actor_y;
varying float shard_y;
varying vec3 shard_normal;
#endif

uniform bool paper_sheet = false;
uniform float age = 0.0;
uniform float life = 1.2;
// The creature's size (m) and the way the blow went (xz, unit or zero).
uniform float size = 0.6;
uniform vec2 push = vec2(0.0);
// The lumen's gold (a speck's light, PlaneSpecks.AddSpeck).
uniform vec3 glow : source_color = vec3(1.0, 0.92, 0.7);

varying float fade;
varying float crack;
varying float heat;
varying float lumen;
// (0.398.0) How far from its middle a point of the body lies (a share of its size): it burns out from there.
varying float from_middle;

// The freed lumen's light on the shards at an age: a flare as the shell breaks (ShatterView.ShowLumen), then its steady
// glow, until the shards are gone.
float sh_lumen(float t) { return (0.4 + 1.6 * exp(-t * 6.0)) * (1.0 - smoothstep(0.7 * life, life, t)); }

float sh_hash(float x) { return fract(sin(x * 127.1 + 311.7) * 43758.5453); }

mat3 sh_rotation(vec3 axis, float a) {
	float c = cos(a), s = sin(a), t = 1.0 - c;
	return mat3(
		vec3(t * axis.x * axis.x + c, t * axis.x * axis.y + s * axis.z, t * axis.x * axis.z - s * axis.y),
		vec3(t * axis.x * axis.y - s * axis.z, t * axis.y * axis.y + c, t * axis.y * axis.z + s * axis.x),
		vec3(t * axis.x * axis.z + s * axis.y, t * axis.y * axis.z - s * axis.x, t * axis.z * axis.z + c));
}

void vertex() {
#ifdef PAPER_CANVAS
	vec3 point = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	vec3 normal = CUSTOM1.xyz;
	vec2 piece = CUSTOM0.yz;
#else
	vec3 point = paper_sheet ? vec3(VERTEX.x, CUSTOM0.x, VERTEX.y) : VERTEX;
	vec3 normal = NORMAL;
	vec2 piece = UV2;
#endif
	vec3 middle = vec3(UV.x, 0.0, UV.y);
	float s = piece.x;
	crack = piece.y;
	// (0.398.0) It no longer flies apart: it stays where it fell, swelling a little as the light inside pushes out.
	from_middle = length(point.xz) / max(size, 0.05);
	point.xz *= 1.0 + 0.08 * smoothstep(0.0, life, age);
#ifdef PAPER_CANVAS
	if (projected_view) {
		EffectProjection p = effect_project(point, normal, MODEL_MATRIX[3].xy);
		VERTEX = p.canvas;
		effect_position = p.world;
		effect_normal = p.normal;
		effect_depth = p.depth;
	} else {
		VERTEX = point.xz;
		shard_y = actor_y + point.y;
		shard_normal = normal;
	}
#else
	VERTEX = point;
	NORMAL = normal;
#endif
	float from = life * (0.35 + 0.3 * sh_hash(s + 9.0));
	fade = 1.0 - smoothstep(from, life, age);
	heat = exp(-age * 7.0);
	// Lit by the lumen at the middle: the faces turned to it, falling off with distance (per vertex: flat shards).
	float d = max(length(point), 0.05);
	lumen = (max(dot(normal, -point / d), 0.0) + 0.1) * sh_lumen(age) / (1.0 + 2.0 * d * d / (size * size));
}

float sh_bayer(vec2 frag) {
	int i = int(mod(frag.x, 4.0)) + 4 * int(mod(frag.y, 4.0));
	float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void fragment() {
#ifdef PAPER_CANVAS
	if (projected_view ? effect_hidden(SCREEN_UV) : paper_actor_hidden(SCREEN_UV, shard_y)) discard;
#endif
	// (0.398.0) Its freed core burns it out from the inside: the burning reaches out from its middle to its edge over its
	// life, dithered away behind a front of the lumen's light. (Its pieces no longer fly: no cracks between them.)
	float burnt = clamp((1.75 * age / life - 0.75 * min(from_middle, 1.0)) / 0.3, 0.0, 1.0);
	float dither = sh_bayer(FRAGCOORD.xy);
	if (dither < burnt) discard;
	float front = 1.0 - smoothstep(0.0, 0.3, dither - burnt);
	// Glossy ink, drained toward ash as it goes (the corruption's colour leaving it): a sheen of her light where the
	// shell's curve turns away from the eye.
	vec3 ink = mix(vec3(0.012, 0.013, 0.018), vec3(0.1, 0.1, 0.105), 0.7 * (1.0 - fade));
#ifdef PAPER_CANVAS
	float facing = projected_view ? dot(normalize(effect_normal), effect_eye_direction()) : normalize(shard_normal).y;
#else
	float facing = dot(normalize(NORMAL), VIEW);
#endif
	float sheen = pow(1.0 - clamp(facing, 0.0, 1.0), 3.0);
	// The shell's face stays ink, lit where it turns to the lumen, white-hot along the burning front.
	vec3 colour = ink + glow * (0.12 * sheen + 1.4 * lumen + 2.4 * front * step(0.001, burnt));
#ifdef PAPER_CANVAS
	COLOR = vec4(paper_actor_display(colour), 1.0);
#else
	ALBEDO = colour;
	ALPHA = 1.0;
#endif
}
