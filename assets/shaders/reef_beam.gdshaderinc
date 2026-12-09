#ifndef REEF_BEAM_INC
#define REEF_BEAM_INC

#include "res://assets/shaders/her_weapon_light.gdshaderinc"

global uniform sampler2D reef_beam_field : filter_nearest, repeat_disable;
global uniform int reef_beam_count;
global uniform vec4 reef_beam_bounds;

// Each texel after the row header is a ray's stop in metres and whether it ended at the reef.
vec2 reef_ray_stop(int index, int row, int last) {
	return texelFetch(reef_beam_field, ivec2(4 + clamp(index, 0, last), row), 0).rg;
}

// Blend the visibility of nearby rays. Blending their distances would send light through the rock at a corner.
vec4 reef_ray_weights(float t) {
	float t2 = t * t, t3 = t2 * t, u = 1.0 - t;
	return vec4(u * u * u, 4.0 - 6.0 * t2 + 3.0 * t3, 1.0 + 3.0 * (t + t2 - t3), t3) / 6.0;
}

// RGB is the scattered light, or the strongest contact's tint when asking about a wall. Alpha is its coverage.
vec4 reef_beam_sample(vec2 at, bool wall_contact, out float half_height) {
	half_height = 0.0;
	if (reef_beam_count == 0 || any(lessThan(at, reef_beam_bounds.xy)) || any(greaterThan(at, reef_beam_bounds.zw))) return vec4(0.0);
	vec4 light = vec4(0.0);
	for (int row = 0; row < reef_beam_count; row++) {
		vec4 frame = texelFetch(reef_beam_field, ivec2(0, row), 0);
		vec4 beam_shape = texelFetch(reef_beam_field, ivec2(1, row), 0);
		vec2 delta = at - frame.xy;
		float along = dot(delta, frame.zw), d2 = dot(delta, delta);
		if (along <= 0.0 || d2 >= beam_shape.x * beam_shape.x) continue;
		float distance = sqrt(d2), across = dot(delta, vec2(-frame.w, frame.z));
		float angle = atan(across, along);
		float cone_half = min(1.50, beam_shape.y * (1.0 + beam_shape.z * distance / beam_shape.x));
		float side = beam_shape.w > 0.0 ? abs(across) / beam_shape.w : abs(angle) / max(cone_half, 1e-4);
		if (side >= 1.08) continue;
		vec2 fan = texelFetch(reef_beam_field, ivec2(3, row), 0).rg;
		float ray = clamp(angle / (2.0 * fan.x) + 0.5, 0.0, 1.0) * fan.y;
		int index = int(ray), last = int(fan.y);
		vec4 weights = reef_ray_weights(fract(ray));
		vec2 a = reef_ray_stop(index - 1, row, last), b = reef_ray_stop(index, row, last);
		vec2 c = reef_ray_stop(index + 1, row, last), d = reef_ray_stop(index + 2, row, last);
		vec4 gap = vec4(a.x, b.x, c.x, d.x) - distance;
		vec4 transmission = smoothstep(vec4(-0.15), vec4(0.32), gap);
		vec4 beam_colour = texelFetch(reef_beam_field, ivec2(2, row), 0);
		vec3 beam_rgb = weapon_light_colour(beam_colour.rgb);
		float cone = 1.0 - smoothstep(0.82, 1.08, side);
		float falloff = 1.0 - smoothstep(0.56, 1.0, distance / beam_shape.x);
		float power = beam_colour.a * falloff * smoothstep(0.2, 0.82, distance);

		if (wall_contact) {
			vec4 faces = vec4(a.y, b.y, c.y, d.y) * transmission * (1.0 - smoothstep(vec4(0.32), vec4(1.38), gap));
			float contact = dot(weights, faces) * power * cone;
			if (contact > light.a) {
				float section_radius = beam_shape.w > 0.0 ? beam_shape.w : along * tan(cone_half);
				float height_sq = min(section_radius * section_radius - across * across, beam_shape.x * beam_shape.x - d2);
				half_height = min(4.0, sqrt(max(0.0, height_sq)));
				light = vec4(beam_rgb, contact);
			}
		} else {
			float visible = power * dot(weights, transmission);
			// The whole cone catches light in the water. A narrow, soft band reads along either shoulder of the cone.
			float core = 1.0 - smoothstep(0.07, 0.83, side);
			float rim = smoothstep(0.77, 0.93, side) * (1.0 - smoothstep(0.93, 1.08, side));
			float glow = visible * ((0.105 + 0.06 * core) * cone + 0.064 * rim);
			light = max(light, vec4(beam_rgb * glow, visible * cone));
		}
	}
	return light;
}

vec4 reef_beam_light(vec2 at) {
	float half_height;
	return reef_beam_sample(at, false, half_height);
}

#endif
