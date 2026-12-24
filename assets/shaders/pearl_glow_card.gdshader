// The active pearl's light behind its close look on the HUD (ActivePearlView): the pattern it lays on the reef's floor
// lying in a clam (pearl_glow.gdshaderinc), on a flat sheet, all round from the pearl's place at the top of the screen.
shader_type canvas_item;
render_mode unshaded, blend_add;

#include "res://assets/shaders/pearl_glow.gdshaderinc"

uniform vec2 centre = vec2(0.0);           // on the sheet, px
uniform float metres_per_px = 0.01;
uniform float reach = 12.0;                // m, where it has faded out

void vertex() {
	// (The pearl rests a little over the floor it lights: glow_pos is the origin, the floor this far under it.)
	vec2 off = (VERTEX - centre) * metres_per_px;
	glow_world = vec3(off.x, -1.2, off.y);
}

void fragment() {
	COLOR = vec4(pearl_glow(glow_world) * (1.0 - smoothstep(reach * 0.45, reach * 0.95, length(glow_world.xz))), 1.0);
}
