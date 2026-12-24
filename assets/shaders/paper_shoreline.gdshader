shader_type canvas_item;
render_mode unshaded, blend_mix;

#include "res://assets/shaders/reef_shoreline.gdshaderinc"
#include "res://assets/shaders/light_map.gdshaderinc"
#include "res://assets/shaders/eink.gdshaderinc"

global uniform vec3 paper_view_eye;
// (0.366.0) The sheets over her plane (paper_sea_layer_above): where one has rock, in her bubble where they show, it covers
// her plane's hatching with its own.
global uniform sampler2D paper_sheet_above_canvas;
global uniform bool paper_sheets_above;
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
	// (0.371.0: the sheets over her are seen everywhere, so wherever one has rock it covers her plane's hatching.)
	float covered = paper_sheets_above ? step(1e-4, texture(paper_sheet_above_canvas, SCREEN_UV).g) : 0.0;
	float hatched = 1.0 - covered;
	// (0.367.0) Her plane's line and hatching in the colour of the sheet under it, lit as it is there.
	vec4 light = light_map_at(world.xz);
	vec4 tint = vec4(reef_layer_colour(REEF_SHEET_STEP, light.a) * light.rgb * reef_day_under(REEF_SHEET_STEP, light.a), 1.0);
	// (0.430.0) On the e-ink her plane's edge and hatching are pen strokes: ink where the page is light, paper where it is dark.
	float page = eink_light(light.rgb);
	vec3 pen = mix(EINK_PAPER * 0.8, EINK_INK, smoothstep(0.45, 0.65, page));
	float share = eink_share(light.a);
	tint.rgb = mix(tint.rgb, pen, share);
	vec4 ink = shoreline(world, grid, tile_origin, 1.0 / max(canvas_scale * SCREEN_PIXEL_SIZE.y, 1e-4), paper_view_eye, hatched, tint, mix(REEF_RIM_GOLD, pen, share));
	// Approximate the legacy HDR blend's lift on the display canvas until the entire world is composed in 2D.
	float coverage = 1.0 - pow(1.0 - ink.a, 1.75);
	COLOR = vec4(pow(max(ink.rgb, vec3(0.0)), vec3(1.0 / 2.2)), coverage);
}
