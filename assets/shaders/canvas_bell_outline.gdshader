// (0.385.0) Her outline when something covers her (BellView.Covered; the kelp over her plane): a thin warm-white line
// along her bell's silhouette, the edge of her own sprite (PaperBellView's canvas), drawn over the kelp (Order 9) so she
// can always be found. The same light as the old clementine_outline. shown fades it in and out.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform sampler2D sprite : filter_linear, repeat_disable;
uniform float shown = 0.0;
const vec3 LINE = vec3(1.0, 0.93, 0.75);

void fragment() {
	// Just outside her silhouette (anything of her at all), so her translucent bell and its inner shapes stay untouched.
	vec2 texel = 2.5 / vec2(textureSize(sprite, 0));
	float most = 0.0;
	for (int i = 0; i < 8; i++) {
		float a = float(i) * 0.7853982;
		most = max(most, smoothstep(0.02, 0.12, texture(sprite, UV + vec2(cos(a), sin(a)) * texel).a));
	}
	float line = most * (1.0 - smoothstep(0.02, 0.12, texture(sprite, UV).a)) * shown;
	COLOR = vec4(LINE * line, line);
}
