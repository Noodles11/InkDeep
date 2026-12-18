#include "res://assets/shaders/pearl_glow.gdshaderinc"

// The way the clam opens (world xz, unit), and the cone's half-angle and its soft edge.
uniform vec2 facing = vec2(0.0, 1.0);
uniform float half_angle = 1.0472;
uniform float edge = 0.2;
uniform float reach = 15.0;

vec3 pearl_floor_paint() {
	vec2 off = glow_world.xz - glow_pos.xz;
	float d = length(off);
	float ang = acos(clamp(dot(off / max(d, 1e-4), facing), -1.0, 1.0));
	float cone = 1.0 - smoothstep(half_angle - edge, half_angle + edge, ang);
	cone *= smoothstep(0.6, 1.4, d);
	cone *= 1.0 - smoothstep(reach * 0.45, reach * 0.95, d);
	return pearl_glow(glow_world) * cone * 0.9;
}
