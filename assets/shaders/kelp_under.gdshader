// The Kelp Forest's strands under her plane (KelpView): a stand-in for the paper actor canvas, which draws them
// (canvas_kelp_under.gdshader). Nothing is drawn in the world itself.
shader_type spatial;
render_mode unshaded, cull_disabled;
uniform sampler2D kelp_offsets : filter_nearest, repeat_disable;
uniform vec2 kelp_eye;
uniform vec2 kelp_world;
uniform float kelp_depth;
uniform float kelp_time;

void fragment() {
	discard;
}
