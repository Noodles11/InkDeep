// A clam room's pearl lighting the chamber (ClamRoomView): its own colours (pearl_glow.gdshaderinc)
// laid over the chamber's floor and the foot of its walls, added to them like light — only in a cone of 120° from the
// clam's mouth toward the chamber's entrance, softly edged; the clam's shell keeps every bit of it off what lies behind.
// A patch of the ground's own surface, lifted a hair off it, reaching well past the chamber's mouth; the light floods
// out through the mouth and fades away smoothly long before the patch ends (reach), so it is never cut off.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "res://assets/shaders/pearl_floor_paint.gdshaderinc"

instance uniform bool paper_scenery = false;

void vertex() {
	if (paper_scenery) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	glow_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	ALBEDO = pearl_floor_paint();
}
