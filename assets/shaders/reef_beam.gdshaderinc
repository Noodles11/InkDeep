#ifndef REEF_BEAM_INC
#define REEF_BEAM_INC

#include "res://assets/shaders/her_weapon_light.gdshaderinc"
#include "res://assets/shaders/beam_reach.gdshaderinc"

global uniform sampler2D reef_beam_field : filter_nearest, repeat_disable;
global uniform int reef_beam_count;
global uniform vec4 reef_beam_bounds;

// Each ray stores its stop in metres, whether it hit the reef, the tapered half-height on that wall, and (in a fan drawn
// from several of her rays of different colours) its colour packed 8 bits a channel, plus one (0: the row's colour).
vec4 reef_ray_stop(int index, int row, int last) {
	return texelFetch(reef_beam_field, ivec2(4 + clamp(index, 0, last), row), 0);
}

vec3 reef_ray_colour(float packed) {
	int p = int(packed + 0.5) - 1;
	return vec3(float((p >> 16) & 255), float((p >> 8) & 255), float(p & 255)) / 255.0;
}

// Blend the visibility of nearby rays. Blending their distances would send light through the rock at a corner.
vec4 reef_ray_weights(float t) {
	float t2 = t * t, t3 = t2 * t, u = 1.0 - t;
	return vec4(u * u * u, 4.0 - 6.0 * t2 + 3.0 * t3, 1.0 + 3.0 * (t + t2 - t3), t3) / 6.0;
}

const float WIDE_BEAM = 1.50;
bool reef_beam_in_bounds(vec2 at) {
	return reef_beam_count > 0 && all(greaterThanEqual(at, reef_beam_bounds.xy)) && all(lessThanEqual(at, reef_beam_bounds.zw));
}

// At a wall: RGB is the contact's tint, alpha its coverage, half_height the tapered contact's. In the water: RGB is the
// beam's colour, alpha how much of its light gets here, and half_height is reused for the point's side across the cone
// (0 on its axis, 1 at its edge), so reef_beam_light can shade a split beam's overlapping rays as one fan.
vec4 reef_beam_sample(vec2 at, int row, bool wall_contact, out float half_height) {
	half_height = 0.0;
	vec4 frame = texelFetch(reef_beam_field, ivec2(0, row), 0);
	vec4 beam_shape = texelFetch(reef_beam_field, ivec2(1, row), 0);
	vec2 delta = at - frame.xy;
	float along = dot(delta, frame.zw), d2 = dot(delta, delta);
	// (0.412.0) Past WIDE_BEAM it may open right round her: her whirl's round light, with neither axis nor edge.
	bool wide = beam_shape.y > WIDE_BEAM;
	if (along <= 0.0 && !wide || d2 >= beam_shape.x * beam_shape.x) return vec4(0.0);
	float distance = sqrt(d2), across = dot(delta, vec2(-frame.w, frame.z));
	float angle = atan(across, along);
	float cone_half = min(wide ? PI : WIDE_BEAM, beam_shape.y * (1.0 + beam_shape.z * distance / beam_shape.x));
	float side = beam_shape.w > 0.0 ? abs(across) / beam_shape.w : abs(angle) / max(cone_half, 1e-4);
	if (wide) side *= 1.0 - 0.6 * smoothstep(2.2, 3.1, beam_shape.y);
	if (side >= 1.08) return vec4(0.0);
	vec4 fan = texelFetch(reef_beam_field, ivec2(3, row), 0);
	float ray = clamp(angle / (2.0 * fan.x) + 0.5, 0.0, 1.0) * fan.y;
	int index = int(ray), last = int(fan.y);
	vec4 weights = reef_ray_weights(fract(ray));
	vec4 a = reef_ray_stop(index - 1, row, last), b = reef_ray_stop(index, row, last);
	vec4 c = reef_ray_stop(index + 1, row, last), d = reef_ray_stop(index + 2, row, last);
	vec4 gap = vec4(a.x, b.x, c.x, d.x) - distance;
	vec4 transmission = smoothstep(vec4(-0.15), vec4(0.32), gap);
	vec4 beam_colour = texelFetch(reef_beam_field, ivec2(2, row), 0);
	vec3 beam_rgb = b.w > 0.5 ? weights.x * reef_ray_colour(a.w) + weights.y * reef_ray_colour(b.w)
		+ weights.z * reef_ray_colour(c.w) + weights.w * reef_ray_colour(d.w) : beam_colour.rgb;
	if (fan.w < 0.5) beam_rgb = weapon_light_colour(beam_rgb);
	float cone = 1.0 - smoothstep(0.82, 1.08, side);
	float falloff = 1.0 - smoothstep(0.56, 1.0, distance / beam_shape.x);
	float power = beam_colour.a * falloff * smoothstep(0.2, 0.82, distance);
#ifndef BEAM_NO_REACH
	// (0.380.0) Brighter and tighter the nearer what it lights is to her bell (beam_reach): far off, its edge softens in.
	float reach = distance / beam_shape.x;
	power *= beam_reach_power(reach) * mix(1.0, 1.0 - smoothstep(0.25, 1.0, side), 0.8 * beam_reach_spread(reach));
#endif

	if (wall_contact) {
		vec4 faces = vec4(a.y, b.y, c.y, d.y) * transmission * (1.0 - smoothstep(vec4(0.32), vec4(1.38), gap));
		vec4 contact_weights = weights * faces;
		float contact = dot(contact_weights, vec4(1.0));
		half_height = dot(contact_weights, vec4(a.z, b.z, c.z, d.z)) / max(contact, 1e-4);
		return vec4(beam_rgb, contact * power * cone);
	}

	half_height = side;
	return vec4(beam_rgb, power * dot(weights, transmission));
}

// Her beam split into rays (her pearls' multishot) is lit as one fan: the shoulder band and the soft edge are the
// union's (the side nearest any ray's axis), the rays' cores add up to one even middle, and their colours blend by how
// much each covers. Taking the brightest ray instead drew each ray's shoulder inside the next as a seam.
// (0.300.0) The rays born where her light meets a wall (column 3's z, ReefBeamField) are lit apart: fainter (BORN_GLOW),
// their edges crisp as hers (0.301.0: only the last fifth fades), where they cross a soft sum that only glows a little
// brighter (no hard step), and under her own
// beam: where hers lights the water they do not show.
// (`shone_hue`, not `hue`: an includer's own uniform of that name, a lumen's, would be taken for it.)
const float BORN_GLOW = 1.0, BORN_SUM = 0.3;
vec4 reef_beam_light(vec2 at, out vec3 shone_hue) {
	shone_hue = vec3(0.0);
	if (!reef_beam_in_bounds(at)) return vec4(0.0);
	float visible = 0.0, side = 2.0, core = 0.0, weight = 0.0;
	vec3 rgb = vec3(0.0);
	float born_glow = 0.0, born_cover = 0.0;
	vec3 born_rgb = vec3(0.0);
	for (int row = 0; row < reef_beam_count; row++) {
		float ray_side;
		vec4 ray = reef_beam_sample(at, row, false, ray_side);
		if (ray.a <= 0.0) continue;
		if (texelFetch(reef_beam_field, ivec2(3, row), 0).b > 0.5) {
			float soft = 1.0 - smoothstep(0.78, 1.08, ray_side);
			float g = ray.a * soft * (0.105 + 0.06 * (1.0 - smoothstep(0.07, 0.83, ray_side)));
			born_glow += g;
			born_cover = max(born_cover, ray.a * soft);
			born_rgb += ray.rgb * g;
			continue;
		}
		float cover = ray.a * (1.0 - smoothstep(0.82, 1.08, ray_side));
		visible = max(visible, ray.a);
		side = min(side, ray_side);
		core += 1.0 - smoothstep(0.07, 0.83, ray_side);
		rgb += ray.rgb * cover;
		weight += cover;
	}
	float glow = 0.0, own = 0.0;
	if (visible > 0.0) {
		// The whole cone catches light in the water. A narrow, soft band reads along either shoulder of the cone.
		float cone = 1.0 - smoothstep(0.82, 1.08, side);
		float rim = smoothstep(0.77, 0.93, side) * (1.0 - smoothstep(0.93, 1.08, side));
		glow = visible * ((0.105 + 0.06 * min(core, 1.0)) * cone + 0.064 * rim);
		own = visible * cone;
		shone_hue = rgb / max(weight, 1e-4);
	}
	if (born_glow <= 0.0) return visible > 0.0 ? vec4(shone_hue * glow, own) : vec4(0.0);
	float under = BORN_GLOW * (1.0 - clamp(own, 0.0, 1.0));
	float born = under * BORN_SUM * (1.0 - exp(-born_glow / BORN_SUM));
	vec3 born_hue = born_rgb / born_glow;
	shone_hue = (shone_hue * glow + born_hue * born) / max(glow + born, 1e-4);
	return vec4(shone_hue * glow + born_hue * born, max(own, under * born_cover));
}

// How much of her beam's light gets to a point, its colour left out.
float reef_beam_strength(vec2 at) {
	vec3 shone_hue;
	return reef_beam_light(at, shone_hue).a;
}

#endif
