// The continuous swimming-plane cut. The smooth density (as the sheets, the shoreline line and her beam: the lattice's
// tetrahedra drew straight and 45° edges, 0.285.0); it also handles the secret cover.
shader_type canvas_item;
render_mode unshaded, blend_disabled;
#include "res://assets/shaders/reef_density.gdshaderinc"
#include "res://assets/shaders/level_frame.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
instance uniform float cut_height;
instance uniform bool upper_lip = false;
varying vec2 tile_position;
void vertex() {
	tile_position = VERTEX * 0.5 + float(textureSize(density_field, 0).x - 3) * 0.5;
}
void fragment() {
	vec3 grid = vec3(tile_position.x, cut_height / REEF_VERTICAL_CELL, tile_position.y);
	float lift = upper_lip ? reef_view.y : 0.0;
	float tile_y = reef_plane_y + lift + cut_height;
	if (reef_section_density_smooth(density_field, grid, tile_y) < 0.0) discard;
	if (upper_lip) {
		vec3 swim_grid = grid + vec3(0.0, lift / REEF_VERTICAL_CELL, 0.0);
		float rises_from_rock = step(0.0, reef_section_density(density_field, swim_grid, tile_y));
		if (lf_reef_dissolve_keeping(vec3(0.0, reef_plane_y + lift, 0.0), FRAGCOORD.xy, 1.0, LF_REEF_HIGH_FADE * rises_from_rock)) discard;
	}
	// Blue records the native lip above the plane; red separately carries the sheets below it.
	COLOR = vec4(0.0, 1.0, lift / max(reef_view.x, 0.001), 1.0);
}
