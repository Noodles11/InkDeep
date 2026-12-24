// (0.428.0) A light of the lost swarm (LostSwarmView): a small soft blot of one of the family's colours, on whatever
// depth it is at (paper_layer.gdshaderinc): fogged under her plane, hidden only by rock at her plane or over it.
// Its colour is the instance's. Custom x: how strongly it glows; y: its radius over its quad's half side (the rest its blur); z: metres under her plane (over it, negative).
shader_type canvas_item;
render_mode unshaded, blend_add;
#include "res://assets/shaders/paper_layer.gdshaderinc"

varying vec3 v_light;
varying vec3 v_tone;

void vertex() {
	v_light = INSTANCE_CUSTOM.xyz;
	v_tone = COLOR.rgb;
}

void fragment() {
	if (v_light.z > 0.05 && layer_hidden(SCREEN_UV, 0.1)) discard;
	float d = length(UV * 2.0 - 1.0);
	float soft = 1.0 - smoothstep(0.0, 1.0, d);
	float core = 1.0 - smoothstep(0.0, max(v_light.y, 0.05), d);
	float glow = 0.55 * soft * soft + 0.45 * core * v_light.y;
	COLOR = vec4(paper_actor_display(v_tone) * glow * v_light.x * layer_seen(v_light.z), 1.0);
}
