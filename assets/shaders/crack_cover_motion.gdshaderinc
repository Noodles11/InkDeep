uniform float sink = 0.0;
uniform vec2 cover_center = vec2(0.0);
uniform float drop = 9.0;

vec4 cover_motion(vec3 point, float radius) {
	// The middle sags and turns first, then the sand sinks away from the middle outward.
	float k = smoothstep(0.0, 1.0, clamp((sink - 0.4 * radius) / 0.6, 0.0, 1.0));
	float inner = 1.0 - radius;
	float sag = sink * 1.4 * inner * inner * (1.0 - k);
	float turn = sink * 0.9 * inner;
	vec2 d = point.xz - cover_center;
	float c = cos(turn), s = sin(turn);
	point.xz = cover_center + vec2(c * d.x - s * d.y, s * d.x + c * d.y);
	point.y -= sag + k * drop;
	return vec4(point, k);
}
