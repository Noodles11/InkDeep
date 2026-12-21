// (0.401.0) A sea anemone on the paper actor canvas (ReefFishView, with its clownfish on their layer): anemone.gdshader's
// swaying tentacles glowing at the tips, on its plan (PlanarEffects.AnemoneCanvas: each point's height in UV.x), seen
// on its layer (paper_layer.gdshaderinc). Per instance custom: rgb its body colour, a 1 for a nest anemone.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/paper_layer.gdshaderinc"

uniform float sway = 0.16;
uniform vec3 tip_color : source_color = vec3(1.0, 0.85, 0.95);
instance uniform float layer_under = 0.0;

varying vec3 body_color;
varying float is_nest;
varying vec3 v_paint;
varying vec2 v_world;

void vertex() {
	float t = COLOR.r;
	v_paint = COLOR.rgb;
	COLOR = vec4(1.0);
	vec2 origin = MODEL_MATRIX[3].xy;
	float phase = origin.x * 0.37 + origin.y * 0.53;
	float height = UV.x;
	float w1 = sin(TIME * 1.2 + phase + height * 2.5);
	float w2 = sin(TIME * 0.9 + phase * 1.3 + height * 2.0 + 1.7);
	VERTEX += vec2(w1, w2) * sway * t * t;
	body_color = INSTANCE_CUSTOM.rgb;
	is_nest = INSTANCE_CUSTOM.a;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	if (layer_hidden(SCREEN_UV, layer_under)) discard;
	float part = v_paint.b;
	float glow = v_paint.g;
	vec3 col = mix(body_color, tip_color, smoothstep(0.25, 1.0, glow) * (0.55 + 0.25 * is_nest));
	if (part > 0.9) col = vec3(0.02, 0.0, 0.03);
	else if (part > 0.4) col = body_color * 0.45;
	vec3 emission = col * (0.12 + (0.9 + 0.6 * is_nest) * glow * glow) * (part > 0.4 ? 0.0 : 1.0);
	float seen = layer_seen(layer_under);
	COLOR = vec4(layer_paint(col, emission, v_world, layer_under) * seen, seen);
}
