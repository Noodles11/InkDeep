// A defeated creature's ink shell breaking apart (ShatterView): Voronoi shards flung out from where it was, slowed by
// the water, tumbling and sinking a little, their fresh fracture faces glowing with her light a moment, each shard then
// dithered away (a 4x4 ordered dither, its own moment). Everything moves here: the CPU sets only `age`. The lumen it
// held is freed at its middle (the model's origin; the sim's speck, ShatterView's flare) and is what lights them: its
// flare, then its glow.
// Each vertex carries its shard's middle (UV: x, z) and the shard's seed and its crack (UV2): 2 on a fracture face; on the
// shell's face 0 at its middle and 1 at its edge, so that face is ink with a hairline of light along its cracks.
shader_type spatial;
// (Drawn in the transparent pass, after the water's post (topdown_post, priority -100), as the corruption's particles
// are: the post would wash the ink in her beam's light. Solid all the same: ALPHA 1, its depth written.)
// (Unshaded: her beam's lights turned the ink white. Its sheen and its glow are its own.)
render_mode unshaded, cull_disabled, shadows_disabled, blend_mix, depth_draw_always, fog_disabled;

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
	vec3 middle = vec3(UV.x, 0.0, UV.y);
	float s = UV2.x;
	crack = UV2.y;
	vec2 away = length(middle.xz) > 1e-3 ? normalize(middle.xz) : vec2(cos(s * 6.283), sin(s * 6.283));
	// Out from the middle and on along the blow, up a little; the water's drag (k) stops it within the second.
	vec3 v = vec3(away.x, 0.0, away.y) * size * (2.4 + 1.8 * sh_hash(s + 1.0))
		+ vec3(push.x, 0.0, push.y) * size * (1.2 + 1.4 * sh_hash(s + 2.0))
		+ vec3(0.0, size * (0.4 + 1.4 * sh_hash(s + 3.0)), 0.0);
	const float k = 3.4;
	float travel = (1.0 - exp(-k * age)) / k;
	vec3 sink = vec3(0.0, -0.3 * age * age, 0.0);
	vec3 axis = normalize(vec3(sh_hash(s + 4.0) - 0.5, 0.35 * (sh_hash(s + 5.0) - 0.5), sh_hash(s + 6.0) - 0.5) + 1e-4);
	float spin = (5.0 + 7.0 * sh_hash(s + 7.0)) * travel * (sh_hash(s + 8.0) < 0.5 ? -1.0 : 1.0) / max(size, 0.3);
	mat3 r = sh_rotation(axis, spin);
	VERTEX = middle + v * travel + sink + r * (VERTEX - middle);
	NORMAL = r * NORMAL;
	float from = life * (0.35 + 0.3 * sh_hash(s + 9.0));
	fade = 1.0 - smoothstep(from, life, age);
	heat = exp(-age * 7.0);
	// Lit by the lumen at the middle: the faces turned to it, falling off with distance (per vertex: flat shards).
	float d = max(length(VERTEX), 0.05);
	lumen = (max(dot(NORMAL, -VERTEX / d), 0.0) + 0.1) * sh_lumen(age) / (1.0 + 2.0 * d * d / (size * size));
}

float sh_bayer(vec2 frag) {
	int i = int(mod(frag.x, 4.0)) + 4 * int(mod(frag.y, 4.0));
	float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void fragment() {
	// A piece cut from a creature's own body (ShatterView.BodyShards, COLOR.a 0): only its own side of its smooth border,
	// a little inside it (COLOR.r 0.5 the border), so it is a rounded chip with a crack round it.
	if (COLOR.a < 0.5 && COLOR.r < 0.56) discard;
	if (sh_bayer(FRAGCOORD.xy) >= fade) discard;
	ALPHA = 1.0;
	// Glossy ink, drained toward ash as it goes (the corruption's colour leaving it): a sheen of her light where the
	// shell's curve turns away from the eye.
	vec3 ink = mix(vec3(0.012, 0.013, 0.018), vec3(0.1, 0.1, 0.105), 0.7 * (1.0 - fade));
	float sheen = pow(1.0 - clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0), 3.0);
	// The cracks glowing a moment, cooling as the shards fly; the shell's face stays ink, lit only where it turns to the
	// lumen.
	float broken = step(1.5, crack);
	float rim = (1.0 - broken) * smoothstep(1.0 - max(2.0 * fwidth(crack), 0.01), 1.0, crack);
	ALBEDO = ink + glow * (0.12 * sheen + 1.4 * lumen + (broken * (0.04 + 1.3 * heat) + rim * (0.1 + 2.2 * heat)));
}
