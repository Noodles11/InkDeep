shader_type canvas_item;
render_mode unshaded, blend_disabled;
#include "res://assets/shaders/reef_density.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
// The sheet comes in the UV's x (PaperSeaCanvas.AddTile).
uniform float subdivisions = 4.0;
varying vec3 grid_point;
varying flat float solid;
void vertex() {
    solid = UV.y;
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
}
void fragment() {
    float depth_fraction = 2.0 * COLOR.a - 1.0;
    float tile_y = reef_plane_y - depth_fraction * reef_view.x + grid_point.y * REEF_VERTICAL_CELL;
    // The classification and exact contour use the same sheet coordinate from UV.x.
    if (solid < 0.5 && reef_section_density_smooth(density_field, grid_point, tile_y) < 0.0) discard;
    COLOR = vec4(depth_fraction, 0.0, 0.0, 1.0);
}
