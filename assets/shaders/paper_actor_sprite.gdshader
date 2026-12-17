shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, blend_premul_alpha;
uniform sampler2D sprite : filter_linear, repeat_disable;

void fragment() {
	vec4 pixel = texture(sprite, UV);
	ALBEDO = pixel.rgb;
	ALPHA = pixel.a;
}
