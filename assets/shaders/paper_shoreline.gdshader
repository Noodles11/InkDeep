shader_type canvas_item;
render_mode unshaded, blend_mix;

#include "res://assets/shaders/reef_shoreline.gdshaderinc"

global uniform vec3 paper_view_eye;
instance uniform float cut_height;
varying vec2 world_point;
varying vec2 grid_point;
varying flat vec2 tile_offset;
varying flat float canvas_scale;

void vertex() {
	vec2 half_tile = vec2(float(textureSize(density_field, 0).x - 3));
	tile_offset = MODEL_MATRIX[3].xy - half_tile;
	world_point = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	grid_point = (VERTEX + half_tile) * 0.5;
	canvas_scale = length(CANVAS_MATRIX[1].xy);
}

void fragment() {
	vec3 world = vec3(world_point.x, reef_plane_y, world_point.y);
	vec3 grid = vec3(grid_point.x, cut_height / REEF_VERTICAL_CELL, grid_point.y);
	vec3 tile_origin = vec3(tile_offset.x, reef_plane_y + cut_height, tile_offset.y);
	vec4 ink = shoreline(world, grid, tile_origin, 1.0 / max(canvas_scale * SCREEN_PIXEL_SIZE.y, 1e-4), paper_view_eye);
	// Approximate the legacy HDR blend's lift on the display canvas until the entire world is composed in 2D.
	float coverage = 1.0 - pow(1.0 - ink.a, 1.75);
	COLOR = vec4(pow(max(ink.rgb, vec3(0.0)), vec3(1.0 / 2.2)), coverage);
}
