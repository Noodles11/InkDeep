#ifndef REEF_BEAM_CONTACT_INC
#define REEF_BEAM_CONTACT_INC

#include "res://assets/shaders/reef_beam.gdshaderinc"

// Project a tapered cross-section onto the lit edge. The receiving surface provides its own face shading.
vec2 reef_beam_contact_profile(float distance_to_wall, float half_height) {
	float width_m = min(0.88, 0.045 + 0.24 * half_height);
	float lip = 1.0 - smoothstep(0.12 * width_m, width_m, distance_to_wall);
	float halo = 1.0 - smoothstep(width_m * 0.25, min(2.15, width_m + 0.24 * half_height + 0.13), distance_to_wall);
	return vec2(lip, halo * halo);
}

float reef_beam_contact_strength(float light, float half_height) {
	return light * smoothstep(0.02, 0.32, half_height);
}

float reef_beam_contact_reflection(vec2 profile, float face, float strength) {
	return strength * (0.66 * profile.x + 0.46 * face * (1.0 - profile.x) + 0.24 * profile.y);
}

#endif
