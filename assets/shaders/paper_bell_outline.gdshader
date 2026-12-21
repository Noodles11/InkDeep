// Her outline when covered (PaperBellView): a stand-in for the paper actor canvas, which draws it
// (canvas_bell_outline.gdshader). Nothing is drawn in the world itself.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, blend_premul_alpha;
uniform sampler2D sprite : filter_linear, repeat_disable;
uniform float shown = 0.0;

void fragment() {
	discard;
}
