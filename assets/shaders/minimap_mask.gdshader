// Cuts the minimap's square render into a disc with a soft antialiased edge (disc off: the Tab map, whole).
// (0.328.0) The viewport's render is premultiplied (blended onto its clear), so it is drawn as such: a faint wash keeps
// its strength instead of being multiplied by its alpha twice.
shader_type canvas_item;
render_mode blend_premul_alpha;

uniform bool disc = true;

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	float r = length(UV - vec2(0.5)) * 2.0;
	float a = disc ? 1.0 - smoothstep(1.0 - fwidth(r) * 1.5, 1.0, r) : 1.0;
	COLOR = vec4(c.rgb * a, c.a * a);
}
