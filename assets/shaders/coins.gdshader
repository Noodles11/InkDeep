// The Treasure Shoals' spilled coins (BiomePropView, 0.205.0): polished gold that catches the water's light, a coin
// here and there glinting for a moment. A glint is small and brief: nothing here out-shines Clementine.
shader_type spatial;
render_mode cull_disabled;

uniform vec3 gold : source_color = vec3(0.94, 0.74, 0.29);
uniform float glow = 0.45;
uniform float glint = 3.0;

varying vec3 world;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

void fragment() {
	ALBEDO = gold;
	METALLIC = 1.0;
	ROUGHNESS = 0.2;
	// (A coin's patch of floor, a fifth of a metre: its own slow beat, the glint at its peak.)
	float h = hash(floor(world.xz * 5.0));
	float flash = pow(max(0.0, sin(TIME * (0.6 + h) + h * 60.0)), 80.0);
	EMISSION = gold * (glow + glint * flash);
}
