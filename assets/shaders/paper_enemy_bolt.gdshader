shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

void fragment() {
	ALBEDO = vec3(1.0, 0.0509, 0.0732) * 4.0;
}
