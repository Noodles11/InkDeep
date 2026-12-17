// (0.285.0) A sheet over her plane is a faint veil, added into the canvas's green (her plane's rock keeps its 1 there,
// the veils stay under 0.5 over it) with nothing else touched: deeper in the rock it is denser, its edge softer the
// higher the sheet lies (as if out of focus), and fainter too, so only the rock overhead's shape shows (passage_frame).
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/reef_density.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform float subdivisions = 4.0;
const float SHEET_VEIL = 0.04;
varying vec3 grid_point;
void vertex() {
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
}
void fragment() {
    float depth_fraction = 2.0 * COLOR.a - 1.0;
    float tile_y = reef_plane_y - depth_fraction * reef_view.x + grid_point.y * REEF_VERTICAL_CELL;
    float density = reef_section_density_smooth(density_field, grid_point, tile_y);
    if (density <= 0.0) discard;
    float high = clamp(-depth_fraction, 0.0, 1.0);
    float veil = SHEET_VEIL * (1.0 - 0.55 * high) * smoothstep(0.0, 0.2 + 2.6 * high, density);
    // (Premultiplied with no alpha: the green is added, the depth in red and alpha kept.)
    COLOR = vec4(0.0, veil, 0.0, 0.0);
}
