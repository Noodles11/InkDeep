#ifndef MENU_DISSOLVE_INC
#define MENU_DISSOLVE_INC

uniform vec2 origin = vec2(0.0);
uniform vec2 dir = vec2(1.0, 0.0);
uniform float front = -100000.0;
uniform float ragged = 26.0;
uniform vec3 burn : source_color = vec3(1.0, 0.9, 0.65);

float menu_hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

float menu_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(menu_hash(i), menu_hash(i + vec2(1.0, 0.0)), f.x),
		mix(menu_hash(i + vec2(0.0, 1.0)), menu_hash(i + vec2(1.0)), f.x), f.y);
}

float menu_dissolve(vec2 at) {
	float along = dot(at - origin, dir) + (menu_noise(at * 0.09) * 0.7 + menu_noise(at * 0.31) * 0.3 - 0.5) * 2.0 * ragged;
	return front - along;
}

float menu_burning_edge(float past) {
	return (1.0 - smoothstep(0.0, 9.0, -past)) * step(-99999.0, front);
}

#endif
