// (0.426.0) A grain of the way down in the dark (WayDownView): a small soft speck of turquoise on a reef layer under her
// plane (paper_layer.gdshaderinc): fogged and out of focus as its sheet is, on the floor where that lies higher (a
// tunnel's), hidden only by rock at her plane or over it. Custom x: how strongly it glows; y: its tone, -1 greener to 1 bluer; z: its radius over its quad's half side (the rest its blur).
shader_type canvas_item;
render_mode unshaded, blend_add;
#include "res://assets/shaders/paper_layer.gdshaderinc"

instance uniform float layer_under = 0.0;

varying vec3 v_grain;

void vertex() {
	v_grain = INSTANCE_CUSTOM.xyz;
}

void fragment() {
	if (layer_hidden(SCREEN_UV, 0.1)) discard;
	float d = length(UV * 2.0 - 1.0);
	float soft = 1.0 - smoothstep(0.0, 1.0, d);
	float grain = 1.0 - smoothstep(0.4 * v_grain.z, 1.2 * v_grain.z, d);
	vec3 tone = mix(vec3(0.03, 0.60, 0.40), vec3(0.03, 0.46, 0.68), 0.5 + 0.5 * v_grain.y);
	COLOR = vec4(paper_actor_display(tone) * (0.7 * grain + 0.3 * soft * soft) * v_grain.x * layer_seen(layer_under), 1.0);
}
