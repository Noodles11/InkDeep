#ifndef HER_WEAPON_LIGHT_INC
#define HER_WEAPON_LIGHT_INC

// Linear RGB from the F1 colour picker. Alpha carries whether the tint is set.
global uniform vec4 her_weapon_tint;

vec3 weapon_light_colour(vec3 automatic_colour) {
	return mix(automatic_colour, her_weapon_tint.rgb, her_weapon_tint.a);
}

vec3 weapon_light_core(vec3 automatic_colour) {
	return mix(automatic_colour, mix(her_weapon_tint.rgb, vec3(1.0), 0.18), her_weapon_tint.a);
}

#endif
