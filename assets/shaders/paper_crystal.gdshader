// Cut crystal facets in the overhead view. Keep their height for lighting, shadows and the reef depth test.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 stone_colour : source_color;
uniform vec3 glow_colour : source_color;
uniform float glow_energy = 1.0;

void vertex() {
	VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
}

void fragment() {
	ALBEDO = stone_colour;
	ROUGHNESS = 0.12;
	METALLIC = 0.25;
	RIM = 0.7;
	RIM_TINT = 0.6;
	EMISSION = glow_colour * glow_energy;
}
