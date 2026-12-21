shader_type canvas_item;
render_mode unshaded, blend_disabled;
#include "res://assets/shaders/reef_density.gdshaderinc"
#include "res://assets/shaders/rock_texture.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
// The sheet comes in the UV's x (PaperSeaCanvas.AddTile).
uniform float subdivisions = 4.0;
// (0.396.0) Where the tile lies (metres) and the sheet's seed (its band × 12 + sheet), for its blotches (PaperSeaCanvas.AddTile).
instance uniform vec2 tile_at;
instance uniform float sheet_seed;
varying vec2 local_at;
varying vec3 grid_point;
varying flat float solid;
void vertex() {
    solid = UV.y;
    local_at = VERTEX;
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
}
void fragment() {
    float depth_fraction = 2.0 * COLOR.a - 1.0;
    float tile_y = reef_plane_y - depth_fraction * reef_view.x + grid_point.y * REEF_VERTICAL_CELL;
    // The classification and exact contour use the same sheet coordinate from UV.x.
    float density = solid < 0.5 ? reef_section_density_smooth(density_field, grid_point, tile_y) : 1e3;
    float slope = max(fwidth(density), 1e-5); // (Before the discard: derivatives need the whole quad.)
    if (density < 0.0) discard;
    // (0.341.0) Its shoreline, as on the sheets over her plane (paper_sea_layer_above): a line about 1.5 px wide along the
    // contour, half seen, coming in over the first step under her plane so a sheet sinking past it does not pop. Carried
    // in the alpha over 1 (every reader tests alpha > 0.5; the veils over her add none), so only the rock's paint reads it
    // (reef_layer_colour_lined) and nothing swimming over it is struck through.
    // (0.350.0) The lower the sheet, the wider its line (the higher ones thinner: half again as wide at the bottom).
    float width = mix(1.0, 1.5, clamp(depth_fraction, 0.0, 1.0));
    float line = 0.5 * smoothstep(0.0, 0.097, depth_fraction) * (1.0 - smoothstep(0.8 * width, 1.6 * width, density / slope));
    // (0.396.0) Its dark blotches see-through, dithered: the sheet under it shows in their holes (its line kept whole).
    if (line < 0.05 && paper_dither(FRAGCOORD.xy) >= rock_blotch_cover(rock_blotch(local_at + tile_at, sheet_seed))) discard;
    COLOR = vec4(depth_fraction, 0.0, 0.0, 1.0 + line);
}
