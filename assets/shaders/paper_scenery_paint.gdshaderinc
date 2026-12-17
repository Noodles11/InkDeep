uniform vec4 paint : source_color = vec4(1.0);
uniform bool vertex_colour = false;
uniform float rough = 1.0;
uniform float metal = 0.0;
uniform float specular = 0.5;
uniform float rim = 0.0;
uniform float rim_tint = 0.0;
uniform vec3 glow : source_color = vec3(0.0);
uniform float glow_energy = 0.0;

void vertex() {
	VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
}

void fragment() {
	vec4 colour = paint * (vertex_colour ? COLOR : vec4(1.0));
	ALBEDO = colour.rgb;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = specular;
	RIM = rim;
	RIM_TINT = rim_tint;
	EMISSION = glow * glow_energy;
#ifdef SCENERY_ALPHA
	ALPHA = colour.a;
#endif
}
