// (0.401.0) A reef fish on a layer out of focus (ReefFishView, PaperLayers: two sheets or more from her plane): the fish
// blurred as its layer blurs (paper_layer.gdshaderinc), drawn as what that leaves of a small body: a soft oval of its
// kind's colour (body_colour), its plan's half length and half breadth (custom x, y) spread by the blur's radius (custom
// z), its strength thinned as it spreads (its area over the spread's). Custom w its turning to ink. The quad
// (PlanarEffects.Quad) is laid along the fish, its sides its plan's plus the blur on each side.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

uniform vec3 body_colour : source_color = vec3(0.6);
instance uniform float layer_under = 0.0;

varying vec2 v_local;
varying vec3 v_shape;
varying float v_ink;
varying vec2 v_world;

void vertex() {
	v_shape = INSTANCE_CUSTOM.xyz;
	v_ink = INSTANCE_CUSTOM.w;
	v_local = VERTEX * 2.0 * (v_shape.xy + v_shape.z);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	if (layer_hidden(SCREEN_UV, layer_under)) discard;
	vec2 half_size = max(v_shape.xy, vec2(0.01));
	float r = max(v_shape.z, 0.01);
	// The oval's signed distance (metres, near enough), blurred over r: a soft edge r wide either side.
	float d = (length(v_local / half_size) - 1.0) * min(half_size.x, half_size.y);
	float cover = 1.0 - smoothstep(-r, r, d);
	float thin = (half_size.x * half_size.y) / ((half_size.x + 0.5 * r) * (half_size.y + 0.5 * r));
	vec3 col = mix(body_colour, vec3(0.01, 0.006, 0.02), v_ink);
	float alpha = cover * thin * layer_seen(layer_under);
	COLOR = vec4(layer_paint(col, vec3(0.0), v_world, layer_under) * alpha, alpha);
}
