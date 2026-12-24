// The reef's boundary at her plane on an open level (0.141.0; ReefStreamer, the plane cap's next pass): where the reef
// meets her plane, the very edge the sim collides with (ReefContour, the density at her plane ≥ 0), drawn everywhere over
// the rock that would hide it (no depth test): thin and faint toward the screen's edge, plainer the closer to her, and
// thicker and brighter still where light falls on it. The beam widens the lit face according to its cross-section
// and the wall's density above and below the swim plane. In the depth's hue (ReefLook.Grade) away from her,
// white as it thickens near her or in her light;
// its course rounded (the density blended smoothly across the lattice, not by its tetrahedra), so it has no sharp corners.
// (0.408.0) It never moves: her bell stops at it (PlaneWorld.HerFits). (0.194.0) "Close to her" is only the few metres
// round her (line_near): with the closer camera it had spanned most of the screen, so her light made no difference.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, blend_mix, shadows_disabled;

#include "res://assets/shaders/reef_shoreline.gdshaderinc"

const float REEF_BAND = 21.0;

varying vec3 grid_position;
varying vec3 world;

void vertex() {
	float cut = reef_plane_y - MODEL_MATRIX[3].y;
	// (Only the band holding her plane draws it.)
	if (reef_volume < 0.5 || cut > 0.0 || cut <= -REEF_BAND) VERTEX.xz = vec2(0.0);
	VERTEX.y = cut;
	grid_position = vec3(VERTEX.x / 2.0, -cut / REEF_VERTICAL_CELL, VERTEX.z / 2.0);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 ink = shoreline(world, grid_position, MODEL_MATRIX[3].xyz, 2.0 / abs(PROJECTION_MATRIX[1][1]), CAMERA_POSITION_WORLD, 0.0, vec4(0.0), line_colour);
	ALBEDO = ink.rgb;
	ALPHA = ink.a;
}
