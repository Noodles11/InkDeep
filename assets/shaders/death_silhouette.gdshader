// Her death (0.158.0; DeathVeil): her silhouette, a solid bright shape over the black, drawn from a render of her body
// alone (its alpha). It comes in with the black (`shown`), then dissolves in an ordered dither (a 4x4 Bayer grid,
// dither_cell pixels a step): `dissolve` 0 is the whole shape, 1 nothing left of it.
shader_type canvas_item;

uniform float shown = 0.0;
uniform float dissolve = 0.0;
uniform vec3 colour : source_color = vec3(1.0, 0.95, 0.82);
uniform float dither_cell = 3.0;

float bayer4(vec2 p) {
	ivec2 i = ivec2(mod(p, 4.0));
	int b[16] = int[](0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
	return (float(b[i.y * 4 + i.x]) + 0.5) / 16.0;
}

void fragment() {
	if (texture(TEXTURE, UV).a < 0.04) discard;
	if (bayer4(floor(FRAGCOORD.xy / dither_cell)) < dissolve) discard;
	COLOR = vec4(colour, shown);
}
