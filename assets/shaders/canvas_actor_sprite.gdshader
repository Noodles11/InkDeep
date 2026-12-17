shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

#include "res://assets/shaders/paper_actor_occlusion.gdshaderinc"
uniform sampler2D sprite : filter_linear, repeat_disable;
uniform bool projected_view = false;
instance uniform float actor_y;

void fragment() {
	if (!projected_view && paper_actor_hidden(SCREEN_UV, actor_y)) discard;
	vec4 pixel = texture(sprite, UV);
	// The paint is already premultiplied. Tone-map its radiance before mixing it with the display.
	COLOR = vec4(paper_actor_display(pixel.rgb), pixel.a);
}
